# ParquetFiles.BlobHelpers
This is a simple library and example console application to illustrate how to read and load data into class models from 
Parquet files saved to Azure Blob Storage by streaming them with [DuckDB](https://duckdb.org/) (via [DuckDB.NET](https://github.com/Giorgi/DuckDB.NET)) 
and hydrating your models with the high performance compiled mappers of [RepoDb](https://github.com/mikependon/RepoDB).

## Overview
This is useful for E-L-T (extract-load-transform) processes whereby you need to load the data into Memory, 
Sql Server (e.g. Azure SQL), etc. or any other location where there is no built-in or default mechanism for 
working with Parquet data.

### [Buy me a Coffee ☕](https://www.buymeacoffee.com/cajuncoding)
*I'm happy to share with the community, but if you find this useful (e.g for professional use), and are so inclinded,
then I do love-me-some-coffee!*

<a href="https://www.buymeacoffee.com/cajuncoding" target="_blank">
<img src="https://cdn.buymeacoffee.com/buttons/default-orange.png" alt="Buy Me A Coffee" height="41" width="174">
</a> 

## Nuget Package
To use in your project, add the [ParquetFiles.BlobHelpers NuGet package](https://www.nuget.org/packages/ParquetFiles.BlobHelpers) to your project.

### v3.0.1 Release Notes:
- Fixed reading from Blob Storage on Linux hosts (e.g. Azure Functions) failing with `Problem with the SSL CA cert (path? access rights?)`; DuckDB's `curl` Azure transport is now the default on Linux, which locates the system CA certificates (Windows keeps the default WinHTTP transport).
- Added `ParquetBlobReaderOptions.DefaultAzureTransportOptionType`; `AzureTransportOptionType` can still be overridden (or set to `null` to keep DuckDB's own default).

### v3.0 Release Notes (BREAKING CHANGES):
- DuckDB now replaces Parquet.NET as the underlying Parquet engine (v2.x remains available on NuGet if you still need the Parquet.NET based implementation).
- True row-by-row async streaming with minimal memory -- the whole file is no longer downloaded (to a MemoryStream or FileStream) before reading begins.
- Models are hydrated by RepoDb's high performance compiled mappers.
- New API: `ParquetBlobReader.ConnectAsync(...)` and `ReadAsync<T>()` which returns an `IAsyncEnumerable<T>` (replaces the constructor, `OpenAsync()` and `ReadAllAsync<T>()`).
  - The reader is now `IAsyncDisposable` and `ParquetBlobReaderOptions` was reworked (see below).
- The attributes are now `ParquetFiles.BlobHelpers.ParquetColumn` and `ParquetIgnore` (no longer from the `Parquet` namespace).
  - Decimal defaults of Precision 38 / Scale 18 are preserved.
- The DuckDB `azure` extension is bundled automatically at build time, matched to the DuckDB.NET version, so there is no runtime download or cold start.
- - This is extremely valuable for Azure Function deployements.
- Now targets `net8.0` and `net10.0`.
- The Parquet.Net and Azure.Storage.Blobs dependencies were removed (the only dependency is now RepoDb.DuckDb).

### v2.0 Release Notes:
- Updated to use the latest Parquet.NET v4.2.2
- Breaking changes in the underlying Parquet.NET necessitated breaking changes here in our API:
    - Mainly `Read<T>()` is now `ReadAllAsync<T>()` -- fully async but no longer supports yielding the enumerable due to limitations in the underlying `ParquetConvert` class at this time.
- Namespace was fixed for consistency ParquetFile.BlobHelpers is now ParquetFiles.BlobHelpers (plural).

### v1.0 Release Notes:
- Initial stable functioning release.

## Details
Processing data from a parquet file requires alot of seeking and traditionally therefore requires that the entire file be
provided in a readable and seekable Stream, which precluded reading data while streaming down from Blob in real-time
(the entire file had to be locally available, in memory or in a temp file).

DuckDB removes that limitation. It reads the Parquet file directly from Blob Storage (via its `azure` extension) using ranged requests,
and reads only the columns that your model needs. This library then:
1. Builds (and caches per model type) a `SELECT` that reads only the model's columns, `CAST` to the model's property types (in DuckDB's vectorized engine)
   and aliased to the property names that RepoDb expects.
2. Runs it with DuckDB.NET's streaming mode so that results are never materialized in memory first.
3. Hydrates your models one row at a time with RepoDb's compiled mappers, exposed as an `IAsyncEnumerable<TModel>`.

The result is a very (very) small memory footprint (e.g. Azure Functions often only have 1GB RAM) regardless of the size of the parquet file.
The DuckDB memory limit (default `256MB`) and number of threads (default `2`) are configurable via the options.

*Notes:*
- *A DuckDB connection runs one query at a time, so enumerate one `ReadAsync()` at a time per reader instance (create more readers if you need to read files in parallel).*
- *The Azure connection string is stored in a TEMPORARY (in-memory only) DuckDB Secret that is scoped to the reader and never persisted to disk.*
- *The library registers RepoDb's DuckDB provider for you (once, thread-safe) the first time you connect, and it does so without calling `GlobalConfiguration.Setup()` so your own RepoDb settings (e.g. `UseSqlServer()`) are left untouched.*

### Dependencies
1. [RepoDb.DuckDb](https://www.nuget.org/packages/RepoDb.DuckDb) -- brings in RepoDb and DuckDB.NET (the DuckDB native engine).

## Use Case Example (E-L-T)
We use this for loading data into Azure Sql via Azure Functions that handle our data-load processes. Unfortunately,
Azure Sql does not have native support for efficiently reading Parquet data like Azure Sql Warehouse or 
Azure Synapse Analytics (the new DW re-branding) -- the OpenRowset() function in DW and Azure Sql Analytics
has unique functionality that makes working with Parquet files much easier.

But, when Parquet is used as a data transport mechanism for API's, Micro-services, etc. then this becomes an issue
as Azure SQL is far appropriate to use as the persistence DB than DW.

And, there isn't alot of information out there about how to easily load a file from Blob storage and read it
efficiently with C# and .Net; which is what this library is for.

### Loading into Azure Sql (or other system)
By using a Model based approach to reading the data, this makes it exceptionally easy to then pipe that data 
into Azure Sql via your ORM or for high performance using SqlBulkHelpers (if you're a Dapper User) or RepoDb 
(which has a very similar Bulk Insert/Update capability OOTB)!

For example, if you're loading data with a Materialized Data pattern, and also using a serverless environment, 
such as Azure Functions, you can can use a distributed lock to ensure that only one process runs at a time
and then load and instantly switch out data into Live loading tables with these other libraries:
1. [Materialized Data Helpers via SqlBulkHelpers Library](https://github.com/cajuncoding/SqlBulkHelpers)
   - Accomplish a near instantaneous live Table refresh leaving the Live tables unblocked until all data is laoded and ready to be switched (in millesconds)!
2. [Implement a Distributed Mutex Application Lock via SqlAppLockHelper Library](https://github.com/cajuncoding/SqlAppLockHelper)
   - Implement background (fully asynchronous) data loading for Materialization of data and ensrue that only one process ever runs at a time with Serverless resources such as Azure Functions! 

## Example Usage

### 1. Define your Model
Properties are read from the Parquet column with the same name unless mapped with `[ParquetColumn]`; use `[ParquetIgnore]` for properties
that are not in the file (e.g. values you compute in code). Column values are `CAST` to your property types (nullable types are supported).
```csharp
using System;
using ParquetFiles.BlobHelpers;

public class ItemModel
{
    [ParquetColumn("ID")]
    public int? Id { get; set; }

    [ParquetColumn("Name")]
    public string Name { get; set; }

    //Read from the Parquet column named 'Budget' (the same as the property name)...
    public decimal? Budget { get; set; }

    [ParquetColumn("created_at")]
    public DateTime? CreatedAt { get; set; }

    //Not in the Parquet file...
    [ParquetIgnore]
    public bool IsLoaded { get; set; }
}
```

### 2. Stream the data (basic)
```csharp
using System;
using ParquetFiles.BlobHelpers;

//The reader MUST be disposed of properly (IAsyncDisposable)...
await using var parquetReader = await ParquetBlobReader.ConnectAsync(blobStorageConnectionString, blobContainerName);

//Rows are streamed one at a time; the whole file is never loaded into memory...
var x = 1;
await foreach (var item in parquetReader.ReadAsync<ItemModel>("my/folder/items.parquet.snappy"))
{
    Console.WriteLine($"{x++}) {item.Id} -- {item.Name}");
}
```

### 3. Streaming E-L-T into Sql Server in batches
This streams from Parquet, transforms/filters each row as it goes, and bulk inserts in batches so memory use stays flat no matter how large the file is.
This example uses `Select()`/`Where()`/`Buffer()` from [System.Interactive.Async](https://www.nuget.org/packages/System.Interactive.Async) 
and RepoDb's SQL Server bulk operations ([RepoDb.SqlServer.BulkOperations](https://www.nuget.org/packages/RepoDb.SqlServer.BulkOperations)).
```csharp
using System;
using System.Linq;
using Microsoft.Data.SqlClient;
using ParquetFiles.BlobHelpers;
using RepoDb;

const int batchSize = 5000;

await using var parquetReader = await ParquetBlobReader.ConnectAsync(blobStorageConnectionString, blobContainerName);
await using var sqlConnection = new SqlConnection(sqlConnectionString);
await sqlConnection.OpenAsync();

var itemsAsyncEnumerable = parquetReader.ReadAsync<ItemModel>("my/folder/items.parquet.snappy")
    .Where(item => item.Id.HasValue) //Filter (per row)...
    .Select(item => //Transform (per row)...
    {
        item.Name = item.Name?.Trim();
        item.IsLoaded = true;
        return item;
    });

//Buffer() yields batches of rows (it never reads the whole file) that we bulk insert as we go...
await foreach (var batch in itemsAsyncEnumerable.Buffer(batchSize))
{
    await sqlConnection.BulkInsertAsync("dbo.Items", batch);
}
```

### 4. Options & Logging
Logging is optional and is simply wired up with `Action<string>` handlers so you can direct it wherever you want (Console, ILogger, etc.).
```csharp
using System;
using ParquetFiles.BlobHelpers;

var options = new ParquetBlobReaderOptions()
{
    LogDebug = message => Console.WriteLine(message),
    LogWarning = message => Console.WriteLine($"WARNING: {message}"),
    MemoryLimit = "512MB", //DuckDB's own (native) memory limit; default is 256MB
    Threads = 4, //DuckDB threads used to decode the Parquet data; default is 2
    AllowExtensionDownloadFallback = true, //Default; see the bundled extension section below
    AzureTransportOptionType = "curl" //Optional: defaults to "curl" on Linux (to locate the system CA certificates) and DuckDB's default (WinHTTP) on Windows
};

await using var parquetReader = await ParquetBlobReader.ConnectAsync(blobStorageConnectionString, blobContainerName, options);
```

| Option | Default | Description |
| --- | --- | --- |
| `MemoryLimit` | `"256MB"` | DuckDB's memory limit (native memory, outside the .NET GC). |
| `Threads` | `2` | DuckDB worker threads used to decode Parquet data. |
| `BundledExtensionsDirectory` | `AppContext.BaseDirectory/duckdb_extensions` | Folder containing the bundled DuckDB extensions. |
| `AllowExtensionDownloadFallback` | `true` | Allow DuckDB to download the `azure` extension at runtime if the bundled one can't be loaded. |
| `AzureTransportOptionType` | `"curl"` on Linux, `null` elsewhere | DuckDB's `azure_transport_option_type`; `curl` on Linux avoids `Problem with the SSL CA cert` errors (e.g. on Azure Functions). Set to `null` to keep DuckDB's own default. |
| `LogDebug` / `LogWarning` | `null` | Optional `Action<string>` log handlers. |

### 5. Bundled DuckDB extension (no cold start)
DuckDB needs its `azure` extension to read from Blob Storage, and by default it downloads it on first use (from extensions.duckdb.org) which adds a 
cold start penalty and a runtime dependency on the internet. To avoid this, this package ships MSBuild targets that bundle the extension automatically:
- **Zero maintenance:** the DuckDB version is derived at build time from the resolved `DuckDB.NET.Bindings.Full` package version (e.g. `1.5.6.1` => DuckDB `v1.5.6`), 
so updating the NuGet packages always bundles the matching extension.
- The extension is downloaded (and decompressed) once per machine and cached under your NuGet package root (`duckdb.bundled-extensions-cache`), then copied into the build/publish
output in DuckDB's layout (e.g. `duckdb_extensions/v1.5.6/linux_amd64/azure.duckdb_extension`).
- The targets are in both the `build` and `buildTransitive` folders of the package, so they also apply to projects that reference a class library that uses this package 
(e.g. an Azure Functions project). *Note: a plain `ProjectReference` to this library's project (instead of the NuGet package) does not flow these, so import `build/ParquetFiles.BlobHelpers.targets` explicitly (as the sample ConsoleApp does).*
- **RID aware:** if a `RuntimeIdentifier` is set (e.g. `linux-x64`) then only that platform is bundled; otherwise `linux_amd64` and `windows_amd64` are bundled to the build output 
for local development, but only `linux_amd64` is copied to the publish output (e.g. Azure Functions on Linux) to keep deployments small.
- If the extension could not be bundled or loaded, then at runtime DuckDB downloads it (unless `AllowExtensionDownloadFallback = false`) and a warning is logged via `LogWarning`.

The behavior may be overridden with these MSBuild properties (e.g. in your `.csproj`):

| Property | Default | Description |
| --- | --- | --- |
| `DuckDbBundledExtensions` | `azure` | Semicolon delimited list of DuckDB extensions to bundle (set blank to disable bundling). |
| `DuckDbBundledExtensionPlatforms` | *(blank)* | Platforms to bundle (e.g. `linux_amd64;windows_amd64`); when blank it is resolved from the `RuntimeIdentifier` or else `linux_amd64;windows_amd64`. |
| `DuckDbPublishedExtensionPlatforms` | `linux_amd64` | Platforms copied to the publish output when no `RuntimeIdentifier` is set. |
| `DuckDbBundledExtensionsFolderName` | `duckdb_extensions` | Output folder name (must match `ParquetBlobReaderOptions.BundledExtensionsDirectory`). |
| `DuckDbExtensionsRepositoryUrl` | `https://extensions.duckdb.org` | Where the extensions are downloaded from at build time. |
| `DuckDbNetBindingsPackageId` | `DuckDB.NET.Bindings.Full` | The package used to determine the DuckDB version. |
