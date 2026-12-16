#nullable enable
using System;
using ParquetFiles.BlobHelpers;

namespace ConsoleApp
{
    public class ParquetItem
    {
        [ParquetColumn("id")]
        public long? Id { get; set; }

        [ParquetColumn("name")]
        public string? Name { get; set; }

        [ParquetColumn("status")]
        public int? StatusId { get; set; }

        [ParquetColumn("item_desc")]
        public string? Description { get; set; }

        [ParquetColumn("notes")]
        public string? Notes { get; set; }

        [ParquetColumn("created_at")]
        public DateTime? CreatedAt { get; set; }

        [ParquetColumn("updated_at")]
        public DateTime? UpdatedAt { get; set; }

        public override string ToString()
        {
            return $"{Id}::{Name}";
        }
    }
}