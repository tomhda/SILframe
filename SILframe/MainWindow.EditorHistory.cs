using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using SILframe.Player;

namespace SILframe;

public sealed partial class MainWindow
{
    private readonly EditHistory _history = new();
    private bool _restoringEdit;
    private bool _zoomDragging;

    private OutputFields ReadOutputFields() => new(OutputNameBox.Text, OutputContainerComboBox.SelectedIndex,
        _outputDirectory, OutputFolderText.Text, ApproximateCopyCheckBox.IsChecked == true);

    private void RecordEdit(OutputFields? beforeReset = null)
    {
        if (_restoringEdit || _isExporting || _segments.Count == 0 || _mediaInfo is null ||
            !double.IsFinite(TrimStartBox.Value) || !double.IsFinite(TrimEndBox.Value) ||
            TrimEndBox.Value <= TrimStartBox.Value)
        {
            return;
        }

        SaveEditorFieldsToCurrentSegment();
        _history.Record(new EditorState(TrimStartBox.Value, TrimEndBox.Value, _segments.ToArray()),
            beforeReset, beforeReset is null ? null : ReadOutputFields());
        UpdateHistoryButtons();
    }

    private void UpdateHistoryButtons()
    {
        EditUndoButton.IsEnabled = !_isExporting && _history.CanUndo;
        EditRedoButton.IsEnabled = !_isExporting && _history.CanRedo;
    }

    private void EditUndoButton_Click(object sender, RoutedEventArgs e) => RestoreEdit(redo: false);
    private void EditRedoButton_Click(object sender, RoutedEventArgs e) => RestoreEdit(redo: true);

    private void RestoreEdit(bool redo)
    {
        if (_isExporting || _mediaInfo is null || EditorPanel.Visibility != Visibility.Visible ||
            _trimDragTarget.HasValue || _activeCropHandle.HasValue || _zoomDragging || _isZoomPanning ||
            _history.Move(redo) is not { } change)
        {
            return;
        }

        _restoringEdit = true;
        try
        {
            SetCropMode(false);
            _segments.Clear();
            _segments.AddRange(change.State.Segments);
            TrimStartBox.Value = change.State.Start;
            TrimEndBox.Value = change.State.End;
            _currentSegmentIndex = GetSelectedSegmentIndex(EditorPosition() ?? change.State.Start);
            LoadCurrentSegment();
            if (change.Output is { } output)
            {
                OutputNameBox.Text = output.Name;
                OutputContainerComboBox.SelectedIndex = output.Container;
                _outputDirectory = output.Directory;
                OutputFolderText.Text = output.FolderLabel;
                Microsoft.UI.Xaml.Controls.ToolTipService.SetToolTip(OutputFolderButton, output.FolderLabel);
                ApproximateCopyCheckBox.IsChecked = output.Copy;
            }
            ValidateEditRange();
        }
        finally
        {
            _restoringEdit = false;
            UpdateHistoryButtons();
        }
    }

    private void InitializeZoomHistory()
    {
        ZoomSlider.AddHandler(UIElement.PointerPressedEvent,
            new PointerEventHandler((_, _) => _zoomDragging = true), true);
        foreach (var routedEvent in new[] { UIElement.PointerReleasedEvent, UIElement.PointerCanceledEvent, UIElement.PointerCaptureLostEvent })
        {
            ZoomSlider.AddHandler(routedEvent, new PointerEventHandler((_, _) =>
            {
                if (_zoomDragging)
                {
                    _zoomDragging = false;
                    RecordEdit();
                }
            }), true);
        }
    }
}
