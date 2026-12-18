# DeskGrid 文件索引（交接用）

> 仓库根：`d:\project\DeskGrid`（分支 `start-panel`）
> 配套：[CLAUDE.md](CLAUDE.md)（约束/命令）· [DEVLOG.md](DEVLOG.md)（进展/设计/坑）

## 目录结构总览

```
DeskGrid/
├─ CLAUDE.md                 # AI 接手说明（命令、约束）
├─ DEVLOG.md                 # 开发日志 / 进展 / 设计决策 / 内存排查 / 待办
├─ FILE_INDEX.md             # 本文件
├─ DeskGrid.sln
├─ src/
│  ├─ DeskGrid.App/          # WPF 应用层（窗口、主题、视图、控件、App 编排）
│  ├─ DeskGrid.Core/         # 领域模型、配置、业务服务（无 Win32 依赖）
│  └─ DeskGrid.Win32/        # Win32/DWM/Shell COM 包装、图标、系统服务
├─ tests/DeskGrid.Tests/     # 手写 [TestFact] 测试运行器 + 各测试类
├─ docs/                     # 上游文档（PRD 等）
└─ publish/                  # 本地发布产物（gitignore）；最新：win-x64-standalone-4/
```

---

## 1. 本次定制新增 / 改动文件（优先阅读）

| 文件 | 状态 | 作用与关键点 |
|---|---|---|
| `src/DeskGrid.App/Views/StartPanelWindow.xaml` | 新增 | 开始面板 UI 结构：共享搜索框；`RootView`（应用网格 `PinnedPanel` + 空提示 + 底栏 运行/锁定/睡眠/重启/关机）；`PickerView`（`PickerPanel` + 返回 + 浏览文件）。资源样式：`SpTileButtonStyle`（64×70，按下用 `SpTilePressScale`）、`SpFooterButtonStyle`、`SpIconButtonStyle`、`SpSearchTextBoxStyle`。 |
| `src/DeskGrid.App/Views/StartPanelWindow.xaml.cs` | 新增，核心 | 开始面板全部逻辑：主题 `ThemeBrushSet`/`ApplyThemeResources`；DWM Chrome；根/选择页切换 `ShowRootView` / `OnAddAppClick` / `PopulatePicker`；搜索过滤 `ApplyFilter` / `ApplyPickerFilter`；图标加载 `LoadTileIconAsync`（先查缓存）；右键菜单；**拖拽排序整套**：`OnRootTileMouseDown/Move/Up/LostCapture`、`BeginDrag`、`BuildGhost`（分层玻璃副本）、`UpdateDrag`、`ComputeFinalIndex`、`SlotCenter`、`RetargetPreview`（实时弹簧避让 + 空位）、`EnsureTranslate`、`AnimateTransformTo`（可重定向）、`AnimatePreviewsToRest`、`CaptureTileCenters`、`EndDrag`、`AnimateReorder`（松手 FLIP/BackEase）、`CancelDrag`、`CleanupDrag`；窗口生命周期 `OpenAnchored` / `HidePanel` / `ClosePermanently` / `ReleaseVisualReferences` / `ScheduleSurfaceRelease`；定位 `PositionNearDock`（水平居中在 Dock 上方）；`DropIndicatorAdorner`、`DragGhostAdorner` 嵌套类。 |
| `src/DeskGrid.App/App.xaml.cs` | 改 | 新增 `_startMenuManager`（两处初始化：`InitializeDomainAndUI` 与配置重载）；`_startPanelWindow` / `_lastStartPanelDeactivatedUtc`；`ToggleStartPanel` / `HideStartPanel` / `IsStartPanelOpenOnDock` / `OnStartPanelDismissed`；`ScheduleOverlayCleanup`（关闭后 GC+trim，字段 `_lastOverlayCleanupUtc`）；`CreateDockWindow` 多传 3 个开始面板回调；各处 `_startPanelWindow?.SyncLiveState()`；`OnExit` 关闭面板。 |
| `src/DeskGrid.App/Views/DockWindow.xaml` | 改 | `StartMenuButton` 移到 `QuickToolsPanel` 第一个（在 `ToggleNativeIconsButton`/`ToggleBoxesButton` 之前）；`SystemIconsPanel` 只剩 `ControlCenterButton`/`SystemTrayButton`；**（dock-glass-wave）** 移除 `DockOuterShadowRim/DockInnerShadowRim/DockShadowBackdrop/DockSheenBorder`，改为底层 `controls:DockGlassSurface DockGlassSurface`，`DockPill` 改为透明命中容器。 |
| `src/DeskGrid.App/Views/DockWindow.xaml.cs` | 改 | 构造参数新增 `onToggleStartPanel` / `isStartPanelOpenOnDock` / `onHideStartPanel`；`HasActiveOverlay` 加入开始面板；`OnStartMenuClick` 调回调（无回调时回退 `SystemShellActionService.OpenStartMenu`）；`OnControlCenterClick`/`OnSystemTrayClick`/`CleanupBeforeClose`/`HideDock` 隐藏开始面板；`ComputeCurrentLayoutMetrics` 计数更新（快速工具 4/5，系统组 1/2）；按钮度量顺序更新；**（dock-glass-wave）** 构造里挂 `PreviewMouseMove`/`MouseLeave` 驱动 `DockGlassSurface.OnPointerMoved/OnPointerExited`；`ApplyLayoutMetricsToChrome` 设置其 `DockEdge/CornerRadius/DockScale`；拖入强调色边框改设 `DockGlassSurface.BorderBrush`；`HideDock/CleanupBeforeClose` 调 `StopAndCleanup/DisposeResources`。 |
| `src/DeskGrid.Core/Models/AppConfig.cs` | 改 | `AppConfig.StartMenu`（`StartMenuConfig`）、`StartMenuConfig.Items`、`StartMenuItem`（Id/DisplayName/TargetPath/Arguments/AppKey/Kind）。 |
| `src/DeskGrid.Core/Services/ConfigService.cs` | 改 | `Sanitize` 新增 StartMenu 容错（null、空 TargetPath 移除、Id/DisplayName/AppKey 补齐、`BoxManager.CleanTargetPath`）。 |
| `src/DeskGrid.Core/Services/StartMenuManager.cs` | 新增 | 开始菜单列表 CRUD/排序/去重/持久化：`Items`、`Contains`、`AddItem`、`RemoveItem`、`MoveItem`、`Changed`、`SaveAndNotify`。 |
| `src/DeskGrid.Win32/Services/InstalledAppCatalog.cs` | 新增 | 已安装应用枚举：`InstalledAppEntry(DisplayName, TargetPath)`、`Enumerate()`（Shell COM `shell:AppsFolder` → 回退扫描 Start Menu `.lnk/.url`）、`NormalizeShellTarget`、排序去重。 |
| `src/DeskGrid.Win32/Services/SystemShellActionService.cs` | 改 | 新增 `OpenRunDialog()`（`keybd_event` 模拟 Win+R）。原 `OpenStartMenu()` 保留。 |
| `src/DeskGrid.Win32/Interop/NativeMethods.cs` | 改 | 新增 `VK_R = 0x52`。 |
| `tests/DeskGrid.Tests/StartMenuManagerTests.cs` | 新增 | 4 个测试：AddItem 去重/持久化、MoveItem 重排/clamp/持久化、RemoveItem、ConfigSanitize 修复缺失字段。 |
| `src/DeskGrid.App/Controls/DockGlassSurface.cs` | 新增（dock-glass-wave） | Dock 玻璃胶囊矢量渲染：`OnRender` 生成带鼠标鼓包的圆角轮廓（`BuildOutlineGeometry`，canonical 顶边 + 四边纯旋转映射），绘制阴影描边/填充/裁剪高光/鼓包径向高光/1px 描边；`OnPointerMoved/OnPointerExited` 驱动 `DockGlassWaveDynamics`；`CompositionTarget.Rendering` 按帧弹簧积分（静止退订）+ 160ms 悬停 watchdog；`StopAndCleanup`/`DisposeResources` 供 `DockWindow.HideDock/CleanupBeforeClose` 调用；DP：`SurfaceBrush/SheenBrush/BorderBrush/DockEdge/CornerRadius/DockScale`。 |
| `src/DeskGrid.Core/Services/DockGlassWaveCalculator.cs` | 新增（dock-glass-wave） | 纯数学：`ComputeAmplitude/ComputeHalfWidth/ComputeHeadroom`、`ComputeBumpWeight`（raised-cosine）、`ToCanonicalAlong`、`ToDockPoint`（四边旋转映射，凸起始终朝屏幕内侧）。 |
| `src/DeskGrid.Core/Services/DockGlassWaveDynamics.cs` | 新增（dock-glass-wave） | 鼓包弹簧状态机：`SetPointer`（首次接触中心吸附）、`ReleasePointer`、`Step(dt)`（半隐式欧拉 + 子步，返回是否仍在运动）、`Reset`、`IsSettled`；中心 k=320/ζ=0.82，幅度 k=240/ζ=0.62。 |
| `tests/DeskGrid.Tests/DockGlassWaveTests.cs` | 新增（dock-glass-wave） | 6 个测试：凸起曲线、缩放/headroom、四边映射方向与旋转、弹簧回弹/跟手/回落。 |

---

## 2. 上游关键文件（理解现有架构时常用）

### DeskGrid.App

| 文件 | 作用 / 关键点 |
|---|---|
| `App.xaml` / `App.xaml.cs` | 单实例互斥、加载配置、创建 `BoxManager`/`DockManager`/`StartMenuManager`、生成各屏幕 `DockWindow`、`DesktopBoxWindow`、托盘 `TrayIconController`、`ControlCenterWindow`、`SettingsWindow`、全屏/边缘揭示定时器、系统任务栏隐藏恢复、内存裁剪请求 `_memoryTrimmer`、配置导入重载（`Reload...` 附近 ~L1728 会重建 managers）。 |
| `Views/DockWindow.xaml(.cs)` | 底部/四边悬浮 Dock：快捷工具区、固定应用 `PinnedPanel`、运行区 `RunningPanel`（`DockMagnifyingPanel` 波浪放大）、控制中心/系统托盘/时钟/电源菜单、右键菜单（固定/取消固定/新建盒子等）、拖拽重排固定项（`DragReorderCalculator`）、智能避让/边缘揭示/全屏隐藏状态机、窗口追踪 + 图标加载。 |
| `Views/DesktopBoxWindow.xaml(.cs)` | 桌面分区盒子（虚拟盒子/目录映射）。 |
| `Views/SettingsWindow.xaml(.cs)` | 偏好设置窗口，左侧导航（外观与桌面 / Dock 栏 / 配置与备份 / 关于与支持），滑块/下拉/开关写入配置并回调 `_onSettingsApplied`。**未来加开始菜单图标大小设置在这里。** |
| `Views/ControlCenterWindow.xaml(.cs)` + `ViewModels/ControlCenterViewModel.cs` | 亚克力 Bento 控制中心；**开始面板的 DWM Acrylic Chrome、失焦隐藏、隐藏后释放 HWND 的写法参考此窗口**。 |
| `Views/WindowListPopup.xaml(.cs)` | 悬停窗口预览弹窗/DWM 缩略图（参考 `WindowListPopup` 的弹窗定位与关闭）。 |
| `Controls/DockMagnifyingPanel.cs` | Dock 图标波浪放大（`RenderTransform`，空闲冻结）。 |
| `Helpers/ThemePalette.cs` | 深浅色主题、动态资源 brush（`Dg*` 资源），`CreateThemedContextMenu()`。 |
| `src/DeskGrid.Core/Services/DragReorderCalculator.cs` | Dock 固定项拖拽重排的纯计算逻辑（开始面板的拖拽没有直接使用它，是独立实现）。 |
| `Services/TrayIconController.cs`、`Overlay` 等 | 托盘代理与浮层辅助。 |

### DeskGrid.Core

| 文件 | 作用 |
|---|---|
| `Models/AppConfig.cs` | 所有配置模型：`AppConfig`、`AppearanceSettings`、`BehaviorSettings`、`DockConfig`、`DockPinnedItem`、`BoxConfig`、`VirtualBoxItemConfig`、**`StartMenuConfig`/`StartMenuItem`（本次新增）**。 |
| `Models/DockModels.cs` | `DockSlotItem`、`DockSnapshot`、`DockClickDecision` 等 Dock 运行模型。 |
| `Services/ConfigService.cs` | 配置读写/备份轮转（`config.bak1..3`）/导入导出/`Sanitize` 校验；`ResolveConfigDirectory`（便携模式 `portable.flag` → `./data`，否则 `%APPDATA%\DeskGrid`）。 |
| `Services/DockManager.cs` | Dock 固定项 + 运行窗口合并成快照、点击决策（启动/激活最小化/多窗口弹窗）、`PinItem`/`UnpinItem`/`ReorderPinnedItem`、`NormalizeAppKey`。 |
| `Services/StartMenuManager.cs` | **本次新增**：独立开始菜单列表管理。 |
| `Services/BoxManager.cs` | 桌面盒子与虚拟条目管理；静态工具：`CleanTargetPath`、`NormalizeTargetPathForComparison`、`DetectItemKind`、`DeriveDisplayName`（开始菜单添加/比较路径复用了它们）。 |
| `Services/UwpAppIdentity.cs` | `shell:AppsFolder\<AUMID>` 路径规范化/解析/AppKey 构造。 |
| `Services/DockPositionCalculator.cs` | Dock 在各屏幕/边缘的定位与 `DisplayMonitorInfo`（`BoundsPx`/`WorkingAreaPx`/`SafeDpiScaleX/Y`）。 |
| `Services/DockLayoutMetrics.cs` | Dock 尺寸/间距/按钮/图标常量与约束计算（改 Dock 按钮数量时相关）。 |
| `Services/DragReorderCalculator.cs` | Dock 固定项拖拽重排的纯计算逻辑（见上）。 |
| `Services/DesktopWatcherService.cs` | 桌面文件/快捷方式变动监听（桌面盒子自动收纳）。 |
| `Services/DockIntellihideEvaluator.cs`、`SmartAutoHideCoordinator.cs`、`DockEdgeRevealStateMachine.cs` | 智能避让/边缘揭示/全屏隐藏状态机。 |
| `Services/ConfigService` 等其余服务 | `FocusModeService`、`ShortcutClassificationEngine`、`UwpAppIdentity`、`ControlCenterToggleGuard`（**开始面板复用了它的防抖 `DecideToggle`**）等。 |

### DeskGrid.Win32

| 文件 | 作用 |
|---|---|
| `Services/ShellIconService.cs` | 图标提取核心：后台 STA worker、LRU 缓存（默认 128 项）、`GetIconForPathAsync`/`GetIconForWindowAsync`/`TryGetCachedIconForPath`、`OpenPath(path,args,asAdmin)`、`ComputePhysicalIconPixels(dip, dpi)`（32/48/64/96/128 桶）。 |
| `Services/InstalledAppCatalog.cs` | **本次新增**：已安装应用枚举。 |
| `Services/SystemShellActionService.cs` | 开始菜单/Run 模拟按键、`ToggleDesktop`、`OpenRecycleBin` 等 shell 动作。 |
| `Services/SystemPowerService.cs` | `LockScreen` / `Sleep` / `Restart` / `Shutdown`（开始面板与 Dock 时钟电源共用）。 |
| `Services/DwmBackdropService.cs` | DWM 亚克力/Mica（Win11 `DWMWA_SYSTEMBACKDROP_TYPE`；Win10 `SetWindowCompositionAttribute` 回退）、`ApplyAcrylicPopupChrome`。 |
| `Services/TaskbarService.cs` | 隐藏/恢复原生任务栏（`ABS_AUTOHIDE` + `SW_HIDE` + 1s watchdog + `taskbar_hidden.flag` 崩溃哨兵）、`BeginTemporaryTrayPeek` 等。 |
| `Services/SystemTrayService.cs` | 托盘图标枚举/溢出面板。 |
| `Services/WindowTrackerService.cs` | 枚举顶层窗口（`RegisterExcludedWindow` 供浮层排除自己，开始面板已注册）；Alt-Tab/切换窗口辅助。 |
| `Services/ProcessMemoryTrimmer.cs` | 事件驱动的工作集裁剪（1800ms 防抖 / 15s 冷却 / `SetProcessWorkingSetSizeEx`）；`App.ScheduleOverlayCleanup` 会调用 `RequestTrim`。 |
| `Services/DesktopHostService.cs` | 桌面宿主/层级、Dock 窗口样式（`ConfigureFloatingDockWindow`、`ApplyDockLayerMode`、`SetWindowClickThrough`）。 |
| `Services/DwmThumbnailService.cs` | 窗口预览缩略图。 |
| `NativeDesktopIconService.cs`、`FocusModeService`、以及 Core 里的 `DesktopWatcherService.cs` 等 | 桌面图标隐藏/监听/专注模式等。 |
| `Interop/NativeMethods.cs` | 所有 P/Invoke、COM 接口定义与常量（`VK_*`、`DWMWA_*`、`APPBARDATA`、`IShellItemImageFactory` 等）。 |

### tests/DeskGrid.Tests

| 文件 | 说明 |
|---|---|
| `Program.cs` | 手写测试运行器：扫描所有带 `[TestFact]` 的公开实例/静态方法（支持 `async Task`），打印 PASS/FAIL 与 Summary，失败返回非零退出码。 |
| `StartMenuManagerTests.cs` | 本次新增 4 个测试。 |
| `DockManagerTests.cs`、`ConfigServiceTests.cs`、`DockIntellihideTests.cs`、`DockEnhancementTests.cs`、`DockHoverPreviewTests.cs`、`ControlCenterAndFocusModeTests.cs`、`ShortcutClassificationTests.cs`、`SystemShellIconTests.cs`、`UwpIconResolutionTests.cs`、`IconTransparencyTests.cs`、`BoxAndGridTests.cs`、`MemoryAndResourceLifecycleTests.cs`、`CategorizationAndInboxTests.cs` | 上游已有 97 个测试（全过）。 |

---

## 3. 快速定位：常见任务该看哪里

- **改开始面板布局/样式** → `StartPanelWindow.xaml` + ApplyThemeResources / ThemeBrushSet（代码里）。
- **改开始面板尺寸/图标大小** → `StartPanelWindow.xaml` 的 `SpTileButtonStyle`、`StartPanelWindow.xaml.cs` 的 `BuildAppTile`（图标 30/26、Grid 32/28）、`BuildGhost`（64×70/30）、`BeginDrag` 的 `tileWidth/tileHeight` 回退值、`ReloadStartItems`/`PopulatePicker` 的像素请求；未来统一读 `StartMenuConfig.IconSize`。
- **改拖拽排序/合并文件夹** → `StartPanelWindow.xaml.cs` 中 `BeginDrag` → `UpdateDrag` → `ComputeFinalIndex` → `RetargetPreview` → `EndDrag` → `AnimateReorder` / `CleanupDrag`；数据结构 `StartMenuManager`。
- **加新应用来源/过滤** → `InstalledAppCatalog`（COM 枚举/回退扫描/规范化目标路径）与 `PopulatePicker`。
- **开始按钮位置/显隐** → `DockWindow.xaml` 的 `QuickToolsPanel` 与 `DockWindow.xaml.cs` 的 `ApplyLayoutMetricsToChrome`（按钮度量、计数）、`OnStartMenuClick`；`App.ToggleStartPanel`。
- **配置/迁移/校验** → `AppConfig.cs` + `ConfigService.Sanitize` + `ConfigService.Save`。
- **内存/性能** → `DEVLOG.md §4`、`App.ScheduleOverlayCleanup`、`StartPanelWindow.ReleaseVisualReferences`、`ProcessMemoryTrimmer`、`ShellIconService` LRU 与像素桶。
- **设置界面扩展** → `Views/SettingsWindow.xaml` + `.xaml.cs`（`OnNavSectionChanged` 导航、`OnSettingChanged` 保存回调、`SyncFromConfig`）、`App.xaml.cs` 的 ShowSettingsWindow 回调链。
- **Dock 原生任务栏隐藏/恢复** → `TaskbarService.cs`；用户配置字段 `dock.autoHideSystemTaskbar`（默认 `false`，UI 在设置 → Dock 栏 →「防打扰与任务栏协同」）。
- **测试运行** → 见 `CLAUDE.md` 命令；新增测试放到 `tests/DeskGrid.Tests/*.cs`，方法打 `[TestFact]`，断言用 `AssertEx`。
