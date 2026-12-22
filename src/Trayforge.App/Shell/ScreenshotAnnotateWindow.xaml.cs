using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Trayforge.Modules.Screenshot;

namespace Trayforge.Shell;

/// <summary>
/// Annotation window for one capture. Tools record marks on the session document.
/// The preview is drawn by <see cref="AnnotationRenderer"/>. Save and copy go through the session.
/// </summary>
public partial class ScreenshotAnnotateWindow : Window
{
    private readonly AnnotationSession _session;
    private readonly List<AnnotationPoint> _penPoints = new();
    private AnnotationTool _tool = AnnotationTool.Pen;
    private bool _dragging;
    private AnnotationPoint _dragStart;
    private AnnotationPoint _dragCurrent;
    private AnnotationPoint _textOrigin;
    private bool _placingText;
    private bool _dirty;
    private bool _allowClose;

    public ScreenshotAnnotateWindow(AnnotationSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        _session = session;
        InitializeComponent();
        SelectTool(AnnotationTool.Pen);
        RefreshPreview();
        Loaded += (_, _) =>
        {
            Activate();
            Focus();
        };
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            if (_placingText)
            {
                CancelText();
                return;
            }

            Close();
            return;
        }

        if (_placingText)
        {
            return;
        }

        if (e.Key == Key.D1 || e.Key == Key.NumPad1)
        {
            SelectTool(AnnotationTool.Pen);
        }
        else if (e.Key == Key.D2 || e.Key == Key.NumPad2)
        {
            SelectTool(AnnotationTool.Arrow);
        }
        else if (e.Key == Key.D3 || e.Key == Key.NumPad3)
        {
            SelectTool(AnnotationTool.Rectangle);
        }
        else if (e.Key == Key.D4 || e.Key == Key.NumPad4)
        {
            SelectTool(AnnotationTool.Text);
        }
        else if (e.Key == Key.S && Keyboard.Modifiers == ModifierKeys.Control)
        {
            e.Handled = true;
            Save();
        }
        else if (e.Key == Key.C && Keyboard.Modifiers == ModifierKeys.Control)
        {
            e.Handled = true;
            Copy();
        }
    }

    private void OnPenClick(object sender, RoutedEventArgs e) => SelectTool(AnnotationTool.Pen);

    private void OnArrowClick(object sender, RoutedEventArgs e) => SelectTool(AnnotationTool.Arrow);

    private void OnRectangleClick(object sender, RoutedEventArgs e) => SelectTool(AnnotationTool.Rectangle);

    private void OnTextClick(object sender, RoutedEventArgs e) => SelectTool(AnnotationTool.Text);

    private void OnSaveClick(object sender, RoutedEventArgs e) => Save();

    private void OnCopyClick(object sender, RoutedEventArgs e) => Copy();

    private void OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_placingText)
        {
            CommitText();
        }

        if (!TryMapPoint(e.GetPosition(PreviewImage), out var point))
        {
            return;
        }

        e.Handled = true;
        if (_tool == AnnotationTool.Text)
        {
            BeginText(point);
            return;
        }

        _dragging = true;
        _dragStart = point;
        _dragCurrent = point;
        _penPoints.Clear();
        if (_tool == AnnotationTool.Pen)
        {
            _penPoints.Add(point);
        }

        PreviewImage.CaptureMouse();
        RefreshPreview();
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        if (!_dragging || !TryMapPoint(e.GetPosition(PreviewImage), out var point))
        {
            return;
        }

        _dragCurrent = point;
        if (_tool == AnnotationTool.Pen && (_penPoints.Count == 0 || _penPoints[^1] != point))
        {
            _penPoints.Add(point);
        }

        RefreshPreview();
    }

    private void OnMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_dragging)
        {
            return;
        }

        e.Handled = true;
        _dragging = false;
        if (PreviewImage.IsMouseCaptured)
        {
            PreviewImage.ReleaseMouseCapture();
        }

        if (TryMapPoint(e.GetPosition(PreviewImage), out var point))
        {
            _dragCurrent = point;
            if (_tool == AnnotationTool.Pen && (_penPoints.Count == 0 || _penPoints[^1] != point))
            {
                _penPoints.Add(point);
            }
        }

        var recorded = _tool switch
        {
            AnnotationTool.Pen => _session.Document.AddPen(_penPoints),
            AnnotationTool.Arrow => _session.Document.AddArrow(_dragStart, _dragCurrent),
            AnnotationTool.Rectangle => _session.Document.AddRectangle(_dragStart, _dragCurrent),
            _ => false
        };
        _penPoints.Clear();
        if (recorded)
        {
            _dirty = true;
        }

        RefreshPreview();
    }

    private void OnTextEntryKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            CommitText();
        }
        else if (e.Key == Key.Escape)
        {
            e.Handled = true;
            CancelText();
        }
    }

    private void OnTextEntryLostFocus(object sender, RoutedEventArgs e)
    {
        if (_placingText)
        {
            CommitText();
        }
    }

    private void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (_allowClose || !_dirty)
        {
            return;
        }

        var result = MessageBox.Show(
            this,
            "Save the annotated image before closing? The file on disk is still the unannotated capture until you save.",
            "Annotate screenshot",
            MessageBoxButton.YesNoCancel,
            MessageBoxImage.Question);
        if (result == MessageBoxResult.Cancel)
        {
            e.Cancel = true;
            return;
        }

        if (result == MessageBoxResult.Yes)
        {
            Save();
            if (_dirty)
            {
                e.Cancel = true;
                return;
            }
        }

        _allowClose = true;
    }

    private void SelectTool(AnnotationTool tool)
    {
        if (_placingText)
        {
            CommitText();
        }

        _tool = tool;
        PenButton.Tag = tool == AnnotationTool.Pen ? "Selected" : null;
        ArrowButton.Tag = tool == AnnotationTool.Arrow ? "Selected" : null;
        RectangleButton.Tag = tool == AnnotationTool.Rectangle ? "Selected" : null;
        TextButton.Tag = tool == AnnotationTool.Text ? "Selected" : null;
        PreviewImage.Cursor = tool == AnnotationTool.Text ? Cursors.IBeam : Cursors.Cross;
    }

    private void BeginText(AnnotationPoint origin)
    {
        _placingText = true;
        _textOrigin = origin;
        TextCanvas.IsHitTestVisible = true;
        Canvas.SetLeft(TextEntry, origin.X);
        Canvas.SetTop(TextEntry, origin.Y);
        TextEntry.Text = string.Empty;
        TextEntry.Visibility = Visibility.Visible;
        TextEntry.Focus();
    }

    private void CommitText()
    {
        if (!_placingText)
        {
            return;
        }

        var text = TextEntry.Text;
        _placingText = false;
        TextCanvas.IsHitTestVisible = false;
        TextEntry.Visibility = Visibility.Collapsed;
        if (_session.Document.AddText(_textOrigin, text))
        {
            _dirty = true;
        }

        RefreshPreview();
    }

    private void CancelText()
    {
        _placingText = false;
        TextCanvas.IsHitTestVisible = false;
        TextEntry.Visibility = Visibility.Collapsed;
        TextEntry.Text = string.Empty;
        RefreshPreview();
    }

    private void Save()
    {
        try
        {
            if (_placingText)
            {
                CommitText();
            }

            _session.Save();
            _dirty = false;
            StatusText.Text = "Saved the annotated image to " + _session.Path + ".";
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            StatusText.Text = ex.Message;
        }
    }

    private void Copy()
    {
        try
        {
            if (_placingText)
            {
                CommitText();
            }

            _session.Copy();
            StatusText.Text = "Copied the annotated image. The file on disk is unchanged until you save.";
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or PlatformNotSupportedException)
        {
            StatusText.Text = ex.Message;
        }
    }

    private void RefreshPreview()
    {
        var marks = new List<AnnotationMark>(_session.Document.Marks);
        if (_dragging)
        {
            var preview = PreviewMark();
            if (preview is not null)
            {
                marks.Add(preview);
            }
        }

        var rendered = AnnotationRenderer.Render(_session.Document.Source, marks);
        PreviewImage.Source = ToBitmapSource(rendered);
        PreviewImage.Width = rendered.Width;
        PreviewImage.Height = rendered.Height;
        TextCanvas.Width = rendered.Width;
        TextCanvas.Height = rendered.Height;
    }

    private AnnotationMark? PreviewMark()
    {
        try
        {
            return _tool switch
            {
                AnnotationTool.Pen when _penPoints.Count > 0 => new AnnotationMark(
                    AnnotationMarkKind.Pen,
                    AnnotationColor.Default,
                    AnnotationDocument.DefaultThickness,
                    _penPoints.ToArray()),
                AnnotationTool.Arrow when _dragStart != _dragCurrent => new AnnotationMark(
                    AnnotationMarkKind.Arrow,
                    AnnotationColor.Default,
                    AnnotationDocument.DefaultThickness,
                    new[] { _dragStart, _dragCurrent }),
                AnnotationTool.Rectangle when _dragStart.X != _dragCurrent.X && _dragStart.Y != _dragCurrent.Y => new AnnotationMark(
                    AnnotationMarkKind.Rectangle,
                    AnnotationColor.Default,
                    AnnotationDocument.DefaultThickness,
                    new[] { _dragStart, _dragCurrent }),
                _ => null
            };
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private bool TryMapPoint(Point position, out AnnotationPoint point)
    {
        var width = _session.Document.Source.Width;
        var height = _session.Document.Source.Height;
        var x = (int)Math.Floor(position.X);
        var y = (int)Math.Floor(position.Y);
        if (x < 0 || y < 0 || x >= width || y >= height)
        {
            point = default;
            return false;
        }

        point = new AnnotationPoint(x, y);
        return true;
    }

    private static BitmapSource ToBitmapSource(CapturedBitmap bitmap)
    {
        var pixels = bitmap.Pixels.ToArray();
        var source = BitmapSource.Create(
            bitmap.Width,
            bitmap.Height,
            96,
            96,
            PixelFormats.Bgra32,
            null,
            pixels,
            bitmap.Width * 4);
        source.Freeze();
        return source;
    }

    private enum AnnotationTool
    {
        Pen,
        Arrow,
        Rectangle,
        Text
    }
}
