using System.Collections.Generic;

namespace ParquetFiles.BlobHelpers
{
    internal static class EnumerableCustomExtensions
    {
        internal static string ToCsvString(this IEnumerable<string> values, bool includeSpaceForReadability = false)
            => string.Join(includeSpaceForReadability ? ", " : ",", values);
    }
}
