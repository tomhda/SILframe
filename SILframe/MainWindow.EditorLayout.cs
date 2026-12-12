using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace SILframe;

public sealed partial class MainWindow
{
    private void UpdateEditorViewport(Windows.Foundation.Size size)
    {
        // Keep the video visible in a very shallow window. Only allow horizontal
        // scrolling below the width needed for two complete time fields.
        EditorPanel.MaxHeight = Math.Max(128, size.Height - 132);
        var narrow = size.Width < EditorContent.MinWidth;
        EditorContent.Width = narrow ? EditorContent.MinWidth : double.NaN;
        EditorPanel.HorizontalScrollMode = narrow ? ScrollMode.Enabled : ScrollMode.Disabled;
        EditorPanel.HorizontalScrollBarVisibility = narrow ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled;
    }

    private void EditorContent_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        var width = e.NewSize.Width;
        var stackPlayback = width < 860;
        var stackTools = width < 988;
        var stackTransforms = width < 660;
        var stackExport = width < 976;
        var compact = width < 548;
        var tiny = width < 440;
        var iconTools = compact || (stackTools ? width is >= 660 and < 730 : width < 1250);

        Grid.SetRow(EditTransportButtons, stackPlayback ? 1 : 0);
        Grid.SetColumn(EditTransportButtons, stackPlayback ? 0 : 1);
        Grid.SetColumnSpan(EditTransportButtons, stackPlayback ? 3 : 1);
        Grid.SetColumnSpan(EditClock, stackPlayback ? 3 : 1);
        CancelEditText.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
        EditDurationText.Visibility = ClockSeparator.Visibility = width < 480 ? Visibility.Collapsed : Visibility.Visible;

        // With two rows, keep the time fields and segment counter together
        // and put cut and transform actions in reading order underneath.
        Grid.SetColumnSpan(EditTimes, stackTransforms ? 4 : stackTools ? 2 : 1);
        Grid.SetRow(EditCuts, stackTools ? 1 : 0);
        Grid.SetColumn(EditCuts, stackTools ? 0 : 1);
        Grid.SetColumnSpan(EditCuts, stackTools ? 2 : 1);
        EditCuts.Margin = new Thickness(0, stackTools ? 6 : 0, 0, 0);
        EditCutDivider.Visibility = stackTools ? Visibility.Collapsed : Visibility.Visible;
        SplitText.Visibility = iconTools ? Visibility.Collapsed : Visibility.Visible;
        Grid.SetRow(SegmentGroup, stackTransforms ? 1 : 0);
        Grid.SetColumnSpan(SegmentGroup, stackTools ? 2 : 1);
        SegmentGroup.HorizontalAlignment = stackTools ? HorizontalAlignment.Right : HorizontalAlignment.Left;
        SegmentLabel.Visibility = iconTools ? Visibility.Collapsed : Visibility.Visible;
        SegmentSeparator.Visibility = stackTools || iconTools ? Visibility.Collapsed : Visibility.Visible;
        UpdateSegmentReadout();
        Grid.SetColumn(EditTransforms, stackTools ? 0 : 3);
        Grid.SetColumnSpan(EditTransforms, stackTools ? 4 : 1);
        Grid.SetRow(EditTransforms, stackTransforms ? 2 : stackTools ? 1 : 0);
        EditTransforms.Margin = new Thickness(0, stackTools ? 6 : 0, 0, 0);
        EditTransforms.HorizontalAlignment = stackTransforms ? HorizontalAlignment.Left : HorizontalAlignment.Right;
        TrimStartBox.Width = TrimEndBox.Width = tiny ? 108 : 116;
        StartLabel.Visibility = EndLabel.Visibility = tiny ? Visibility.Collapsed : Visibility.Visible;
        CropModeButtonText.Visibility = iconTools ? Visibility.Collapsed : Visibility.Visible;
        CropModeButton.MinWidth = iconTools ? 36 : 96;
        RotateButtonText.Visibility = tiny ? Visibility.Collapsed : Visibility.Visible;
        RotateButton.Width = tiny ? 36 : iconTools ? 80 : 90;
        EditTransforms.Spacing = tiny ? 2 : 6;
        ZoomButton.Width = EditSpeedButton.Width = tiny ? 104 : iconTools ? 108 : 132;
        SpeedLabel.Visibility = iconTools ? Visibility.Collapsed : Visibility.Visible;
        SpeedIcon.Visibility = iconTools ? Visibility.Visible : Visibility.Collapsed;

        Grid.SetColumnSpan(EditDestination, stackExport ? 2 : 1);
        Grid.SetColumn(ExportActions, stackExport ? 0 : 1);
        Grid.SetColumnSpan(ExportActions, stackExport ? 2 : 1);
        Grid.SetRow(ExportActions, stackExport ? 1 : 0);
        ExportActions.Margin = new Thickness(0, stackExport ? 8 : 0, 0, 0);
        ApproximateCopyHost.Margin = stackExport ? new Thickness(0) : new Thickness(16, 0, 18, 0);
        EditNameLabel.Visibility = compact || (!stackExport && width < 1110) ? Visibility.Collapsed : Visibility.Visible;
        OutputFolderText.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
        OutputFolderButton.MaxWidth = compact ? 48 : !stackExport && width < 1160 ? 182 : 248;
        ExportActions.ColumnSpacing = compact ? 6 : 12;
        ExportButton.Width = compact ? 96 : 126;
        EditSummary.MinWidth = compact ? 98 : 120;
        EditSummary.MaxWidth = compact ? 128 : 190;
    }
}
