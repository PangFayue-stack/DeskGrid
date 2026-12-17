using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using DeskGrid.App.Helpers;
using DeskGrid.Core.Models;
using DeskGrid.Core.Services;
using DeskGrid.Win32.Services;
using Microsoft.Win32;

namespace DeskGrid.App.Views;

/// <summary>
/// Lightweight Start panel opened from the Dock's Start button:
/// its own app grid (add / remove / drag to reorder) with search, a Run button that opens the
/// Windows Run dialog, and lock/sleep/restart/shutdown actions in the footer.
/// Uses DWM Acrylic (same chrome as ControlCenterWindow), closes on focus loss or Esc,
/// and releases its HWND once hidden so it holds no surface while idle.
/// </summary>
public partial class StartPanelWindow : Window
{
    private sealed class ThemeBrushSet
    {
        public required Brush Surface { get; init; }
        public required Brush Border { get; init; }
        public required Brush Card { get; init; }
        public required Brush CardHover { get; init; }
        public required Brush CardBorder { get; init; }
        public required Brush Input { get; init; }
        public required Brush TextPrimary { get; init; }
        public required Brush TextSecondary { get; init; }
        public required Brush Accent { get; init; }
        public required Brush Danger { get; init; }
        public required Brush Ghost { get; init; }
        public required Brush DropTarget { get; init; }
    }

    private static readonly ThemeBrushSet DarkBrushSet = new()
    {
        Surface = CreateFrozenBrush(Color.FromArgb(0x1A, 0x14, 0x18, 0x22)),
        Border = CreateFrozenBrush(Color.FromArgb(0x33, 0xFF, 0xFF, 0xFF)),
        Card = CreateFrozenBrush(Color.FromArgb(0x18, 0xFF, 0xFF, 0xFF)),
        CardHover = CreateFrozenBrush(Color.FromArgb(0x26, 0xFF, 0xFF, 0xFF)),
        CardBorder = CreateFrozenBrush(Color.FromArgb(0x24, 0xFF, 0xFF, 0xFF)),
        Input = CreateFrozenBrush(Color.FromArgb(0x1F, 0xFF, 0xFF, 0xFF)),
        TextPrimary = CreateFrozenBrush(Color.FromRgb(0xFA, 0xFC, 0xFF)),
        TextSecondary = CreateFrozenBrush(Color.FromArgb(0xB8, 0xE6, 0xEC, 0xF5)),
        Accent = CreateFrozenBrush(Color.FromRgb(0x0A, 0x84, 0xFF)),
        Danger = CreateFrozenBrush(Color.FromRgb(0xFF, 0x8A, 0x8A)),
        Ghost = CreateFrozenBrush(Color.FromArgb(0xF0, 0x1B, 0x1F, 0x27)),
        DropTarget = CreateFrozenBrush(Color.FromArgb(0x33, 0x0A, 0x84, 0xFF))
    };

    private static readonly ThemeBrushSet LightBrushSet = new()
    {
        Surface = CreateFrozenBrush(Color.FromArgb(0x30, 0xFF, 0xFF, 0xFF)),
        Border = CreateFrozenBrush(Color.FromArgb(0x33, 0xFF, 0xFF, 0xFF)),
        Card = CreateFrozenBrush(Color.FromArgb(0x52, 0xFF, 0xFF, 0xFF)),
        CardHover = CreateFrozenBrush(Color.FromArgb(0x78, 0xFF, 0xFF, 0xFF)),
        CardBorder = CreateFrozenBrush(Color.FromArgb(0x24, 0x0F, 0x17, 0x2A)),
        Input = CreateFrozenBrush(Color.FromArgb(0x66, 0xFF, 0xFF, 0xFF)),
        TextPrimary = CreateFrozenBrush(Color.FromRgb(0x11, 0x18, 0x27)),
        TextSecondary = CreateFrozenBrush(Color.FromRgb(0x4B, 0x55, 0x63)),
        Accent = CreateFrozenBrush(Color.FromRgb(0x0A, 0x84, 0xFF)),
        Danger = CreateFrozenBrush(Color.FromRgb(0xC4, 0x2B, 0x1C)),
        Ghost = CreateFrozenBrush(Color.FromArgb(0xF5, 0xFF, 0xFF, 0xFF)),
        DropTarget = CreateFrozenBrush(Color.FromArgb(0x29, 0x0A, 0x84, 0xFF))
    };

    private sealed class TileEntry
    {
        public required StartMenuItem Item { get; init; }
        public required Button Tile { get; init; }
        public required Image Icon { get; init; }
        public bool IconLoaded { get; set; }
    }

    private sealed class PickerEntry
    {
        public required InstalledAppEntry App { get; init; }
        public required Button Tile { get; init; }
        public required Image Icon { get; init; }
        public required FrameworkElement CheckBadge { get; init; }
        public required string ComparisonKey { get; init; }
    }

    /// <summary>Floating copy of the dragged tile that tracks the pointer 1:1 (no easing while tracking).</summary>
    private sealed class DragGhostAdorner : Adorner
    {
        private readonly FrameworkElement _ghost;
        private Point _offset;

        public DragGhostAdorner(UIElement adornedElement, FrameworkElement ghost)
            : base(adornedElement)
        {
            _ghost = ghost;
            IsHitTestVisible = false;
            AddVisualChild(_ghost);
        }

        public void SetOffset(Point offset)
        {
            _offset = offset;
            InvalidateArrange();
        }

        protected override int VisualChildrenCount => 1;
        protected override Visual GetVisualChild(int index) => _ghost;
        protected override Size MeasureOverride(Size constraint)
        {
            _ghost.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            return new Size(0, 0);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            _ghost.Arrange(new Rect(_offset, _ghost.DesiredSize));
            return finalSize;
        }
    }

    /// <summary>Accent highlight placed over the tile the dragged app would drop onto.</summary>
    private sealed class DropTargetAdorner : Adorner
    {
        private readonly Border _box;
        private Rect _rect;

        public DropTargetAdorner(UIElement adornedElement, Brush fill, Brush border)
            : base(adornedElement)
        {
            _box = new Border
            {
                Background = fill,
                BorderBrush = border,
                BorderThickness = new Thickness(1.5),
                CornerRadius = new CornerRadius(9),
                IsHitTestVisible = false,
                Opacity = 0
            };
            IsHitTestVisible = false;
            AddVisualChild(_box);
        }

        public void SetRect(Rect rect)
        {
            _rect = rect;
            _box.Opacity = 1;
            InvalidateArrange();
        }

        public void Clear()
        {
            _box.Opacity = 0;
        }

        protected override int VisualChildrenCount => 1;
        protected override Visual GetVisualChild(int index) => _box;
        protected override Size MeasureOverride(Size constraint)
        {
            _box.Measure(_rect.Size);
            return new Size(0, 0);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            _box.Arrange(_rect);
            return finalSize;
        }
    }

    private readonly AppConfig _config;
    private readonly StartMenuManager _startMenuManager;
    private readonly ShellIconService _shellService;
    private readonly Action<nint> _registerExcludedHwnd;
    private readonly Action<nint> _unregisterExcludedHwnd;
    private readonly Action<DateTime>? _onDeactivatedUtc;
    private readonly Action? _onDismissed;
    private readonly List<TileEntry> _rootEntries = [];
    private readonly List<PickerEntry> _pickerEntries = [];
    private IReadOnlyList<InstalledAppEntry> _installedApps = [];

    private CancellationTokenSource? _iconCts;
    private CancellationTokenSource? _pickerIconCts;
    private FrameworkElement? _anchorButton;
    private DisplayMonitorInfo? _anchorMonitor;
    private DockEdge _anchorDockEdge = DockEdge.Bottom;
    private nint _registeredHwnd;
    private bool _isClosingPermanently;
    private bool _releaseScheduled;
    private bool? _lastAppliedDarkTheme;
    private bool _contextMenuOpen;
    private bool _isModalOpen;
    private bool _isPickerOpen;
    private int _pickerGeneration;

    // Drag-to-reorder state (root view only)
    private TileEntry? _dragCandidate;
    private TileEntry? _dragEntry;
    private Point _dragStartPoint;
    private bool _isDragging;
    private bool _endingDrag;
    private int _dragIndex = -1;
    private int _dragTargetIndex = -1;
    private DragGhostAdorner? _ghostAdorner;
    private DropTargetAdorner? _dropAdorner;
    private AdornerLayer? _dragAdornerLayer;
    private long _lastDragEndedAt;

    public bool IsPermanentlyClosed => _isClosingPermanently;

    public StartPanelWindow(
        AppConfig config,
        StartMenuManager startMenuManager,
        ShellIconService shellService,
        Action<nint> registerExcludedHwnd,
        Action<nint> unregisterExcludedHwnd,
        Action<DateTime>? onDeactivatedUtc = null,
        Action? onDismissed = null)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _startMenuManager = startMenuManager ?? throw new ArgumentNullException(nameof(startMenuManager));
        _shellService = shellService ?? throw new ArgumentNullException(nameof(shellService));
        _registerExcludedHwnd = registerExcludedHwnd;
        _unregisterExcludedHwnd = unregisterExcludedHwnd;
        _onDeactivatedUtc = onDeactivatedUtc;
        _onDismissed = onDismissed;

        InitializeComponent();
        ApplyThemeResources();

        SourceInitialized += OnSourceInitialized;
        Deactivated += OnWindowDeactivated;
        SizeChanged += OnWindowSizeChanged;
        Closed += OnWindowClosed;
    }

    public bool IsOpenOnDock(Window dockWindow) =>
        IsVisible &&
        _anchorButton is not null &&
        ReferenceEquals(Window.GetWindow(_anchorButton), dockWindow);

    public void OpenAnchored(FrameworkElement anchorButton, DisplayMonitorInfo monitor, DockEdge dockEdge)
    {
        if (_isClosingPermanently)
            return;

        _anchorButton = anchorButton;
        _anchorMonitor = monitor;
        _anchorDockEdge = dockEdge;

        ApplyThemeResources();
        ShowRootView(reload: true);

        if (!IsVisible)
        {
            Opacity = 0.0;
            Show();
        }

        ApplyDwmAcrylicChrome();
        UpdateLayout();
        PositionNearDock();
        Opacity = 1.0;

        Activate();
        SearchBox.Focus();
        Keyboard.Focus(SearchBox);
    }

    public void HidePanel()
    {
        if (_contextMenuOpen || _isModalOpen)
            return;

        if (_isDragging)
            CancelDrag();

        var wasVisible = IsVisible;
        if (wasVisible)
            Hide();
        _anchorButton = null;
        _anchorMonitor = null;
        if (wasVisible)
            _onDismissed?.Invoke();
        ScheduleSurfaceRelease();
    }

    public void SyncLiveState()
    {
        if (_isClosingPermanently)
            return;

        ApplyThemeResources();
        if (!IsVisible)
            return;

        ApplyDwmAcrylicChrome();
        if (!_isPickerOpen)
            ReloadStartItems();
    }

    public void ClosePermanently()
    {
        if (_isClosingPermanently)
            return;
        _isClosingPermanently = true;

        CancelDrag();
        CancelRootIconLoads();
        CancelPickerIconLoads();
        try { Close(); } catch { }
    }

    private void ScheduleSurfaceRelease()
    {
        if (_isClosingPermanently || _releaseScheduled)
            return;

        _releaseScheduled = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
        {
            _releaseScheduled = false;
            if (!_isClosingPermanently && !IsVisible)
                ClosePermanently();
        });
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        ApplyDwmAcrylicChrome();

        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd != 0 && _registeredHwnd == 0)
        {
            _registeredHwnd = hwnd;
            _registerExcludedHwnd(hwnd);
        }
    }

    private void ApplyDwmAcrylicChrome()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == 0)
            return;

        if (HwndSource.FromHwnd(hwnd) is { CompositionTarget: not null } source)
            source.CompositionTarget.BackgroundColor = Colors.Transparent;

        DwmBackdropService.ApplyAcrylicPopupChrome(hwnd, ThemePalette.IsDarkMode(_config.Appearance.Theme));
    }

    private void ApplyThemeResources()
    {
        var dark = ThemePalette.IsDarkMode(_config.Appearance.Theme);
        if (_lastAppliedDarkTheme == dark)
            return;

        _lastAppliedDarkTheme = dark;
        var palette = dark ? DarkBrushSet : LightBrushSet;

        Resources["SpSurfaceBrush"] = palette.Surface;
        Resources["SpBorderBrush"] = palette.Border;
        Resources["SpCardBrush"] = palette.Card;
        Resources["SpCardHoverBrush"] = palette.CardHover;
        Resources["SpCardBorderBrush"] = palette.CardBorder;
        Resources["SpInputBrush"] = palette.Input;
        Resources["SpTextPrimaryBrush"] = palette.TextPrimary;
        Resources["SpTextSecondaryBrush"] = palette.TextSecondary;
        Resources["SpAccentBrush"] = palette.Accent;
        Resources["SpDangerBrush"] = palette.Danger;
        Resources["SpGhostBrush"] = palette.Ghost;
        Resources["SpDropTargetBrush"] = palette.DropTarget;
    }

    // ===================================================================== Root view

    private void ShowRootView(bool reload)
    {
        _isPickerOpen = false;
        CancelPickerIconLoads();
        _pickerGeneration++;
        PickerView.Visibility = Visibility.Collapsed;
        RootView.Visibility = Visibility.Visible;

        if (SearchBox.Text.Length > 0)
        {
            SearchBox.Text = string.Empty; // triggers ApplyFilter
        }

        if (reload)
            ReloadStartItems();
        else
            ApplyFilter();
    }

    private void ReloadStartItems()
    {
        if (_isDragging)
            CancelDrag();

        CancelRootIconLoads();
        var cts = new CancellationTokenSource();
        _iconCts = cts;

        PinnedPanel.Children.Clear();
        _rootEntries.Clear();

        var pixelSize = Math.Max(64, ShellIconService.ComputePhysicalIconPixels(36, _anchorMonitor?.SafeDpiScaleX ?? 1.0));
        foreach (var item in _startMenuManager.Items)
        {
            var (tile, iconImage, fallbackText, nameText) = BuildAppTile(item.DisplayName, isPicker: false);
            var entry = new TileEntry { Item = item, Tile = tile, Icon = iconImage };
            tile.Tag = entry;

            tile.Click += OnRootTileClick;
            tile.PreviewMouseLeftButtonDown += OnRootTileMouseDown;
            tile.PreviewMouseMove += OnRootTileMouseMove;
            tile.PreviewMouseLeftButtonUp += OnRootTileMouseUp;
            tile.LostMouseCapture += OnRootTileLostCapture;

            var menu = ThemePalette.CreateThemedContextMenu();
            menu.Opened += (_, _) => _contextMenuOpen = true;
            menu.Closed += (_, _) =>
            {
                _contextMenuOpen = false;
                if (!_isClosingPermanently && IsVisible && !IsActive)
                    PressDeactivation();
            };
            var removeItem = new MenuItem { Header = "从开始菜单移除" };
            removeItem.Click += (_, _) =>
            {
                _startMenuManager.RemoveItem(item.Id);
                ReloadStartItems();
            };
            menu.Items.Add(removeItem);
            tile.ContextMenu = menu;

            PinnedPanel.Children.Add(tile);
            _rootEntries.Add(entry);

            _ = LoadTileIconAsync(item.TargetPath, iconImage, fallbackText, pixelSize, cts.Token);
        }

        ApplyFilter();
    }

    private (Button Tile, Image Icon, TextBlock Fallback, TextBlock Name) BuildAppTile(string displayName, bool isPicker)
    {
        var iconImage = new Image
        {
            Width = isPicker ? 30 : 34,
            Height = isPicker ? 30 : 34,
            Stretch = Stretch.Uniform,
            Visibility = Visibility.Collapsed
        };
        RenderOptions.SetBitmapScalingMode(iconImage, BitmapScalingMode.HighQuality);

        var fallbackText = new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(displayName) ? "?" : displayName.Trim()[..1].ToUpperInvariant(),
            FontSize = isPicker ? 15 : 17,
            FontWeight = FontWeights.SemiBold,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        fallbackText.SetResourceReference(TextBlock.ForegroundProperty, "SpTextPrimaryBrush");

        var iconGrid = new Grid { Width = isPicker ? 34 : 38, Height = isPicker ? 34 : 38 };
        iconGrid.Children.Add(iconImage);
        iconGrid.Children.Add(fallbackText);

        var nameText = new TextBlock
        {
            Text = displayName,
            FontSize = 10.5,
            TextAlignment = TextAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            TextWrapping = TextWrapping.NoWrap,
            Margin = new Thickness(0, 4, 0, 0)
        };
        nameText.SetResourceReference(TextBlock.ForegroundProperty, "SpTextPrimaryBrush");

        var content = new StackPanel
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        content.Children.Add(iconGrid);
        content.Children.Add(nameText);

        var tile = new Button
        {
            Style = (Style)FindResource("SpTileButtonStyle"),
            Content = content,
            ToolTip = displayName
        };

        return (tile, iconImage, fallbackText, nameText);
    }

    private async Task LoadTileIconAsync(
        string targetPath,
        Image target,
        TextBlock fallback,
        int pixelSize,
        CancellationToken ct,
        Action? onLoaded = null)
    {
        BitmapSource? bitmap = null;
        try
        {
            if (!string.IsNullOrWhiteSpace(targetPath))
                bitmap = await _shellService.GetIconForPathAsync(targetPath, pixelSize, ct).ConfigureAwait(false);
        }
        catch
        {
            // Unreadable shell item: keep the letter fallback
        }

        if (bitmap is null || ct.IsCancellationRequested || _isClosingPermanently)
            return;

        _ = Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
        {
            if (ct.IsCancellationRequested || _isClosingPermanently)
                return;
            target.Source = bitmap;
            target.Visibility = Visibility.Visible;
            fallback.Visibility = Visibility.Collapsed;
            onLoaded?.Invoke();
        });
    }

    private void CancelRootIconLoads()
    {
        var cts = _iconCts;
        _iconCts = null;
        if (cts is not null)
        {
            try { cts.Cancel(); } catch { }
            try { cts.Dispose(); } catch { }
        }
    }

    private void CancelPickerIconLoads()
    {
        var cts = _pickerIconCts;
        _pickerIconCts = null;
        if (cts is not null)
        {
            try { cts.Cancel(); } catch { }
            try { cts.Dispose(); } catch { }
        }
    }

    private void OnRootTileClick(object sender, RoutedEventArgs e)
    {
        if (Environment.TickCount64 - _lastDragEndedAt < 250)
            return;

        if (sender is Button { Tag: TileEntry entry })
        {
            HidePanel();
            try
            {
                _shellService.OpenPath(entry.Item.TargetPath, entry.Item.Arguments);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"无法启动 \"{entry.Item.DisplayName}\"：{ex.Message}", "DeskGrid", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
    }

    private void ApplyFilter()
    {
        if (_isPickerOpen)
        {
            ApplyPickerFilter();
            return;
        }

        var query = SearchBox.Text.Trim();
        SearchPlaceholder.Text = "搜索应用...";
        SearchPlaceholder.Visibility = query.Length == 0 ? Visibility.Visible : Visibility.Collapsed;

        var visibleCount = 0;
        foreach (var entry in _rootEntries)
        {
            var match = query.Length == 0 ||
                        entry.Item.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                        entry.Item.TargetPath.Contains(query, StringComparison.OrdinalIgnoreCase);
            entry.Tile.Visibility = match ? Visibility.Visible : Visibility.Collapsed;
            if (match)
                visibleCount++;
        }

        PinnedCountText.Text = _rootEntries.Count > 0
            ? (query.Length == 0 ? $"{_rootEntries.Count} 个" : $"{visibleCount} / {_rootEntries.Count} 个")
            : string.Empty;

        if (_rootEntries.Count == 0)
        {
            EmptyHint.Text = "还没有应用。点击右上角「添加」选择已安装的应用或浏览文件，也可以用鼠标拖动图标调整顺序。";
            EmptyHint.Visibility = Visibility.Visible;
        }
        else if (visibleCount == 0)
        {
            EmptyHint.Text = "没有匹配的应用。";
            EmptyHint.Visibility = Visibility.Visible;
        }
        else
        {
            EmptyHint.Visibility = Visibility.Collapsed;
        }
    }

    // ===================================================================== Drag to reorder

    private void OnRootTileMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (_isPickerOpen || _isDragging)
            return;

        // Reordering is disabled while a search filter is active (indices would be ambiguous)
        if (SearchBox.Text.Trim().Length > 0)
            return;

        if (e.LeftButton != MouseButtonState.Pressed)
            return;

        if (sender is Button { Tag: TileEntry entry })
        {
            _dragCandidate = entry;
            _dragStartPoint = e.GetPosition(PinnedPanel);
        }
    }

    private void OnRootTileMouseMove(object sender, MouseEventArgs e)
    {
        if (_dragCandidate is null)
            return;

        if (e.LeftButton != MouseButtonState.Pressed)
        {
            _dragCandidate = null;
            return;
        }

        var position = e.GetPosition(PinnedPanel);
        if (!_isDragging)
        {
            var dx = Math.Abs(position.X - _dragStartPoint.X);
            var dy = Math.Abs(position.Y - _dragStartPoint.Y);
            if (dx < 6 && dy < 6)
                return;

            BeginDrag(_dragCandidate, position);
        }

        UpdateDrag(position);
        e.Handled = true;
    }

    private void OnRootTileMouseUp(object sender, MouseButtonEventArgs e)
    {
        _dragCandidate = null;
        if (!_isDragging)
            return;

        e.Handled = true;
        EndDrag(commit: true);
    }

    private void OnRootTileLostCapture(object sender, MouseEventArgs e)
    {
        if (_isDragging && !_endingDrag)
            CancelDrag();
        _dragCandidate = null;
    }

    private void BeginDrag(TileEntry entry, Point pointer)
    {
        var index = _rootEntries.IndexOf(entry);
        if (index < 0)
            return;

        _dragEntry = entry;
        _dragIndex = index;
        _dragTargetIndex = index;
        _isDragging = true;
        entry.Tile.Opacity = 0.3;

        _dragAdornerLayer = AdornerLayer.GetAdornerLayer(PinnedPanel);
        if (_dragAdornerLayer is not null)
        {
            _ghostAdorner = new DragGhostAdorner(PinnedPanel, BuildGhost(entry));
            _dragAdornerLayer.Add(_ghostAdorner);

            var fill = (Brush)FindResource("SpDropTargetBrush");
            var accent = (Brush)FindResource("SpAccentBrush");
            _dropAdorner = new DropTargetAdorner(PinnedPanel, fill, accent);
            _dragAdornerLayer.Add(_dropAdorner);
        }

        entry.Tile.CaptureMouse();
        UpdateDrag(pointer);
    }

    private FrameworkElement BuildGhost(TileEntry entry)
    {
        var stack = new StackPanel
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };

        var iconGrid = new Grid { Width = 38, Height = 38, HorizontalAlignment = HorizontalAlignment.Center };
        if (entry.Icon.Source is ImageSource source)
        {
            iconGrid.Children.Add(new Image
            {
                Source = source,
                Width = 34,
                Height = 34,
                Stretch = Stretch.Uniform
            });
        }
        else
        {
            var letter = new TextBlock
            {
                Text = string.IsNullOrWhiteSpace(entry.Item.DisplayName) ? "?" : entry.Item.DisplayName.Trim()[..1].ToUpperInvariant(),
                FontSize = 16,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = (Brush)FindResource("SpTextPrimaryBrush")
            };
            iconGrid.Children.Add(letter);
        }

        var name = new TextBlock
        {
            Text = entry.Item.DisplayName,
            FontSize = 10.5,
            TextAlignment = TextAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(0, 4, 0, 0),
            Foreground = (Brush)FindResource("SpTextPrimaryBrush")
        };
        stack.Children.Add(iconGrid);
        stack.Children.Add(name);

        var ghost = new Border
        {
            Width = 74,
            Height = 80,
            Padding = new Thickness(4, 6, 4, 4),
            CornerRadius = new CornerRadius(9),
            Background = (Brush)FindResource("SpGhostBrush"),
            BorderBrush = (Brush)FindResource("SpAccentBrush"),
            BorderThickness = new Thickness(1),
            Child = stack,
            RenderTransformOrigin = new Point(0.5, 0.5),
            RenderTransform = new ScaleTransform(1.08, 1.08)
        };
        return ghost;
    }

    private void UpdateDrag(Point pointer)
    {
        if (!_isDragging || _dragEntry is null)
            return;

        _ghostAdorner?.SetOffset(new Point(pointer.X - 37, pointer.Y - 40));

        var targetIndex = HitTestTargetIndex(pointer);
        if (targetIndex != _dragTargetIndex)
        {
            _dragTargetIndex = targetIndex;
            UpdateDropAdorner(targetIndex);
        }
    }

    private int HitTestTargetIndex(Point pointer)
    {
        var found = -1;
        for (var i = 0; i < _rootEntries.Count; i++)
        {
            var tile = _rootEntries[i].Tile;
            if (tile.Visibility != Visibility.Visible || tile.ActualWidth <= 0)
                continue;

            var origin = tile.TranslatePoint(new Point(0, 0), PinnedPanel);
            var rect = new Rect(origin, new Size(tile.ActualWidth, tile.ActualHeight));
            if (rect.Contains(pointer))
            {
                found = i;
                break;
            }
        }

        // Outside every tile: snap to the nearest tile centre so dropping past the last row still works
        if (found < 0)
        {
            var best = double.MaxValue;
            for (var i = 0; i < _rootEntries.Count; i++)
            {
                var tile = _rootEntries[i].Tile;
                if (tile.Visibility != Visibility.Visible || tile.ActualWidth <= 0)
                    continue;

                var origin = tile.TranslatePoint(new Point(tile.ActualWidth / 2, tile.ActualHeight / 2), PinnedPanel);
                var dx = origin.X - pointer.X;
                var dy = origin.Y - pointer.Y;
                var dist = dx * dx + dy * dy;
                if (dist < best && dist < 140 * 140)
                {
                    best = dist;
                    found = i;
                }
            }
        }

        return found;
    }

    private void UpdateDropAdorner(int targetIndex)
    {
        if (_dropAdorner is null)
            return;

        if (targetIndex < 0 || targetIndex == _dragIndex || targetIndex >= _rootEntries.Count)
        {
            _dropAdorner.Clear();
            return;
        }

        var tile = _rootEntries[targetIndex].Tile;
        if (tile.ActualWidth <= 0)
        {
            _dropAdorner.Clear();
            return;
        }

        var origin = tile.TranslatePoint(new Point(0, 0), PinnedPanel);
        _dropAdorner.SetRect(new Rect(origin, new Size(tile.ActualWidth, tile.ActualHeight)));
    }

    private void EndDrag(bool commit)
    {
        if (!_isDragging)
            return;

        _endingDrag = true;
        var oldIndex = _dragIndex;
        var targetIndex = _dragTargetIndex;
        CleanupDrag();

        if (commit && targetIndex >= 0 && targetIndex != oldIndex)
        {
            _lastDragEndedAt = Environment.TickCount64;
            if (_startMenuManager.MoveItem(oldIndex, targetIndex))
            {
                ReloadStartItems();
                return;
            }
        }

        _lastDragEndedAt = Environment.TickCount64;
    }

    private void CancelDrag()
    {
        if (!_isDragging)
            return;
        _endingDrag = true;
        CleanupDrag();
    }

    private void CleanupDrag()
    {
        try
        {
            if (_dragEntry is not null)
            {
                _dragEntry.Tile.Opacity = 1.0;
                if (_dragEntry.Tile.IsMouseCaptured)
                    _dragEntry.Tile.ReleaseMouseCapture();
            }

            if (_ghostAdorner is not null && _dragAdornerLayer is not null)
                _dragAdornerLayer.Remove(_ghostAdorner);
            if (_dropAdorner is not null && _dragAdornerLayer is not null)
                _dragAdornerLayer.Remove(_dropAdorner);
        }
        catch
        {
            // Visual cleanup is best-effort
        }

        _ghostAdorner = null;
        _dropAdorner = null;
        _dragAdornerLayer = null;
        _dragEntry = null;
        _dragCandidate = null;
        _dragIndex = -1;
        _dragTargetIndex = -1;
        _isDragging = false;
        _endingDrag = false;
    }

    // ===================================================================== Add-app view (picker)

    private void OnAddAppClick(object sender, RoutedEventArgs e)
    {
        if (_isDragging)
            CancelDrag();

        _isPickerOpen = true;
        RootView.Visibility = Visibility.Collapsed;
        PickerView.Visibility = Visibility.Visible;

        if (SearchBox.Text.Length > 0)
            SearchBox.Text = string.Empty;
        SearchPlaceholder.Text = "搜索已安装应用...";
        SearchPlaceholder.Visibility = Visibility.Visible;

        PickerPanel.Children.Clear();
        _pickerEntries.Clear();
        _installedApps = [];
        PickerCountText.Text = string.Empty;
        PickerEmptyHint.Text = "正在读取已安装的应用...";
        PickerEmptyHint.Visibility = Visibility.Visible;

        var generation = ++_pickerGeneration;
        _ = LoadInstalledAppsAsync(generation);
        SearchBox.Focus();
    }

    private async Task LoadInstalledAppsAsync(int generation)
    {
        IReadOnlyList<InstalledAppEntry> apps;
        try
        {
            apps = await Task.Run(InstalledAppCatalog.Enumerate).ConfigureAwait(false);
        }
        catch
        {
            apps = [];
        }

        if (generation != _pickerGeneration || _isClosingPermanently)
            return;

        _ = Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
        {
            if (generation != _pickerGeneration || _isClosingPermanently || !_isPickerOpen)
                return;
            PopulatePicker(apps);
        });
    }

    private void PopulatePicker(IReadOnlyList<InstalledAppEntry> apps)
    {
        CancelPickerIconLoads();
        var cts = new CancellationTokenSource();
        _pickerIconCts = cts;

        _installedApps = apps;
        _pickerEntries.Clear();
        PickerPanel.Children.Clear();

        var pixelSize = Math.Max(64, ShellIconService.ComputePhysicalIconPixels(30, _anchorMonitor?.SafeDpiScaleX ?? 1.0));

        foreach (var app in apps)
        {
            var (tile, iconImage, fallbackText, _) = BuildAppTile(app.DisplayName, isPicker: true);
            tile.ToolTip = app.DisplayName;

            var contentPanel = (StackPanel)tile.Content;
            var iconGrid = (Grid)contentPanel.Children[0];

            var badge = new Border
            {
                Width = 18,
                Height = 18,
                CornerRadius = new CornerRadius(9),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, -4, -4, 0),
                IsHitTestVisible = false,
                Visibility = Visibility.Collapsed,
                Child = new TextBlock
                {
                    Text = "✓",
                    FontSize = 10,
                    FontWeight = FontWeights.Bold,
                    Foreground = Brushes.White,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            badge.SetResourceReference(Border.BackgroundProperty, "SpAccentBrush");
            iconGrid.Children.Add(badge);

            var key = BoxManager.NormalizeTargetPathForComparison(app.TargetPath);
            var entry = new PickerEntry
            {
                App = app,
                Tile = tile,
                Icon = iconImage,
                CheckBadge = badge,
                ComparisonKey = key
            };
            tile.Tag = entry;
            tile.Click += OnPickerTileClick;

            PickerPanel.Children.Add(tile);
            _pickerEntries.Add(entry);

            _ = LoadTileIconAsync(app.TargetPath, iconImage, fallbackText, pixelSize, cts.Token);
        }

        RefreshPickerChecks();
        ApplyPickerFilter();
    }

    private void OnPickerTileClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: PickerEntry entry })
            return;

        var existing = _startMenuManager.Items.FirstOrDefault(i =>
            string.Equals(
                BoxManager.NormalizeTargetPathForComparison(i.TargetPath),
                entry.ComparisonKey,
                StringComparison.OrdinalIgnoreCase));

        if (existing is not null)
            _startMenuManager.RemoveItem(existing.Id);
        else
            _startMenuManager.AddItem(entry.App.TargetPath, entry.App.DisplayName);

        RefreshPickerChecks();
        ApplyPickerFilter();
    }

    private void RefreshPickerChecks()
    {
        foreach (var entry in _pickerEntries)
        {
            var added = _startMenuManager.Items.Any(i =>
                string.Equals(
                    BoxManager.NormalizeTargetPathForComparison(i.TargetPath),
                    entry.ComparisonKey,
                    StringComparison.OrdinalIgnoreCase));
            entry.CheckBadge.Visibility = added ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private void ApplyPickerFilter()
    {
        var query = SearchBox.Text.Trim();
        SearchPlaceholder.Text = "搜索已安装应用...";
        SearchPlaceholder.Visibility = query.Length == 0 ? Visibility.Visible : Visibility.Collapsed;

        var visibleCount = 0;
        foreach (var entry in _pickerEntries)
        {
            var match = query.Length == 0 ||
                        entry.App.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                        entry.App.TargetPath.Contains(query, StringComparison.OrdinalIgnoreCase);
            entry.Tile.Visibility = match ? Visibility.Visible : Visibility.Collapsed;
            if (match)
                visibleCount++;
        }

        PickerCountText.Text = _pickerEntries.Count > 0 ? $"{visibleCount} / {_pickerEntries.Count} 个" : string.Empty;

        if (_pickerEntries.Count == 0)
        {
            PickerEmptyHint.Text = "没有读取到已安装的应用，可以点击下方「浏览文件...」手动选择。";
            PickerEmptyHint.Visibility = Visibility.Visible;
        }
        else if (visibleCount == 0)
        {
            PickerEmptyHint.Text = "没有匹配的应用。";
            PickerEmptyHint.Visibility = Visibility.Visible;
        }
        else
        {
            PickerEmptyHint.Visibility = Visibility.Collapsed;
        }
    }

    private void OnPickerBackClick(object sender, RoutedEventArgs e)
    {
        ShowRootView(reload: true);
        SearchBox.Focus();
    }

    private void OnBrowseClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "选择要添加到开始菜单的应用",
            Filter = "应用或快捷方式|*.exe;*.lnk;*.url;*.bat;*.cmd|所有文件|*.*",
            Multiselect = true,
            CheckFileExists = true
        };

        bool? accepted;
        _isModalOpen = true;
        try
        {
            accepted = dialog.ShowDialog(this);
        }
        catch
        {
            accepted = false;
        }
        finally
        {
            _isModalOpen = false;
        }

        if (!IsActive && IsVisible)
        {
            try { Activate(); } catch { }
        }

        if (accepted == true)
        {
            foreach (var file in dialog.FileNames)
            {
                var name = Path.GetFileNameWithoutExtension(file);
                _startMenuManager.AddItem(file, string.IsNullOrWhiteSpace(name) ? file : name);
            }

            RefreshPickerChecks();
            ApplyPickerFilter();
        }
    }

    // ===================================================================== Input & lifecycle

    private void OnSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        if (PinnedPanel is null)
            return;
        ApplyFilter();
    }

    private void OnSearchKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
            return;

        if (_isPickerOpen)
        {
            var firstPicker = _pickerEntries.FirstOrDefault(p => p.Tile.Visibility == Visibility.Visible);
            if (firstPicker is not null)
            {
                e.Handled = true;
                OnPickerTileClick(firstPicker.Tile, new RoutedEventArgs());
            }
            return;
        }

        var firstRoot = _rootEntries.FirstOrDefault(t => t.Tile.Visibility == Visibility.Visible);
        if (firstRoot is not null)
        {
            e.Handled = true;
            OnRootTileClick(firstRoot.Tile, new RoutedEventArgs());
        }
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape)
            return;

        if (_isDragging)
        {
            CancelDrag();
            e.Handled = true;
            return;
        }

        if (_isPickerOpen)
        {
            ShowRootView(reload: true);
            e.Handled = true;
            return;
        }

        if (IsVisible)
        {
            HidePanel();
            e.Handled = true;
        }
    }

    private void PressDeactivation()
    {
        _onDeactivatedUtc?.Invoke(DateTime.UtcNow);
        HidePanel();
    }

    private void OnWindowDeactivated(object? sender, EventArgs e)
    {
        if (_isClosingPermanently || _contextMenuOpen || _isModalOpen || _isDragging)
            return;

        PressDeactivation();
    }

    private void OnWindowSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (!_isClosingPermanently && IsVisible && _anchorButton is not null)
            PositionNearDock();
    }

    private void OnWindowClosed(object? sender, EventArgs e)
    {
        _isClosingPermanently = true;
        CancelDrag();
        CancelRootIconLoads();
        CancelPickerIconLoads();
        SourceInitialized -= OnSourceInitialized;
        Deactivated -= OnWindowDeactivated;
        SizeChanged -= OnWindowSizeChanged;
        Closed -= OnWindowClosed;
        _anchorButton = null;
        _anchorMonitor = null;
        if (_registeredHwnd != 0)
        {
            _unregisterExcludedHwnd(_registeredHwnd);
            _registeredHwnd = 0;
        }
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        if (!_isClosingPermanently && IsVisible)
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, PositionNearDock);
    }

    /// <summary>
    /// Centres the panel horizontally on the Dock's monitor and sits it above the bottom edge
    /// (below the top edge when the Dock is docked at the top).
    /// </summary>
    private void PositionNearDock()
    {
        if (_anchorMonitor is null)
            return;

        var source = PresentationSource.FromVisual(_anchorButton ?? (Visual)this) ?? PresentationSource.FromVisual(this);
        var transformFromDevice = source?.CompositionTarget?.TransformFromDevice ?? Matrix.Identity;

        var monitor = _anchorMonitor;
        if (monitor.Handle != 0 && DisplayMonitorService.TryGetMonitorInfoByHandle(monitor.Handle, out var refreshed))
        {
            monitor = refreshed;
            _anchorMonitor = refreshed;
        }

        var areaPx = monitor.WorkingAreaPx.Width > 0 && monitor.WorkingAreaPx.Height > 0
            ? monitor.WorkingAreaPx
            : monitor.BoundsPx;

        var topLeft = transformFromDevice.Transform(new Point(areaPx.Left, areaPx.Top));
        var bottomRight = transformFromDevice.Transform(new Point(areaPx.Right, areaPx.Bottom));

        var areaLeft = Math.Min(topLeft.X, bottomRight.X);
        var areaTop = Math.Min(topLeft.Y, bottomRight.Y);
        var areaRight = Math.Max(topLeft.X, bottomRight.X);
        var areaBottom = Math.Max(topLeft.Y, bottomRight.Y);

        var panelWidth = ActualWidth > 0 ? ActualWidth : Width;
        var panelHeight = ActualHeight > 0 ? ActualHeight : Height;
        if (!double.IsFinite(panelWidth) || panelWidth <= 0)
            panelWidth = 600;
        if (!double.IsFinite(panelHeight) || panelHeight <= 0)
            panelHeight = 500;

        const double edgeMargin = 8.0;
        const double dockClearance = 72.0;

        var left = areaLeft + (areaRight - areaLeft - panelWidth) / 2.0;
        left = Math.Clamp(left, areaLeft + edgeMargin, Math.Max(areaLeft + edgeMargin, areaRight - panelWidth - edgeMargin));

        var top = _anchorDockEdge == DockEdge.Top
            ? areaTop + dockClearance
            : areaBottom - panelHeight - dockClearance;
        top = Math.Clamp(top, areaTop + edgeMargin, Math.Max(areaTop + edgeMargin, areaBottom - panelHeight - edgeMargin));

        Left = left;
        Top = top;
    }

    // ===================================================================== Footer actions

    private void OnRunClick(object sender, RoutedEventArgs e)
    {
        HidePanel();
        SystemShellActionService.OpenRunDialog();
    }

    private void OnLockClick(object sender, RoutedEventArgs e)
    {
        HidePanel();
        SystemPowerService.LockScreen();
    }

    private void OnSleepClick(object sender, RoutedEventArgs e)
    {
        HidePanel();
        SystemPowerService.Sleep();
    }

    private void OnRestartClick(object sender, RoutedEventArgs e)
    {
        HidePanel();
        ConfirmPowerAction(
            "确定要立即重启计算机吗？请先保存所有未保存的工作。",
            "DeskGrid - 重启确认",
            "执行重启失败",
            SystemPowerService.Restart);
    }

    private void OnShutdownClick(object sender, RoutedEventArgs e)
    {
        HidePanel();
        ConfirmPowerAction(
            "确定要立即关闭计算机吗？请先保存所有未保存的工作。",
            "DeskGrid - 关机确认",
            "执行关机失败",
            SystemPowerService.Shutdown);
    }

    private static void ConfirmPowerAction(string question, string caption, string failurePrefix, Action action)
    {
        var confirm = MessageBox.Show(question, caption, MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (confirm != MessageBoxResult.Yes)
            return;

        try
        {
            action();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"{failurePrefix}：{ex.Message}", "DeskGrid", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private static SolidColorBrush CreateFrozenBrush(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
