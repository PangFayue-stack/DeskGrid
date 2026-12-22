# DeskGrid 文件索引（交接用）

> 仓库根：`d:\project\DeskGrid`（分支 `start-panel`，另有 `dock-glass-wave` 等本地分支）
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
└─ publish/                  # 本地发布产物（gitignore）；最新：win-x64-standalone-27/
```

---

## 1. 本次定制新增 / 改动文件（优先阅读）

| 文件 | 状态 | 作用与关键点 |
|---|---|---|
| `src/DeskGrid.App/Views/StartPanelWindow.xaml` | 新增，改 | 开始面板 UI 结构：共享搜索框；`RootView`（分类胶囊行 Row 0 为两列 Grid：左列横向滚动 `CategoryTabScrollViewer > CategoryTabPanel`，行尾跟随「＋」新建分类胶囊 `AddCategoryButton`（与分类胶囊同高、随胶囊行滚动，重建/重排后由代码重挂行尾，不进 `_categoryTabs` 故不参与拖拽排序/拖应用归类；落定排序时与胶囊同款 FLIP 弹簧滑动）；右列固定 `AllAppsButton`（`>` `E76C`，ToolTip「所有应用」）；应用网格 `PinnedPanel`；空提示；底栏左侧 ＋图标（添加应用） / 管理（铅笔 `E70F`）+ 右侧 运行图标/系统设置/锁定/睡眠/重启/关机）；`PickerView`（`PickerPanel` + 返回 + 浏览文件）；`AllAppsView`（返回 + 「所有应用」标题 + `AllAppsCountText` + `AllAppsScrollViewer > AllAppsPanel` + `AllAppsEmptyHint`）；`CategoryToast` 位于外层内容 Grid Row 1（根/所有应用等视图共用，底栏上方）。资源样式：`SpTileButtonStyle`（64×70，按下用 `SpTilePressScale`）、`SpCategoryChipStyle`（胶囊 RadioButton：选中强调色浅底+描边、hover、`Tag="Drag"` 强调描边、`Tag="Drop"` 拖拽归类实底）、`SpCategoryAddStyle`、`SpAllAppsRowStyle`（所有应用行：40 高、透明卡片 hover）、`SpChipEditTextBoxStyle`（胶囊内行内编辑 TextBox，MaxLength 12）、`SpFooterIconButtonStyle`、`SpManageToggleStyle`、`SpFooterButtonStyle`、`SpIconButtonStyle`、`SpSearchTextBoxStyle`。 |
| `src/DeskGrid.App/Views/StartPanelWindow.xaml.cs` | 新增，核心，改 | 开始面板全部逻辑：主题 `ThemeBrushSet`/`ApplyThemeResources`（`ChipActive/ChipActiveBorder/ChipDrop`）；DWM Chrome；根/选择页切换 `ShowRootView` / `OnAddAppClick` / `PopulatePicker`；搜索过滤 `ApplyFilter` / `ApplyPickerFilter`；图标加载 `LoadTileIconAsync`（先查缓存）；右键菜单；**分类胶囊**：`RebuildCategoryTabs` / `AddCategoryChip` / `UpdateCategoryChipSelection` / `SelectCategoryTab`（清空搜索、不重建胶囊、入场动画）/ `ScrollSelectedChipIntoView` / `OnCategoryTabsMouseWheel` / `BuildCategoryContextMenu` / `SetDragTabHighlight` / `FindDropTabAt`（拖到胶囊归类高亮）/ `CategoryTabRef` 嵌套类；**行内编辑**：`BeginTileRename` / `FinishTileRename` / `OnTileRenameKeyDown` / `OnTileRenameLostFocus`（应用格子行内重命名，`SpTileRenameTextBoxStyle`）、`BuildRootTileContextMenu`（打开 / 以管理员身份运行 / 固定到任务栏（经 `pinToDock` 回调固定到 DeskGrid Dock 栏）/ 打开文件所在位置 / 重命名 / 从开始菜单移除）、`LaunchTileEntry` / `DismissPanelAfterContextMenuAction` / `ResolveRevealTarget` / `ResolveShortcutTargetForPin` / `CanRunAsAdmin`；`BeginCategoryEdit` / `FinishCategoryEdit` / `OnCategoryEditKeyDown`（Enter 提交 / Space 手动插入 / Esc 取消）/ `OnCategoryEditLostFocus` / `CreateDefaultCategoryName`；**删除 Toast**：`DeleteCategory`（立即删除）/ `ShowCategoryToast` / `OnCategoryToastUndoClick` / `BeginHideCategoryToast` / `StopCategoryToastTimer` / `ResetCategoryToastVisual`（胶囊 Toast + 5 秒一次性 `DispatcherTimer`，撤销走 `RemoveCategoryWithSnapshot`/`RestoreCategory`）；**胶囊拖动排序**：`OnCategoryChipPreviewMouseDown/Move/Up`、`OnCategoryChipLostCapture`、`BeginChipDrag`、`UpdateChipDrag`、`ComputeChipFinalIndex`、`RetargetChipPreview`、`EndChipDrag`、`ReorderCategoryChips`、`ResetChipDragState`、`EnsureChipTranslate`；**动画**：`AnimateChipPop`（点击回弹）、`AnimateCategorySwitchEntrance`（网格入场）、`AnimateTransformTo`（可重定向）；`OnSystemSettingsClick`；**拖拽排序整套**：`OnRootTileMouseDown/Move/Up/LostCapture`、`BeginDrag`、`BuildGhost`（分层玻璃副本）、`UpdateDrag`、`ComputeFinalIndex`、`SlotCenter`、`RetargetPreview`（实时弹簧避让 + 空位）、`EnsureTranslate`、`AnimatePreviewsToRest`、`CaptureTileCenters`、`EndDrag`（指针落在分类胶囊上则归类，否则分类内重排）、`AnimateReorder`（松手 FLIP/BackEase）、`CancelDrag`、`CleanupDrag`；**所有应用视图**：`OnAllAppsClick` / `LoadAllAppsAsync` / `PopulateAllApps` / `BuildAllAppsRow`（独立项行 + 文件夹行 2×2 迷你图标 + chevron + 行右键菜单）/ `BuildAllAppsSectionHeader`（A–Z 与 `#` 段首）/ `BuildAllAppsIconCell` / `OnAllAppsFolderClick` / `ToggleAllAppsFolder` / `OnAllAppsStandaloneClick` / `OnAllAppsChildClick` / `LaunchAllAppsTarget` / `IsAllAppsEntryInStartMenu` / `BuildAllAppsEntryContextMenu`（打开 / 以管理员身份运行 / 打开文件所在位置 / 添加到开始菜单）/ `BuildAllAppsFolderContextMenu`（展开/收起）/ `WireContextMenuDismissTracking` / `EnsureAllAppsChildrenBuilt`（紧凑磁贴）/ `ApplyAllAppsRowExpansion` / `AnimateAllAppsChevron` / `AnimateAllAppsChildrenIn` / `ApplyAllAppsFilter` / `UpdateAllAppsSummary` / `OnAllAppsBackClick` / `OnAllAppsScrollChanged` / `EnqueueAllAppsIcon` / `ScheduleAllAppsVisibleIconLoad` / `LoadVisibleAllAppsIcons` / `LoadAllAppsIconAsync` / `CancelAllAppsIconLoads` / `ResetAllAppsState`；`BuildAppTile(..., compact)` 紧凑模式。窗口生命周期 `OpenAnchored` / `HidePanel` / `ClosePermanently` / `ReleaseVisualReferences` / `ScheduleSurfaceRelease`；定位 `PositionNearDock`（水平居中在 Dock 上方）；`DropIndicatorAdorner`、`DragGhostAdorner` 嵌套类。 |
| `src/DeskGrid.App/App.xaml.cs` | 改 | 新增 `_startMenuManager`（两处初始化：`InitializeDomainAndUI` 与配置重载）；`_startPanelWindow` / `_lastStartPanelDeactivatedUtc`；`ToggleStartPanel` / `HideStartPanel` / `IsStartPanelOpenOnDock` / `OnStartPanelDismissed`；`ScheduleOverlayCleanup`（关闭后 GC+trim，字段 `_lastOverlayCleanupUtc`）；`CreateDockWindow` 多传 3 个开始面板回调；各处 `_startPanelWindow?.SyncLiveState()`；`OnExit` 关闭面板。**滚轮切换虚拟桌面**：`_dockWheelSwitchAccumulator`；订阅/退订 `_desktopHost.GlobalMouseWheel`；`OnGlobalMouseWheel` 检查 `Dock.EnableWheelDesktopSwitch` → 遍历 `_dockWindows` 查 `IsScreenPointOnDockPill` → 不在胶囊上 Reset → 调 `SystemShellActionService.SwitchVirtualDesktop(direction)`。**安全退出**：`ShutdownSafely`（幂等，无锁清理 + `TaskbarService.RequestExitRestore` 后立即 `Shutdown()`）、`StopBackgroundServicesBeforeExit`、`RestoreSystemStateCore`（后台线程恢复任务栏/原生图标）、`EnsureExitRestoreStarted`、`OnExit` 全清理 try/catch + 1200ms 有界等待 + `TryDispose`。 |
| `src/DeskGrid.App/Views/DockWindow.xaml` | 改 | `StartMenuButton` 移到 `QuickToolsPanel` 第一个（在 `ToggleNativeIconsButton`/`ToggleBoxesButton` 之前）；`SystemIconsPanel` 只剩 `ControlCenterButton`/`SystemTrayButton`。 |
| `src/DeskGrid.App/Views/DockWindow.xaml.cs` | 改 | 构造参数新增 `onToggleStartPanel` / `isStartPanelOpenOnDock` / `onHideStartPanel`；`HasActiveOverlay` 加入开始面板；`OnStartMenuClick` 调回调（无回调时回退 `SystemShellActionService.OpenStartMenu`）；`OnControlCenterClick`/`OnSystemTrayClick`/`CleanupBeforeClose`/`HideDock` 隐藏开始面板；`ComputeCurrentLayoutMetrics` 计数更新（快速工具 4/5，系统组 1/2）；按钮度量顺序更新；新增 `IsScreenPointOnDockPill(x, y)`（实时/缓存 `DockPill` 物理矩形命中，排除关闭/不可见/不可命中/软隐藏/托盘 peek/全屏隐藏）。 |
| `src/DeskGrid.Core/Models/AppConfig.cs` | 改 | `AppConfig.StartMenu`（`StartMenuConfig`）：`Items`、`Categories`（上限 `MaxCategoryCount = 8`）、`UseCustomStartPanel`（默认 true，false 时开始按钮打开原生开始菜单）、`IconSize`（20–44，默认 30）+ `ClampIconSize`；`StartMenuItem`（Id/DisplayName/TargetPath/Arguments/AppKey/CategoryId/Kind）；`StartMenuCategory`（Id 自动 GUID/Name）。`DockConfig.EnableWheelDesktopSwitch`（默认 true，Dock 胶囊滚轮切换虚拟桌面开关；`FirstRunInitializer` 显式写入）。 |
| `src/DeskGrid.Core/Services/ConfigService.cs` | 改 | `Sanitize` 新增 StartMenu 容错（null、空 TargetPath 移除、Id/DisplayName/AppKey 补齐、`BoxManager.CleanTargetPath`）；分类容错（空名丢弃、≤8 钳制、名字 trim 并截断到 12 字、空 Id 补 GUID、重复 Id 去重、空白或孤儿 `CategoryId` 置 null）。 |
| `src/DeskGrid.Core/Services/StartMenuManager.cs` | 新增，改 | 开始菜单列表 CRUD/排序/去重/持久化：`Items`、`Categories`、`Contains`、`AddItem`、`RemoveItem`、`MoveItem`、分类 API（`AddCategory`/`RenameCategory`/`MoveCategory`/`RemoveCategory`/`RemoveCategoryWithSnapshot`/`RestoreCategory`（`CategoryRemovalSnapshot` 快照撤销）/`MoveItemToCategory`/`MoveItemWithinCategory`）、条目 `RenameItem(id, name)`（trim + 32 字截断）、`Changed`、`SaveAndNotify`。 |
| `src/DeskGrid.Win32/Services/InstalledAppCatalog.cs` | 新增 | 已安装应用枚举：`InstalledAppEntry(DisplayName, TargetPath)`、`Enumerate()`（Shell COM `shell:AppsFolder` → 回退扫描 Start Menu `.lnk/.url`）、`NormalizeShellTarget`、排序去重；默认枚举即应用 `InstalledAppFilter` 过滤。 |
| `src/DeskGrid.Win32/Services/InstalledAppFilter.cs` | 新增 | 内置应用过滤（`f600f9a`）：隐藏 UWP 内置应用、帮助/卸载/安装器与管理工具条目，选择页只留真实应用。 |
| `src/DeskGrid.Win32/Services/AllAppsCatalog.cs` | 新增 | 「所有应用」只读目录：`AllAppsItem(DisplayName, TargetPath, Children, IsFolder)`、`AllAppsGroup(Letter, Items)`；`Enumerate()`＝扫描用户/公共开始菜单 `Programs` 目录（`ScanDirectories`：文件夹内保留 `.lnk/.url/.appref-ms` 含卸载/帮助，按文件夹名分组、同名散落链接丢弃、单子项文件夹提升为独立项、文件夹内排序 主应用→普通→帮助→卸载）+ `EnumeratePackagedApps`（仅 `family!appId` UWP、跳过隐藏噪音）+ `MergeFlatApps`（按名去重并排序）；**字母分段**：`GroupItems` 输出 A–Z 段 + 末尾 `#` 段（段内 zh-CN 排序）、`GetGroupLetter`（ASCII 直接取字母；中文用 GBK 码位 + GB2312 一级字表拼音边界 `GetPinyinInitial`，一级字表外用 zh-CN 排序与 `PinyinAnchors` 比较兜底；数字/符号/不可归类归 `#`）。 |
| `src/DeskGrid.Win32/Services/SystemShellActionService.cs` | 改 | 新增 `OpenRunDialog()`（`keybd_event` 模拟 Win+R）、`OpenSystemSettings()`（启动 `ms-settings:` 打开 Windows 设置）。原 `OpenStartMenu()` 保留。 |
| `src/DeskGrid.Win32/Interop/NativeMethods.cs` | 改 | 新增 `VK_R = 0x52`。 |
| `tests/DeskGrid.Tests/StartMenuManagerTests.cs` | 新增，改 | 22 个测试：AddItem 去重/持久化、MoveItem 重排/clamp/持久化、RenameItem（trim/32 字截断/持久化/非法拒绝）、RemoveItem、UseCustomStartPanel 默认值与旧配置容错、IconSize 默认/clamp/持久化、ConfigSanitize 修复缺失字段；分类 13 个：MoveItemWithinCategory（分类内重排/clamp/仅未分类）、MoveItemToCategory（归类/移出/非法 id）、AddCategory（上限/截断/空名）、RenameCategory、MoveCategory（排序/clamp/持久化）、RemoveCategory（应用回「应用」页）、RemoveCategoryWithSnapshot/RestoreCategory（恢复顺序/条目/持久化/重复拒绝、保留期间改归其他分类的条目、满额拒绝）、Sanitize 分类容错 ×3（数量/孤儿、Id 去重/补 Id、名字截断/空白引用归一）。 |
| `tests/DeskGrid.Tests/InstalledAppFilterTests.cs` | 新增 | 5 个测试：内置应用隐藏规则（UWP/帮助卸载/管理工具）与 RemoveHidden 顺序保持。 |
| `tests/DeskGrid.Tests/AllAppsCatalogTests.cs` | 新增 | 10 个测试（全部使用通用示例名）：文件夹分组/主应用→帮助→卸载排序/忽略非启动文件、单子项文件夹提升、空目录忽略、顶层混排、多根目录合并去重、同名散落链接被文件夹覆盖、`MergeFlatApps` 去重排序与原列表返回、`GetGroupLetter`（英文/中文拼音/数字符号/二级汉字兜底）、`GroupItems`（中英同段、`#` 排最后）。 |
| `src/DeskGrid.Core/Services/DockPreviewHoverPolicy.cs` | 改 | Dock 悬停预览交互策略：`HoverOpenDelayMs = 400`、`HoverSwitchDelayMs = 75`、`HoverCloseGraceDelayMs = 180`；`DecideClickPreviewAction` 增加 `activePopupOpenedByClick`，悬停打开的预览点击不再收起，而是 `DismissHoverPreviewAndActivatePrimary`。 |
| `src/DeskGrid.Core/Services/DockPeekPolicy.cs` | 新增 | Aero Peek 策略：`PeekDelayMs = 500`、`PeekLeaveGraceMs = 150`、`CanStartPeek`。 |
| `src/DeskGrid.Core/Services/DockWheelSwitchPolicy.cs` | 新增 | Dock 滚轮切换虚拟桌面纯策略：`DockWheelSwitchPolicy`（`WheelNotchDelta = 120`、`SwitchCooldownMs = 300`、`PreviousDesktop = -1`/`NextDesktop = +1`、`MapDirection` 上滚=左/下滚=右）+ `DockWheelSwitchAccumulator`（触摸板小增量累积、触发消耗一格、冷却期丢弃不排队、反向抵消、`Reset()`）。 |
| `src/DeskGrid.Win32/Services/DesktopHostService.cs` | 改 | 现有 `WH_MOUSE_LL` 钩子（`StartEmptyDesktopDoubleClickMonitor` / `LowLevelMouseCallback`）新增 `WM_MOUSEWHEEL` 分支：取 `pt`／`mouseData >> 16` 增量，忽略 `LLMHF_INJECTED`，经 `DispatcherPriority.Input` 抛 `GlobalMouseWheel` 事件（`GlobalMouseWheelEventArgs(ScreenX, ScreenY, WheelDelta)`）；`Dispose` 清空事件。 |
| `src/DeskGrid.Win32/Services/SystemShellActionService.cs` | 改 | 新增 `SwitchVirtualDesktop(int direction)`：`keybd_event` 依序发 `Win↓ → Ctrl↓ → ←/→↓↑ → Ctrl↑ → Win↑`（direction < 0 左/上一个，否则右/下一个；Windows 原生不循环）。 |
| `src/DeskGrid.Win32/Interop/NativeMethods.cs` | 改 | 新增 `WM_MOUSEWHEEL (0x020A)`、`LLMHF_INJECTED (0x1)`、`VK_CONTROL (0x11)`、`VK_LEFT (0x25)`、`VK_RIGHT (0x27)`。 |
| `tests/DeskGrid.Tests/DockWheelSwitchPolicyTests.cs` | 新增 | 5 个测试：方向映射、小增量累积、300ms 冷却丢弃、反向抵消/Reset、`DockConfig.EnableWheelDesktopSwitch` 默认 true。 |
| `src/DeskGrid.Win32/Services/DwmPeekService.cs` | 新增 | DWM 序号 `#113` `DwmpActivateLivePreview`（peekType 3）封装、`EnableAeroPeek` 注册表读取、`DWMWA_EXCLUDED_FROM_PEEK` 设置；全部 fail-soft。说明见 DEVLOG §3.8。 |

---

## 2. 上游关键文件（理解现有架构时常用）

### DeskGrid.App

| 文件 | 作用 / 关键点 |
|---|---|
| `App.xaml` / `App.xaml.cs` | 单实例互斥、加载配置、创建 `BoxManager`/`DockManager`/`StartMenuManager`、生成各屏幕 `DockWindow`、`DesktopBoxWindow`、托盘 `TrayIconController`、`ControlCenterWindow`、`SettingsWindow`、全屏/边缘揭示定时器、系统任务栏隐藏恢复、内存裁剪请求 `_memoryTrimmer`、配置导入重载（`Reload...` 附近 ~L1728 会重建 managers）。 |
| `Views/DockWindow.xaml(.cs)` | 底部/四边悬浮 Dock：快捷工具区、固定应用 `PinnedPanel`、运行区 `RunningPanel`（`DockMagnifyingPanel` 波浪放大）、控制中心/系统托盘/时钟/电源菜单、右键菜单（固定/取消固定/新建盒子等）、拖拽重排固定项（`DragReorderCalculator`）、智能避让/边缘揭示/全屏隐藏状态机、窗口追踪 + 图标加载。 |
| `Views/DesktopBoxWindow.xaml(.cs)` | 桌面分区盒子（虚拟盒子/目录映射）。 |
| `Views/SettingsWindow.xaml(.cs)` | 偏好设置窗口，左侧导航（外观与桌面 / Dock 栏 / 配置与备份 / 关于与支持 / **开始菜单**），滑块/下拉/开关写入配置并回调 `_onSettingsApplied`。开始菜单区（`NavStartMenuRadio`/`StartMenuSection`）已实现：`UseCustomStartPanel` 开关 + 图标大小滑条（`StartMenuIconSizeSlider`，20–44）。Dock 栏区新增 `WheelDesktopSwitchCheck`（「在 Dock 胶囊上滚动鼠标滚轮切换虚拟桌面（上滚切到左侧，下滚切到右侧，不循环）」，绑定 `Dock.EnableWheelDesktopSwitch`）。 |
| `Views/ControlCenterWindow.xaml(.cs)` + `ViewModels/ControlCenterViewModel.cs` | 亚克力 Bento 控制中心；**开始面板的 DWM Acrylic Chrome、失焦隐藏、隐藏后释放 HWND 的写法参考此窗口**。 |
| `Views/WindowListPopup.xaml(.cs)` | 悬停窗口预览弹窗/DWM 缩略图；卡片/紧凑行悬停发出 `ThumbnailPeekStarted(hwnd)` / `ThumbnailPeekEnded` / `ThumbnailPeekCanceled` 驱动 Aero Peek（见 DEVLOG §3.8）。 |
| `Controls/DockMagnifyingPanel.cs` | Dock 图标波浪放大（`RenderTransform`，空闲冻结）。 |
| `Helpers/ThemePalette.cs` | 深浅色主题、动态资源 brush（`Dg*` 资源），`CreateThemedContextMenu()`。 |
| `src/DeskGrid.Core/Services/DragReorderCalculator.cs` | Dock 固定项拖拽重排的纯计算逻辑（开始面板的拖拽没有直接使用它，是独立实现）。 |
| `Services/TrayIconController.cs`、`Overlay` 等 | 托盘代理与浮层辅助。 |

### DeskGrid.Core

| 文件 | 作用 |
|---|---|
| `Models/AppConfig.cs` | 所有配置模型：`AppConfig`、`AppearanceSettings`、`BehaviorSettings`、`DockConfig`、`DockPinnedItem`、`BoxConfig`、`VirtualBoxItemConfig`、**`StartMenuConfig`/`StartMenuItem`/`StartMenuCategory`（本次新增）**。 |
| `Models/DockModels.cs` | `DockSlotItem`、`DockSnapshot`、`DockClickDecision` 等 Dock 运行模型。 |
| `Services/ConfigService.cs` | 配置读写/备份轮转（`config.bak1..3`）/导入导出/`Sanitize` 校验；`ResolveConfigDirectory`（便携模式 `portable.flag` → `./data`，否则 `%APPDATA%\DeskGrid`）。 |
| `Services/DockManager.cs` | Dock 固定项 + 运行窗口合并成快照、点击决策（启动/激活最小化/多窗口弹窗）、`PinItem`/`UnpinItem`/`ReorderPinnedItem`、`NormalizeAppKey`。 |
| `Services/StartMenuManager.cs` | **本次新增，改**：独立开始菜单列表管理 + 分类（增/改/删、应用归类与分类内排序）。 |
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
| `Services/SystemShellActionService.cs` | 开始菜单/Run 模拟按键、`OpenSystemSettings`（ms-settings:）、`ToggleDesktop`、`OpenRecycleBin` 等 shell 动作。 |
| `Services/SystemPowerService.cs` | `LockScreen` / `Sleep` / `Restart` / `Shutdown`（开始面板与 Dock 时钟电源共用）。 |
| `Services/DwmBackdropService.cs` | DWM 亚克力/Mica（Win11 `DWMWA_SYSTEMBACKDROP_TYPE`；Win10 `SetWindowCompositionAttribute` 回退）、`ApplyAcrylicPopupChrome`。 |
| `Services/TaskbarService.cs` | 隐藏/恢复原生任务栏（`ABS_AUTOHIDE` + `SW_HIDE` + 1s watchdog + `taskbar_hidden.flag` 崩溃哨兵）、`RequestExitRestore()`（无锁退出标志 + 停强制隐藏定时器，避免退出死锁）、`BeginTemporaryTrayPeek` 等。 |
| `Services/SystemTrayService.cs` | 托盘图标枚举/溢出面板。 |
| `Services/WindowTrackerService.cs` | 枚举顶层窗口（`RegisterExcludedWindow` 供浮层排除自己，开始面板已注册）；Alt-Tab/切换窗口辅助。 |
| `Services/ProcessMemoryTrimmer.cs` | 事件驱动的工作集裁剪（1800ms 防抖 / 15s 冷却 / `SetProcessWorkingSetSizeEx`）；`App.ScheduleOverlayCleanup` 会调用 `RequestTrim`；`a2911b6` 起推迟被冷却期挡住的裁剪并在空闲时裁剪工作集。 |
| `Services/DesktopHostService.cs` | 桌面宿主/层级、Dock 窗口样式（`ConfigureFloatingDockWindow`、`ApplyDockLayerMode`、`SetWindowClickThrough`）。 |
| `Services/DwmThumbnailService.cs` | 窗口预览缩略图。 |
| `NativeDesktopIconService.cs`、`FocusModeService`、以及 Core 里的 `DesktopWatcherService.cs` 等 | 桌面图标隐藏/监听/专注模式等。 |
| `Interop/NativeMethods.cs` | 所有 P/Invoke、COM 接口定义与常量（`VK_*`、`DWMWA_*`、`APPBARDATA`、`IShellItemImageFactory` 等）。 |

### tests/DeskGrid.Tests

| 文件 | 说明 |
|---|---|
| `Program.cs` | 手写测试运行器：扫描所有带 `[TestFact]` 的公开实例/静态方法（支持 `async Task`），打印 PASS/FAIL 与 Summary，失败返回非零退出码。 |
| `StartMenuManagerTests.cs` | 本次新增 22 个测试（含 UseCustomStartPanel / IconSize / 分类）。 |
| `InstalledAppFilterTests.cs` | 本次新增 5 个测试（内置应用过滤规则）。 |
| `DockManagerTests.cs`、`ConfigServiceTests.cs`、`DockIntellihideTests.cs`、`DockEnhancementTests.cs`、`DockHoverPreviewTests.cs`、`ControlCenterAndFocusModeTests.cs`、`ShortcutClassificationTests.cs`、`SystemShellIconTests.cs`、`UwpIconResolutionTests.cs`、`IconTransparencyTests.cs`、`BoxAndGridTests.cs`、`MemoryAndResourceLifecycleTests.cs`、`CategorizationAndInboxTests.cs`、`CustomSystemTrayTests.cs`、`MultiMonitorStartMenuTests.cs` | 上游已有 130 个测试（全过；v0.3.7 合并后）。全部 179 个测试 2026-12-22 实测通过。 |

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
- **Dock 滚轮切换虚拟桌面** → `DockWheelSwitchPolicy.cs`（累积/冷却/方向）、`DesktopHostService` 的 `WM_MOUSEWHEEL` 钩子分支、`DockWindow.IsScreenPointOnDockPill`、`App.OnGlobalMouseWheel`、`SystemShellActionService.SwitchVirtualDesktop`、`DockConfig.EnableWheelDesktopSwitch` + 设置 `WheelDesktopSwitchCheck`。
- **Dock 原生任务栏隐藏/恢复** → `TaskbarService.cs`；用户配置字段 `dock.autoHideSystemTaskbar`（默认 `false`，UI 在设置 → Dock 栏 →「防打扰与任务栏协同」）。
- **测试运行** → 见 `CLAUDE.md` 命令；新增测试放到 `tests/DeskGrid.Tests/*.cs`，方法打 `[TestFact]`，断言用 `AssertEx`。
