#nullable enable
using ParquetFiles.BlobHelpers;
using System;
using System.Diagnostics;
using System.Threading.Tasks;

namespace ConsoleApp
{
    class Program
    {
        static async Task Main(string[] args)
        {
            var config = new ParquetReaderConsoleAppConfig();
            var options = new ParquetBlobReaderOptions() { LogDebug = Console.WriteLine, LogWarning = Console.WriteLine };

            //Reader is IAsyncDisposable!
            await using var parquetBlobReader = await ParquetBlobReader.ConnectAsync(
                config.AzureBlobStorageConnectionString,
                config.BlobContainerName,
                options
            ).ConfigureAwait(false);

            //Example of Streaming a Parquet File into the specified Model (by Generic Type) one row at a time.
            //NOTE: Results are streamed (never fully loaded in memory) so they can only be enumerated once, and there is no
            //          Linq OrderBy() here; per-row filtering/transforms can be added with Where()/Select() from System.Interactive.Async.
            var timer = Stopwatch.StartNew();
            var count = 0;
            await foreach (var item in parquetBlobReader.ReadAsync<ParquetItem>("some_folder/my_test_file.parquet.snappy").ConfigureAwait(false))
            {
                Console.WriteLine($"{++count}) {item}");
            }

            Console.WriteLine($"[{count}] Valid Items found in [{timer.ToElapsedTimeDescriptiveFormat()}]!");
        }

        public class FCModel
        {
            [ParquetColumn("name")]
            public string? Name { get; set; }

            [ParquetColumn("budget")]
            public decimal? Budget { get; set; }
        }
    }
}
