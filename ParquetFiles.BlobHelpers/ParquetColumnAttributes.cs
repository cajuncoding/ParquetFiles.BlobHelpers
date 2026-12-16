using System;

namespace ParquetFiles.BlobHelpers
{
    /// <summary>
    /// BBernard
    /// Maps a Model Property to a differently named column in the Parquet file (e.g. [ParquetColumn("Genre_ID")] => GenreId).
    /// Properties without this attribute are read from the Parquet column with the same name as the Property.
    /// </summary>
    [AttributeUsage(AttributeTargets.Property, Inherited = true, AllowMultiple = false)]
    public sealed class ParquetColumnAttribute : Attribute
    {
        public ParquetColumnAttribute(string name)
        {
            Name = string.IsNullOrWhiteSpace(name) ? throw new ArgumentNullException(nameof(name)) : name;
        }

        /// <summary>The name of the column in the Parquet file.</summary>
        public string Name { get; }
    }

    /// <summary>
    /// BBernard
    /// Excludes a Model Property from being read from the Parquet file (e.g. a value computed in code after reading).
    /// </summary>
    [AttributeUsage(AttributeTargets.Property, Inherited = true, AllowMultiple = false)]
    public sealed class ParquetIgnoreAttribute : Attribute
    {
    }
}
