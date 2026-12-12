namespace SILframe.Player;

internal enum TrimDragTarget { Playhead, Start, End }

// Drawing and pointer handling must agree even when a handle covers the playhead.
internal readonly record struct TrimTimeline(double Width, double Duration)
{
    public const double Padding = 12;
    public const double TrackTop = 18;
    public const double TrackHeight = 52;
    public double TrackWidth => Math.Max(0, Width - 2 * Padding);
    public bool IsValid => TrackWidth > 0 && double.IsFinite(Duration) && Duration > 0;

    public double XAt(double seconds) => Padding + Math.Clamp(seconds / Duration, 0, 1) * TrackWidth;
    public double TimeAt(double x) => Math.Clamp((x - Padding) / TrackWidth, 0, 1) * Duration;

    public (TrimDragTarget Target, double Offset) HitTest(double x, double y, double start, double end, double position)
    {
        var headOffset = x - XAt(position);
        if (y >= TrackTop && y < TrackTop + TrackHeight)
        {
            // Inside the filmstrip the visible range handles take precedence.
            // A little extra room at their edges must not steal a nearby yellow line.
            var left = x - XAt(start);
            var right = x - XAt(end);
            var nearerStart = Math.Abs(left) <= Math.Abs(right);
            var offset = nearerStart ? left : right;
            if (Math.Abs(offset) <= 8 || (Math.Abs(offset) <= 14 && Math.Abs(headOffset) > 6))
            {
                return (nearerStart ? TrimDragTarget.Start : TrimDragTarget.End, offset);
            }
        }

        // The two exposed ends always seek, including at the first and last frame.
        var radius = y < TrackTop || y >= TrackTop + TrackHeight ? 12 : 5;
        return (TrimDragTarget.Playhead, Math.Abs(headOffset) <= radius ? headOffset : 0);
    }
}

internal sealed class TrimSeek
{
    private long? _releasedAt;
    private double? _lastPreview;
    private long _nextPreviewAt;
    private bool _settled;
    public double? Target { get; private set; }
    public bool NeedsUpdates => Target.HasValue && !_settled;

    public void Move(double seconds)
    {
        Target = seconds;
        _releasedAt = null;
        _settled = false;
    }

    // Draw every pointer movement, but send only the latest preview to the decoder.
    public double? TakePreview(long now)
    {
        if (Target is not { } target || _releasedAt.HasValue || _lastPreview == target || now < _nextPreviewAt)
        {
            return null;
        }

        _nextPreviewAt = now + 40;
        _lastPreview = target;
        return target;
    }

    public bool Release(long now)
    {
        _releasedAt = now;
        return Target.HasValue && Target != _lastPreview;
    }

    public double Resolve(double actual, bool seeking, double? frameRate, double speed, long now)
    {
        if (Target is not { } target)
        {
            return actual;
        }
        if (_releasedAt is not { } released)
        {
            return target;
        }

        // A completed command can still report the frame from the previous seek.
        // Hand control back on the requested frame (or subsequent playback).
        var frame = 1 / (frameRate is > 0 ? frameRate.Value : 24) + 0.001;
        // A paused video reports the start of the displayed frame. Keep the
        // requested edit time within that frame, including the very end.
        if (speed == 0 && !seeking && Math.Abs(actual - target) <= frame)
        {
            _settled = true;
            return target;
        }
        if (_settled && speed > 0)
        {
            // Playback may resume long after the original seek.
            _settled = false;
            released = now;
            _releasedAt = now;
        }
        var elapsed = now - released;
        if (elapsed < 1500 && (seeking || actual < target || actual > target + frame + elapsed * speed / 1000))
        {
            return target;
        }

        Reset();
        return actual;
    }

    public void Reset()
    {
        Target = _lastPreview = null;
        _releasedAt = null;
        _nextPreviewAt = 0;
        _settled = false;
    }
}
