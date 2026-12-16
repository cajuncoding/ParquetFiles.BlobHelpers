using System;
using System.IO;

namespace ParquetFiles.BlobHelpers
{
    /// <summary>
    /// BBernard
    /// Options for the ParquetBlobReader; the defaults are tuned for a small footprint in serverless (e.g. Azure Functions Consumption plan) hosts.
    /// </summary>
    public class ParquetBlobReaderOptions
    {
        /// <summary>The folder name (relative to the app's base directory) where the build bundles the DuckDB extensions.</summary>
        public const string DefaultBundledExtensionsFolderName = "duckdb_extensions";

        /// <summary>DuckDB's own memory limit (native memory, outside the .NET GC).</summary>
        public string MemoryLimit { get; set; } = "256MB";

        /// <summary>DuckDB worker threads used to decode Parquet data.</summary>
        public int Threads { get; set; } = 2;

        /// <summary>Folder containing the bundled DuckDB extensions (in DuckDB's [version]/[platform]/[name].duckdb_extension layout).</summary>
        public string BundledExtensionsDirectory { get; set; } = Path.Combine(AppContext.BaseDirectory, DefaultBundledExtensionsFolderName);

        /// <summary>
        /// If the bundled Azure extension can't be loaded, allow DuckDB to download it at runtime (from extensions.duckdb.org)
        /// rather than failing; this is logged as a warning because it adds a cold-start penalty.
        /// </summary>
        public bool AllowExtensionDownloadFallback { get; set; } = true;

        /// <summary>
        /// Optional override of DuckDB's [azure_transport_option_type] setting (e.g. "curl"),
        /// which some Linux hosts need when the default transport can't locate the CA certificates.
        /// </summary>
        public string AzureTransportOptionType { get; set; }

        /// <summary>Optional handler for debug messages (e.g. Console.WriteLine).</summary>
        public Action<string> LogDebug { get; set; }

        /// <summary>Optional handler for warning messages (e.g. falling back to the runtime download of the DuckDB extension).</summary>
        public Action<string> LogWarning { get; set; }
    }
}
