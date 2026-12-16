using System.Diagnostics;

namespace ParquetFiles.BlobHelpers
{
    public static class TimeSpanCustomExtensions
    {
        public static string ToElapsedTimeDescriptiveFormat(this Stopwatch timer)
        {
            var timeSpan = timer.Elapsed;
            var descriptiveFormat = $"{timeSpan:hh\\h\\:mm\\m\\:ss\\s\\:fff\\m\\s}";
            return descriptiveFormat;
        }
    }
}
