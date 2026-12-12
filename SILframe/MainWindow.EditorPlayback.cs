using Microsoft.UI.Xaml;
using SILframe.Localization;
using SILframe.Player;

namespace SILframe;

public sealed partial class MainWindow
{
    private List<PreviewRun> _previewRuns = new();
    private int _playingRun = -1;
    private double? _stoppedAt;
    private bool RepeatSelection => EditRepeatButton.IsChecked == true;

    private List<EditSegment> SelectedClips() =>
        EditorTimeline.Select(_segments, GetEditorRangeStart(), GetEditorRangeEnd());

    private void UpdatePreviewRuns(List<EditSegment> clips)
    {
        var runs = EditorTimeline.Runs(clips);
        var usable = runs.Count > 0;
        EditPlayButton.IsEnabled = EditRepeatButton.IsEnabled = EditStartButton.IsEnabled = usable;
        if (_previewRuns.SequenceEqual(runs) && usable)
        {
            return;
        }

        _previewRuns = runs;
        if (_player is null || EditorPanel.Visibility != Visibility.Visible)
        {
            return;
        }

        var playing = !_player.GetFlag("pause") || _resumeAfterRestartSeek;
        var position = EditorPosition() ?? 0;
        ClearPreviewLimits();
        if (playing)
        {
            StartEditorPlayback(position);
        }
    }

    private void FollowEditorPosition(double position)
    {
        if (_mediaInfo is null || _restoringEdit || _segments.Count < 2)
        {
            return;
        }
        var selected = GetSelectedSegmentIndex(position);
        if (selected != _currentSegmentIndex)
        {
            SwitchEditorSegment(selected);
        }
    }

    private void ClearPreviewLimits()
    {
        _stoppedAt = null;
        _resumeAfterRestartSeek = false;
        if (_playingRun < 0)
        {
            return;
        }
        _playingRun = -1;
        try
        {
            _player?.SetPreviewWindow(null);
        }
        catch (Exception ex)
        {
            App.WriteErrorLog(ex);
            ShowError(Strings.Get("Error_SeekFailed"));
        }
    }

    private void StartEditorPlayback(double position, bool seek = false)
    {
        if (_player is not { } player)
        {
            return;
        }
        var index = EditorTimeline.RunAtOrAfter(_previewRuns, position);
        if (index < 0)
        {
            SetTrimPaused(true);
            ClearPreviewLimits();
            return;
        }

        var run = _previewRuns[index];
        try
        {
            _playingRun = index;
            _stoppedAt = null;
            bool wasAtEnd = player.GetFlag("eof-reached");
            var target = position >= run.Start && position < run.End ? position : run.Start;
            FollowEditorPosition(target);
            player.SetPreviewWindow(run.End, RepeatSelection && _previewRuns.Count == 1 ? run.Start : null);
            if (seek || wasAtEnd || target != position)
            {
                _trimSeek.Reset();
                player.SeekAbsolute(target);
                DrawPlayhead(Timeline, target);
            }
            _resumeAfterRestartSeek = wasAtEnd && player.GetFlag("eof-reached");
            if (!_resumeAfterRestartSeek)
            {
                player.SetPaused(false);
            }
            TrackPlayhead(true);
        }
        catch (Exception ex)
        {
            SetTrimPaused(true);
            ClearPreviewLimits();
            App.WriteErrorLog(ex);
            ShowError(Strings.Get("Error_SeekFailed"));
        }
    }

    private void ToggleEditorPlayback()
    {
        if (_player is not { } player)
        {
            return;
        }
        if (_resumeAfterRestartSeek || !player.GetFlag("pause"))
        {
            player.SetPaused(true);
            ClearPreviewLimits();
            return;
        }

        var restart = _stoppedAt.HasValue || player.GetFlag("eof-reached");
        StartEditorPlayback(restart ? GetEditorRangeStart() : EditorPosition() ?? 0, seek: restart);
    }

    private double CheckPreviewBoundary(double position)
    {
        if (_stoppedAt.HasValue)
        {
            return _stoppedAt.Value;
        }
        if (_playingRun < 0 || _playingRun >= _previewRuns.Count || _player is not { } player ||
            _resumeAfterRestartSeek || player.GetFlag("seeking"))
        {
            return position;
        }

        var end = _previewRuns[_playingRun].End;
        if (!player.GetFlag("eof-reached") && position < end)
        {
            return position;
        }
        if (_playingRun + 1 < _previewRuns.Count || RepeatSelection)
        {
            var next = _previewRuns[(_playingRun + 1) % _previewRuns.Count].Start;
            StartEditorPlayback(next, seek: true);
            return next;
        }

        SetTrimPaused(true);
        ClearPreviewLimits();
        _trimSeek.Reset();
        _stoppedAt = end;
        return end;
    }

    private void EditRepeatButton_Click(object sender, RoutedEventArgs e)
    {
        if (_playingRun >= 0)
        {
            StartEditorPlayback(EditorPosition() ?? GetEditorRangeStart());
        }
    }

    private void EditStartButton_Click(object sender, RoutedEventArgs e)
    {
        if (_player is null || _previewRuns.Count == 0)
        {
            return;
        }

        var start = _previewRuns[0].Start;
        var playing = !_player.GetFlag("pause");
        ClearPreviewLimits();
        _trimSeek.Reset();
        if (playing)
        {
            StartEditorPlayback(start, seek: true);
        }
        else
        {
            _trimSeek.Move(start);
            _trimSeek.Release(Environment.TickCount64);
            SeekTrimPlayhead(start);
        }
        RefreshStatus();
    }
}
