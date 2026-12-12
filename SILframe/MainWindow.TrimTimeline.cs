using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using SILframe.Localization;
using SILframe.Player;

namespace SILframe;

public sealed partial class MainWindow
{
    private readonly TrimSeek _trimSeek = new();
    private TrimDragTarget? _trimDragTarget;
    private TrimDragTarget? _trimHover;
    private Pointer? _trimPointer;
    private double _trimDragPointerOffset;
    private bool _resumeAfterTrimDrag;
    private bool _trackingPlayhead;
    private double _drawnPosition;
    private long _drawnHundredths = -1;
    private TrimTimeline Timeline => new(TrimTimelineCanvas.ActualWidth, _mediaInfo?.DurationSeconds ?? 0);

    private void TrimTimelineCanvas_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        UpdateTrimTimeline();
        PositionThumbnailStrip();
        if (EditorPanel.Visibility == Visibility.Visible && TrimThumbnailStrip.Children.Count == 0)
        {
            _ = LoadTrimThumbnailsAsync();
        }
    }

    private (TrimDragTarget Target, double Offset) TrimHit(double x, double y) =>
        Timeline.HitTest(x, y, GetEditorRangeStart(), GetEditorRangeEnd(), _drawnPosition);

    private void TrimTimelineCanvas_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        var point = e.GetCurrentPoint(TrimTimelineCanvas);
        if (_trimDragTarget.HasValue || !point.Properties.IsLeftButtonPressed || !Timeline.IsValid ||
            !TrimTimelineCanvas.CapturePointer(e.Pointer))
        {
            return;
        }

        if (GetFocusedInputKind() == FocusedInputKind.TextEntry)
        {
            RootGrid.Focus(FocusState.Programmatic);
        }
        _trimPointer = e.Pointer;
        BeginTrimDrag(point.Position.X, point.Position.Y);
        e.Handled = true;
    }

    private void BeginTrimDrag(double x, double y)
    {
        (_trimDragTarget, _trimDragPointerOffset) = TrimHit(x, y);
        SetTrimFeedback(_trimDragTarget, pressed: true);
        if (_player is { } player)
        {
            if (_trimDragTarget == TrimDragTarget.Playhead)
            {
                _trimSeek.Reset();
            }
            ClearPreviewLimits();
            _resumeAfterTrimDrag = !player.GetFlag("pause");
            if (_resumeAfterTrimDrag)
            {
                SetTrimPaused(true);
            }
            TrackPlayhead(_trimDragTarget == TrimDragTarget.Playhead);
        }
        if (_trimDragTarget == TrimDragTarget.Playhead)
        {
            MoveTrimTimeline(x);
        }
    }

    private void TrimTimelineCanvas_PointerMoved(object sender, PointerRoutedEventArgs e)
    {
        var point = e.GetCurrentPoint(TrimTimelineCanvas);
        if (_trimDragTarget is null)
        {
            if (Timeline.IsValid)
            {
                var hit = TrimHit(point.Position.X, point.Position.Y);
                var nearHead = Math.Abs(point.Position.X - Timeline.XAt(_drawnPosition)) <= 12;
                SetTrimFeedback(hit.Target != TrimDragTarget.Playhead || nearHead ? hit.Target : null);
            }
            return;
        }

        if (_trimPointer?.PointerId != e.Pointer.PointerId)
        {
            return;
        }
        if (point.Properties.IsLeftButtonPressed)
        {
            MoveTrimTimeline(point.Position.X);
        }
        else
        {
            FinishTrimDrag();
        }
        e.Handled = true;
    }

    private void TrimTimelineCanvas_PointerExited(object sender, PointerRoutedEventArgs e)
    {
        if (_trimDragTarget is null)
        {
            SetTrimFeedback(null);
        }
    }

    private void SetTrimFeedback(TrimDragTarget? target, bool pressed = false)
    {
        if (!pressed && _trimHover == target)
        {
            return;
        }
        _trimHover = target;
        var knob = target == TrimDragTarget.Playhead ? (pressed ? 20 : 18) : 16;
        TrimPlayheadKnob.Width = TrimPlayheadKnob.Height = knob;
        TrimPlayheadLine.Width = target == TrimDragTarget.Playhead && pressed ? 8 : 6;
        var grip = pressed ? 10 : 5;
        TrimStartGrip.Width = target == TrimDragTarget.Start ? grip : 2;
        TrimEndGrip.Width = target == TrimDragTarget.End ? grip : 2;
        Canvas.SetZIndex(TrimStartHandle, target == TrimDragTarget.Start ? 12 : 10);
        Canvas.SetZIndex(TrimEndHandle, target == TrimDragTarget.End ? 12 : 10);
    }

    private void TrimTimelineCanvas_PointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (_trimPointer?.PointerId != e.Pointer.PointerId)
        {
            return;
        }
        MoveTrimTimeline(e.GetCurrentPoint(TrimTimelineCanvas).Position.X);
        FinishTrimDrag();
        e.Handled = true;
    }

    private void TrimTimelineCanvas_PointerCaptureLost(object sender, PointerRoutedEventArgs e)
    {
        if (_trimPointer?.PointerId == e.Pointer.PointerId)
        {
            _trimPointer = null;
            FinishTrimDrag();
        }
    }

    private void TrimTimelineCanvas_PointerCanceled(object sender, PointerRoutedEventArgs e)
    {
        if (_trimPointer?.PointerId == e.Pointer.PointerId)
        {
            FinishTrimDrag();
        }
    }

    private void FinishTrimDrag()
    {
        var pointer = _trimPointer;
        var target = _trimDragTarget;
        _trimPointer = null;
        _trimDragTarget = null;
        _trimDragPointerOffset = 0;
        SetTrimFeedback(null);
        if (pointer is not null)
        {
            TrimTimelineCanvas.ReleasePointerCapture(pointer);
        }

        if (target == TrimDragTarget.Playhead && _trimSeek.Target is { } seconds)
        {
            if (_trimSeek.Release(Environment.TickCount64))
            {
                SeekTrimPlayhead(seconds);
            }
        }
        else if (target is TrimDragTarget.Start or TrimDragTarget.End)
        {
            RecordEdit();
        }

        if (target.HasValue)
        {
            if (_resumeAfterTrimDrag && EditorPanel.Visibility == Visibility.Visible)
            {
                StartEditorPlayback(EditorPosition() ?? GetEditorRangeStart());
            }
            _resumeAfterTrimDrag = false;
            RefreshStatus();
        }
    }

    private void ResetTrimInteraction()
    {
        FinishTrimDrag();
        _trimSeek.Reset();
        TrackPlayhead(false);
    }

    private void SetTrimPaused(bool paused)
    {
        try
        {
            _player?.SetPaused(paused);
        }
        catch (Exception ex)
        {
            App.WriteErrorLog(ex);
            ShowError(Strings.Get("Error_TogglePlayFailed"));
        }
    }

    private void SeekTrimPlayhead(double seconds)
    {
        try
        {
            _player?.SeekAbsolute(seconds);
        }
        catch (Exception ex)
        {
            App.WriteErrorLog(ex);
            ShowError(Strings.Get("Error_SeekFailed"));
        }
    }

    private void MoveTrimTimeline(double x)
    {
        var track = Timeline;
        if (!track.IsValid)
        {
            return;
        }

        var seconds = track.TimeAt(x - _trimDragPointerOffset);
        switch (_trimDragTarget)
        {
            case TrimDragTarget.Start:
                var latestStart = Math.Floor(Math.Max(0, GetEditorRangeEnd() - 0.01) * 100) / 100;
                TrimStartBox.Value = Math.Clamp(Math.Round(seconds, 2, MidpointRounding.AwayFromZero), 0, latestStart);
                break;
            case TrimDragTarget.End:
                var earliestEnd = Math.Ceiling(Math.Min(track.Duration, GetEditorRangeStart() + 0.01) * 100) / 100;
                var latestEnd = Math.Floor(track.Duration * 100) / 100;
                TrimEndBox.Value = Math.Clamp(Math.Round(seconds, 2, MidpointRounding.AwayFromZero), Math.Min(earliestEnd, latestEnd), latestEnd);
                break;
            case TrimDragTarget.Playhead:
                _trimSeek.Move(seconds);
                DrawPlayhead(track, seconds);
                break;
        }
    }

    private double? EditorPosition() => _stoppedAt ?? _trimSeek.Target ?? _player?.GetNumber("time-pos");

    private double? ReadPlaybackPosition()
    {
        if (_trimDragTarget == TrimDragTarget.Playhead)
        {
            return _trimSeek.Target;
        }
        var actual = _player?.GetNumber("time-pos");
        if (actual.HasValue && (_playingRun >= 0 || _stoppedAt.HasValue))
        {
            actual = CheckPreviewBoundary(actual.Value);
        }
        if (_trimSeek.Target is null || actual is null || _player is null)
        {
            return actual ?? _trimSeek.Target;
        }

        return _trimSeek.Resolve(actual.Value, _player.GetFlag("seeking"), _mediaInfo?.FrameRate,
            _player.GetFlag("pause") ? 0 : _editSpeed, Environment.TickCount64);
    }

    // Only the playhead needs frame-rate updates. The rest of the controls stay
    // on the slower status timer and the filmstrip stays put until a resize.
    private void TrackPlayhead(bool enabled)
    {
        if (_trackingPlayhead == enabled)
        {
            return;
        }
        _trackingPlayhead = enabled;
        if (enabled)
        {
            CompositionTarget.Rendering += RenderPlayhead;
        }
        else
        {
            CompositionTarget.Rendering -= RenderPlayhead;
        }
    }

    private void RenderPlayhead(object? sender, object args)
    {
        if (_trimDragTarget == TrimDragTarget.Playhead)
        {
            if (_trimSeek.TakePreview(Environment.TickCount64) is { } preview)
            {
                SeekTrimPlayhead(preview);
            }
        }
        else if (ReadPlaybackPosition() is { } position && position != _drawnPosition)
        {
            if (_playingRun >= 0 && !_resumeAfterRestartSeek && _player?.GetFlag("seeking") == false)
            {
                FollowEditorPosition(position);
            }
            DrawPlayhead(Timeline, position);
        }
    }

    private void DrawPlayhead(TrimTimeline track, double position)
    {
        if (!track.IsValid)
        {
            return;
        }
        _drawnPosition = Math.Clamp(position, 0, track.Duration);
        TrimPlayheadOffset.X = track.XAt(_drawnPosition) - TrimPlayhead.Width / 2;
        var hundredths = (long)Math.Round(_drawnPosition * 100, MidpointRounding.AwayFromZero);
        if (_drawnHundredths != hundredths)
        {
            _drawnHundredths = hundredths;
            TrimPlayheadReadout.Text = TrimTimeFormatter.FormatSeconds(_drawnPosition);
        }
    }

    private void UpdateTrimTimeline()
    {
        var track = Timeline;
        if (!track.IsValid || EditorPanel.Visibility != Visibility.Visible)
        {
            return;
        }

        const double pad = TrimTimeline.Padding;
        const double trackY = TrimTimeline.TrackTop;
        const double trackHeight = TrimTimeline.TrackHeight;
        var start = GetEditorRangeStart();
        var end = GetEditorRangeEnd();
        var startX = track.XAt(start);
        var endX = track.XAt(end);

        SetTimelineElement(TrimTimelineBase, pad, trackY, track.TrackWidth, trackHeight);
        SetTimelineElement(TrimTimelineBefore, pad, trackY, startX - pad, trackHeight);
        SetTimelineElement(TrimTimelineSelection, startX, trackY, endX - startX, trackHeight);
        SetTimelineElement(TrimTimelineAfter, endX, trackY, pad + track.TrackWidth - endX, trackHeight);
        SetTimelineElement(TrimStartHandle, startX - TrimStartHandle.Width / 2, trackY, TrimStartHandle.Width, TrimStartHandle.Height);
        SetTimelineElement(TrimEndHandle, endX - TrimEndHandle.Width / 2, trackY, TrimEndHandle.Width, TrimEndHandle.Height);
        EditDurationText.Text = TrimTimeFormatter.FormatSeconds(track.Duration);
        DrawPlayhead(track, EditorPosition() ?? 0);
        UpdateSegmentTimelineVisuals(track.TrackWidth, track.Duration, pad, trackY, trackHeight);
    }
}
