using SILframe.Core;

namespace SILframe.Player;

// Splits belong to the source. Changing the in/out points only changes the
// intersection used by the preview and the export, never the source segments.
internal sealed record EditSegment
{
    public double StartSeconds;
    public double EndSeconds;
    public CropRect? Crop;
    public int AdditionalRotationDegreesClockwise;
    public double ZoomFactor = 1;
    public double ZoomFocusX = 0.5;
    public double ZoomFocusY = 0.5;
    public double Speed = 1;
    public bool IsDeleted;
}

internal readonly record struct PreviewRun(double Start, double End);

internal static class EditorTimeline
{
    public static List<EditSegment> Select(IEnumerable<EditSegment> source, double start, double end)
    {
        var clips = new List<EditSegment>();
        foreach (var segment in source)
        {
            var left = Math.Max(start, segment.StartSeconds);
            var right = Math.Min(end, segment.EndSeconds);
            if (!segment.IsDeleted && right > left)
            {
                clips.Add(segment with { StartSeconds = left, EndSeconds = right });
            }
        }
        return clips;
    }

    // Adjacent edits can play through without a seek, even at different speeds.
    public static List<PreviewRun> Runs(IEnumerable<EditSegment> clips)
    {
        var runs = new List<PreviewRun>();
        foreach (var clip in clips)
        {
            if (runs.Count != 0 && runs[^1].End == clip.StartSeconds)
            {
                runs[^1] = runs[^1] with { End = clip.EndSeconds };
            }
            else
            {
                runs.Add(new(clip.StartSeconds, clip.EndSeconds));
            }
        }
        return runs;
    }

    public static int RunAtOrAfter(IReadOnlyList<PreviewRun> runs, double position)
    {
        for (var i = 0; i < runs.Count; i++)
        {
            if (position < runs[i].End)
            {
                return i;
            }
        }
        return runs.Count > 0 ? 0 : -1;
    }

    public static ExportRequest CreateExport(string source, string destination, ExportMode mode,
        ExportContainer container, IReadOnlyList<EditSegment> clips)
    {
        if (clips.Count == 0)
        {
            throw new ArgumentException("No footage selected.", nameof(clips));
        }
        var first = clips[0];
        var ranges = clips.Count == 1 ? null : clips.Select(s => new ExportSegment(
            s.StartSeconds, s.EndSeconds, s.Crop, s.AdditionalRotationDegreesClockwise,
            s.Speed, s.ZoomFactor, s.ZoomFocusX, s.ZoomFocusY)).ToArray();
        return new ExportRequest(source, destination, first.StartSeconds, clips[^1].EndSeconds,
            first.Crop, mode, AdditionalRotationDegreesClockwise: first.AdditionalRotationDegreesClockwise,
            PlaybackSpeed: first.Speed, OutputContainer: container, ZoomFactor: first.ZoomFactor,
            ZoomFocusX: first.ZoomFocusX, ZoomFocusY: first.ZoomFocusY, Segments: ranges);
    }
}

internal sealed record OutputFields(string Name, int Container, string? Directory, string FolderLabel, bool Copy);

internal sealed record EditorState(double Start, double End, EditSegment[] Segments)
{
    public EditorState Copy() => this with { Segments = Segments.Select(s => s with { }).ToArray() };
}

internal sealed class EditHistory
{
    // Only Reset changes the output fields. Undoing a split must leave a
    // filename typed since then alone. Never keep a live segment in history.
    private sealed record Change(EditorState State, OutputFields? BeforeReset, OutputFields? AfterReset);
    private readonly List<Change> _entries = new();
    private int _index = -1;
    public bool CanUndo => _index > 0;
    public bool CanRedo => _index + 1 < _entries.Count;

    public void Clear()
    {
        _entries.Clear();
        _index = -1;
    }

    public void Record(EditorState state, OutputFields? beforeReset = null, OutputFields? afterReset = null)
    {
        if (_index >= 0 && beforeReset == afterReset)
        {
            var last = _entries[_index].State;
            if (last.Start == state.Start && last.End == state.End && last.Segments.SequenceEqual(state.Segments))
            {
                return;
            }
        }
        _entries.RemoveRange(_index + 1, _entries.Count - _index - 1);
        _entries.Add(new(state.Copy(), beforeReset, afterReset));
        if (_entries.Count > 101)
        {
            _entries.RemoveAt(0);
        }
        _index = _entries.Count - 1;
    }

    public (EditorState State, OutputFields? Output)? Move(bool redo)
    {
        if (redo ? !CanRedo : !CanUndo)
        {
            return null;
        }
        var output = redo ? _entries[_index + 1].AfterReset : _entries[_index].BeforeReset;
        _index += redo ? 1 : -1;
        return (_entries[_index].State.Copy(), output);
    }
}
