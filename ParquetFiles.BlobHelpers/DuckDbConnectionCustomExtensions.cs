using System.IO;
using System.Threading;
using System.Threading.Tasks;
using DuckDB.NET.Data;

namespace ParquetFiles.BlobHelpers
{
    internal static class DuckDbConnectionCustomExtensions
    {
        internal static async Task ExecuteSqlAsync(this DuckDBConnection duckDbConnection, string sql, CancellationToken cancellationToken)
        {
            await using var duckDbCommand = duckDbConnection.CreateCommand();
            duckDbCommand.CommandText = sql;
            await duckDbCommand.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Loads the Azure extension from the folder bundled by the build (no download, no cold start penalty), and only
        /// falls back to DuckDB's runtime download if the bundled extension is missing (e.g. an unsupported platform).
        /// </summary>
        internal static async Task LoadAzureExtensionAsync(this DuckDBConnection duckDbConnection, ParquetBlobReaderOptions options, CancellationToken cancellationToken)
        {
            var extensionsDirectory = options.BundledExtensionsDirectory;
            if (!string.IsNullOrWhiteSpace(extensionsDirectory) && Directory.Exists(extensionsDirectory))
            {
                try
                {
                    await duckDbConnection.ExecuteSqlAsync(
                        $"SET autoinstall_known_extensions = false; SET extension_directory = '{extensionsDirectory.Replace("'", "''")}'; LOAD azure;",
                        cancellationToken
                    ).ConfigureAwait(false);

                    options.LogDebug?.Invoke($"[{nameof(ParquetBlobReader)}] Loaded the bundled DuckDB [azure] extension from [{extensionsDirectory}].");
                    return;
                }
                catch (DuckDBException exc) when (options.AllowExtensionDownloadFallback)
                {
                    options.LogWarning?.Invoke($"[{nameof(ParquetBlobReader)}] The bundled DuckDB [azure] extension could not be loaded from [{extensionsDirectory}] so it will be downloaded at runtime; {exc.Message}");
                }
            }
            else if (!options.AllowExtensionDownloadFallback)
            {
                throw new DirectoryNotFoundException($"The bundled DuckDB extensions folder [{extensionsDirectory}] does not exist and runtime download is disabled.");
            }
            else
            {
                options.LogWarning?.Invoke($"[{nameof(ParquetBlobReader)}] The bundled DuckDB extensions folder [{extensionsDirectory}] does not exist so the [azure] extension will be downloaded at runtime.");
            }

            //Fallback: let DuckDB download & install the extension (into its default per-user extension folder) and then load it...
            await duckDbConnection.ExecuteSqlAsync("SET autoinstall_known_extensions = true; RESET extension_directory; INSTALL azure; LOAD azure;", cancellationToken).ConfigureAwait(false);
        }
    }
}
