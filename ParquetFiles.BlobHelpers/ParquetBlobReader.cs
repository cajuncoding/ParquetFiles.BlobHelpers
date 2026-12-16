using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using DuckDB.NET.Data;
using RepoDb;
using RepoDb.Reflection;

namespace ParquetFiles.BlobHelpers
{
    /// <summary>
    /// BBernard
    /// Streams Parquet files directly from Azure Blob Storage into Models with minimal memory footprint:
    ///  - DuckDB reads the Parquet file directly from Blob Storage (via its Azure extension) reading only the columns the Model needs.
    ///  - Each column is CAST to the Model Property's type (in DuckDB's vectorized engine) and aliased to the RepoDb mapped Property name.
    ///  - RepoDb's compiled (high performance) mapper hydrates the Models one row at a time as an IAsyncEnumerable&lt;TModel&gt;.
    ///
    /// Usage:
    ///     await using var parquetReader = await ParquetBlobReader.ConnectAsync(blobConnectionString, blobContainerName);
    ///     await foreach (var item in parquetReader.ReadAsync&lt;ItemModel&gt;("my/folder/items.parquet.snappy"))
    ///         ...
    ///
    /// NOTE: A DuckDB connection runs one query at a time, so enumerate one ReadAsync() at a time per reader instance.
    /// </summary>
    public sealed class ParquetBlobReader : IAsyncDisposable
    {
        private static readonly ConcurrentDictionary<Type, string> _selectColumnsSqlCache = new();
        private static readonly object _repoDbDuckDbRegistrationLock = new();

        private readonly DuckDBConnection _duckDbConnection;

        private ParquetBlobReader(DuckDBConnection duckDbConnection, string blobContainerName)
        {
            _duckDbConnection = duckDbConnection;
            ContainerName = blobContainerName;
        }

        /// <summary>The Blob Storage Container that the Parquet files are read from.</summary>
        public string ContainerName { get; }

        /// <summary>
        /// Creates an in-memory DuckDB instance that is configured (Azure extension & temporary Secret) to read Parquet files from the specified Blob Storage Container.
        /// The returned reader must be disposed.
        /// </summary>
        public static async Task<ParquetBlobReader> ConnectAsync(
            string blobConnectionString,
            string blobContainerName,
            ParquetBlobReaderOptions options = null,
            CancellationToken cancellationToken = default
        )
        {
            if (string.IsNullOrWhiteSpace(blobConnectionString)) throw new ArgumentNullException(nameof(blobConnectionString));
            if (string.IsNullOrWhiteSpace(blobContainerName)) throw new ArgumentNullException(nameof(blobContainerName));

            EnsureRepoDbDuckDbProviderIsRegistered();
            options ??= new ParquetBlobReaderOptions();

            var duckDbConnection = new DuckDBConnection("DataSource=:memory:");
            try
            {
                await duckDbConnection.OpenAsync(cancellationToken).ConfigureAwait(false);
                await duckDbConnection.ExecuteSqlAsync($"SET memory_limit = {ToSqlLiteral(options.MemoryLimit)}; SET threads = {options.Threads};", cancellationToken).ConfigureAwait(false);
                await duckDbConnection.LoadAzureExtensionAsync(options, cancellationToken).ConfigureAwait(false);

                if (!string.IsNullOrWhiteSpace(options.AzureTransportOptionType))
                    await duckDbConnection.ExecuteSqlAsync($"SET azure_transport_option_type = {ToSqlLiteral(options.AzureTransportOptionType)};", cancellationToken).ConfigureAwait(false);

                //NOTE: The Secret is TEMPORARY (in-memory only) and scoped to this in-memory DuckDB instance; it is never persisted to disk.
                await duckDbConnection.ExecuteSqlAsync($"CREATE SECRET (TYPE azure, CONNECTION_STRING {ToSqlLiteral(blobConnectionString)});", cancellationToken).ConfigureAwait(false);

                return new ParquetBlobReader(duckDbConnection, blobContainerName);
            }
            catch
            {
                await duckDbConnection.DisposeAsync().ConfigureAwait(false);
                throw;
            }
        }

        /// <summary>
        /// Streams the Parquet file at the specified Blob path (within the Container) as hydrated Models, one row at a time.
        /// </summary>
        public async IAsyncEnumerable<TModel> ReadAsync<TModel>(string blobFilePath, [EnumeratorCancellation] CancellationToken cancellationToken = default)
            where TModel : class, new()
        {
            if (string.IsNullOrWhiteSpace(blobFilePath)) throw new ArgumentNullException(nameof(blobFilePath));

            await using var duckDbCommand = _duckDbConnection.CreateCommand();
            //NOTE: Streaming Mode is critical; otherwise DuckDB.NET materializes the entire result set in (native) memory before the first row is returned!
            duckDbCommand.UseStreamingMode = true;
            duckDbCommand.CommandText = BuildParquetSelectSql<TModel>($"az://{ContainerName}/{blobFilePath.TrimStart('/')}");

            await using var dataReader = await duckDbCommand.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            await foreach (var model in DataReader.ToEnumerableAsync<TModel>(dataReader, cancellationToken: cancellationToken).ConfigureAwait(false))
                yield return model;
        }

        /// <summary>
        /// Builds the DuckDB query that reads (only) the Model's columns from the Parquet file, CAST to the Model's Property types
        /// and aliased to the RepoDb mapped Property names, so RepoDb's compiled mapper can hydrate the Models directly.
        /// </summary>
        public static string BuildParquetSelectSql<TModel>(string parquetFileUri) where TModel : class
            => $"SELECT {_selectColumnsSqlCache.GetOrAdd(typeof(TModel), BuildSelectColumnsSql)} FROM read_parquet({ToSqlLiteral(parquetFileUri)})";

        public ValueTask DisposeAsync() => _duckDbConnection.DisposeAsync();

        /// <summary>
        /// Registers RepoDb's DuckDB provider once (thread-safe) when first needed, so the library works with zero setup.
        /// NOTE: We intentionally do NOT call GlobalConfiguration.Setup() because that resets the application's other RepoDb settings (e.g. UseSqlServer);
        ///         instead the provider's own bootstrap is initialized directly.
        /// </summary>
        private static void EnsureRepoDbDuckDbProviderIsRegistered()
        {
            if (DuckDbBootstrap.IsInitialized) return;

            lock (_repoDbDuckDbRegistrationLock)
            {
                if (!DuckDbBootstrap.IsInitialized)
                    new GlobalConfiguration().UseDuckDb();
            }
        }

        private static string BuildSelectColumnsSql(Type modelType)
        {
            //NOTE: We use RepoDb's own Property cache (and mapped names) so the aliases always match what RepoDb's compiled mapper expects...
            var selectColumns = PropertyCache.Get(modelType)
                .Where(p => p.PropertyInfo.CanWrite && p.PropertyInfo.GetCustomAttribute<ParquetIgnoreAttribute>() is null)
                .Select(p =>
                {
                    var parquetColumn = ToSqlIdentifier(p.PropertyInfo.GetCustomAttribute<ParquetColumnAttribute>()?.Name ?? p.PropertyInfo.Name);
                    var mappedPropertyName = ToSqlIdentifier(p.GetMappedName());
                    var duckDbType = ParquetDuckDbTypeMappings.GetDuckDbCastTypeOrNull(p.PropertyInfo.PropertyType);
                    return duckDbType is null
                        ? $"{parquetColumn} AS {mappedPropertyName}"
                        : $"CAST({parquetColumn} AS {duckDbType}) AS {mappedPropertyName}";
                })
                .ToList();

            return selectColumns.Count > 0
                ? selectColumns.ToCsvString(includeSpaceForReadability: true)
                : throw new InvalidOperationException($"The Model [{modelType.Name}] has no writable Properties to read from the Parquet file.");
        }

        private static string ToSqlIdentifier(string name) => $"\"{name.Replace("\"", "\"\"")}\"";

        private static string ToSqlLiteral(string value) => $"'{value.Replace("'", "''")}'";
    }
}
