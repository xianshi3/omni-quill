using System;
using System.ComponentModel;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using OmniQuill.Models;
using OmniQuill.ViewModels;

namespace OmniQuill.Views.Components;

/// <summary>Resume Studio workspace: resume list, structured editor and interactive WYSIWYG preview.</summary>
public partial class ResumeWorkspaceComponent : UserControl
{
    private static readonly double[] ZoomSteps =
    {
        0.25, 0.33, 0.5, 0.67, 0.75, 0.9, 1.0, 1.1, 1.25, 1.5, 1.75, 2.0, 2.5, 3.0,
    };

    private ResumeViewModel? _viewModel;
    private PreviewTextTarget? _editingTarget;
    private bool _isClosingEditor;

    public ResumeWorkspaceComponent()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        PreviewScroll.SizeChanged += (_, _) => UpdatePreviewViewport();
        PreviewScroll.ScrollChanged += (_, _) =>
        {
            if (_editingTarget != null) CommitInlineEdit();
        };
        PreviewScroll.AddHandler(InputElement.PointerWheelChangedEvent, OnPreviewPointerWheelChanged, RoutingStrategies.Tunnel);

        if (PreviewCanvas != null)
        {
            PreviewCanvas.TextEditRequested += OnTextEditRequested;
            PreviewCanvas.SectionReorderRequested += OnSectionReorderRequested;
            PreviewCanvas.EntryReorderRequested += OnEntryReorderRequested;
            PreviewCanvas.PhotoResizeRequested += OnPhotoResizeRequested;
            PreviewCanvas.PhotoMoveRequested += OnPhotoMoveRequested;
            PreviewCanvas.AddHandler(InputElement.PointerPressedEvent, OnPreviewPointerPressedTunnel, RoutingStrategies.Tunnel);
            PreviewCanvas.LayoutUpdated += (_, _) => UpdateZoomLabel();
        }
    }

    // ---------------------------------------------------------------------
    // Preview zoom & scrolling
    // ---------------------------------------------------------------------

    private void OnPreviewPointerWheelChanged(object? sender, PointerWheelEventArgs e)
    {
        if (!e.KeyModifiers.HasFlag(KeyModifiers.Control)) return;
        if (e.Delta.Y > 0) ZoomIn();
        else if (e.Delta.Y < 0) ZoomOut();
        else return;
        e.Handled = true;
    }

    private void OnZoomInClick(object? sender, RoutedEventArgs e) => ZoomIn();

    private void OnZoomOutClick(object? sender, RoutedEventArgs e) => ZoomOut();

    private void OnZoomFitClick(object? sender, RoutedEventArgs e)
    {
        if (PreviewCanvas == null) return;
        CommitInlineEdit();
        PreviewCanvas.SetZoom(0);
        UpdateZoomLabel();
    }

    private void ZoomIn()
    {
        if (PreviewCanvas == null) return;
        CommitInlineEdit();
        var current = PreviewCanvas.CurrentScale > 0 ? PreviewCanvas.CurrentScale : 0.5;
        var next = ZoomSteps.FirstOrDefault(s => s > current + 0.005);
        if (next <= 0) next = Math.Min(3.0, current * 1.2);
        PreviewCanvas.SetZoom(next);
        UpdateZoomLabel();
    }

    private void ZoomOut()
    {
        if (PreviewCanvas == null) return;
        CommitInlineEdit();
        var current = PreviewCanvas.CurrentScale > 0 ? PreviewCanvas.CurrentScale : 0.5;
        var prev = ZoomSteps.Where(s => s < current - 0.005).DefaultIfEmpty(Math.Max(0.15, current * 0.8)).Last();
        PreviewCanvas.SetZoom(Math.Max(0.15, prev));
        UpdateZoomLabel();
    }

    private void UpdateZoomLabel()
    {
        if (ZoomLabel == null || PreviewCanvas == null) return;
        var percent = (int)Math.Round(PreviewCanvas.CurrentScale * 100);
        var text = $"{percent}%";
        if (!string.Equals(ZoomLabel.Text, text, StringComparison.Ordinal))
            ZoomLabel.Text = text;
    }

    private void OnPreviewPointerPressedTunnel(object? sender, PointerPressedEventArgs e)
    {
        // Clicking anywhere in the preview commits the currently open inline editor first;
        // if another text element was clicked, the control will open a new editor afterwards.
        if (_editingTarget != null) CommitInlineEdit();
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        CancelInlineEdit();
        if (_viewModel != null)
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        _viewModel = DataContext as ResumeViewModel;
        if (_viewModel != null)
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        SyncPreview();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ResumeViewModel.PreviewVersion) or nameof(ResumeViewModel.CurrentDocument))
        {
            CancelInlineEdit();
            SyncPreview();
        }
    }

    private void SyncPreview()
    {
        UpdatePreviewViewport();
        PreviewCanvas?.SetResume(_viewModel?.CurrentDocument);
    }

    private void UpdatePreviewViewport()
    {
        if (PreviewCanvas == null || PreviewScroll == null) return;
        var bounds = PreviewScroll.Bounds;
        var width = bounds.Width - PreviewScroll.Padding.Left - PreviewScroll.Padding.Right - 4;
        var height = bounds.Height - PreviewScroll.Padding.Top - PreviewScroll.Padding.Bottom - 4;
        if (width > 80 && double.IsFinite(width))
        {
            PreviewCanvas.SetViewport(width, height > 40 && double.IsFinite(height) ? height : double.PositiveInfinity);
            UpdateZoomLabel();
        }
    }

    // ---------------------------------------------------------------------
    // Direct manipulation events from the preview control
    // ---------------------------------------------------------------------

    private void OnTextEditRequested(PreviewTextTarget target, Rect rect)
    {
        if (PreviewCanvas == null || PreviewOverlay == null) return;
        if (_editingTarget != null) CommitInlineEdit();

        _editingTarget = target;
        InlineEditBox.AcceptsReturn = target.Multiline;
        InlineEditBox.TextWrapping = TextWrapping.Wrap;
        InlineEditBox.Text = target.Text ?? string.Empty;

        var overlayWidth = PreviewOverlay.Bounds.Width > 0 ? PreviewOverlay.Bounds.Width : Math.Max(160, rect.Right + 12);
        var overlayHeight = PreviewOverlay.Bounds.Height > 0 ? PreviewOverlay.Bounds.Height : Math.Max(160, rect.Bottom + 12);
        var origin = PreviewCanvas.TranslatePoint(new Point(rect.X, rect.Y), PreviewOverlay);
        var x = origin?.X ?? rect.X;
        var y = origin?.Y ?? rect.Y;
        var width = Math.Clamp(rect.Width + 10, 150, Math.Max(160, overlayWidth - 16));
        var height = Math.Max(target.Multiline ? 92 : 34, rect.Height + (target.Multiline ? 14 : 8));
        InlineEditorHost.Width = width;
        InlineEditorHost.MinHeight = height;
        InlineEditorHost.MaxHeight = Math.Max(height, Math.Min(300, overlayHeight - 12));
        x = Math.Clamp(x, 4, Math.Max(4, overlayWidth - width - 4));
        y = Math.Clamp(y, 4, Math.Max(4, overlayHeight - Math.Min(height, overlayHeight - 8) - 4));
        Canvas.SetLeft(InlineEditorHost, x);
        Canvas.SetTop(InlineEditorHost, y);
        InlineEditorHost.IsVisible = true;
        InlineEditBox.Focus();
        InlineEditBox.SelectAll();
    }

    private void OnInlineEditorKeyDown(object? sender, KeyEventArgs e)
    {
        if (_editingTarget == null) return;
        if (e.Key == Key.Escape)
        {
            CancelInlineEdit();
            e.Handled = true;
            return;
        }
        if (e.Key == Key.Enter)
        {
            var ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control) || e.KeyModifiers.HasFlag(KeyModifiers.Meta);
            if (!InlineEditBox.AcceptsReturn || ctrl)
            {
                CommitInlineEdit();
                e.Handled = true;
            }
        }
    }

    private void OnInlineEditorLostFocus(object? sender, RoutedEventArgs e)
    {
        if (_isClosingEditor || _editingTarget == null) return;
        // When switching directly from one text element to another the same TextBox is reused
        // and regains focus; ignore the transient lost-focus notification in that case.
        if (InlineEditBox.IsFocused) return;
        CommitInlineEdit();
    }

    private void CommitInlineEdit()
    {
        if (_editingTarget == null) return;
        var target = _editingTarget;
        var text = InlineEditBox.Text ?? string.Empty;
        _editingTarget = null;
        HideInlineEditor();
        if (!string.Equals(text, target.Text, StringComparison.Ordinal))
            _viewModel?.ApplyPreviewTextEdit(target, text);
    }

    private void CancelInlineEdit()
    {
        _editingTarget = null;
        HideInlineEditor();
    }

    private void HideInlineEditor()
    {
        _isClosingEditor = true;
        try
        {
            if (InlineEditorHost != null) InlineEditorHost.IsVisible = false;
        }
        finally
        {
            _isClosingEditor = false;
        }
    }

    private void OnSectionReorderRequested(string sectionId, string? beforeSectionId)
    {
        CancelInlineEdit();
        _viewModel?.ReorderSection(sectionId, beforeSectionId);
    }

    private void OnEntryReorderRequested(string sectionId, string itemId, string? beforeItemId)
    {
        CancelInlineEdit();
        _viewModel?.ReorderEntry(sectionId, itemId, beforeItemId);
    }

    private void OnPhotoResizeRequested(double width, double height)
    {
        CancelInlineEdit();
        _viewModel?.ResizePhoto(width, height);
    }

    private void OnPhotoMoveRequested(double offsetX, double offsetY)
    {
        CancelInlineEdit();
        _viewModel?.MovePhoto(offsetX, offsetY);
    }
}
