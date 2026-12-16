using System;
using System.Collections.Frozen;
using System.Collections.Generic;

namespace ParquetFiles.BlobHelpers
{
    /// <summary>
    /// BBernard
    /// The DuckDB SQL types that Parquet columns are CAST to so that they match the .NET Property types of the Models
    /// exactly (which keeps RepoDb's compiled mappers fast and free of any type conversion surprises).
    /// NOTE: A FrozenDictionary gives us a readable, declarative mapping table with fast, allocation free lookups.
    /// </summary>
    internal static class ParquetDuckDbTypeMappings
    {
        private static readonly FrozenDictionary<Type, string> _duckDbCastTypesByPropertyType = new Dictionary<Type, string>
        {
            [typeof(string)] = "VARCHAR",
            [typeof(int)] = "INTEGER",
            [typeof(long)] = "BIGINT",
            [typeof(short)] = "SMALLINT",
            [typeof(byte)] = "UTINYINT",
            [typeof(bool)] = "BOOLEAN",
            //NOTE: Matches the original Parquet.Net decimal defaults (Precision = 38, Scale = 18)...
            [typeof(decimal)] = "DECIMAL(38, 18)",
            [typeof(double)] = "DOUBLE",
            [typeof(float)] = "FLOAT",
            [typeof(DateTime)] = "TIMESTAMP",
            [typeof(DateTimeOffset)] = "TIMESTAMPTZ",
            [typeof(DateOnly)] = "DATE",
            [typeof(TimeOnly)] = "TIME",
            [typeof(Guid)] = "UUID",
        }.ToFrozenDictionary();

        /// <summary>
        /// Gets the DuckDB type to CAST to for the specified Property type (Nullable types use their underlying type);
        /// returns null for any other type, which is then read as-is from the Parquet file.
        /// </summary>
        internal static string GetDuckDbCastTypeOrNull(Type propertyType)
            => _duckDbCastTypesByPropertyType.GetValueOrDefault(Nullable.GetUnderlyingType(propertyType) ?? propertyType);
    }
}
