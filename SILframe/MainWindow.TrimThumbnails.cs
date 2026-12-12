using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using SILframe.Player;

namespace SILframe;

public sealed partial class MainWindow
{
    private CancellationTokenSource? _thumbnailCancellation;

    private void PositionThumbnailStrip()
    {
        var strip = TrimThumbnailStrip;
        if (strip.Children.Count == 0)
        {
            return;
        }

        var width = Math.Max(0, Timeline.TrackWidth - 2);
        strip.Width = width;
        strip.Height = TrimTimeline.TrackHeight - 2;
        var cellWidth = width / strip.Children.Count;
        for (var i = 0; i < strip.Children.Count; i++)
        {
            var tile = (Image)strip.Children[i];
            tile.Width = cellWidth;
            tile.Height = strip.Height;
            Canvas.SetLeft(tile, i * cellWidth);
        }
    }

    private async Task LoadTrimThumbnailsAsync()
    {
        var track = Timeline;
        if (_loadedPath is not { } source || !track.IsValid || _thumbnailCancellation is not null ||
            EditorPanel.Visibility != Visibility.Visible || _isClosing)
        {
            return;
        }

        // Reserve the final slots up front. A partially filled strip survives
        // closing and reopening the editor, but never a change of file.
        var strip = TrimThumbnailStrip;
        if (strip.Children.Count == 0)
        {
            var count = Math.Clamp((int)Math.Round(track.TrackWidth / 72), 2, ThumbnailSamples.MaxTiles);
            count = Math.Min(count, Math.Max(1, (int)Math.Ceiling(track.Duration * 24)));
            for (var i = 0; i < count; i++)
            {
                strip.Children.Add(new Image { Stretch = Stretch.UniformToFill, IsHitTestVisible = false });
            }
            PositionThumbnailStrip();
        }

        var missing = new Queue<(Image Tile, double Seconds, int Preview)>();
        foreach (var i in ThumbnailSamples.TileOrder(strip.Children.Count))
        {
            var tile = (Image)strip.Children[i];
            var time = ThumbnailSamples.Time(i, strip.Children.Count, track.Duration);
            var preview = Array.IndexOf(_seekPreviewTimes, time);
            if (preview >= 0)
            {
                tile.Source ??= _seekPreviewBitmaps[preview];
            }
            if (tile.Source is null)
            {
                missing.Enqueue((tile, time, preview));
            }
        }

        if (missing.Count == 0)
        {
            return;
        }

        using var cancellation = new CancellationTokenSource();
        _thumbnailCancellation = cancellation;
        var token = cancellation.Token;

        // Queue access and bitmap assignment stay on the UI thread. Only the
        // independent FFmpeg seeks run in parallel, at below-normal priority.
        async Task FillTilesAsync()
        {
            while (!token.IsCancellationRequested && missing.TryDequeue(out var item))
            {
                var paths = await Task.Run(() => GenerateSeekPreviewBatchAsync(source, new[] { item.Seconds }, token), token);
                if (paths is null)
                {
                    continue;
                }

                try
                {
                    token.ThrowIfCancellationRequested();
                    var image = await ReadThumbnailAsync(paths[0]);
                    token.ThrowIfCancellationRequested();
                    item.Tile.Source = image;
                    if (item.Preview >= 0)
                    {
                        _seekPreviewBitmaps[item.Preview] = image;
                    }
                }
                finally
                {
                    DeleteThumbnailFiles(paths);
                }
            }
        }

        try
        {
            var workers = Math.Min(missing.Count, Math.Clamp(Environment.ProcessorCount / 4, 1, 4));
            await Task.WhenAll(Enumerable.Range(0, workers).Select(_ => FillTilesAsync()));
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            // The timeline remains usable if a thumbnail cannot be decoded.
            App.WriteErrorLog(ex);
        }
        finally
        {
            if (ReferenceEquals(_thumbnailCancellation, cancellation))
            {
                _thumbnailCancellation = null;
            }
        }
    }

    private void CancelThumbnailGeneration()
    {
        _thumbnailCancellation?.Cancel();
        _thumbnailCancellation = null;
    }
}
