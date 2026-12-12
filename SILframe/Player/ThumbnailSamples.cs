namespace SILframe.Player;

internal static class ThumbnailSamples
{
    public const int MaxTiles = 12;

    public static double Time(int index, int count, double duration) => duration * (index + 0.5) / count;

    // Keep the hover previews at roughly five-second intervals. Snap the
    // closest samples to the strip's midpoints so the two can reuse frames.
    public static double[] PreviewTimes(double duration)
    {
        var count = (int)Math.Clamp(Math.Ceiling(duration / 5), MaxTiles, 160);
        var times = Enumerable.Range(0, count).Select(i => Time(i, count, duration)).ToArray();
        for (var i = 0; i < MaxTiles; i++)
        {
            times[PreviewIndex(i, count)] = Time(i, MaxTiles, duration);
        }
        return times;
    }

    private static int PreviewIndex(int tile, int count) => (int)((tile + 0.5) * count / MaxTiles);

    public static IEnumerable<int> PreviewOrder(int count) =>
        TileOrder(MaxTiles).Select(i => PreviewIndex(i, count)).Concat(TileOrder(count)).Distinct();

    // Cover both ends and the middle first, then fill the largest gaps.
    public static IEnumerable<int> TileOrder(int count)
    {
        if (count <= 0)
        {
            yield break;
        }
        yield return 0;
        if (count == 1)
        {
            yield break;
        }
        yield return count - 1;
        var gaps = new Queue<(int First, int Last)>();
        gaps.Enqueue((1, count - 2));
        while (gaps.TryDequeue(out var gap))
        {
            if (gap.First <= gap.Last)
            {
                int middle = (gap.First + gap.Last) / 2;
                yield return middle;
                gaps.Enqueue((gap.First, middle - 1));
                gaps.Enqueue((middle + 1, gap.Last));
            }
        }
    }
}
