using System.Windows;
using System.Windows.Controls;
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
/// pinned apps grid on top, Run / power actions in the footer.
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
        Danger = CreateFrozenBrush(Color.FromRgb(0xFF, 0x8A, 0x8A))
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
        Danger = CreateFrozenBrush(Color.FromRgb(0xC4, 0x2B, 0x1C))
    };

    private sealed class PinnedTileEntry
    {
        public required DockPinnedItem Item { get; init; }
        public required Button Tile { get; init; }
    }

    private readonly AppConfig _config;
    private readonly DockManager _dockManager;
    private readonly ShellIconService _shellService;
    private readonly Action<nint> _registerExcludedHwnd;
    private readonly Action<nint> _unregisterExcludedHwnd;
    private readonly Action<DateTime>? _onDeactivatedUtc;
    private readonly Action? _onDismissed;
    private readonly List<PinnedTileEntry> _tiles = [];

    private CancellationTokenSource? _iconCts;
    private FrameworkElement? _anchorButton;
    private DisplayMonitorInfo? _anchorMonitor;
    private DockEdge _anchorDockEdge = DockEdge.Bottom;
    private nint _registeredHwnd;
    private bool _isClosingPermanently;
    private bool _releaseScheduled;
    private bool? _lastAppliedDarkTheme;
    private bool _contextMenuOpen;

    public bool IsPermanentlyClosed => _isClosingPermanently;

    public StartPanelWindow(
        AppConfig config,
        DockManager dockManager,
        ShellIconService shellService,
        Action<nint> registerExcludedHwnd,
        Action<nint> unregisterExcludedHwnd,
        Action<DateTime>? onDeactivatedUtc = null,
        Action? onDismissed = null)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _dockManager = dockManager ?? throw new ArgumentNullException(nameof(dockManager));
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
        ReloadPinnedApps();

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
        if (_contextMenuOpen)
        {
            // A tile's context menu took focus: hide once the menu closes.
            return;
        }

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
        if (IsVisible)
        {
            ReloadPinnedApps();
            ApplyDwmAcrylicChrome();
        }
    }

    public void ClosePermanently()
    {
        if (_isClosingPermanently)
            return;
        _isClosingPermanently = true;

        CancelIconLoads();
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
    }

    private void ReloadPinnedApps()
    {
        CancelIconLoads();
        var cts = new CancellationTokenSource();
        _iconCts = cts;

        PinnedPanel.Children.Clear();
        _tiles.Clear();

        var pixelSize = Math.Max(96, ShellIconService.ComputePhysicalIconPixels(48, _anchorMonitor?.SafeDpiScaleX ?? 1.0));

        foreach (var item in _config.Dock.PinnedItems)
        {
            var iconImage = new Image
            {
                Width = 44,
                Height = 44,
                Stretch = Stretch.Uniform,
                Visibility = Visibility.Collapsed
            };
            RenderOptions.SetBitmapScalingMode(iconImage, BitmapScalingMode.HighQuality);

            var fallbackText = new TextBlock
            {
                Text = string.IsNullOrWhiteSpace(item.DisplayName) ? "?" : item.DisplayName.Trim()[..1].ToUpperInvariant(),
                FontSize = 20,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = (Brush)FindResource("SpTextPrimaryBrush")
            };

            var iconGrid = new Grid { Width = 48, Height = 48 };
            iconGrid.Children.Add(iconImage);
            iconGrid.Children.Add(fallbackText);

            var nameText = new TextBlock
            {
                Text = item.DisplayName,
                FontSize = 11.5,
                TextAlignment = TextAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                TextWrapping = TextWrapping.NoWrap,
                Margin = new Thickness(0, 6, 0, 0),
                Foreground = (Brush)FindResource("SpTextPrimaryBrush")
            };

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
                ToolTip = item.DisplayName
            };
            tile.Click += (_, _) => LaunchPinned(item);

            var menu = ThemePalette.CreateThemedContextMenu();
            menu.Opened += (_, _) => _contextMenuOpen = true;
            menu.Closed += (_, _) =>
            {
                _contextMenuOpen = false;
                Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
                {
                    if (!_isClosingPermanently && IsVisible && !IsActive)
                    {
                        _onDeactivatedUtc?.Invoke(DateTime.UtcNow);
                        HidePanel();
                    }
                });
            };
            var unpinItem = new MenuItem { Header = "从 Dock 取消固定" };
            unpinItem.Click += (_, _) =>
            {
                _dockManager.UnpinItem(item.Id);
                ReloadPinnedApps();
            };
            menu.Items.Add(unpinItem);
            tile.ContextMenu = menu;

            PinnedPanel.Children.Add(tile);
            _tiles.Add(new PinnedTileEntry { Item = item, Tile = tile });

            _ = LoadTileIconAsync(item, iconImage, fallbackText, pixelSize, cts.Token);
        }

        ApplyFilter();
    }

    private async Task LoadTileIconAsync(
        DockPinnedItem item,
        Image target,
        TextBlock fallback,
        int pixelSize,
        CancellationToken ct)
    {
        BitmapSource? bitmap = null;
        try
        {
            if (!string.IsNullOrWhiteSpace(item.TargetPath))
                bitmap = await _shellService.GetIconForPathAsync(item.TargetPath, pixelSize, ct).ConfigureAwait(false);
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
        });
    }

    private void CancelIconLoads()
    {
        var cts = _iconCts;
        _iconCts = null;
        if (cts is not null)
        {
            try { cts.Cancel(); } catch { }
            try { cts.Dispose(); } catch { }
        }
    }

    private void LaunchPinned(DockPinnedItem item)
    {
        HidePanel();
        try
        {
            _shellService.OpenPath(item.TargetPath, item.Arguments);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"无法启动 \"{item.DisplayName}\"：{ex.Message}", "DeskGrid", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void ApplyFilter()
    {
        var query = SearchBox.Text.Trim();
        var visibleCount = 0;
        foreach (var entry in _tiles)
        {
            var match = query.Length == 0 ||
                        entry.Item.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                        entry.Item.TargetPath.Contains(query, StringComparison.OrdinalIgnoreCase);
            entry.Tile.Visibility = match ? Visibility.Visible : Visibility.Collapsed;
            if (match)
                visibleCount++;
        }

        PinnedCountText.Text = _tiles.Count > 0 ? $"{visibleCount} / {_tiles.Count} 个应用" : string.Empty;
        SearchPlaceholder.Visibility = query.Length == 0 ? Visibility.Visible : Visibility.Collapsed;

        if (_tiles.Count == 0)
        {
            EmptyHint.Text = "还没有固定应用。在 Dock 上右键应用选择“固定到 Dock”，或把快捷方式拖到 Dock 上。";
            EmptyHint.Visibility = Visibility.Visible;
        }
        else if (visibleCount == 0)
        {
            EmptyHint.Text = "没有匹配的固定应用。";
            EmptyHint.Visibility = Visibility.Visible;
        }
        else
        {
            EmptyHint.Visibility = Visibility.Collapsed;
        }
    }

    private void OnSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        if (PinnedPanel is null)
            return;
        ApplyFilter();
    }

    private void OnSearchKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            var firstVisible = _tiles.FirstOrDefault(t => t.Tile.Visibility == Visibility.Visible);
            if (firstVisible is not null)
            {
                e.Handled = true;
                LaunchPinned(firstVisible.Item);
            }
        }
        else if (e.Key == Key.Escape)
        {
            HidePanel();
            e.Handled = true;
        }
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && IsVisible)
        {
            HidePanel();
            e.Handled = true;
        }
    }

    private void OnWindowDeactivated(object? sender, EventArgs e)
    {
        if (_isClosingPermanently || _contextMenuOpen)
            return;

        var nowUtc = DateTime.UtcNow;
        _onDeactivatedUtc?.Invoke(nowUtc);
        HidePanel();
    }

    private void OnWindowSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (!_isClosingPermanently && IsVisible && _anchorButton is not null)
            PositionNearDock();
    }

    private void OnWindowClosed(object? sender, EventArgs e)
    {
        _isClosingPermanently = true;
        CancelIconLoads();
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

    // ---------------------------------------------------------------- Footer actions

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
