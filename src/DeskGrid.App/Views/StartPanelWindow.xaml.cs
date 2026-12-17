using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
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
        public required Brush Indicator { get; init; }
        public required Brush IndicatorGlow { get; init; }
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
        Indicator = CreateFrozenBrush(Color.FromRgb(0x6C, 0xD4, 0xFF)),
        IndicatorGlow = CreateFrozenBrush(Color.FromArgb(0x4D, 0x6C, 0xD4, 0xFF))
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
        Indicator = CreateFrozenBrush(Color.FromRgb(0x0A, 0x84, 0xFF)),
        IndicatorGlow = CreateFrozenBrush(Color.FromArgb(0x38, 0x0A, 0x84, 0xFF))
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

    /// <summary>
    /// Slim vertical insertion bar shown in the gap between two tiles while reordering
    /// (mirrors the Dock's own drop indicator): muted wide glow + bright inner line.
    /// </summary>
    private sealed class DropIndicatorAdorner : Adorner
    {
        private const double IndicatorWidth = 7.0;
        private readonly Grid _visual;
        private Rect _rect;

        public DropIndicatorAdorner(UIElement adornedElement, Brush innerBrush, Brush glowBrush)
            : base(adornedElement)
        {
            _visual = new Grid
            {
                Width = IndicatorWidth,
                IsHitTestVisible = false,
                Opacity = 0,
                Children =
                {
                    new Border
                    {
                        Width = IndicatorWidth,
                        CornerRadius = new CornerRadius(IndicatorWidth / 2.0),
                        Background = glowBrush,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Stretch
                    },
                    new Border
                    {
                        Width = 2.5,
                        CornerRadius = new CornerRadius(1.25),
                        Background = innerBrush,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Stretch,
                        Margin = new Thickness(0, 3, 0, 3)
                    }
                }
            };
            IsHitTestVisible = false;
            AddVisualChild(_visual);
        }

        public void SetRect(Rect rect)
        {
            _rect = new Rect(rect.X, rect.Y, IndicatorWidth, rect.Height);
            _visual.Opacity = 1;
            InvalidateArrange();
        }

        public void Clear()
        {
            _visual.Opacity = 0;
        }

        protected override int VisualChildrenCount => 1;
        protected override Visual GetVisualChild(int index) => _visual;
        protected override Size MeasureOverride(Size constraint)
        {
            _visual.Measure(_rect.Size);
            return new Size(0, 0);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            _visual.Arrange(_rect);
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
    private int _insertionSlot = -1;
    private Point _dragPointer;
    private DragGhostAdorner? _ghostAdorner;
    private DropIndicatorAdorner? _dropAdorner;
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
        Resources["SpIndicatorBrush"] = palette.Indicator;
        Resources["SpIndicatorGlowBrush"] = palette.IndicatorGlow;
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

        var pixelSize = Math.Max(64, ShellIconService.ComputePhysicalIconPixels(30, _anchorMonitor?.SafeDpiScaleX ?? 1.0));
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

            if (_shellService.TryGetCachedIconForPath(item.TargetPath, pixelSize, out var cachedIcon) && cachedIcon is not null)
            {
                iconImage.Source = cachedIcon;
                iconImage.Visibility = Visibility.Visible;
                fallbackText.Visibility = Visibility.Collapsed;
            }
            else
            {
                _ = LoadTileIconAsync(item.TargetPath, iconImage, fallbackText, pixelSize, cts.Token);
            }
        }

        ApplyFilter();
    }

    private (Button Tile, Image Icon, TextBlock Fallback, TextBlock Name) BuildAppTile(string displayName, bool isPicker)
    {
        var iconImage = new Image
        {
            Width = isPicker ? 26 : 30,
            Height = isPicker ? 26 : 30,
            Stretch = Stretch.Uniform,
            Visibility = Visibility.Collapsed
        };
        RenderOptions.SetBitmapScalingMode(iconImage, BitmapScalingMode.HighQuality);

        var fallbackText = new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(displayName) ? "?" : displayName.Trim()[..1].ToUpperInvariant(),
            FontSize = isPicker ? 13 : 15,
            FontWeight = FontWeights.SemiBold,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        fallbackText.SetResourceReference(TextBlock.ForegroundProperty, "SpTextPrimaryBrush");

        var iconGrid = new Grid { Width = isPicker ? 28 : 32, Height = isPicker ? 28 : 32 };
        iconGrid.Children.Add(iconImage);
        iconGrid.Children.Add(fallbackText);

        var nameText = new TextBlock
        {
            Text = displayName,
            FontSize = 10,
            TextAlignment = TextAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            TextWrapping = TextWrapping.NoWrap,
            Margin = new Thickness(0, 3, 0, 0)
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
        _insertionSlot = -1;
        _dragPointer = pointer;
        _isDragging = true;
        entry.Tile.Opacity = 0.3;

        _dragAdornerLayer = AdornerLayer.GetAdornerLayer(PinnedPanel);
        if (_dragAdornerLayer is not null)
        {
            _ghostAdorner = new DragGhostAdorner(PinnedPanel, BuildGhost(entry));
            _dragAdornerLayer.Add(_ghostAdorner);

            var inner = (Brush)FindResource("SpIndicatorBrush");
            var glow = (Brush)FindResource("SpIndicatorGlowBrush");
            _dropAdorner = new DropIndicatorAdorner(PinnedPanel, inner, glow);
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

        var iconGrid = new Grid { Width = 32, Height = 32, HorizontalAlignment = HorizontalAlignment.Center };
        if (entry.Icon.Source is ImageSource source)
        {
            iconGrid.Children.Add(new Image
            {
                Source = source,
                Width = 30,
                Height = 30,
                Stretch = Stretch.Uniform
            });
        }
        else
        {
            var letter = new TextBlock
            {
                Text = string.IsNullOrWhiteSpace(entry.Item.DisplayName) ? "?" : entry.Item.DisplayName.Trim()[..1].ToUpperInvariant(),
                FontSize = 14,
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
            FontSize = 10,
            TextAlignment = TextAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(0, 3, 0, 0),
            Foreground = (Brush)FindResource("SpTextPrimaryBrush")
        };
        stack.Children.Add(iconGrid);
        stack.Children.Add(name);

        var ghost = new Border
        {
            Width = 64,
            Height = 70,
            Padding = new Thickness(2, 4, 2, 3),
            CornerRadius = new CornerRadius(8),
            Background = (Brush)FindResource("SpGhostBrush"),
            BorderBrush = (Brush)FindResource("SpAccentBrush"),
            BorderThickness = new Thickness(1),
            Child = stack,
            RenderTransformOrigin = new Point(0.5, 0.5),
            RenderTransform = new ScaleTransform(1.04, 1.04)
        };
        return ghost;
    }

    private void UpdateDrag(Point pointer)
    {
        if (!_isDragging || _dragEntry is null)
            return;

        _dragPointer = pointer;
        _ghostAdorner?.SetOffset(new Point(pointer.X - 32, pointer.Y - 35));

        var insertion = ComputeInsertionIndicator(pointer);
        if (insertion is { } target)
        {
            _insertionSlot = target.Slot;
            if (target.Show)
            {
                _dropAdorner?.SetRect(target.Rect);
            }
            else
            {
                _dropAdorner?.Clear();
            }
        }
        else
        {
            _insertionSlot = -1;
            _dropAdorner?.Clear();
        }
    }

    private readonly record struct RowTile(int Index, double Left, double Top, double Width, double Height);

    /// <summary>
    /// Works out where a drop would insert the dragged tile: the row nearest the pointer and the
    /// gap between two tiles in that row. Returns the global insertion slot (0..Count) and the
    /// 7px-wide vertical bar rect drawn in that gap. <c>Show=false</c> for the dragged tile's own
    /// two slots (dropping there changes nothing).
    /// </summary>
    private (int Slot, Rect Rect, bool Show)? ComputeInsertionIndicator(Point pointer)
    {
        if (_rootEntries.Count == 0)
            return null;

        var visible = new List<RowTile>(_rootEntries.Count);
        for (var i = 0; i < _rootEntries.Count; i++)
        {
            var tile = _rootEntries[i].Tile;
            if (tile.Visibility != Visibility.Visible || tile.ActualWidth <= 0 || tile.ActualHeight <= 0)
                continue;

            var origin = tile.TranslatePoint(new Point(0, 0), PinnedPanel);
            visible.Add(new RowTile(i, origin.X, origin.Y, tile.ActualWidth, tile.ActualHeight));
        }

        if (visible.Count == 0)
            return null;

        // Group into visual rows by top coordinate (tolerant of sub-pixel rounding)
        var rows = new List<List<RowTile>>();
        foreach (var tile in visible.OrderBy(t => t.Top).ThenBy(t => t.Left))
        {
            var row = rows.LastOrDefault();
            if (row is not null && Math.Abs(row[0].Top - tile.Top) <= 4.0)
                row.Add(tile);
            else
                rows.Add([tile]);
        }

        foreach (var row in rows)
            row.Sort((a, b) => a.Left.CompareTo(b.Left));

        // Nearest row to the pointer's Y (prefer a row whose vertical band contains it)
        List<RowTile>? bestRow = null;
        var bestScore = double.MaxValue;
        foreach (var row in rows)
        {
            var rowTop = row.Min(t => t.Top);
            var rowBottom = row.Max(t => t.Top + t.Height);
            var score = pointer.Y < rowTop ? rowTop - pointer.Y
                : pointer.Y > rowBottom ? pointer.Y - rowBottom
                : 0.0;
            // Small bias toward the row containing the pointer, otherwise nearest by centre
            if (score == 0.0)
                score = Math.Abs(pointer.Y - (rowTop + rowBottom) / 2.0) * 0.001;
            if (score < bestScore)
            {
                bestScore = score;
                bestRow = row;
            }
        }

        if (bestRow is null || bestRow.Count == 0)
            return null;

        var slotInRow = 0;
        while (slotInRow < bestRow.Count &&
               pointer.X > bestRow[slotInRow].Left + bestRow[slotInRow].Width / 2.0)
        {
            slotInRow++;
        }

        var firstIndex = bestRow[0].Index;
        var globalSlot = firstIndex + slotInRow;
        var noOp = globalSlot == _dragIndex || globalSlot == _dragIndex + 1;

        var rowTopY = bestRow.Min(t => t.Top);
        var rowHeight = bestRow.Max(t => t.Top + t.Height) - rowTopY;
        var barHeight = Math.Max(36.0, rowHeight - 12.0);

        double centerX;
        if (slotInRow == 0)
            centerX = bestRow[0].Left - 2.0;
        else if (slotInRow == bestRow.Count)
            centerX = bestRow[^1].Left + bestRow[^1].Width + 2.0;
        else
        {
            var previous = bestRow[slotInRow - 1];
            var next = bestRow[slotInRow];
            centerX = (previous.Left + previous.Width + next.Left) / 2.0;
        }

        var standardRect = new Rect(
            centerX - 3.5,
            rowTopY + (rowHeight - barHeight) / 2.0,
            7.0,
            barHeight);
        return (globalSlot, standardRect, !noOp);
    }

    private Dictionary<string, Point> CaptureTileCenters()
    {
        var centers = new Dictionary<string, Point>(_rootEntries.Count, StringComparer.Ordinal);
        foreach (var entry in _rootEntries)
        {
            var tile = entry.Tile;
            if (tile.ActualWidth <= 0 || tile.ActualHeight <= 0)
                continue;
            var origin = tile.TranslatePoint(new Point(0, 0), PinnedPanel);
            centers[entry.Item.Id] = new Point(origin.X + tile.ActualWidth / 2.0, origin.Y + tile.ActualHeight / 2.0);
        }
        return centers;
    }

    private void EndDrag(bool commit)
    {
        if (!_isDragging)
            return;

        _endingDrag = true;
        var oldIndex = _dragIndex;
        var insertionSlot = _insertionSlot;
        var draggedId = _dragEntry?.Item.Id;
        var releaseCenter = _dragPointer;
        var oldCenters = CaptureTileCenters();
        CleanupDrag();

        var finalIndex = oldIndex;
        if (insertionSlot >= 0)
            finalIndex = insertionSlot > oldIndex ? insertionSlot - 1 : insertionSlot;

        _lastDragEndedAt = Environment.TickCount64;
        if (commit && draggedId is not null && finalIndex != oldIndex && _startMenuManager.MoveItem(oldIndex, finalIndex))
        {
            ReloadStartItems();
            AnimateReorder(oldCenters, draggedId, releaseCenter);
        }
    }

    /// <summary>
    /// Release phase: tiles FLIP from their previous centres to their new slots with a strong
    /// ease-out (fast start, soft landing); the dragged tile travels from where the pointer let go.
    /// Skipped when Windows animations are disabled.
    /// </summary>
    private void AnimateReorder(Dictionary<string, Point> oldCenters, string draggedId, Point releaseCenter)
    {
        if (!SystemParameters.ClientAreaAnimation || _rootEntries.Count == 0)
            return;

        PinnedPanel.UpdateLayout();

        foreach (var entry in _rootEntries)
        {
            var tile = entry.Tile;
            if (tile.ActualWidth <= 0 || tile.ActualHeight <= 0)
                continue;

            var origin = tile.TranslatePoint(new Point(0, 0), PinnedPanel);
            var endCenter = new Point(origin.X + tile.ActualWidth / 2.0, origin.Y + tile.ActualHeight / 2.0);

            Point startCenter;
            var isDragged = string.Equals(entry.Item.Id, draggedId, StringComparison.Ordinal);
            if (isDragged)
                startCenter = releaseCenter;
            else if (!oldCenters.TryGetValue(entry.Item.Id, out startCenter))
                continue;

            var dx = startCenter.X - endCenter.X;
            var dy = startCenter.Y - endCenter.Y;
            if (Math.Abs(dx) < 0.5 && Math.Abs(dy) < 0.5)
                continue;

            var transform = new TranslateTransform(dx, dy);
            tile.RenderTransform = transform;

            var duration = TimeSpan.FromMilliseconds(isDragged ? 220 : 190);
            var animX = new DoubleAnimation(0, duration)
            {
                EasingFunction = new PowerEase { Power = 3.2, EasingMode = EasingMode.EaseOut }
            };
            var animY = new DoubleAnimation(0, duration)
            {
                EasingFunction = new PowerEase { Power = 3.2, EasingMode = EasingMode.EaseOut }
            };
            animY.Completed += (_, _) =>
            {
                if (ReferenceEquals(tile.RenderTransform, transform))
                    tile.RenderTransform = Transform.Identity;
            };
            transform.BeginAnimation(TranslateTransform.XProperty, animX);
            transform.BeginAnimation(TranslateTransform.YProperty, animY);
        }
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
        _insertionSlot = -1;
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

        var pixelSize = Math.Max(64, ShellIconService.ComputePhysicalIconPixels(26, _anchorMonitor?.SafeDpiScaleX ?? 1.0));

        foreach (var app in apps)
        {
            var (tile, iconImage, fallbackText, _) = BuildAppTile(app.DisplayName, isPicker: true);
            tile.ToolTip = app.DisplayName;

            var contentPanel = (StackPanel)tile.Content;
            var iconGrid = (Grid)contentPanel.Children[0];

            var badge = new Border
            {
                Width = 16,
                Height = 16,
                CornerRadius = new CornerRadius(8),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, -3, -3, 0),
                IsHitTestVisible = false,
                Visibility = Visibility.Collapsed,
                Child = new TextBlock
                {
                    Text = "✓",
                    FontSize = 9,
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

            if (_shellService.TryGetCachedIconForPath(app.TargetPath, pixelSize, out var cachedPickerIcon) && cachedPickerIcon is not null)
            {
                iconImage.Source = cachedPickerIcon;
                iconImage.Visibility = Visibility.Visible;
                fallbackText.Visibility = Visibility.Collapsed;
            }
            else
            {
                _ = LoadTileIconAsync(app.TargetPath, iconImage, fallbackText, pixelSize, cts.Token);
            }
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
