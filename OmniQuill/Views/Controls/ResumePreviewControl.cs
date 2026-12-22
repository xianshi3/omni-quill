using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.TextFormatting;
using Avalonia.VisualTree;
using OmniQuill.Models;
using OmniQuill.Resume;
using OmniQuill.Resume.Models;

namespace OmniQuill.Views.Controls;

internal enum PreviewRegionKind { Text, PhotoBody, PhotoHandle, SectionHandle, EntryHandle }

internal sealed class PreviewRegion
{
    public Rect Bounds { get; init; }
    public PreviewRegionKind Kind { get; init; }
    public PreviewTextTarget? Target { get; init; }
    public string? SectionId { get; init; }
    public string? ItemId { get; init; }
}

internal sealed class PreviewBlockInfo
{
    public string SectionId { get; init; } = "";
    public string? ItemId { get; init; }
    public Rect Bounds { get; init; }
}

internal enum PreviewDragKind { None, Photo, PhotoMove, Section, Entry }

/// <summary>
/// Renders a true WYSIWYG preview of the resume using the same template layout,
/// colours and typography as the exported HTML/PDF documents. The preview is also
/// interactive: click text to edit it, drag section/entry handles to reorder with
/// alignment guides, and drag the photo corner to resize it.
/// </summary>
public sealed class ResumePreviewControl : Control
{
    /// <summary>A4 page width at 96 DPI (210 mm).</summary>
    public const double PageWidth = 794;

    /// <summary>A4 page height at 96 DPI (297 mm).</summary>
    public const double MinPageHeight = 1123;

    /// <summary>Below this scale a fit-to-panel preview becomes unreadable, so we scroll instead.</summary>
    private const double MinFitScale = 0.34;

    // Follows the app's active accent palette (falls back to a vivid blue on white pages).
    private static Color AccentColor =>
        Application.Current?.TryFindResource("ThemeAccentBrush", out var res) == true && res is ISolidColorBrush b
            ? b.Color
            : Color.Parse("#2563EB");
    private static readonly Color GuideColor = Color.Parse("#E5484D");
    private static IBrush AccentBrush => new SolidColorBrush(AccentColor);
    private static readonly IBrush GuideBrush = new SolidColorBrush(GuideColor);
    // Subtle page-break hint shown when the resume grows beyond one A4 sheet.
    private static readonly IBrush PageBreakBrush = new SolidColorBrush(Color.FromArgb(185, 217, 119, 6));
    private static readonly IBrush PageBreakChipBackground = new SolidColorBrush(Color.FromArgb(245, 254, 243, 199));
    private static readonly IBrush PageBreakChipBorder = new SolidColorBrush(Color.FromArgb(150, 217, 119, 6));
    private static readonly IBrush PageBreakChipText = new SolidColorBrush(Color.Parse("#92400E"));
    private static readonly DashStyle PageBreakDash = new(new[] { 6.0, 5.0 }, 0);
    private static readonly Cursor ArrowCursor = new(StandardCursorType.Arrow);
    private static readonly Cursor IbeamCursor = new(StandardCursorType.Ibeam);
    private static readonly Cursor HandCursor = new(StandardCursorType.SizeAll);
    private static readonly Cursor PanCursor = new(StandardCursorType.Hand);

    private ResumeDocument? _resume;
    private PreviewLayout? _layout;
    private double _scale = 1;
    private double _viewportWidth = PageWidth;
    private double _viewportHeight = double.PositiveInfinity;
    private double _manualScale;

    // Interaction state
    private PreviewRegion? _hovered;
    private PreviewRegion? _pendingDragRegion;
    private Point _pendingLocalStart;
    private Point _pendingPageStart;
    private bool _isPanning;
    private Point _panStartLocal;
    private Vector _panOriginOffset;
    private ScrollViewer? _scrollViewer;
    private PreviewDragKind _dragKind = PreviewDragKind.None;
    private PreviewRegion? _dragRegion;
    private Point _dragStartPage;
    private PreviewBlockInfo? _dragBlock;
    private string? _dragSectionId;
    private string? _dragItemId;
    private string? _dragBeforeId;
    private double _guideX;
    private double _guideY;
    private double _guideWidth;
    private double _photoLeft;
    private double _photoTop;
    private double _photoStartW;
    private double _photoStartH;
    private double _photoPreviewW;
    private double _photoPreviewH;
    private double _photoBaseX;
    private double _photoBaseY;
    private double _photoStartOffsetX;
    private double _photoStartOffsetY;
    private double _photoMoveOffsetX;
    private double _photoMoveOffsetY;
    private Rect _photoMoveRect;

    /// <summary>Raised when the user clicks an editable text element in the preview.</summary>
    public event Action<PreviewTextTarget, Rect>? TextEditRequested;

    /// <summary>Raised when a section is dropped at a new position (beforeSectionId null = end).</summary>
    public event Action<string, string?>? SectionReorderRequested;

    /// <summary>Raised when an entry is dropped at a new position (beforeItemId null = end).</summary>
    public event Action<string, string, string?>? EntryReorderRequested;

    /// <summary>Raised when the photo has been resized (page units / CSS pixels).</summary>
    public event Action<double, double>? PhotoResizeRequested;

    /// <summary>Raised when the photo has been moved to a new offset (CSS pixels from its template position).</summary>
    public event Action<double, double>? PhotoMoveRequested;

    /// <summary>Current scale factor (page units → control DIPs).</summary>
    public double CurrentScale => _scale;

    /// <summary>True while the preview is auto-fitting the whole page.</summary>
    public bool IsAutoZoom => _manualScale <= 0;

    /// <summary>Measures the full rendered height of a resume at A4 width (used by the one-page optimizer).</summary>
    public static double MeasureDocumentHeight(ResumeDocument resume)
    {
        var clone = ResumeJson.Clone(resume);
        ResumeOperations.NormalizeDocument(clone);
        var layout = PreviewLayoutBuilder.Build(clone, PageWidth);
        var height = layout.ContentHeight > 0 ? layout.ContentHeight : layout.Height;
        layout.Dispose();
        return height;
    }

    /// <summary>Updates the available preview viewport so the page can auto-fit or scroll when zoomed.</summary>
    public void SetViewport(double width, double height)
    {
        if (width > 80 && double.IsFinite(width))
            _viewportWidth = width;
        _viewportHeight = height > 0 && double.IsFinite(height) ? height : double.PositiveInfinity;
        InvalidateMeasure();
        InvalidateVisual();
    }

    /// <summary>Sets a manual zoom scale (e.g. 1.0 = 100%); pass 0 to return to auto-fit.</summary>
    public void SetZoom(double scale)
    {
        _manualScale = scale > 0 && double.IsFinite(scale) ? Math.Clamp(scale, 0.15, 4.0) : 0;
        InvalidateMeasure();
        InvalidateVisual();
    }

    public void SetResume(ResumeDocument? resume)
    {
        _resume = resume;
        _layout?.Dispose();
        _layout = null;
        _hovered = null;
        _pendingDragRegion = null;
        _isPanning = false;
        CancelDrag();
        InvalidateMeasure();
        InvalidateVisual();
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var viewportWidth = _viewportWidth > 80 && double.IsFinite(_viewportWidth) ? _viewportWidth : PageWidth;
        if (_resume == null)
        {
            _scale = Math.Min(1.0, viewportWidth / PageWidth);
            return new Size(viewportWidth, 0);
        }
        var layout = EnsureLayout();
        double scale;
        if (_manualScale > 0)
        {
            scale = _manualScale;
        }
        else
        {
            var widthScale = Math.Min(1.0, viewportWidth / PageWidth);
            var heightScale = !double.IsInfinity(_viewportHeight) && _viewportHeight > 0 && layout.Height > 0
                ? _viewportHeight / layout.Height
                : widthScale;
            scale = Math.Min(widthScale, heightScale);
            // For very long documents (or very short windows) a fit-to-page scale becomes unreadable:
            // fall back to fit-width with vertical scrolling instead.
            if (scale < MinFitScale) scale = widthScale;
        }
        _scale = Math.Max(0.1, scale);
        var desiredWidth = Math.Max(viewportWidth, PageWidth * _scale);
        var desiredHeight = Math.Max(1, Math.Ceiling(layout.Height * _scale));
        return new Size(desiredWidth, desiredHeight);
    }

    private PreviewLayout EnsureLayout()
    {
        if (_layout == null && _resume != null)
            _layout = PreviewLayoutBuilder.Build(_resume, PageWidth);
        return _layout!;
    }

    private (double Scale, double OffsetX) GetViewTransform()
    {
        var scale = _scale > 0 && double.IsFinite(_scale) ? _scale : 1;
        var offsetX = Math.Max(0, (Bounds.Width - PageWidth * scale) / 2);
        return (scale, offsetX);
    }

    private Point ToPage(Point local)
    {
        var (scale, offsetX) = GetViewTransform();
        return new Point((local.X - offsetX) / scale, local.Y / scale);
    }

    private Rect ToLocal(Rect page)
    {
        var (scale, offsetX) = GetViewTransform();
        return new Rect(page.X * scale + offsetX, page.Y * scale, page.Width * scale, page.Height * scale);
    }

    public override void Render(DrawingContext context)
    {
        if (_resume == null) return;
        var layout = EnsureLayout();
        var scale = _scale > 0 && double.IsFinite(_scale) ? _scale : 1;
        if (scale <= 0) scale = 1;
        var offsetX = Math.Max(0, (Bounds.Width - PageWidth * scale) / 2);
        // Avalonia uses row-vector matrices, so scale first and then translate:
        // the horizontal centering offset is in viewport (DIP) units and must not be scaled.
        using (context.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(offsetX, 0)))
        {
            layout.Draw(context);
            DrawPageBreakHints(context, layout, scale);
            DrawOverlay(context, layout);
        }
    }

    /// <summary>
    /// Draws a thin dashed line (with a small page label) at every A4 page boundary when the
    /// content exceeds one sheet, so users can immediately see that the resume spills onto
    /// the second (or a further) printed page.
    /// </summary>
    private void DrawPageBreakHints(DrawingContext context, PreviewLayout layout, double scale)
    {
        var contentHeight = layout.ContentHeight > 0 ? layout.ContentHeight : layout.Height;
        if (contentHeight <= MinPageHeight + 0.5) return;

        var safeScale = Math.Max(0.15, scale);
        // Keep the overlay around 1.4 screen pixels thick and ~11px tall at any zoom level.
        var thickness = Math.Max(0.9, 1.4 / safeScale);
        var pen = new Pen(PageBreakBrush, thickness, PageBreakDash);
        var english = _resume != null && ResumeOperations.IsEnglish(ResumeOperations.DetectLanguage(_resume));
        var typeface = new Typeface(new FontFamily("Segoe UI, Microsoft YaHei"));
        var fontSize = 11.0 / safeScale;
        var padX = 5.0 / safeScale;
        var padY = 1.5 / safeScale;
        var edge = 8.0 / safeScale;
        var radius = 3.0 / safeScale;

        var pageNumber = 2;
        for (var boundary = MinPageHeight; boundary < contentHeight - 0.5; boundary += MinPageHeight, pageNumber++)
        {
            context.DrawLine(pen, new Point(0, boundary), new Point(PageWidth, boundary));
            var label = english ? $"Page {pageNumber}" : $"第 {pageNumber} 页";
            var text = new TextLayout(label, typeface, fontSize, PageBreakChipText);
            var chipWidth = text.Width + padX * 2;
            var chipHeight = text.Height + padY * 2;
            var chip = new Rect(PageWidth - chipWidth - edge, boundary - chipHeight - 4.0 / safeScale, chipWidth, chipHeight);
            context.DrawRectangle(PageBreakChipBackground, new Pen(PageBreakChipBorder, thickness * 0.7), chip, radius, radius);
            text.Draw(context, new Point(chip.X + padX, chip.Y + padY));
        }
    }

    private void DrawOverlay(DrawingContext context, PreviewLayout layout)
    {
        if (_dragKind == PreviewDragKind.None && _hovered != null)
        {
            if (_hovered.Kind == PreviewRegionKind.Text)
            {
                var fill = new SolidColorBrush(Color.FromArgb(20, AccentColor.R, AccentColor.G, AccentColor.B));
                context.DrawRectangle(fill, new Pen(AccentBrush, 1.3), _hovered.Bounds, 2, 2);
            }
            else if (_hovered.Kind == PreviewRegionKind.PhotoBody)
            {
                var fill = new SolidColorBrush(Color.FromArgb(14, AccentColor.R, AccentColor.G, AccentColor.B));
                context.DrawRectangle(fill, new Pen(AccentBrush, 1.4), _hovered.Bounds, 2, 2);
            }
            else
            {
                var center = _hovered.Bounds.Center;
                var radius = Math.Max(9, Math.Min(_hovered.Bounds.Width, _hovered.Bounds.Height) / 2 + 2);
                context.DrawEllipse(null, new Pen(AccentBrush, 1.4), center, radius, radius);
            }
        }

        if (_dragKind == PreviewDragKind.PhotoMove)
        {
            var guidePen = new Pen(GuideBrush, 1.1);
            var center = _photoMoveRect.Center;
            context.DrawLine(guidePen, new Point(center.X, 0), new Point(center.X, layout.Height));
            context.DrawLine(guidePen, new Point(0, center.Y), new Point(PageWidth, center.Y));
            context.DrawRectangle(null, new Pen(AccentBrush, 1.6), _photoMoveRect);
            var label = $"X {_photoMoveOffsetX:0} · Y {_photoMoveOffsetY:0}";
            var typeface = new Typeface(new FontFamily("Segoe UI, Microsoft YaHei"));
            var text = new TextLayout(label, typeface, 12, Brushes.White);
            var chip = new Rect(
                Math.Min(PageWidth - text.Width - 16, _photoMoveRect.Right + 6),
                Math.Max(2, Math.Min(layout.Height - text.Height - 8, _photoMoveRect.Bottom + 6)),
                text.Width + 12,
                text.Height + 4);
            context.DrawRectangle(GuideBrush, null, new RoundedRect(chip, 4));
            text.Draw(context, new Point(chip.X + 6, chip.Y + 2));
        }
        else if (_dragKind == PreviewDragKind.Photo)
        {
            var guidePen = new Pen(GuideBrush, 1.1);
            context.DrawLine(guidePen, new Point(_guideX, 0), new Point(_guideX, layout.Height));
            context.DrawLine(guidePen, new Point(0, _guideY), new Point(PageWidth, _guideY));
            context.DrawRectangle(null, new Pen(AccentBrush, 1.6), new Rect(_photoLeft, _photoTop, _photoPreviewW, _photoPreviewH));
            var label = $"{_photoPreviewW:0} × {_photoPreviewH:0}";
            var typeface = new Typeface(new FontFamily("Segoe UI, Microsoft YaHei"));
            var text = new TextLayout(label, typeface, 12, Brushes.White);
            var chip = new Rect(
                Math.Min(PageWidth - text.Width - 16, _guideX + 6),
                Math.Max(2, Math.Min(layout.Height - text.Height - 8, _guideY + 6)),
                text.Width + 12,
                text.Height + 4);
            context.DrawRectangle(GuideBrush, null, new RoundedRect(chip, 4));
            text.Draw(context, new Point(chip.X + 6, chip.Y + 2));
        }
        else if (_dragKind is PreviewDragKind.Section or PreviewDragKind.Entry)
        {
            if (_dragBlock != null)
            {
                var fill = new SolidColorBrush(Color.FromArgb(18, AccentColor.R, AccentColor.G, AccentColor.B));
                context.DrawRectangle(fill, new Pen(AccentBrush, 1.2), _dragBlock.Bounds, 2, 2);
            }
            var guidePen = new Pen(GuideBrush, 2);
            context.DrawLine(guidePen, new Point(_guideX, _guideY), new Point(_guideX + _guideWidth, _guideY));
            context.DrawEllipse(GuideBrush, null, new Point(_guideX, _guideY), 4, 4);
            context.DrawEllipse(GuideBrush, null, new Point(_guideX + _guideWidth, _guideY), 4, 4);
        }
    }

    private PreviewRegion? HitTest(PreviewLayout layout, Point page)
    {
        for (int i = layout.Regions.Count - 1; i >= 0; i--)
        {
            var region = layout.Regions[i];
            if (region.Bounds.Contains(page)) return region;
        }
        // Generous hit tolerance (in screen pixels) around handles so they stay easy to grab when zoomed out.
        var tolerance = _scale > 0.01 ? 5.0 / _scale : 5.0;
        for (int i = layout.Regions.Count - 1; i >= 0; i--)
        {
            var region = layout.Regions[i];
            if (region.Kind == PreviewRegionKind.Text) continue;
            var b = region.Bounds;
            var expanded = new Rect(b.X - tolerance, b.Y - tolerance, b.Width + tolerance * 2, b.Height + tolerance * 2);
            if (expanded.Contains(page)) return region;
        }
        return null;
    }

    private static bool IsDraggableText(PreviewRegion region)
    {
        var target = region.Target;
        if (region.Kind != PreviewRegionKind.Text || target == null) return false;
        if (target.Field == "sectionTitle" && !string.IsNullOrEmpty(target.SectionId)) return true;
        return !string.IsNullOrEmpty(target.SectionId) && !string.IsNullOrEmpty(target.ItemId);
    }

    private bool TryBeginPan(PointerPressedEventArgs e, Point local)
    {
        _scrollViewer ??= this.FindAncestorOfType<ScrollViewer>();
        if (_scrollViewer == null) return false;
        var sv = _scrollViewer;
        var canPan = sv.Extent.Width > sv.Viewport.Width + 1 || sv.Extent.Height > sv.Viewport.Height + 1;
        if (!canPan) return false;
        _isPanning = true;
        _panStartLocal = local;
        _panOriginOffset = sv.Offset;
        e.Pointer.Capture(this);
        e.Handled = true;
        Cursor = PanCursor;
        return true;
    }

    private bool CanPan()
    {
        _scrollViewer ??= this.FindAncestorOfType<ScrollViewer>();
        if (_scrollViewer == null) return false;
        return _scrollViewer.Extent.Width > _scrollViewer.Viewport.Width + 1 ||
               _scrollViewer.Extent.Height > _scrollViewer.Viewport.Height + 1;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (_resume == null) return;
        var point = e.GetCurrentPoint(this);
        if (!point.Properties.IsLeftButtonPressed) return;
        var layout = EnsureLayout();
        var page = ToPage(point.Position);
        var region = HitTest(layout, page);
        if (region == null)
        {
            TryBeginPan(e, point.Position);
            return;
        }

        switch (region.Kind)
        {
            case PreviewRegionKind.Text:
                if (region.Target != null)
                {
                    if (IsDraggableText(region))
                    {
                        // Click edits the text; dragging beyond a small threshold reorders the section/entry.
                        _pendingDragRegion = region;
                        _pendingLocalStart = point.Position;
                        _pendingPageStart = page;
                        e.Pointer.Capture(this);
                        e.Handled = true;
                    }
                    else
                    {
                        TextEditRequested?.Invoke(region.Target, ToLocal(region.Bounds));
                        e.Handled = true;
                    }
                }
                break;
            case PreviewRegionKind.PhotoBody:
                if (layout.PhotoRect.Width > 0)
                {
                    var config = _resume.Basic.PhotoConfig;
                    _dragKind = PreviewDragKind.PhotoMove;
                    _dragRegion = region;
                    _dragStartPage = page;
                    _photoBaseX = layout.PhotoRect.X - config.OffsetX;
                    _photoBaseY = layout.PhotoRect.Y - config.OffsetY;
                    _photoStartW = layout.PhotoRect.Width;
                    _photoStartH = layout.PhotoRect.Height;
                    _photoStartOffsetX = config.OffsetX;
                    _photoStartOffsetY = config.OffsetY;
                    _photoMoveOffsetX = config.OffsetX;
                    _photoMoveOffsetY = config.OffsetY;
                    _photoMoveRect = layout.PhotoRect;
                    e.Pointer.Capture(this);
                    e.Handled = true;
                    InvalidateVisual();
                }
                break;
            case PreviewRegionKind.PhotoHandle:
                if (layout.PhotoRect.Width > 0)
                {
                    _dragKind = PreviewDragKind.Photo;
                    _dragRegion = region;
                    _dragStartPage = page;
                    _photoLeft = layout.PhotoRect.X;
                    _photoTop = layout.PhotoRect.Y;
                    _photoStartW = layout.PhotoRect.Width;
                    _photoStartH = layout.PhotoRect.Height;
                    _photoPreviewW = _photoStartW;
                    _photoPreviewH = _photoStartH;
                    _guideX = _photoLeft + _photoStartW;
                    _guideY = _photoTop + _photoStartH;
                    e.Pointer.Capture(this);
                    e.Handled = true;
                    InvalidateVisual();
                }
                break;
            case PreviewRegionKind.SectionHandle:
                {
                    var block = layout.SectionBlocks.FirstOrDefault(b => b.SectionId == region.SectionId);
                    if (block == null) break;
                    StartReorderDrag(e, page, PreviewDragKind.Section, region, block, region.SectionId, null);
                }
                break;
            case PreviewRegionKind.EntryHandle:
                {
                    var block = layout.EntryBlocks.FirstOrDefault(b => b.SectionId == region.SectionId && b.ItemId == region.ItemId);
                    if (block == null) break;
                    StartReorderDrag(e, page, PreviewDragKind.Entry, region, block, region.SectionId, region.ItemId);
                }
                break;
        }
    }

    private void StartReorderDrag(PointerPressedEventArgs e, Point page, PreviewDragKind kind, PreviewRegion region,
        PreviewBlockInfo block, string? sectionId, string? itemId)
    {
        _dragKind = kind;
        _dragRegion = region;
        _dragBlock = block;
        _dragSectionId = sectionId;
        _dragItemId = itemId;
        _dragStartPage = page;
        _dragBeforeId = null;
        _guideX = block.Bounds.X;
        _guideY = block.Bounds.Y;
        _guideWidth = block.Bounds.Width;
        e.Pointer.Capture(this);
        e.Handled = true;
        InvalidateVisual();
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_resume == null) return;
        var layout = EnsureLayout();
        var localPos = e.GetPosition(this);
        var page = ToPage(localPos);

        if (_isPanning && _scrollViewer != null)
        {
            var sv = _scrollViewer;
            var maxX = Math.Max(0, sv.Extent.Width - sv.Viewport.Width);
            var maxY = Math.Max(0, sv.Extent.Height - sv.Viewport.Height);
            var nx = Math.Clamp(_panOriginOffset.X - (localPos.X - _panStartLocal.X), 0, maxX);
            var ny = Math.Clamp(_panOriginOffset.Y - (localPos.Y - _panStartLocal.Y), 0, maxY);
            sv.Offset = new Vector(nx, ny);
            e.Handled = true;
            return;
        }

        if (_pendingDragRegion != null)
        {
            var dx = localPos.X - _pendingLocalStart.X;
            var dy = localPos.Y - _pendingLocalStart.Y;
            if (dx * dx + dy * dy < 16) return; // still a click, not a drag yet
            var region = _pendingDragRegion;
            _pendingDragRegion = null;
            StartPendingReorder(layout, region, page);
            if (_dragKind is PreviewDragKind.Section or PreviewDragKind.Entry)
            {
                UpdateReorderGuide(layout, page);
                e.Handled = true;
                InvalidateVisual();
            }
            return;
        }

        if (_dragKind == PreviewDragKind.PhotoMove)
        {
            var dx = page.X - _dragStartPage.X;
            var dy = page.Y - _dragStartPage.Y;
            var newOffsetX = _photoStartOffsetX + dx;
            var newOffsetY = _photoStartOffsetY + dy;
            if (Math.Abs(newOffsetX) < 4) newOffsetX = 0;
            if (Math.Abs(newOffsetY) < 4) newOffsetY = 0;
            var centerOffsetX = PageWidth / 2 - (_photoBaseX + _photoStartW / 2);
            if (Math.Abs(newOffsetX - centerOffsetX) < 5) newOffsetX = centerOffsetX;
            newOffsetX = Math.Clamp(newOffsetX, -320, 320);
            newOffsetY = Math.Clamp(newOffsetY, -400, 400);
            _photoMoveOffsetX = Math.Round(newOffsetX);
            _photoMoveOffsetY = Math.Round(newOffsetY);
            _photoMoveRect = new Rect(_photoBaseX + _photoMoveOffsetX, _photoBaseY + _photoMoveOffsetY, _photoStartW, _photoStartH);
            e.Handled = true;
            InvalidateVisual();
            return;
        }

        if (_dragKind == PreviewDragKind.Photo)
        {
            var dx = page.X - _dragStartPage.X;
            var dy = page.Y - _dragStartPage.Y;
            var ratio = _photoStartH / Math.Max(1, _photoStartW);
            var scaleX = (_photoStartW + dx) / Math.Max(1, _photoStartW);
            var scaleY = (_photoStartH + dy) / Math.Max(1, _photoStartH);
            var factor = Math.Max(scaleX, scaleY);
            var newW = Math.Clamp(_photoStartW * factor, 24, 300);
            foreach (var snap in new[] { 40d, 50, 60, 70, 80, 90, 100, 110, 120, 130, 140, 150, 160, 180, 200 })
            {
                if (Math.Abs(newW - snap) <= 2.5) { newW = snap; break; }
            }
            var newH = Math.Clamp(newW * ratio, 24, 460);
            if (newH >= 460) newH = 460;
            _photoPreviewW = Math.Round(newW);
            _photoPreviewH = Math.Round(newH);
            _guideX = _photoLeft + _photoPreviewW;
            _guideY = _photoTop + _photoPreviewH;
            e.Handled = true;
            InvalidateVisual();
            return;
        }

        if (_dragKind is PreviewDragKind.Section or PreviewDragKind.Entry)
        {
            UpdateReorderGuide(layout, page);
            e.Handled = true;
            InvalidateVisual();
            return;
        }

        var hovered = HitTest(layout, page);
        if (!ReferenceEquals(hovered, _hovered))
        {
            _hovered = hovered;
            Cursor = hovered == null
                ? (CanPan() ? PanCursor : ArrowCursor)
                : hovered.Kind == PreviewRegionKind.Text ? IbeamCursor : HandCursor;
            InvalidateVisual();
        }
    }

    private void StartPendingReorder(PreviewLayout layout, PreviewRegion region, Point page)
    {
        var target = region.Target;
        if (target == null) return;
        var sectionId = target.SectionId;
        if (string.IsNullOrEmpty(sectionId)) return;
        if (target.Field == "sectionTitle")
        {
            var block = layout.SectionBlocks.FirstOrDefault(b => b.SectionId == sectionId);
            if (block == null) return;
            _dragKind = PreviewDragKind.Section;
            _dragRegion = region;
            _dragBlock = block;
            _dragSectionId = sectionId;
            _dragItemId = null;
            _dragBeforeId = null;
            _dragStartPage = _pendingPageStart;
            _guideX = block.Bounds.X;
            _guideY = block.Bounds.Y;
            _guideWidth = block.Bounds.Width;
            Cursor = HandCursor;
            InvalidateVisual();
            return;
        }
        if (string.IsNullOrEmpty(target.ItemId)) return;
        var entryBlock = layout.EntryBlocks.FirstOrDefault(b => b.SectionId == sectionId && b.ItemId == target.ItemId);
        if (entryBlock == null) return;
        _dragKind = PreviewDragKind.Entry;
        _dragRegion = region;
        _dragBlock = entryBlock;
        _dragSectionId = sectionId;
        _dragItemId = target.ItemId;
        _dragBeforeId = null;
        _dragStartPage = _pendingPageStart;
        _guideX = entryBlock.Bounds.X;
        _guideY = entryBlock.Bounds.Y;
        _guideWidth = entryBlock.Bounds.Width;
        Cursor = HandCursor;
        InvalidateVisual();
    }

    private void UpdateReorderGuide(PreviewLayout layout, Point page)
    {
        if (_dragBlock == null) return;
        List<PreviewBlockInfo> siblings;
        if (_dragKind == PreviewDragKind.Section)
            siblings = layout.SectionBlocks.Where(b => b.SectionId != _dragSectionId).OrderBy(b => b.Bounds.Y).ToList();
        else
            siblings = layout.EntryBlocks.Where(b => b.SectionId == _dragSectionId && b.ItemId != _dragItemId).OrderBy(b => b.Bounds.Y).ToList();

        if (siblings.Count == 0)
        {
            _dragBeforeId = null;
            _guideX = _dragBlock.Bounds.X;
            _guideWidth = _dragBlock.Bounds.Width;
            _guideY = _dragBlock.Bounds.Bottom + 3;
            return;
        }
        foreach (var sibling in siblings)
        {
            if (page.Y < sibling.Bounds.Y + sibling.Bounds.Height / 2)
            {
                _dragBeforeId = _dragKind == PreviewDragKind.Section ? sibling.SectionId : sibling.ItemId;
                _guideX = sibling.Bounds.X;
                _guideWidth = sibling.Bounds.Width;
                _guideY = Math.Max(2, sibling.Bounds.Y - 3);
                return;
            }
        }
        var last = siblings[^1];
        _dragBeforeId = null;
        _guideX = last.Bounds.X;
        _guideWidth = last.Bounds.Width;
        _guideY = last.Bounds.Bottom + 3;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_isPanning)
        {
            _isPanning = false;
            e.Pointer.Capture(null);
            Cursor = ArrowCursor;
            e.Handled = true;
            return;
        }
        if (_pendingDragRegion != null)
        {
            var region = _pendingDragRegion;
            _pendingDragRegion = null;
            e.Pointer.Capture(null);
            if (region.Target != null && _dragKind == PreviewDragKind.None)
                TextEditRequested?.Invoke(region.Target, ToLocal(region.Bounds));
            e.Handled = true;
            return;
        }
        FinishDrag(e.Pointer);
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        _pendingDragRegion = null;
        _isPanning = false;
        if (_dragKind != PreviewDragKind.None)
            CancelDrag();
    }

    private void FinishDrag(IPointer pointer)
    {
        if (_dragKind == PreviewDragKind.None) return;
        var kind = _dragKind;
        var sectionId = _dragSectionId;
        var itemId = _dragItemId;
        var beforeId = _dragBeforeId;
        var photoW = _photoPreviewW;
        var photoH = _photoPreviewH;
        CancelDrag();
        pointer.Capture(null);
        InvalidateVisual();

        switch (kind)
        {
            case PreviewDragKind.Photo:
                PhotoResizeRequested?.Invoke(photoW, photoH);
                break;
            case PreviewDragKind.PhotoMove:
                PhotoMoveRequested?.Invoke(_photoMoveOffsetX, _photoMoveOffsetY);
                break;
            case PreviewDragKind.Section:
                if (sectionId != null) SectionReorderRequested?.Invoke(sectionId, beforeId);
                break;
            case PreviewDragKind.Entry:
                if (sectionId != null && itemId != null) EntryReorderRequested?.Invoke(sectionId, itemId, beforeId);
                break;
        }
    }

    private void CancelDrag()
    {
        _dragKind = PreviewDragKind.None;
        _dragRegion = null;
        _dragBlock = null;
        _dragSectionId = null;
        _dragItemId = null;
        _dragBeforeId = null;
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        if (_dragKind != PreviewDragKind.None || _pendingDragRegion != null || _isPanning) return;
        if (_hovered != null)
        {
            _hovered = null;
            Cursor = ArrowCursor;
            InvalidateVisual();
        }
    }
}

internal sealed class PreviewLayout : IDisposable
{
    private readonly List<Action<DrawingContext>> _ops = new();
    public double Height { get; set; }
    /// <summary>Rendered content height before being clamped to the minimum A4 page height.</summary>
    public double ContentHeight { get; set; }
    public List<Bitmap> Images { get; } = new();
    public List<PreviewRegion> Regions { get; } = new();
    public List<PreviewBlockInfo> SectionBlocks { get; } = new();
    public List<PreviewBlockInfo> EntryBlocks { get; } = new();
    public Rect PhotoRect { get; set; }
    public void Add(Action<DrawingContext> op) => _ops.Add(op);
    public void Draw(DrawingContext context)
    {
        foreach (var op in _ops) op(context);
    }
    public void Dispose()
    {
        foreach (var bitmap in Images)
        {
            try { bitmap.Dispose(); } catch { /* ignore */ }
        }
        Images.Clear();
    }
}

internal static class PreviewLayoutBuilder
{
    public static PreviewLayout Build(ResumeDocument resume, double pageWidth)
    {
        ResumeOperations.NormalizeDocument(resume);
        var locale = ResumeOperations.NormalizeLanguage(ResumeOperations.DetectLanguage(resume));
        var template = ResumeTemplates.Resolve(resume.TemplateId);
        var painter = new PreviewPainter(resume, resume.GlobalSettings, template, locale, pageWidth);
        painter.Build();
        return painter.Layout;
    }
}

internal sealed class PreviewPainter
{
    public ResumeDocument Resume { get; }
    public GlobalSettings Settings { get; }
    public ResumeTemplateInfo Template { get; }
    public string Locale { get; }
    public bool English { get; }
    public PreviewLayout Layout { get; } = new();
    public double PageWidth { get; }

    public Color ThemeColor { get; }
    /// <summary>Theme colour adjusted to stay readable as heading/accent text on a light page.</summary>
    public Color AccentColor { get; }
    public Color SecondaryColor { get; }
    public Color TextColor { get; }
    public Color BackgroundColor { get; }
    public Color ThemeSoftColor { get; }
    public double BaseSize { get; }
    public double HeaderSize { get; }
    public double SubheaderSize { get; }
    public double LineHeight { get; }
    public double SectionGap { get; }
    public double ItemGap { get; }
    public double PagePadding { get; }

    public PreviewPainter(ResumeDocument resume, GlobalSettings settings, ResumeTemplateInfo template, string locale, double pageWidth)
    {
        Resume = resume;
        Settings = settings;
        Template = template;
        Locale = locale;
        English = ResumeOperations.IsEnglish(locale);
        PageWidth = pageWidth;

        ThemeColor = ParseColor(settings.ThemeColor, ParseColor(template.Primary, Colors.Black));
        AccentColor = ReadableAccent(ThemeColor, TextColorFor(template));
        SecondaryColor = ParseColor(template.Secondary, Color.Parse("#4b5563"));
        TextColor = ParseColor(template.TextColor, Color.Parse("#212529"));
        BackgroundColor = ParseColor(template.Background, Colors.White);
        ThemeSoftColor = Color.FromArgb(26, ThemeColor.R, ThemeColor.G, ThemeColor.B);

        BaseSize = Math.Clamp(settings.BaseFontSize <= 0 ? 16 : settings.BaseFontSize, 8, 40);
        HeaderSize = Math.Clamp(settings.HeaderSize <= 0 ? 18 : settings.HeaderSize, 10, 60);
        SubheaderSize = Math.Clamp(settings.SubheaderSize <= 0 ? 16 : settings.SubheaderSize, 8, 48);
        LineHeight = Math.Clamp(settings.LineHeight <= 0 ? 1.5 : settings.LineHeight, 1.1, 2.2);
        SectionGap = Math.Clamp(settings.SectionSpacing, 0, 120);
        ItemGap = Math.Clamp(settings.ParagraphSpacing, 0, 80);
        PagePadding = Math.Clamp(settings.PagePadding, 0, 120);
    }

    public static Color ParseColor(string? value, Color fallback)
    {
        var text = (value ?? "").Trim();
        if (Color.TryParse(text, out var color)) return color;
        return fallback;
    }

    private static Color TextColorFor(ResumeTemplateInfo template) =>
        ParseColor(template.TextColor, Color.Parse("#212529"));

    /// <summary>Darkens very light theme colours towards the text colour so headings stay legible.</summary>
    public static Color ReadableAccent(Color theme, Color text)
    {
        var luminance = (0.299 * theme.R + 0.587 * theme.G + 0.114 * theme.B) / 255.0;
        if (luminance <= 0.72) return theme;
        return Color.FromArgb(
            255,
            (byte)Math.Round(theme.R * 0.45 + text.R * 0.55),
            (byte)Math.Round(theme.G * 0.45 + text.G * 0.55),
            (byte)Math.Round(theme.B * 0.45 + text.B * 0.55));
    }

    public static IBrush Brush(Color color) => new SolidColorBrush(color);

    public Bitmap? LoadBitmap(string? photo)
    {
        if (string.IsNullOrWhiteSpace(photo)) return null;
        var comma = photo.IndexOf(',');
        if (comma < 0) return null;
        var header = photo[..comma];
        if (!header.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase)) return null;
        try
        {
            var bytes = Convert.FromBase64String(photo[(comma + 1)..]);
            using var stream = new MemoryStream(bytes);
            var bitmap = new Bitmap(stream);
            Layout.Images.Add(bitmap);
            return bitmap;
        }
        catch
        {
            return null;
        }
    }

    public List<MenuSection> EnabledSections()
    {
        var enabled = (Resume.MenuSections ?? new List<MenuSection>())
            .Where(s => s.Enabled)
            .OrderBy(s => s.Order)
            .ToList();
        if (enabled.Count > 0) return enabled;
        var ids = new List<string> { "basic" };
        ids.AddRange(ResumeOperations.SectionOrder);
        return ids.Select((id, i) => new MenuSection
        {
            Id = id,
            Title = ResumeOperations.LocalSectionTitle(id, Locale),
            Enabled = true,
            Order = i,
        }).ToList();
    }

    private FontFamily FamilyForTemplate(string templateId)
    {
        var custom = Settings.FontFamily?.Trim();
        if (!string.IsNullOrEmpty(custom))
        {
            var cleaned = custom.Replace("\"", "").Replace("<", "").Replace(">", "")
                .Replace(";", "").Replace("{", "").Replace("}", "");
            if (!string.IsNullOrWhiteSpace(cleaned))
                return new FontFamily(cleaned);
        }
        return templateId switch
        {
            "editorial" => new FontFamily("Georgia, Times New Roman, SimSun, serif"),
            "swiss" => new FontFamily("Helvetica Neue, Arial, Microsoft YaHei, sans-serif"),
            _ => new FontFamily("Inter, Segoe UI, Microsoft YaHei, sans-serif"),
        };
    }

    public Writer CreateWriter(double x, double width, double y, bool sidebar = false)
    {
        var family = FamilyForTemplate(Template.Id);
        var text = sidebar ? Brushes.White : Brush(TextColor);
        var secondary = sidebar ? Brush(Color.FromArgb(225, 255, 255, 255)) : Brush(SecondaryColor);
        var title = sidebar ? Brushes.White : Brush(AccentColor);
        return new Writer(this)
        {
            X = x,
            Width = width,
            Y = y,
            Sidebar = sidebar,
            TextBrush = text,
            SecondaryBrush = secondary,
            TitleBrush = title,
            ThemeBrush = Brush(ThemeColor),
            Family = family,
        };
    }

    public void AddPageBackground(double height)
    {
        Layout.Height = height;
        var rect = new Rect(0, 0, PageWidth, height);
        var brush = Brush(BackgroundColor);
        Layout.Add(ctx => ctx.DrawRectangle(brush, null, rect));
    }

    public void Build()
    {
        switch (Template.Id)
        {
            case "modern":
                BuildModern();
                break;
            case "creative":
                BuildCreative();
                break;
            default:
                BuildStandard();
                break;
        }
    }

    private void BuildStandard()
    {
        var enabled = EnabledSections();
        var pad = PagePadding;
        var top = pad + (Template.Id == "editorial" ? 14 : 0);
        var writer = CreateWriter(pad, PageWidth - pad * 2, top);
        if (enabled.Any(s => s.Id == "basic"))
            writer.RenderBasicHeader();
        writer.RenderSections(enabled);
        var contentHeight = writer.Y + pad;
        Layout.ContentHeight = contentHeight;
        var height = Math.Max(ResumePreviewControl.MinPageHeight, contentHeight);
        AddPageBackground(height);
        foreach (var op in writer.Ops) Layout.Add(op);
    }

    private void BuildModern()
    {
        var enabled = EnabledSections();
        var sidebarWidth = PageWidth * 0.333333;
        const double sidePad = 20;
        const double mainPad = 24;
        const double top = 28;

        var side = CreateWriter(sidePad, sidebarWidth - sidePad * 2, top, sidebar: true);
        var basicEnabled = enabled.Any(s => s.Id == "basic");
        if (basicEnabled) side.RenderBasicHeader();

        var sideSections = enabled.Where(s => s.Id == "education").ToList();
        var mainSections = enabled.Where(s => s.Id != "basic" && s.Id != "education").ToList();

        if (basicEnabled && sideSections.Count > 0)
        {
            side.Y += 16;
            side.GapBeforeFirst = false;
            side.RenderSections(sideSections);
        }

        var main = CreateWriter(sidebarWidth + mainPad, PageWidth - sidebarWidth - mainPad * 2, top);
        main.GapBeforeFirst = false;
        main.RenderSections(mainSections);

        var contentBottom = Math.Max(side.Y, main.Y);
        var contentHeight = contentBottom + 28;
        Layout.ContentHeight = contentHeight;
        var height = Math.Max(ResumePreviewControl.MinPageHeight, contentHeight);
        AddPageBackground(height);
        var sideRect = new Rect(0, 0, sidebarWidth, height);
        var themeBrush = Brush(ThemeColor);
        Layout.Add(ctx => ctx.DrawRectangle(themeBrush, null, sideRect));
        foreach (var op in side.Ops) Layout.Add(op);
        foreach (var op in main.Ops) Layout.Add(op);
    }

    private void BuildCreative()
    {
        var enabled = EnabledSections();
        var pad = PagePadding;
        const double headerPadV = 30;

        var header = CreateWriter(pad, PageWidth - pad * 2, headerPadV, sidebar: true);
        if (enabled.Any(s => s.Id == "basic"))
            header.RenderBasicHeader();
        var headerHeight = header.Y + headerPadV;

        var body = CreateWriter(pad, PageWidth - pad * 2, headerHeight + 22);
        body.GapBeforeFirst = false;
        body.RenderSections(enabled.Where(s => s.Id != "basic"));
        var contentHeight = body.Y + pad;
        Layout.ContentHeight = contentHeight;
        var height = Math.Max(ResumePreviewControl.MinPageHeight, contentHeight);

        AddPageBackground(height);
        var headerRect = new Rect(0, 0, PageWidth, headerHeight);
        var themeBrush = Brush(ThemeColor);
        Layout.Add(ctx => ctx.DrawRectangle(themeBrush, null, new RoundedRect(headerRect, 0, 0, 24, 24)));
        foreach (var op in header.Ops) Layout.Add(op);
        foreach (var op in body.Ops) Layout.Add(op);
    }
}

internal sealed class Writer
{
    public PreviewPainter P { get; }
    public double X { get; set; }
    public double Width { get; set; }
    public double Y { get; set; }
    public bool Sidebar { get; init; }
    public required IBrush TextBrush { get; init; }
    public required IBrush SecondaryBrush { get; init; }
    public required IBrush TitleBrush { get; init; }
    public required IBrush ThemeBrush { get; init; }
    public required FontFamily Family { get; init; }
    public List<Action<DrawingContext>> Ops { get; } = new();
    public bool GapBeforeFirst { get; set; } = true;
    private bool _anySectionDrawn;

    public Writer(PreviewPainter painter)
    {
        P = painter;
    }

    private double BaseSize => P.BaseSize;
    private double HeaderSize => P.HeaderSize;
    private double SubheaderSize => P.SubheaderSize;
    private double BodyLineHeight => Math.Max(1.3, P.LineHeight);

    // ---------------------------------------------------------------------
    // Text primitives
    // ---------------------------------------------------------------------

    public TextLayout Layout(string text, double size, IBrush brush, bool bold = false, bool italic = false,
        TextAlignment align = TextAlignment.Left, double maxWidth = -1, double lineHeightFactor = 1.5, double letterSpacing = 0)
    {
        var typeface = new Typeface(Family, italic ? FontStyle.Italic : FontStyle.Normal,
            bold ? FontWeight.Bold : FontWeight.Normal);
        var lineHeight = Math.Max(size * 1.15, size * lineHeightFactor);
        return new TextLayout(
            text ?? "",
            typeface,
            size,
            brush,
            align,
            TextWrapping.Wrap,
            TextTrimming.None,
            null,
            FlowDirection.LeftToRight,
            maxWidth > 0 ? maxWidth : Math.Max(20, Width),
            double.PositiveInfinity,
            lineHeight,
            letterSpacing);
    }

    public double Draw(string text, double size, IBrush brush, double x, double y, bool bold = false, bool italic = false,
        TextAlignment align = TextAlignment.Left, double width = -1, double lineHeightFactor = 1.5, double letterSpacing = 0)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        var layout = Layout(text, size, brush, bold, italic, align, width, lineHeightFactor, letterSpacing);
        Ops.Add(ctx => layout.Draw(ctx, new Point(x, y)));
        return layout.Height;
    }

    public double Measure(string text, double size, bool bold = false, bool italic = false, double letterSpacing = 0)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        var typeface = new Typeface(Family, italic ? FontStyle.Italic : FontStyle.Normal,
            bold ? FontWeight.Bold : FontWeight.Normal);
        var layout = new TextLayout(text, typeface, size, TextBrush, TextAlignment.Left, TextWrapping.NoWrap,
            TextTrimming.None, null, FlowDirection.LeftToRight,
            double.PositiveInfinity, double.PositiveInfinity, double.NaN, letterSpacing);
        return layout.WidthIncludingTrailingWhitespace;
    }

    private void DrawPhotoWithHandle(Bitmap photo, double x, double y, double w, double h, double radius)
    {
        var config = P.Resume.Basic.PhotoConfig;
        var drawX = x + config.OffsetX;
        var drawY = y + config.OffsetY;
        var rect = new Rect(drawX, drawY, w, h);
        Ops.Add(ctx =>
        {
            using (radius > 0 ? ctx.PushClip(new RoundedRect(rect, radius)) : default)
            {
                ctx.DrawImage(photo, rect);
            }
        });
        P.Layout.PhotoRect = rect;
        P.Layout.Regions.Add(new PreviewRegion
        {
            Kind = PreviewRegionKind.PhotoBody,
            Bounds = rect,
        });
        var handleCenter = new Point(drawX + w - 6, drawY + h - 6);
        var accent = new SolidColorBrush(Color.Parse("#2F81F7"));
        Ops.Add(ctx =>
        {
            ctx.DrawEllipse(Brushes.White, new Pen(accent, 2.2), handleCenter, 8, 8);
            var pen = new Pen(accent, 1.8);
            ctx.DrawLine(pen, new Point(handleCenter.X - 3.5, handleCenter.Y + 2), new Point(handleCenter.X + 2, handleCenter.Y - 3.5));
            ctx.DrawLine(pen, new Point(handleCenter.X - 1.5, handleCenter.Y + 3.5), new Point(handleCenter.X + 3.5, handleCenter.Y - 1.5));
        });
        P.Layout.Regions.Add(new PreviewRegion
        {
            Kind = PreviewRegionKind.PhotoHandle,
            Bounds = new Rect(drawX + w - 20, drawY + h - 20, 30, 30),
        });
    }

    private void DrawLine(Point a, Point b, IBrush brush, double thickness)
    {
        var pen = new Pen(brush, thickness);
        Ops.Add(ctx => ctx.DrawLine(pen, a, b));
    }

    private void FillRect(Rect rect, IBrush brush, double radius = 0)
    {
        Ops.Add(ctx =>
        {
            if (radius > 0) ctx.DrawRectangle(brush, null, new RoundedRect(rect, radius));
            else ctx.DrawRectangle(brush, null, rect);
        });
    }

    // ---------------------------------------------------------------------
    // Header
    // ---------------------------------------------------------------------

    private sealed record ContactItem(string Text, string? Icon, string Field = "", string EditText = "");

    private List<ContactItem> BuildContacts()
    {
        var basic = P.Resume.Basic;
        var settings = P.Settings;
        var en = P.English;
        var fields = basic.FieldOrder.Count > 0 ? basic.FieldOrder : ResumeOperations.DefaultFieldOrder(P.Locale);
        var contacts = new List<ContactItem>();
        var iconMode = settings.UseIconMode;

        foreach (var field in fields)
        {
            var key = field.Key ?? "";
            if (key is "name" or "title") continue;
            if (field.Visible == false) continue;
            var raw = key switch
            {
                "employementStatus" => ResumeText.Text(basic.EmployementStatus),
                "birthDate" => ResumeText.Text(basic.BirthDate),
                "email" => ResumeText.Text(basic.Email),
                "phone" => ResumeText.Text(basic.Phone),
                "location" => ResumeText.Text(basic.Location),
                _ => "",
            };
            if (raw.Length == 0) continue;
            var value = key == "birthDate" ? ResumeText.FormatDateString(raw, P.Locale, settings.DateFormat) : raw;
            if (value.Length == 0) continue;
            var label = ResumeText.Text(field.Label);
            if (label.Length == 0) label = key switch
            {
                "employementStatus" => en ? "Status" : "状态",
                "birthDate" => en ? "Birth Date" : "生日",
                "email" => en ? "Email" : "邮箱",
                "phone" => en ? "Phone" : "电话",
                "location" => en ? "Location" : "所在地",
                _ => key,
            };
            if (iconMode)
            {
                var icon = basic.Icons.TryGetValue(key, out var iconName) && !string.IsNullOrWhiteSpace(iconName)
                    ? iconName
                    : key switch
                    {
                        "email" => "Mail",
                        "phone" => "Phone",
                        "birthDate" => "CalendarRange",
                        "employementStatus" => "Briefcase",
                        "location" => "MapPin",
                        _ => "User",
                    };
                contacts.Add(new ContactItem(value, icon, $"contact:{key}", value));
            }
            else
            {
                contacts.Add(new ContactItem($"{label}: {value}", null, $"contact:{key}", value));
            }
        }

        foreach (var field in basic.CustomFields)
        {
            if (!field.Visible) continue;
            var display = ResumeText.GetCustomFieldDisplayText(field.Label, field.Value, field.DisplayLabel);
            if (display.Length == 0) continue;
            var showPrefix = ResumeText.ShouldShowCustomFieldLabelPrefix(field.Label, field.DisplayLabel);
            var fieldId = $"custom:{field.Id}:value";
            if (iconMode)
            {
                contacts.Add(new ContactItem(display, string.IsNullOrWhiteSpace(field.Icon) ? "Globe" : field.Icon, fieldId, field.Value));
            }
            else
            {
                contacts.Add(new ContactItem(showPrefix ? $"{ResumeText.Text(field.Label)}: {display}" : display, null, fieldId, field.Value));
            }
        }
        return contacts;
    }

    private void DrawContactIcon(string? icon, double x, double y, double size, IBrush brush)
    {
        if (string.IsNullOrEmpty(icon)) return;
        var key = icon.Trim().ToLowerInvariant();
        var pen = new Pen(brush, Math.Max(1.05, size * 0.085));
        var u = size;
        switch (key)
        {
            case "mail":
                {
                    var rect = new Rect(x + u * .08, y + u * .2, u * .84, u * .62);
                    var p1 = new Point(x + u * .1, y + u * .24);
                    var p2 = new Point(x + u * .5, y + u * .58);
                    var p3 = new Point(x + u * .9, y + u * .24);
                    Ops.Add(ctx =>
                    {
                        ctx.DrawRectangle(null, pen, rect, 1.5, 1.5);
                        ctx.DrawLine(pen, p1, p2);
                        ctx.DrawLine(pen, p3, p2);
                    });
                }
                break;
            case "phone":
                {
                    var rect = new Rect(x + u * .28, y + u * .05, u * .44, u * .9);
                    var p1 = new Point(x + u * .4, y + u * .8);
                    var p2 = new Point(x + u * .6, y + u * .8);
                    var p3 = new Point(x + u * .42, y + u * .17);
                    var p4 = new Point(x + u * .58, y + u * .17);
                    Ops.Add(ctx =>
                    {
                        ctx.DrawRectangle(null, pen, rect, 2, 2);
                        ctx.DrawLine(pen, p1, p2);
                        ctx.DrawLine(pen, p3, p4);
                    });
                }
                break;
            case "calendarrange":
            case "calendar":
                {
                    var rect = new Rect(x + u * .08, y + u * .18, u * .84, u * .72);
                    var h1 = new Point(x + u * .08, y + u * .4);
                    var h2 = new Point(x + u * .92, y + u * .4);
                    var t1a = new Point(x + u * .3, y + u * .06);
                    var t1b = new Point(x + u * .3, y + u * .26);
                    var t2a = new Point(x + u * .7, y + u * .06);
                    var t2b = new Point(x + u * .7, y + u * .26);
                    Ops.Add(ctx =>
                    {
                        ctx.DrawRectangle(null, pen, rect, 1.5, 1.5);
                        ctx.DrawLine(pen, h1, h2);
                        ctx.DrawLine(pen, t1a, t1b);
                        ctx.DrawLine(pen, t2a, t2b);
                    });
                }
                break;
            case "briefcase":
                {
                    var rect = new Rect(x + u * .08, y + u * .3, u * .84, u * .58);
                    var h1a = new Point(x + u * .34, y + u * .3);
                    var h1b = new Point(x + u * .34, y + u * .16);
                    var h2a = new Point(x + u * .34, y + u * .16);
                    var h2b = new Point(x + u * .66, y + u * .16);
                    var h3a = new Point(x + u * .66, y + u * .16);
                    var h3b = new Point(x + u * .66, y + u * .3);
                    var m1 = new Point(x + u * .08, y + u * .52);
                    var m2 = new Point(x + u * .92, y + u * .52);
                    Ops.Add(ctx =>
                    {
                        ctx.DrawRectangle(null, pen, rect, 1.5, 1.5);
                        ctx.DrawLine(pen, h1a, h1b);
                        ctx.DrawLine(pen, h2a, h2b);
                        ctx.DrawLine(pen, h3a, h3b);
                        ctx.DrawLine(pen, m1, m2);
                    });
                }
                break;
            case "mappin":
            case "location":
                {
                    var center = new Point(x + u * .5, y + u * .36);
                    var l1 = new Point(x + u * .26, y + u * .5);
                    var l2 = new Point(x + u * .5, y + u * .9);
                    var r1 = new Point(x + u * .74, y + u * .5);
                    var r2 = new Point(x + u * .5, y + u * .9);
                    Ops.Add(ctx =>
                    {
                        ctx.DrawEllipse(null, pen, center, u * .25, u * .25);
                        ctx.DrawLine(pen, l1, l2);
                        ctx.DrawLine(pen, r1, r2);
                    });
                }
                break;
            case "globe":
                {
                    var center = new Point(x + u * .5, y + u * .5);
                    var inner = new Rect(x + u * .28, y + u * .1, u * .44, u * .8);
                    var h1 = new Point(x + u * .1, y + u * .5);
                    var h2 = new Point(x + u * .9, y + u * .5);
                    Ops.Add(ctx =>
                    {
                        ctx.DrawEllipse(null, pen, center, u * .4, u * .4);
                        ctx.DrawEllipse(null, pen, inner);
                        ctx.DrawLine(pen, h1, h2);
                    });
                }
                break;
            case "github":
                {
                    var center = new Point(x + u * .5, y + u * .5);
                    var dot = new Point(x + u * .5, y + u * .44);
                    Ops.Add(ctx =>
                    {
                        ctx.DrawEllipse(null, pen, center, u * .4, u * .4);
                        ctx.DrawEllipse(brush, null, dot, u * .1, u * .1);
                    });
                }
                break;
            case "link":
                {
                    var a1 = new Point(x + u * .18, y + u * .74);
                    var a2 = new Point(x + u * .48, y + u * .44);
                    var a3 = new Point(x + u * .54, y + u * .5);
                    var a4 = new Point(x + u * .84, y + u * .2);
                    Ops.Add(ctx =>
                    {
                        ctx.DrawLine(pen, a1, a2);
                        ctx.DrawLine(pen, a3, a4);
                    });
                }
                break;
            case "user":
                {
                    var head = new Point(x + u * .5, y + u * .3);
                    var body = new Point(x + u * .5, y + u * .82);
                    Ops.Add(ctx =>
                    {
                        ctx.DrawEllipse(null, pen, head, u * .18, u * .18);
                        ctx.DrawEllipse(null, pen, body, u * .34, u * .22);
                    });
                }
                break;
            default:
                {
                    var center = new Point(x + u * .5, y + u * .5);
                    Ops.Add(ctx => ctx.DrawEllipse(brush, null, center, u * .16, u * .16));
                }
                break;
        }
    }

    public void RenderBasicHeader()
    {
        var basic = P.Resume.Basic;
        var fields = basic.FieldOrder.Count > 0 ? basic.FieldOrder : ResumeOperations.DefaultFieldOrder(P.Locale);
        var nameField = fields.FirstOrDefault(f => string.Equals(f.Key, "name", StringComparison.Ordinal));
        var titleField = fields.FirstOrDefault(f => string.Equals(f.Key, "title", StringComparison.Ordinal));
        var showName = nameField?.Visible != false && !string.IsNullOrWhiteSpace(basic.Name);
        var showTitle = titleField?.Visible != false && !string.IsNullOrWhiteSpace(basic.Title);

        Bitmap? photo = null;
        double photoW = 0, photoH = 0, radius = 0;
        if (basic.PhotoConfig.Visible != false)
        {
            photo = P.LoadBitmap(basic.Photo);
            if (photo != null)
            {
                photoW = Math.Clamp(basic.PhotoConfig.Width <= 0 ? 90 : basic.PhotoConfig.Width, 24, 400);
                var ratio = basic.PhotoConfig.Width > 0 ? basic.PhotoConfig.Height / basic.PhotoConfig.Width : 1.3;
                if (ratio <= 0 || double.IsNaN(ratio) || double.IsInfinity(ratio)) ratio = 1.3;
                photoH = Math.Clamp(photoW * ratio, 24, 480);
                radius = basic.PhotoConfig.BorderRadius switch
                {
                    "medium" => 8,
                    "full" => Math.Min(photoW, photoH) / 2,
                    "custom" => Math.Clamp(basic.PhotoConfig.CustomBorderRadius, 0, 400),
                    _ => 0,
                };
            }
        }

        var contacts = BuildContacts();
        var contactSize = BaseSize * 0.9;
        var layout = (basic.Layout ?? P.Template.Layout ?? "left").Trim().ToLowerInvariant();
        if (layout is not ("left" or "center" or "right")) layout = "left";

        var isSidebarLayout = Sidebar && P.Template.Id == "modern";
        if (isSidebarLayout || layout == "center")
        {
            var centered = !isSidebarLayout;
            var itemX = X;
            if (photo != null)
            {
                DrawPhotoWithHandle(photo, centered ? X + (Width - photoW) / 2 : X, Y, photoW, photoH, radius);
                Y += photoH + (isSidebarLayout ? 14 : 12);
            }
            var nameSize = NameFontSize();
            var nameSpacing = P.Template.Id == "editorial" ? nameSize * 0.08 : 0;
            if (showName)
            {
                var align = centered ? TextAlignment.Center : TextAlignment.Left;
                Y += DrawEditable(basic.Name, nameSize, TextBrush, itemX, Y, bold: true, align: align, width: Width, lineHeightFactor: 1.18, field: "name", editText: basic.Name, letterSpacing: nameSpacing);
                Y += 2;
            }
            if (showTitle)
            {
                var align = centered ? TextAlignment.Center : TextAlignment.Left;
                var headlineSize = HeadlineFontSize();
                var spacing = P.Template.Id == "swiss" ? headlineSize * 0.12 : 0;
                Y += DrawEditable(basic.Title, headlineSize, SecondaryBrush, itemX, Y, bold: false, align: align, width: Width, lineHeightFactor: 1.3, field: "headline", editText: basic.Title, letterSpacing: spacing);
            }
            if (contacts.Count > 0)
            {
                Y += centered ? 10 : 12;
                if (centered)
                {
                    Y += DrawContactsCentered(contacts, X, Y, Width, contactSize);
                }
                else
                {
                    foreach (var contact in contacts)
                    {
                        Y += DrawContactCell(contact, X, Y, Width, contactSize, 1.4);
                        Y += 3;
                    }
                    Y -= 3;
                }
            }
        }
        else
        {
            RenderLeftRightHeader(layout == "right", showName, showTitle, photo, photoW, photoH, radius, contacts, contactSize);
        }

        if (P.Template.Id == "editorial" && !Sidebar)
        {
            Y += 14;
            var lineY = Y;
            DrawLine(new Point(X, lineY), new Point(X + Width, lineY), TitleBrush, 3);
            Y += 3;
        }
    }

    private double NameFontSize() => P.Template.Id switch
    {
        "editorial" => HeaderSize * 2.1,
        "swiss" => 38,
        _ => 30,
    };

    private double HeadlineFontSize() => P.Template.Id switch
    {
        "editorial" => SubheaderSize,
        _ => 18,
    };

    private void RenderLeftRightHeader(bool mirrored, bool showName, bool showTitle, Bitmap? photo,
        double photoW, double photoH, double radius, List<ContactItem> contacts, double contactSize)
    {
        var startY = Y;
        var hasContacts = contacts.Count > 0;
        var contactsWidth = hasContacts ? Math.Min(Width * 0.62, 420) : 0;
        var gap = 24.0;
        var identityArea = Width - (hasContacts ? contactsWidth + gap : 0);
        var stackContacts = hasContacts && identityArea < 160;
        if (stackContacts) identityArea = Width;

        double textX = X;
        double textWidth = identityArea;
        if (photo != null)
        {
            if (mirrored && !stackContacts)
            {
                var photoX = X + identityArea - photoW;
                DrawPhotoWithHandle(photo, photoX, Y, photoW, photoH, radius);
                textX = X;
                textWidth = Math.Max(60, identityArea - photoW - 18);
            }
            else
            {
                DrawPhotoWithHandle(photo, X, Y, photoW, photoH, radius);
                textX = X + photoW + 18;
                textWidth = Math.Max(60, identityArea - photoW - 18);
            }
        }

        var swissAccent = P.Template.Id == "swiss";
        if (swissAccent) { textX += 18; textWidth = Math.Max(40, textWidth - 18); }

        var identityTop = Y;
        var textY = Y;
        if (showName)
        {
            var nameSize = NameFontSize();
            var spacing = P.Template.Id == "editorial" ? nameSize * 0.08 : 0;
            textY += DrawEditable(P.Resume.Basic.Name, nameSize, TextBrush, textX, textY, bold: true, align: TextAlignment.Left,
                width: textWidth, lineHeightFactor: 1.18, field: "name", editText: P.Resume.Basic.Name, letterSpacing: spacing);
            textY += 2;
        }
        if (showTitle)
        {
            var headlineSize = HeadlineFontSize();
            var spacing = P.Template.Id == "swiss" ? headlineSize * 0.12 : 0;
            textY += DrawEditable(P.Resume.Basic.Title, headlineSize, SecondaryBrush, textX, textY, bold: false,
                align: TextAlignment.Left, width: textWidth, lineHeightFactor: 1.3, field: "headline", editText: P.Resume.Basic.Title, letterSpacing: spacing);
        }
        var identityBottom = Math.Max(textY, photo != null && !(mirrored && !stackContacts) ? Y + photoH : Y);

        if (swissAccent)
        {
            var barHeight = Math.Max(24, textY - identityTop - 6);
            FillRect(new Rect(textX - 18, identityTop + 4, 5, barHeight), TitleBrush, 2);
        }

        if (hasContacts)
        {
            if (stackContacts)
            {
                Y = identityBottom + 14;
                Y += DrawContactsGrid(contacts, X, Y, Width, contactSize);
            }
            else if (mirrored)
            {
                var lh = DrawContactsGrid(contacts, X, startY, contactsWidth, contactSize);
                Y = Math.Max(identityBottom, startY + lh);
            }
            else
            {
                var contactsX = X + Width - contactsWidth;
                var ch = DrawContactsGrid(contacts, contactsX, startY, contactsWidth, contactSize);
                Y = Math.Max(identityBottom, startY + ch);
            }
        }
        else
        {
            Y = identityBottom;
        }
    }

    private double DrawContactCell(ContactItem contact, double x, double y, double width, double size, double lineHeightFactor = 1.4)
    {
        var icon = contact.Icon;
        var text = contact.Text;
        var iconSize = string.IsNullOrEmpty(icon) ? 0 : size * 0.95;
        var iconOffset = iconSize > 0 ? iconSize + 5 : 0;
        if (iconSize > 0)
            DrawContactIcon(icon, x, y + size * 0.16, iconSize, SecondaryBrush);
        var layout = Layout(text, size, SecondaryBrush, false, false, TextAlignment.Left, Math.Max(24, width - iconOffset), lineHeightFactor);
        Ops.Add(ctx => layout.Draw(ctx, new Point(x + iconOffset, y)));
        if (!string.IsNullOrEmpty(contact.Field))
        {
            var measured = Math.Min(Math.Max(20, width - iconOffset), Math.Max(18, Measure(text, size) + 4));
            AddTextRegion(new Rect(x + iconOffset, y, measured, Math.Max(layout.Height, size * 1.2)), new PreviewTextTarget
            {
                Field = contact.Field,
                Text = contact.EditText,
                Multiline = false,
            });
        }
        return Math.Max(layout.Height, iconSize);
    }

    private void AddTextRegion(Rect rect, PreviewTextTarget target)
    {
        if (rect.Width < 4 || rect.Height < 4) return;
        P.Layout.Regions.Add(new PreviewRegion
        {
            Bounds = rect,
            Kind = PreviewRegionKind.Text,
            Target = target,
        });
    }

    private void RegisterTextLayout(string displayText, double size, bool bold, double x, double y, double maxWidth, double height,
        PreviewTextTarget? target, double letterSpacing = 0)
    {
        if (target == null) return;
        var measured = Math.Min(Math.Max(20, maxWidth), Math.Max(16, Measure(displayText, size, bold, false, letterSpacing) + 6));
        AddTextRegion(new Rect(x, y, measured, Math.Max(height, size * 1.15)), target);
    }

    private double DrawEditable(string text, double size, IBrush brush, double x, double y, bool bold, TextAlignment align,
        double width, double lineHeightFactor, string field, string editText, string? sectionId = null, string? itemId = null,
        bool multiline = false, double letterSpacing = 0)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        var layout = Layout(text, size, brush, bold, false, align, width, lineHeightFactor, letterSpacing);
        Ops.Add(ctx => layout.Draw(ctx, new Point(x, y)));
        var measured = Math.Min(width, Math.Max(18, Measure(text, size, bold, false, letterSpacing) + 6));
        var regionX = align == TextAlignment.Center ? x + Math.Max(0, (width - measured) / 2)
            : align == TextAlignment.Right ? x + Math.Max(0, width - measured)
            : x;
        AddTextRegion(new Rect(regionX, y, measured, Math.Max(layout.Height, size * 1.15)), new PreviewTextTarget
        {
            Field = field,
            SectionId = sectionId,
            ItemId = itemId,
            Text = editText,
            Multiline = multiline,
        });
        return layout.Height;
    }

    private double DrawContactsGrid(List<ContactItem> contacts, double x, double y, double width, double size)
    {
        if (contacts.Count == 0) return 0;
        const double colGap = 18;
        const double rowGap = 5;
        var colWidth = Math.Max(60, (width - colGap) / 2);
        var startY = y;
        for (int i = 0; i < contacts.Count; i += 2)
        {
            var rowY = y;
            var leftHeight = DrawContactCell(contacts[i], x, rowY, colWidth, size);
            var rightHeight = 0.0;
            if (i + 1 < contacts.Count)
                rightHeight = DrawContactCell(contacts[i + 1], x + colWidth + colGap, rowY, colWidth, size);
            y += Math.Max(leftHeight, rightHeight) + rowGap;
        }
        return y - rowGap - startY;
    }

    private double DrawContactsCentered(List<ContactItem> contacts, double x, double y, double width, double size)
    {
        if (contacts.Count == 0) return 0;
        const double gap = 14;
        var startY = y;
        var rows = new List<List<(ContactItem Item, double Width)>>();
        var current = new List<(ContactItem Item, double Width)>();
        double rowWidth = 0;
        foreach (var item in contacts)
        {
            var iconWidth = string.IsNullOrEmpty(item.Icon) ? 0 : size * 0.95 + 5;
            var itemWidth = iconWidth + Measure(item.Text, size);
            if (current.Count > 0 && rowWidth + gap + itemWidth > width)
            {
                rows.Add(current);
                current = new List<(ContactItem, double)>();
                rowWidth = 0;
            }
            rowWidth += (current.Count > 0 ? gap : 0) + itemWidth;
            current.Add((item, itemWidth));
        }
        if (current.Count > 0) rows.Add(current);

        foreach (var row in rows)
        {
            var total = row.Sum(r => r.Width) + gap * (row.Count - 1);
            var cursor = x + Math.Max(0, (width - total) / 2);
            var rowHeight = 0.0;
            foreach (var (item, itemWidth) in row)
            {
                var height = DrawContactCell(item, cursor, y, itemWidth + 2, size, 1.4);
                rowHeight = Math.Max(rowHeight, height);
                cursor += itemWidth + gap;
            }
            y += rowHeight + 5;
        }
        return y - 5 - startY;
    }


    // ---------------------------------------------------------------------
    // Sections
    // ---------------------------------------------------------------------

    private string FormatDate(string? value)
    {
        var raw = ResumeText.Text(value);
        if (raw.Length == 0) return "";
        return ResumeText.FormatDateString(raw, P.Locale, P.Settings.DateFormat);
    }

    private static string Trimmed(string? value) => ResumeText.Text(value);

    public void RenderSections(IEnumerable<MenuSection> sections)
    {
        foreach (var section in sections) RenderSection(section);
    }

    private string _currentSectionId = "";

    private void RenderSection(MenuSection section)
    {
        var id = section.Id;
        if (id == "basic") return;
        var resume = P.Resume;

        // Skip empty sections so the preview only shows sections the export would show.
        List<ResumeTextLine>? cachedLines = null;
        switch (id)
        {
            case "skills":
                cachedLines = ResumeText.ExtractLines(resume.SkillContent);
                if (cachedLines.Count == 0) return;
                break;
            case "selfEvaluation":
                cachedLines = ResumeText.ExtractLines(resume.SelfEvaluationContent);
                if (cachedLines.Count == 0) return;
                break;
            case "experience":
                if (!resume.Experience.Any(e => e.Visible)) return;
                break;
            case "projects":
                if (!resume.Projects.Any(e => e.Visible)) return;
                break;
            case "education":
                if (!resume.Education.Any(e => e.Visible)) return;
                break;
            case "publications":
                if (!resume.Publications.Any(p => p.Visible && ResumeText.HasPublicationContent(p))) return;
                break;
            case "certificates":
                return;
            default:
                if (!resume.CustomData.TryGetValue(id, out var items) || !items.Any(i => i.Visible)) return;
                break;
        }

        var title = string.IsNullOrWhiteSpace(section.Title)
            ? ResumeOperations.LocalSectionTitle(id, P.Locale)
            : section.Title;
        var timeline = P.Template.Id == "timeline" && !Sidebar;
        var savedX = X;
        var savedWidth = Width;
        var sectionGap = timeline ? Math.Max(18, P.SectionGap) : P.SectionGap;
        if (!_anySectionDrawn || GapBeforeFirst) Y += sectionGap;
        var titleTop = Y;
        var sectionTop = Y;
        _currentSectionId = id;

        if (timeline)
        {
            X = savedX + 28;
            Width = savedWidth - 28;
            // Draw the timeline gutter after the body (no overlap with content).
        }

        DrawSectionTitle(title);

        // Drag handle for reordering sections (grip dots at the right edge of the title row).
        var gripX = savedX + savedWidth - 13;
        var gripY = titleTop + 5;
        for (int r = 0; r < 3; r++)
        {
            for (int c = 0; c < 2; c++)
            {
                var px = gripX + c * 6;
                var py = gripY + r * 6;
                var dotBrush = SecondaryBrush;
                Ops.Add(ctx => ctx.DrawEllipse(dotBrush, null, new Point(px, py), 1.9, 1.9));
            }
        }
        P.Layout.Regions.Add(new PreviewRegion
        {
            Kind = PreviewRegionKind.SectionHandle,
            SectionId = id,
            Bounds = new Rect(gripX - 6, gripY - 6, 24, 34),
        });

        switch (id)
        {
            case "skills":
                DrawRichLines(cachedLines!, X, Width, BaseSize, TextBrush, new PreviewTextTarget
                {
                    Field = "skills",
                    Text = string.Join("\n", cachedLines!.Select(l => l.Text)),
                    Multiline = true,
                });
                break;
            case "selfEvaluation":
                DrawRichLines(cachedLines!, X, Width, BaseSize, TextBrush, new PreviewTextTarget
                {
                    Field = "selfEvaluation",
                    Text = string.Join("\n", cachedLines!.Select(l => l.Text)),
                    Multiline = true,
                });
                break;
            case "experience":
                DrawExperience();
                break;
            case "projects":
                DrawProjects();
                break;
            case "education":
                DrawEducation();
                break;
            case "publications":
                DrawPublications();
                break;
            default:
                DrawCustom(id, resume.CustomData[id]);
                break;
        }

        if (timeline)
        {
            var gutterX = savedX + 6;
            var top = sectionTop + 2;
            var bottom = Math.Max(top + 10, Y);
            DrawLine(new Point(gutterX, top), new Point(gutterX, bottom), TitleBrush, 1.6);
            var dot = new Point(gutterX, sectionTop + 12);
            var brush = TitleBrush;
            Ops.Add(ctx => ctx.DrawEllipse(brush, null, dot, 6, 6));
            X = savedX;
            Width = savedWidth;
        }

        P.Layout.SectionBlocks.Add(new PreviewBlockInfo
        {
            SectionId = id,
            Bounds = new Rect(savedX, titleTop, savedWidth, Math.Max(24, Y - titleTop)),
        });

        _anySectionDrawn = true;
        GapBeforeFirst = true;
    }

    private void RegisterEntry(string sectionId, string itemId, double top, double bottom)
    {
        if (string.IsNullOrEmpty(itemId)) return;
        var handleX = X + Width + 3;
        var handleY = top + 3;
        for (int r = 0; r < 3; r++)
        {
            for (int c = 0; c < 2; c++)
            {
                var px = handleX + c * 6;
                var py = handleY + r * 6;
                var dotBrush = SecondaryBrush;
                Ops.Add(ctx => ctx.DrawEllipse(dotBrush, null, new Point(px, py), 1.9, 1.9));
            }
        }
        P.Layout.Regions.Add(new PreviewRegion
        {
            Kind = PreviewRegionKind.EntryHandle,
            SectionId = sectionId,
            ItemId = itemId,
            Bounds = new Rect(handleX - 6, handleY - 6, 24, 34),
        });
        P.Layout.EntryBlocks.Add(new PreviewBlockInfo
        {
            SectionId = sectionId,
            ItemId = itemId,
            Bounds = new Rect(X, top, Width, Math.Max(18, bottom - top)),
        });
    }

    private void DrawSectionTitle(string title)
    {
        var y = Y;
        var left = X;
        var t = P.Template.Id;
        var size = HeaderSize;
        var sectionId = _currentSectionId;

        void RegisterTitle(double tx, double ty, double drawnSize, double spacing, double height, string measuredText)
        {
            var mw = Measure(measuredText, drawnSize, bold: true, letterSpacing: spacing);
            var w = Math.Min(Width, Math.Max(20, mw + 6));
            AddTextRegion(new Rect(tx, ty, w, Math.Max(height, drawnSize * 1.15)), new PreviewTextTarget
            {
                Field = "sectionTitle",
                SectionId = sectionId,
                Text = title,
            });
        }

        if (Sidebar)
        {
            var tl = Layout(title, size, Brushes.White, true, false, TextAlignment.Left, Width, 1.3, size * 0.04);
            Ops.Add(ctx => tl.Draw(ctx, new Point(left, y)));
            RegisterTitle(left, y, size, size * 0.04, tl.Height, title);
            Y += tl.Height + 4;
            DrawLine(new Point(X, Y), new Point(X + Width, Y), PreviewPainter.Brush(Color.FromArgb(70, 255, 255, 255)), 1);
            Y += 1 + P.ItemGap;
            return;
        }

        switch (t)
        {
            case "modern":
                {
                    var tl = Layout(title, size, TitleBrush, true, false, TextAlignment.Left, Width, 1.3, size * 0.04);
                    Ops.Add(ctx => tl.Draw(ctx, new Point(left, y)));
                    RegisterTitle(left, y, size, size * 0.04, tl.Height, title);
                    Y += tl.Height + 4;
                    DrawLine(new Point(X, Y), new Point(X + Width, Y), TitleBrush, 1.5);
                    Y += 1.5 + P.ItemGap;
                }
                break;
            case "left-right":
                {
                    var tl = Layout(title, size, TitleBrush, true, false, TextAlignment.Left, Math.Max(20, Width - 14), 1.3);
                    var boxHeight = tl.Height + 8;
                    FillRect(new Rect(X, y, Width, boxHeight), PreviewPainter.Brush(P.ThemeSoftColor));
                    FillRect(new Rect(X, y, 2.6, boxHeight), TitleBrush);
                    Ops.Add(ctx => tl.Draw(ctx, new Point(left + 10, y + 4)));
                    RegisterTitle(left + 10, y + 4, size, 0, tl.Height, title);
                    Y = y + boxHeight + P.ItemGap;
                }
                break;
            case "minimalist":
                {
                    var tl = Layout(title, size * 0.92, TitleBrush, true, false, TextAlignment.Left, Width, 1.3, size * 0.13);
                    Ops.Add(ctx => tl.Draw(ctx, new Point(left, y)));
                    RegisterTitle(left, y, size * 0.92, size * 0.13, tl.Height, title);
                    Y += tl.Height + P.ItemGap;
                }
                break;
            case "elegant":
                {
                    var tl = Layout(title, size, TitleBrush, true, false, TextAlignment.Left, Width, 1.3);
                    var textWidth = Math.Min(Width, Measure(title, size, bold: true));
                    var tx = X + (Width - textWidth) / 2;
                    Ops.Add(ctx => tl.Draw(ctx, new Point(tx, y)));
                    RegisterTitle(tx, y, size, 0, tl.Height, title);
                    var midY = y + tl.Height / 2;
                    var lineBrush = PreviewPainter.Brush(Color.FromArgb(90, P.AccentColor.R, P.AccentColor.G, P.AccentColor.B));
                    var leftEnd = tx - 14;
                    var rightStart = tx + textWidth + 14;
                    if (leftEnd > X + 4) DrawLine(new Point(X, midY), new Point(leftEnd, midY), lineBrush, 1);
                    if (rightStart < X + Width - 4) DrawLine(new Point(rightStart, midY), new Point(X + Width, midY), lineBrush, 1);
                    Y += tl.Height + P.ItemGap;
                }
                break;
            case "creative":
                {
                    var tl = Layout(title, size, Brushes.White, true, false, TextAlignment.Left, Width, 1.3);
                    var textWidth = Measure(title, size, bold: true);
                    var boxWidth = Math.Min(Width, textWidth + 24);
                    var boxHeight = tl.Height + 6;
                    FillRect(new Rect(X, y, boxWidth, boxHeight), ThemeBrush, 5);
                    Ops.Add(ctx => tl.Draw(ctx, new Point(left + 12, y + 3)));
                    RegisterTitle(left + 12, y + 3, size, 0, tl.Height, title);
                    Y = y + boxHeight + P.ItemGap;
                }
                break;
            case "editorial":
                {
                    var tl = Layout(title, size * 0.88, TitleBrush, true, false, TextAlignment.Left, Width, 1.3, size * 0.16);
                    Ops.Add(ctx => tl.Draw(ctx, new Point(left, y)));
                    RegisterTitle(left, y, size * 0.88, size * 0.16, tl.Height, title);
                    Y += tl.Height + P.ItemGap;
                }
                break;
            case "swiss":
                {
                    var tl = Layout(title.ToUpperInvariant(), size, TextBrush, true, false, TextAlignment.Left, Math.Max(20, Width - 12), 1.3, size * 0.04);
                    FillRect(new Rect(X, y + 1, 3.6, tl.Height), TitleBrush, 1.5);
                    Ops.Add(ctx => tl.Draw(ctx, new Point(left + 12, y)));
                    RegisterTitle(left + 12, y, size, size * 0.04, tl.Height, title.ToUpperInvariant());
                    Y += tl.Height + 4;
                    DrawLine(new Point(X, Y), new Point(X + Width, Y), PreviewPainter.Brush(Color.Parse("#D2D6DE")), 1);
                    Y += 1 + P.ItemGap;
                }
                break;
            case "timeline":
                {
                    var tl = Layout(title, size, TitleBrush, true, false, TextAlignment.Left, Width, 1.3);
                    Ops.Add(ctx => tl.Draw(ctx, new Point(left, y)));
                    RegisterTitle(left, y, size, 0, tl.Height, title);
                    Y += tl.Height + P.ItemGap;
                }
                break;
            default: // classic
                {
                    var tl = Layout(title, size, TitleBrush, true, false, TextAlignment.Left, Width, 1.3);
                    Ops.Add(ctx => tl.Draw(ctx, new Point(left, y)));
                    RegisterTitle(left, y, size, 0, tl.Height, title);
                    Y += tl.Height + 4;
                    DrawLine(new Point(X, Y), new Point(X + Width, Y), TitleBrush, 1.5);
                    Y += 1.5 + P.ItemGap;
                }
                break;
        }
    }

    private void DrawRichLines(List<ResumeTextLine> lines, double x, double width, double size, IBrush brush, PreviewTextTarget? target = null)
    {
        if (lines.Count == 0) return;
        var lhFactor = BodyLineHeight;
        var blockTop = Y;
        foreach (var line in lines)
        {
            var isBullet = line.Bullet || line.OrderNumber > 0;
            var prefix = line.OrderNumber > 0 ? $"{line.OrderNumber}. " : (line.Bullet ? "• " : "");
            var indent = isBullet ? 14.0 : 0.0;
            var drawY = Y;
            if (isBullet)
            {
                var prefixLayout = Layout(prefix, size, brush, false, false, TextAlignment.Left, 22, lhFactor);
                Ops.Add(ctx => prefixLayout.Draw(ctx, new Point(x, drawY)));
            }
            var textLayout = Layout(line.Text, size, brush, false, false, TextAlignment.Left, Math.Max(20, width - indent), lhFactor);
            Ops.Add(ctx => textLayout.Draw(ctx, new Point(x + indent, drawY)));
            Y = drawY + textLayout.Height + 1;
        }
        Y += 1;
        if (target != null)
            AddTextRegion(new Rect(x, blockTop, width, Math.Max(16, Y - blockTop)), target);
    }

    private void DrawEntryHeader(string title, string subtitle, string meta,
        PreviewTextTarget? titleTarget = null, PreviewTextTarget? subtitleTarget = null, PreviewTextTarget? metaTarget = null)
    {
        var startY = Y;
        var originX = X;
        if (Sidebar)
        {
            var y = startY;
            if (!string.IsNullOrEmpty(title))
            {
                var layout = Layout(title, SubheaderSize, TextBrush, true, false, TextAlignment.Left, Width, 1.28);
                Ops.Add(ctx => layout.Draw(ctx, new Point(originX, y)));
                RegisterTextLayout(title, SubheaderSize, true, X, y, Width, layout.Height, titleTarget);
                y += layout.Height;
            }
            if (!string.IsNullOrEmpty(subtitle))
            {
                var subSize = SubheaderSize * 0.92;
                var layout = Layout(subtitle, subSize, SecondaryBrush, false, false, TextAlignment.Left, Width, 1.25);
                Ops.Add(ctx => layout.Draw(ctx, new Point(originX, y)));
                RegisterTextLayout(subtitle, subSize, false, X, y, Width, layout.Height, subtitleTarget);
                y += layout.Height;
            }
            if (!string.IsNullOrEmpty(meta))
            {
                var metaSize = BaseSize * 0.88;
                var layout = Layout(meta, metaSize, SecondaryBrush, false, false, TextAlignment.Left, Width, 1.25);
                Ops.Add(ctx => layout.Draw(ctx, new Point(originX, y)));
                RegisterTextLayout(meta, metaSize, false, X, y, Width, layout.Height, metaTarget);
                y += layout.Height;
            }
            Y = y;
            return;
        }
        var metaFontSize = BaseSize * 0.9;
        var metaWidth = string.IsNullOrEmpty(meta) ? 0 : Measure(meta, metaFontSize);
        var metaReserve = metaWidth > 0 ? Math.Min(metaWidth + 12, Width * 0.48) : 0;
        var leftWidth = Math.Max(60, Width - metaReserve);
        var contentBottom = startY;
        if (!string.IsNullOrEmpty(meta))
        {
            var metaLayout = Layout(meta, metaFontSize, SecondaryBrush, false, false, TextAlignment.Right, metaReserve, 1.25);
            var mx = X + Width - metaReserve;
            Ops.Add(ctx => metaLayout.Draw(ctx, new Point(mx, startY)));
            if (metaTarget != null)
            {
                var measured = Math.Min(metaReserve, Math.Max(16, Measure(meta, metaFontSize) + 6));
                AddTextRegion(new Rect(mx + metaReserve - measured, startY, measured, Math.Max(metaLayout.Height, metaFontSize * 1.15)), metaTarget);
            }
            contentBottom = Math.Max(contentBottom, startY + metaLayout.Height);
        }

        if (!string.IsNullOrEmpty(title))
        {
            var titleLayout = Layout(title, SubheaderSize, TextBrush, true, false, TextAlignment.Left, leftWidth, 1.28);
            Ops.Add(ctx => titleLayout.Draw(ctx, new Point(originX, startY)));
            RegisterTextLayout(title, SubheaderSize, true, originX, startY, leftWidth, titleLayout.Height, titleTarget);
            if (!string.IsNullOrEmpty(subtitle))
            {
                var subSize = SubheaderSize * 0.92;
                var titleSingle = Measure(title, SubheaderSize, bold: true);
                var subWidth = Measure(subtitle, subSize);
                if (titleSingle <= leftWidth && titleSingle + 10 + subWidth <= leftWidth)
                {
                    var subLayout = Layout(subtitle, subSize, SecondaryBrush, false, false, TextAlignment.Left, leftWidth - titleSingle - 10, 1.28);
                    var sx = X + titleSingle + 10;
                    Ops.Add(ctx => subLayout.Draw(ctx, new Point(sx, startY + 1)));
                    RegisterTextLayout(subtitle, subSize, false, sx, startY + 1, leftWidth - titleSingle - 10, subLayout.Height, subtitleTarget);
                    contentBottom = Math.Max(contentBottom, startY + Math.Max(titleLayout.Height, subLayout.Height));
                }
                else
                {
                    var afterTitle = startY + titleLayout.Height;
                    var subLayout = Layout(subtitle, subSize, SecondaryBrush, false, false, TextAlignment.Left, Width, 1.28);
                    Ops.Add(ctx => subLayout.Draw(ctx, new Point(originX, afterTitle)));
                    RegisterTextLayout(subtitle, subSize, false, originX, afterTitle, Width, subLayout.Height, subtitleTarget);
                    contentBottom = Math.Max(contentBottom, afterTitle + subLayout.Height);
                }
            }
            else
            {
                contentBottom = Math.Max(contentBottom, startY + titleLayout.Height);
            }
        }
        else if (!string.IsNullOrEmpty(subtitle))
        {
            var subSize = SubheaderSize * 0.92;
            var subLayout = Layout(subtitle, subSize, SecondaryBrush, false, false, TextAlignment.Left, Width, 1.28);
            Ops.Add(ctx => subLayout.Draw(ctx, new Point(originX, startY)));
            RegisterTextLayout(subtitle, subSize, false, originX, startY, Width, subLayout.Height, subtitleTarget);
            contentBottom = Math.Max(contentBottom, startY + subLayout.Height);
        }
        Y = contentBottom;
    }

    private static string PlainLines(string? richText) =>
        string.Join("\n", ResumeText.ExtractLines(richText).Select(l => l.Text));

    private void DrawExperience()
    {
        var first = true;
        var index = 0;
        foreach (var item in P.Resume.Experience.Where(e => e.Visible))
        {
            index++;
            if (!first) Y += P.ItemGap;
            first = false;
            var id = string.IsNullOrWhiteSpace(item.Id) ? $"experience-{index}" : item.Id;
            var entryTop = Y;
            DrawEntryHeader(Trimmed(item.Company), Trimmed(item.Position), FormatDate(item.Date),
                new PreviewTextTarget { Field = "company", SectionId = "experience", ItemId = id, Text = item.Company },
                new PreviewTextTarget { Field = "position", SectionId = "experience", ItemId = id, Text = item.Position },
                new PreviewTextTarget { Field = "date", SectionId = "experience", ItemId = id, Text = item.Date });
            if (!string.IsNullOrWhiteSpace(item.Details))
            {
                Y += 2;
                DrawRichLines(ResumeText.ExtractLines(item.Details), X, Width, BaseSize, TextBrush,
                    new PreviewTextTarget { Field = "details", SectionId = "experience", ItemId = id, Text = PlainLines(item.Details), Multiline = true });
            }
            RegisterEntry("experience", id, entryTop, Y);
        }
    }

    private void DrawProjects()
    {
        var first = true;
        var index = 0;
        foreach (var item in P.Resume.Projects.Where(e => e.Visible))
        {
            index++;
            if (!first) Y += P.ItemGap;
            first = false;
            var id = string.IsNullOrWhiteSpace(item.Id) ? $"projects-{index}" : item.Id;
            var entryTop = Y;
            DrawEntryHeader(Trimmed(item.Name), Trimmed(item.Role), FormatDate(item.Date),
                new PreviewTextTarget { Field = "name", SectionId = "projects", ItemId = id, Text = item.Name },
                new PreviewTextTarget { Field = "role", SectionId = "projects", ItemId = id, Text = item.Role },
                new PreviewTextTarget { Field = "date", SectionId = "projects", ItemId = id, Text = item.Date });
            if (!string.IsNullOrWhiteSpace(item.Description))
            {
                Y += 2;
                DrawRichLines(ResumeText.ExtractLines(item.Description), X, Width, BaseSize, TextBrush,
                    new PreviewTextTarget { Field = "description", SectionId = "projects", ItemId = id, Text = PlainLines(item.Description), Multiline = true });
            }
            var href = ResumeText.GetProjectLinkHref(item.Link);
            if (href != null)
            {
                var label = ResumeText.GetProjectLinkLabel(item.Link, item.LinkLabel, P.Settings.CenterSubtitle);
                Y += 2;
                var linkSize = BaseSize * 0.88;
                var linkX = X;
                var linkY = Y;
                var layout = Layout(label, linkSize, SecondaryBrush, false, false, TextAlignment.Left, Width, 1.3);
                Ops.Add(ctx => layout.Draw(ctx, new Point(linkX, linkY)));
                var isLinkLabel = !string.IsNullOrEmpty(item.LinkLabel);
                RegisterTextLayout(label, linkSize, false, linkX, linkY, Width, layout.Height, new PreviewTextTarget
                {
                    Field = isLinkLabel ? "linkLabel" : "link",
                    SectionId = "projects",
                    ItemId = id,
                    Text = isLinkLabel ? item.LinkLabel : item.Link,
                });
                Y = linkY + layout.Height;
            }
            RegisterEntry("projects", id, entryTop, Y);
        }
    }

    private void DrawEducation()
    {
        var first = true;
        var index = 0;
        foreach (var item in P.Resume.Education.Where(e => e.Visible))
        {
            index++;
            if (!first) Y += P.ItemGap;
            first = false;
            var id = string.IsNullOrWhiteSpace(item.Id) ? $"education-{index}" : item.Id;
            var entryTop = Y;
            var metaParts = new List<string>();
            if (!string.IsNullOrWhiteSpace(item.Degree)) metaParts.Add(Trimmed(item.Degree));
            var duration = ResumeText.FormatDateRange(item.StartDate, item.EndDate, P.Locale, P.Settings.DateFormat);
            if (duration.Length > 0) metaParts.Add(duration);
            if (!string.IsNullOrWhiteSpace(item.Gpa)) metaParts.Add("GPA: " + Trimmed(item.Gpa));
            DrawEntryHeader(Trimmed(item.School), Trimmed(item.Major), string.Join(" · ", metaParts),
                new PreviewTextTarget { Field = "school", SectionId = "education", ItemId = id, Text = item.School },
                new PreviewTextTarget { Field = "major", SectionId = "education", ItemId = id, Text = item.Major });
            if (!string.IsNullOrWhiteSpace(item.Description))
            {
                Y += 2;
                DrawRichLines(ResumeText.ExtractLines(item.Description), X, Width, BaseSize, TextBrush,
                    new PreviewTextTarget { Field = "description", SectionId = "education", ItemId = id, Text = PlainLines(item.Description), Multiline = true });
            }
            RegisterEntry("education", id, entryTop, Y);
        }
    }

    private void DrawPublications()
    {
        var first = true;
        var index = 0;
        foreach (var item in P.Resume.Publications.Where(p => p.Visible && ResumeText.HasPublicationContent(p)))
        {
            index++;
            if (!first) Y += P.ItemGap;
            first = false;
            var id = string.IsNullOrWhiteSpace(item.Id) ? $"publications-{index}" : item.Id;
            var entryTop = Y;
            var title = Trimmed(item.Title);
            if (title.Length > 0)
            {
                var titleSize = SubheaderSize * 0.95;
                Y += DrawEditable(title, titleSize, TextBrush, X, Y, bold: true, align: TextAlignment.Left, width: Width,
                    lineHeightFactor: 1.28, field: "title", editText: item.Title, sectionId: "publications", itemId: id);
            }
            var authors = ResumeText.GetPublicationAuthors(item.Authors, item.HighlightedAuthor);
            if (authors.Count > 0)
            {
                var authorText = string.Join(ResumeText.GetAuthorDelimiter(item.Authors), authors.Select(a => a.Name));
                var authorSize = BaseSize * 0.9;
                var authorsX = X;
                var authorsY = Y;
                var layout = Layout(authorText, authorSize, SecondaryBrush, false, false, TextAlignment.Left, Width, 1.25);
                Ops.Add(ctx => layout.Draw(ctx, new Point(authorsX, authorsY)));
                RegisterTextLayout(authorText, authorSize, false, authorsX, authorsY, Width, layout.Height, new PreviewTextTarget
                {
                    Field = "authors",
                    SectionId = "publications",
                    ItemId = id,
                    Text = item.Authors,
                });
                Y = authorsY + layout.Height;
            }
            var metaParts = new List<string>();
            if (!string.IsNullOrWhiteSpace(item.Venue)) metaParts.Add(Trimmed(item.Venue));
            var date = FormatDate(item.Date);
            if (date.Length > 0) metaParts.Add(date);
            var status = ResumeText.GetPublicationStatusLabel(item.Status, P.Locale);
            if (status.Length > 0) metaParts.Add(status);
            if (metaParts.Count > 0)
                Y += Draw(string.Join(" · ", metaParts), BaseSize * 0.88, SecondaryBrush, X, Y, width: Width, lineHeightFactor: 1.25);
            var href = ResumeText.GetPublicationLink(item.Link);
            if (href != null)
            {
                var linkSize = BaseSize * 0.88;
                var linkX = X;
                var linkY = Y;
                var layout = Layout(href, linkSize, TitleBrush, false, false, TextAlignment.Left, Width, 1.25);
                Ops.Add(ctx => layout.Draw(ctx, new Point(linkX, linkY)));
                RegisterTextLayout(href, linkSize, false, linkX, linkY, Width, layout.Height, new PreviewTextTarget
                {
                    Field = "link",
                    SectionId = "publications",
                    ItemId = id,
                    Text = item.Link,
                });
                Y = linkY + layout.Height;
            }
            if (!string.IsNullOrWhiteSpace(item.Description))
            {
                Y += 2;
                DrawRichLines(ResumeText.ExtractLines(item.Description), X, Width, BaseSize, TextBrush,
                    new PreviewTextTarget { Field = "description", SectionId = "publications", ItemId = id, Text = PlainLines(item.Description), Multiline = true });
            }
            RegisterEntry("publications", id, entryTop, Y);
        }
    }

    private void DrawCustom(string sectionId, List<CustomItem> items)
    {
        var first = true;
        int index = 0;
        foreach (var item in items.Where(i => i.Visible))
        {
            index++;
            if (!first) Y += P.ItemGap;
            first = false;
            var id = string.IsNullOrWhiteSpace(item.Id) ? $"{sectionId}-{index}" : item.Id;
            var entryTop = Y;
            var displayTitle = Trimmed(item.Title);
            if (displayTitle.Length == 0) displayTitle = Trimmed(item.Subtitle);
            if (displayTitle.Length == 0) displayTitle = P.English ? $"Item {index}" : $"条目 {index}";
            var subtitle = Trimmed(item.Subtitle);
            if (subtitle == displayTitle) subtitle = "";
            var date = FormatDate(item.DateRange);
            DrawEntryHeader(displayTitle, subtitle, date,
                new PreviewTextTarget { Field = "title", SectionId = sectionId, ItemId = id, Text = item.Title },
                subtitle.Length > 0 ? new PreviewTextTarget { Field = "subtitle", SectionId = sectionId, ItemId = id, Text = item.Subtitle } : null,
                new PreviewTextTarget { Field = "dateRange", SectionId = sectionId, ItemId = id, Text = item.DateRange });
            if (!string.IsNullOrWhiteSpace(item.Description))
            {
                Y += 2;
                DrawRichLines(ResumeText.ExtractLines(item.Description), X, Width, BaseSize, TextBrush,
                    new PreviewTextTarget { Field = "description", SectionId = sectionId, ItemId = id, Text = PlainLines(item.Description), Multiline = true });
            }
            RegisterEntry(sectionId, id, entryTop, Y);
        }
    }
}
