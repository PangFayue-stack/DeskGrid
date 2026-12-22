# DeskGrid 开发日志 / 交接文档

> 更新：2026-12-22（本地定制分支 `start-panel`，基线为上游 v0.3.6 `2f50229`，已合并上游 v0.3.7、v0.3.8 `7920a46` 与 upstream/main）
> 配套文件索引：[FILE_INDEX.md](FILE_INDEX.md)

---

## 1. 背景与目标

- 上游：[JINGSEN11/DeskGrid](https://github.com/JINGSEN11/DeskGrid) v0.3.6（MIT）：Windows 11/10 的轻量桌面分区盒子 + 悬浮 Fluent Dock，.NET 10 + WPF + Win32/DWM。
- 用户在本机（Windows 10 19045 x64）用它替代原生任务栏，并隐藏原生任务栏。
- 用户偏好：**简约、现代美观、低内存、动画跟手**；中文交流；不要花哨多余功能；改动先在本地提交，不推送。
- 上游原版开始按钮只是模拟按一下 Win 键打开 Windows 自带开始菜单；定制目标：
  1. ✅ 自制开始面板：独立应用列表 + 添加应用 + 拖动排序（第一步，已完成并多轮美化）。
  2. ⬜ 拖两个图标合成文件夹，类安卓/iOS 体验（第二步，**尚未实现**，设计见 §5.1）。
  3. ✅ 偏好设置里自定义开始菜单（设置 → 开始菜单：原生开始菜单开关 + 图标大小 20–44，见 §3.6）。
  4. ✅ 拖动体验美化（液态玻璃浮起副本、实时弹簧避让、胶囊落点、FLIP 落定）。
  5. ✅ 排查并缓解内存增长（见 §4）。

---

## 2. 当前进展（Git）

分支 `start-panel`，基于 `2f50229 (release: v0.3.6)`，后续合并上游 v0.3.7（`9206b17`）、upstream/main（`7b1471b`）与上游 v0.3.8（`d0eb8a1`）；本地/远端 `main` 均已快进同步到 `upstream/main` `7920a46`：

| commit | 内容 |
|---|---|
| `d5a129a` | feat: custom Start panel opened from the Dock Start button（初版开始面板：固定项网格 + 搜索 + 运行 + 电源四键） |
| `28c0f91` | feat: independent Start menu app list with app picker and drag reorder（独立 `StartMenuConfig`、应用选择页、浏览文件、拖拽排序；当时面板靠左对齐） |
| `337899b` | fix: smaller Start panel tiles, centred panel, Start button moved leftmost（图标缩小；面板改回水平居中；Dock 开始按钮移到左侧快捷工具组最前面） |
| `2752e72` | polish: insertion-bar drag indicator, FLIP reorder animation, smaller tiles（落点改为间隙竖线；松手 FLIP；格子 64×70/图标 30；按下 0.96；等宽数字） |
| `0deea93` | polish: live spring reorder preview, glass drag ghost, release WPF resources（拖动实时避让、玻璃浮起副本、重定向动画；关闭清理 + GC + trim + 图标像素桶） |
| `6a59dcc` | docs: 交接文档 CLAUDE.md / DEVLOG.md / FILE_INDEX.md |
| `c118492` | release: v0.3.7（上游：自定义亚克力托盘弹窗、多显示器开始菜单 & 菜单重定位） |
| `9206b17` | merge: upstream v0.3.7 into start-panel |
| `a0f7113` | fix: fall back to native tray overflow on Windows 10（Win10 托盘溢出回退原生） |
| `e9a457e` | fix: close native tray overflow when session is dismissed outside click or blur |
| `92cb15d` | feat: add 开始菜单 settings section with native Start menu switch（设置 → 开始菜单；`UseCustomStartPanel`） |
| `9951f27` | 更新配置 |
| `4dbe45c` | fix: bound Start panel picker memory per PR review（选择页内存上限） |
| `f600f9a` | feat: filter built-in apps in picker and add root remove mode（`InstalledAppFilter` + 根层移除模式） |
| `6ec2607` | feat: add Start panel icon size setting and fix remove mode after delete（图标大小 20–44；删除后角标可点击） |
| `cb8caa3` | fix: keep tray overflow open while cursor rests on the Dock ^ button |
| `a2911b6` | perf: defer cooldown-blocked trims and trim idle working set（裁剪优化） |
| `48f10d2` | feat: custom Start panel with independent app list, drag reorder and glass drag preview (#1)（开始面板 PR 合并） |
| `5ab7292` | fix: avoid DWM topmost disruption by using click-through opacity for dock intellihide |
| `b92c124` | feat(box): add virtualized list view mode with drag-reorder support（盒子虚拟化列表视图） |
| `7b1471b` | Merge remote-tracking branch 'upstream/main' into start-panel |
| `9393a9d` | feat: add system settings button and custom category tags（系统设置按钮 + 自定义分类标签：增/改/删、行内新建/重命名、胶囊拖动排序、拖应用到胶囊归类、「应用」页只显示未分类；胶囊筛选条横向滚动 + 固定＋新建按钮；点击回弹 + 网格入场动画；添加应用/管理移到底栏左侧；+11 个测试） |
| `33c6449` | feat(start-panel): expand tile context menu, tweak footer, harden exit（右键菜单扩充、底栏调整、安全退出加固） |
| `e6fb3e9` | feat(start-panel): add pinned all-apps button and grouped all-apps view（`AllAppsCatalog` 只读分组所有应用视图、A–Z 字母分段、视口懒加载、+10 个 `AllAppsCatalogTests`） |
| `d835cd7` | fix(start-panel): avoid crash when inline-renaming app tiles |
| `f53365b` | merge: dock-glass-wave into start-panel |
| `44aa967` | fix(dock): dismiss context menus when clicking outside or losing foreground |
| `ebc61c0` | release: v0.3.8（上游：自定义开始面板、盒子列表视图 & Intellihide 修复） |
| `7920a46` | feat(start-panel): category tags, richer tile menu and grouped all-apps view (#2)（上游 squash 合并 PR #2） |
| `d0eb8a1` | Merge remote-tracking branch 'upstream/main' into start-panel |
| `fe02d45` | 更新配置（同步状态、测试数、本机环境、发布产物） |
| `0d3f388` | feat(dock): add Aero Peek on preview hover and refine hover-click behavior（悬停打开的多窗口预览点击改为激活/最小化主窗口；首次悬停 400ms；缩略图停留 500ms 触发 DWM Aero Peek，跨缩略图秒切 + 150ms 离开宽限，Dock/预览排除在透视外） |
| `16500af` | feat(dock): switch virtual desktops with mouse wheel over Dock pill（Dock 胶囊滚轮切换虚拟桌面：上滚=左、下滚=右、不循环；复用现有全局鼠标钩子捕获 WM_MOUSEWHEEL；触摸板小增量累积、300ms 冷却；`Dock.EnableWheelDesktopSwitch` 默认开 + 设置 → Dock 栏开关；+5 测试） |

**测试**：**179 个全过**（2026-12-22 实测 0 失败，构建 0 warning / 0 error）。
**最新可执行文件**：`publish/win-x64-standalone-27/DeskGrid.exe`（本机已发布）。
**同步状态**：本地 `main` 与 `origin/main` 均为 `upstream/main` `7920a46`；`start-panel` 已合并 `upstream/main`（`d0eb8a1`）。
**PR 分支**：`pr/dock-peek-and-wheel-switch`（基于 `origin/main` `7920a46`，cherry-pick `0d3f388` → `71743d5`、`16500af` → `a7e667b`；仅含 Aero Peek/悬停点击优化与 Dock 滚轮切换虚拟桌面两个功能提交，不含 `fe02d45`、`09af90e`、`b07e929` 等配置/文档提交；已构建 0 warning/0 error、179 个测试全过；尚未 push）。

---

## 3. 已完成功能细节

### 3.1 开始面板（`StartPanelWindow`）

- 打开：Dock 左侧最前面的 Windows 标志按钮（`StartMenuButton`，在 `QuickToolsPanel` 中、`ToggleNativeIconsButton`/`ToggleBoxesButton` 之前）。点击 → `DockWindow.OnStartMenuClick` → App `ToggleStartPanel`；用 `ControlCenterToggleGuard` 防抖，点击遮罩失焦自动关闭，Esc 关闭。
- 布局（`Width=600 Height=500`，无边框，DWM Acrylic `DwmBackdropService.ApplyAcrylicPopupChrome`）：
  - 顶部搜索框（根视图过滤开始菜单应用；选择页过滤已安装应用）；
  - 根视图：分类胶囊筛选条（横向可滚动 `ScrollViewer` 内首「应用」胶囊 + 自定义分类胶囊，行尾跟随「＋」新建分类胶囊——与分类胶囊同形同高（高 32、圆角 16），随胶囊行一起横向滚动，重建/重排后由代码重新挂到行尾且不参与胶囊拖拽排序与拖应用归类；选中=强调色浅底+描边，拖拽悬停=实底白字）；`ScrollViewer > WrapPanel PinnedPanel` 只显示当前选中分类的应用（「应用」胶囊只显示未分类项）；空状态提示；
  - 选择页（`PickerView`）：返回按钮 +「添加应用」+ 数量；`WrapPanel PickerPanel` 已安装应用网格，点一下切换添加/已添加（右上蓝底 ✓ 角标）；底部「浏览文件...」调 `OpenFileDialog` 选 `.exe/.lnk/.url/.bat/.cmd`；
  - 底栏：左「运行」│「添加应用」+ 铅笔「管理」开关（管理模式下点红色角标移除应用）→ `SystemShellActionService.OpenRunDialog()`（模拟 Win+R 打开原生运行对话框）；右 系统设置（glyph `&#xE713;`，`SystemShellActionService.OpenSystemSettings()` → `ms-settings:` 打开 Windows 设置）/ 锁定/睡眠/重启/关机（复用 `SystemPowerService`，重启/关机 `MessageBox` 确认，逻辑同 Dock 时钟电源菜单）。
- 位置：Dock 所在显示器 `WorkingAreaPx` **水平居中**、底部留 72 DIP 在 Dock 上方（Dock 在顶部时靠上）；DPI 用 `CompositionTarget.TransformFromDevice` 换算。**注意：用户要求过"开始按钮放最左"，不是面板靠左，面板是居中的。**
- 主题：`ThemeBrushSet`（Dark/Light）写入窗口资源 `SpSurfaceBrush / SpBorderBrush / SpCard* / SpInputBrush / SpTextPrimaryBrush / SpTextSecondaryBrush / SpAccentBrush / SpDangerBrush / SpGhostBrush / SpGhostGlowBrush / SpGhostBorderBrush / SpIndicatorBrush / SpIndicatorGlowBrush / SpChipActiveBrush / SpChipActiveBorderBrush / SpChipDropBrush`；XAML 用 `DynamicResource`。
- 与 Dock 协同：`DockWindow.HasActiveOverlay` 加入 `_isStartPanelOpenOnDock`，避免智能避让在面板打开时把 Dock 藏掉；`StartPanelWindow` 构造时注册 `WindowTracker` 排除自己的 HWND，否则会出现在 Dock 运行应用里。
- 失焦关闭的例外：`_contextMenuOpen`（右键菜单）、`_isModalOpen`（OpenFileDialog）、`_isDragging` 期间不关闭。
- 生命周期：单次使用——隐藏后 `ScheduleSurfaceRelease` 在 Dispatcher Background 调 `ClosePermanently()` → `Close()`；`App` 在 `Closed` 时置空并 `ScheduleOverlayCleanup()`。Window 不保留/复用（若后续要复用需重新设计 deactivation/清理）。

### 3.2 独立开始菜单数据

- 模型（`DeskGrid.Core/Models/AppConfig.cs`）：
  ```csharp
  public sealed class AppConfig {
      ...
      public StartMenuConfig StartMenu { get; set; } = new();
  }
  public sealed class StartMenuConfig {
      public List<StartMenuItem> Items { get; set; } = [];
      public List<StartMenuCategory> Categories { get; set; } = [];   // 自定义分类（上限 8，名字 ≤12 字）
  }
  public sealed class StartMenuCategory { public string Id; public string Name; }
  public sealed class StartMenuItem {
      public string Id; public string DisplayName; public string TargetPath;
      public string? Arguments; public string? AppKey; public string? CategoryId;  // null = 「应用」页（未分类）
      public BoxItemKind Kind = Application;
  }
  ```
- 持久化：`%APPDATA%\DeskGrid\config.json` 的 `startMenu.items`（ConfigService 的 JSON 选项为 camelCase；保存会轮转 `config.bak1..3.json`）。
- `ConfigService.Sanitize` 对 `StartMenu` 做 null 修复、丢弃空 TargetPath、补齐 Id/DisplayName/AppKey、`BoxManager.CleanTargetPath`；分类容错：丢弃空名分类、钳制到 8 个、名字 trim 到 12 字、空 Id 补 GUID、重复 Id 去重、`CategoryId` 指向不存在分类的条目重置为 null。
- `StartMenuManager`（Core/Services）：`Items`、`Categories`、`Contains`、`AddItem(targetPath, displayName?, arguments?, kind?)`（按 `BoxManager.NormalizeTargetPathForComparison` 去重）、`RemoveItem(id)`、`MoveItem(oldIndex, newIndex)`（保留兼容旧测试）、分类 API：`AddCategory(name)`（名字空或数量 ≥8 返回 null；名字 trim 并截断到 12 字）、`RenameCategory(id, name)`、`RemoveCategory(id)` / `RemoveCategoryWithSnapshot(id)`（返回 `CategoryRemovalSnapshot`：分类 Id/Name/原索引/受影响条目 Id）与 `RestoreCategory(snapshot)`（按原位置恢复分类、把仍未分类的受影响条目归回，超上限/重复返回 false）、`MoveCategory(oldIndex, newIndex)`（分类排序，越界 clamp）、`MoveItemToCategory(itemId, categoryId?)`、`MoveItemWithinCategory(oldLocalIndex, newLocalIndex, categoryId?)`（分类内局部索引，null = 「应用」页；越界 clamp），每次修改 `ConfigService.Save` 并触发 `Changed`。
- **不自动从 `Dock.PinnedItems` 迁移**；旧配置加载后开始菜单为空，用户自行添加（符合用户"不要直接拿 Dock 固定项"的要求）。

### 3.3 已安装应用目录（`InstalledAppCatalog`）

- `InstalledAppCatalog.Enumerate()`（`DeskGrid.Win32/Services`）：
  - 通过 `Shell.Application` COM `NameSpace("shell:AppsFolder")` 枚举（动态 COM，用 `Marshal.FinalReleaseComObject` 释放）；每项取 `Name` + `Path`；
  - `NormalizeShellTarget`：`::{CLSID}\...` 取末段；绝对路径/exe/已有文件保持原路径；AUMID 转 `shell:AppsFolder\<AUMID>`；清理后按 `BoxManager.CleanTargetPath`；
  - 若 AppsFolder 枚举为空则回退扫描开始菜单 Programs 目录 `.lnk/.url`；
  - 按规范化路径去重，按当前 UI 文化排序。本机枚举到约 175 项（含 UWP 和桌面程序；也包含部分 `.chm/.txt` 帮助/卸载类入口）。
- 启动和图标复用 `ShellIconService.OpenPath` / `GetIconForPathAsync`（已支持 `shell:AppsFolder\...`、`.lnk`、`.exe`）。
- 该 COM 枚举在后台 `Task.Run` 进行，返回后若 `_pickerGeneration` 已变或面板已关闭则丢弃；每次离开选择页/进根视图会清空选择页视觉树和 `_pickerEntries`。

### 3.4 拖拽排序交互（重点，改前先读）

文件：`src/DeskGrid.App/Views/StartPanelWindow.xaml.cs` 的拖拽段（`OnRootTileMouseDown/Move/Up`、`BeginDrag`、`UpdateDrag`、`ComputeFinalIndex`、`RetargetPreview`、`AnimateTransformTo`、`AnimatePreviewsToRest`、`EndDrag`、`AnimateReorder`、`CancelDrag`、`CleanupDrag`）。

规则与实现：
- 仅在**根视图 + 搜索框为空**时允许拖动；按下移动超过 6px 才进入 `_isDragging`；在被拖 Button 上 `CaptureMouse()`，`Esc` 取消。
- 浮起副本 `DragGhostAdorner`：分层玻璃（外发光 `SpGhostGlowBrush`、半透明本体 `SpGhostBrush`、顶部高光渐变、强调色描边），拿起时 `Scale 0.98→1.04` BackEase，跟手偏移固定 `(pointer.X-32, pointer.Y-35)`（副本 64×70，中心=指针）。
- **槽位几何在 `BeginDrag` 时记录一次**：首格中心 `_dragCenter0`、列宽 `_dragPitchX`、行高 `_dragPitchY`、列数 `_dragColumns`、格子数 `_dragSlotCount`、格子尺寸。之后只把指针映射到槽位索引，**不要**用实时位移后的可见位置做命中测试。
- `ComputeFinalIndex(pointer)`：按 Y 找最近行 `Math.Round((y-center0.Y)/pitchY)` clamp；行内按 `pointer.X > 每格中心X` 计数得插入位 `insertion = rowStart + slotInRow`（0..N）；`finalIndex = insertion > oldIndex ? insertion - 1 : insertion`，clamp 到 0..N-1。
- `RetargetPreview(finalIndex)`（实时预览，iOS/Android 风格）：
  - `moving = finalIndex != oldIndex`；移动时被拖原格 `Opacity=0`（原地不动时 0.25）；
  - 非被拖格子：若 `finalIndex < old` 则 `[finalIndex, old)` 的格子索引 +1；若 `finalIndex > old` 则 `(old, finalIndex]` 的格子索引 -1；用 `TranslateTransform` 平移到目标槽位，`BackEase(Amplitude=0.22, EaseOut)` 260ms 产生 "duang" 过冲；
  - 空出的目标槽位中央显示 `DropIndicatorAdorner` 竖胶囊（7px 光晕 + 2.5px 亮线，圆角胶囊，`ShowAt(rect, pulse)` BackEase ScaleY/ScaleX 弹性展开/脉冲）；原地不移动时隐藏胶囊，其他格子 PowerEase 回原位。
- `AnimateTransformTo(...)`：**先读取 `transform.X/Y` 当前动画值，取消旧动画并写回 base，再启动新动画**（可中途改向不跳变）；`SystemParameters.ClientAreaAnimation == false` 时直接定位。
- `EndDrag(commit=true)`：先 `CaptureTileCenters()`（含当前位移）→ `CleanupDrag()` → 先判指针是否落在分类胶囊上（`FindDropTabAt`，`OnRootTileMouseUp` 也会重测）：是则 `StartMenuManager.MoveItemToCategory(draggedId, 胶囊.CategoryId)`（拖到「应用」胶囊 = 移出分类），`UpdateDrag` 期间指针在胶囊上时跳过槽位预览并高亮该胶囊（`SetDragTabHighlight` → `Chip.Tag = "Drop"` 触发模板里实底白字）；否则若 `finalIndex != oldIndex` 且 `StartMenuManager.MoveItemWithinCategory(oldLocalIndex, finalIndex, _selectedCategoryId)` 成功（`BeginDrag` 记录的 `_dragIndex` 是当前分类内的局部索引）：`ReloadStartItems(rebuildTabs: false)`（只重绘网格、不重建胶囊），`AnimateReorder`：
  - 被拖的新格子从松手位置 `releaseCenter` 以 `BackEase(EaseOut)` 240ms 弹入最终槽位（过冲落定）；
  - 其它格子若仍在过冲途中，从捕获位置以 `PowerEase(Power=3.2,EaseOut)` 180ms 回正；
  - 完成后如果仍未被新拖动占用，`RenderTransform = Transform.Identity`。
  - `ReloadStartItems` 命中 `ShellIconService.TryGetCachedIconForPath` 时同步显示缓存图标，避免重建时闪字母占位。
- `CancelDrag`（Esc / 失去捕获 / 隐藏面板）：`CleanupDrag` 恢复被拖格 `Opacity=1`、释放捕获、移除两个 Adorner；`AnimatePreviewsToRest()` 把所有位移格子 PowerEase 180ms 收回 0。
- 防误触启动：拖拽结束/取消记录 `_lastDragEndedAt`，250ms 内 `OnRootTileClick` 忽略；拖动中 `OnRootTileMouseUp` 设置 `e.Handled=true` 压掉 Button.Click。
- 右键菜单：每格有主题化 ContextMenu「从开始菜单移除」；菜单打开期间不因失焦隐藏面板（`_contextMenuOpen`），菜单关闭后若窗口未激活则触发失焦关闭。

### 3.5 视觉/尺寸参数（当前值）

- 根视图 & 选择页格子统一样式 `SpTileButtonStyle`：**64×70**、Margin 2、Padding 2,4,2,3、圆角 8；按下 `Opacity 0.85` + `SpTilePressScale`(0.96)。
- 根图标 30 DIP（`Grid 32×32`），选择页图标 26 DIP（`Grid 28×28`）；文字 10px（`TextTrimming=CharacterEllipsis`、`ToolTip=DisplayName`）。
- 浮起副本 64×70、图标 30、缩放 1.04；落点胶囊高度 `max(36, 格高-12)`。
- 图标像素请求用 `ShellIconService.ComputePhysicalIconPixels(30/26, monitor.SafeDpiScaleX)`（32/48/64 桶，不强制 64/96/128）。
- 数量文本 `Typography.NumeralAlignment="Tabular"`。
- **不要用 `DropShadowEffect`**（本地上游 README 明确把内存优化重点放在移除阴影特效；玻璃效果用分层 Border + 渐变）。

### 3.6 开始菜单设置与增强（2026-12-18~19）

- **设置页**：`SettingsWindow` 导航新增「开始菜单」（`NavStartMenuRadio`/`StartMenuSection`）：开关 `StartMenuConfig.UseCustomStartPanel`（默认 true；关闭后 Dock 开始按钮改调 `SystemShellActionService.OpenStartMenu` 打开原生开始菜单）+「应用图标 → 图标大小」滑条（20–44，默认 30，`StartMenuIconSizeSlider`）。
- **图标大小**：`StartMenuConfig.IconSize` + `ClampIconSize`（Min 20 / Max 44 / Default 30），`Sanitize` 钳制；`StartPanelWindow` 启动时经 `ClampIconSize` 读取（xaml.cs 约 L317），根/选择页格子、拖拽幽灵、落点胶囊均按配置值计算几何。
- **管理模式**（原移除模式，`f600f9a`/`6ec2607`）：根视图底栏左侧 `RemoveModeButton`（铅笔 `E70F`，Tooltip「管理应用 / 完成管理」，激活态强调色浅底+描边），开启后点格子/角标直接移除（`_removeInProgress` 防并发；拖拽、选择页、关闭期间互斥）；删除条目后重建的角标保持可命中。
- **内置应用过滤**（`f600f9a`）：`InstalledAppFilter`（Win32/Services）在选择页隐藏 UWP 内置应用、帮助/卸载/安装器与管理工具条目；`InstalledAppCatalog` 默认枚举即应用过滤。
- **选择页内存上限**（`4dbe45c`）：按 PR review 对 `PickerView` 做内存 bound。
- **盒子虚拟化列表视图**（`b92c124`）：`DesktopBoxWindow` 新增虚拟化列表视图模式并支持拖拽重排。
- **开始面板右键菜单 + 底栏调整（2026-12-21）**：底栏左侧只保留「＋ 添加应用」「铅笔 管理」两个图标按钮；「运行」改为图标按钮挪到右侧紧挨「系统设置」（Tooltip 仍提示 Win+R）。应用格子右键菜单扩充：打开、以管理员身份运行（`.exe/.bat/.cmd/.lnk` 且非 shell/AppsFolder；`OpenPath(asAdmin:true)`，忽略 UAC 取消 1223）、固定到任务栏（固定到 DeskGrid 自己的 Dock 栏：经构造函数 `pinToDock`（`Func<string,string,string?,bool>`，App 传入 `_dockManager.PinItem`）执行，`.lnk` 先解析目标以生成稳定 AppKey，已固定时 `PinItem` 返回 false；结果用胶囊 Toast 提示「已固定到任务栏 / 已在任务栏中固定」）、打开文件所在位置（`.lnk` 先解析目标再 `RevealInExplorer`；shell/AppsFolder 项隐藏）、重命名（格子内行内编辑：`BeginTileRename`/`FinishTileRename`/`OnTileRenameKeyDown`/`OnTileRenameLostFocus`，`StartMenuManager.RenameItem` trim+32 字截断+持久化；Enter/失焦提交，Esc 还原，点编辑框外自动提交；重命名结束 200ms 内忽略格子点击；`SpTileRenameTextBoxStyle`）、从开始菜单移除。菜单 `Closed` 延后失焦关闭并检查 `_editingTileItemId/_editingCategoryId/_menuActionInvokedAt`；打开/管理员/打开位置先启动再在下一个消息循环隐藏面板（`DismissPanelAfterContextMenuAction`）。
- **系统设置按钮 + 自定义分类标签（2026-12-19~20，`9393a9d`，规划见 `docs/plan-start-panel-category-redesign.md`）**：底栏右侧新增「系统设置」按钮（锁定按钮前，glyph `&#xE713;`，先 `HidePanel()` 再 `SystemShellActionService.OpenSystemSettings()` → `ms-settings:`）。原「应用」标题改为**胶囊筛选条**：首「应用」胶囊（只显示未分类应用）+ 自定义分类胶囊（上限 8、名字 ≤12 字；`RadioButton` + `SpCategoryChipStyle`，选中=强调色 20% 底 + 45% 描边，不换字重；深/浅主题均由 token 驱动）+ 达到 8 个上限时不弹框，改为复用同一胶囊 Toast 提示「最多只能创建 8 个分类」（无撤销按钮，约 3 秒自动消失）；**新建/重命名改为行内编辑、无弹窗**：点「＋」直接创建默认名（「新分类」/「新分类 N」）胶囊并选中，内容换成 `SpChipEditTextBoxStyle` 无边框 TextBox（预填并全选、聚焦），Enter/失焦提交、Esc 还原，空白保留原名；右键「重命名」同样行内编辑（先选中该分类）；原地换回 TextBlock，不重建胶囊。胶囊区水平 `ScrollViewer`（隐藏滚动条、滚轮横向滚动、选中/新建胶囊 `BringIntoView`）；右键分类胶囊 → 重命名/删除（点「删除分类」**立即删除，无确认框**；底栏上方浮出胶囊 Toast「已删除「xxx」 · 撤销」，5 秒自动消失，一次性 `DispatcherTimer` + 淡入/缩放/上浮动画，不常驻；点撤销按 `CategoryRemovalSnapshot` 恢复分类原位置与仍为未分类的受影响条目并保存、重新选中该分类；撤销失败/超上限显示提示 Toast；「应用」胶囊只显示未分类项）；**胶囊拖动排序**：自定义分类胶囊可拖（应用固定首位），拖动跟手 1:1 + 拾起缩放 1.06（`Tag="Drag"` 强调描边、ZIndex 100），其余胶囊 `BackEase` 实时让位，松手 `MoveCategory` + `ReorderCategoryChips` + FLIP 落定（被拖 BackEase 240ms，其余 PowerEase 190ms），未移动弹性归位，结束 250ms 内忽略 Click；拖动应用时悬停胶囊变实底白字（`Tag="Drop"`）、松手归类；搜索只在当前分类内过滤，切换分类时清空搜索框；**动画**：点击胶囊 `AnimateChipPop`（Scale 0.92→1 BackEase，240ms），切换/新建分类后 `AnimateCategorySwitchEntrance`（前 8 个可见应用格 Opacity+Scale+TranslateY 错峰入场，只动 RenderTransform/Opacity，尊重系统动画开关）；底栏左侧「＋（添加应用） ✎（管理）」，右侧「▶（运行） ⚙（系统设置） 🔒/🌙 | ↻/⏻」。`ReloadStartItems(rebuildTabs)` 在切换分类/排序/移除时只重绘网格不重建胶囊。`ReleaseVisualReferences` 同步清理胶囊/编辑/拖拽引用。

### 3.7 「所有应用」入口与只读分组视图（2026-12-21）

- **入口**：分类胶囊行 Row 0 改为两列 Grid（左 `*` 滚动胶囊 + 行尾 `＋`，右 `Auto` 固定 `AllAppsButton`：`SpCategoryAddStyle` 胶囊、Segoe Fluent `&#xE76C;` ChevronRight、ToolTip「所有应用」），胶囊再多按钮也固定最右。
- **数据**（`AllAppsCatalog`，Win32/Services）：只读扫描开始菜单 `Programs` 目录（用户 + 公共），保留文件夹结构；目录内所有 `.lnk/.url/.appref-ms` 均保留（含卸载/帮助/安装选项，与 Windows 原生一致），按文件夹名分组；**与文件夹同名的散落快捷方式丢弃**；仅 1 个子项的文件夹提升为独立项；文件夹内排序：同名主应用 → 普通 → 帮助 → 卸载（关键词排序）；顶层文件夹与独立项按名称混排；UWP 经 `InstalledAppCatalog` 取 `family!appId` 的打包项，跳过 `InstalledAppFilter` 隐藏噪音并按名字与扫描结果去重。`ScanDirectories` / `MergeFlatApps` 为纯函数可测（`AllAppsCatalogTests` 8 个）。
- **视图**：`StartPanelWindow` 第三种面板内视图 `AllAppsView`（`RootView`/`PickerView` 同级，不持久化、不改配置；旧 Picker 与底栏「＋」保留不动）：标题「← 所有应用 + N 项」、共享搜索框（placeholder 切「搜索所有应用...」）、纵向行列表（`SpAllAppsRowStyle` 40 高卡片 hover）：文件夹行图标为前 4 个子项 2×2 迷你图标、右侧 chevron（展开旋转 90°）；点击文件夹才展开，展开后缩进显示 `BuildAppTile(..., isPicker:true, compact:true)` 紧凑磁贴网格（图标 `root-8`，20ms 级一次性淡入+6→0 位移，170ms），可同时展开多个；点击应用/子项直接 `OpenPath` 启动并关闭面板。**字母分段（Windows 样式）**：`AllAppsCatalog.GroupItems` 把顶层项分成 A–Z 与末尾 `#` 段，段首显示小号半粗字母（非首段上间距 12px）；中文按拼音首字母归档并与英文同段、段内按 `zh-CN` 排序（如 A 段同时有「阿波罗工具」与 Alpha Tool）；数字/符号开头归 `#` 段排最后。拼音首字母：GB2312 一级字表（3755 字，按拼音有序）+ GBK 码位边界表精确映射；一级字表外的二级/生僻汉字用 zh-CN 排序规则与 23 个拼音锚点字比较兜底（如「飓」→J、「淼」→M），其余无法归类的字符归 `#`。搜索时只显示有可见行的段首，清空恢复。搜索时匹配的文件夹自动展开并只显示匹配子项，清空后恢复手动展开态；Enter 启动首个可见项；Esc/返回按钮回根视图。**右键菜单**：独立应用行与展开后的子项磁贴：「打开 / 以管理员身份运行（同根视图规则）/ 打开文件所在位置（同根视图规则）/ 添加到开始菜单（已在开始菜单中时禁用并显示「已在开始菜单中」，打开菜单时动态刷新；添加成功用胶囊 Toast「已添加到开始菜单」，面板保持打开）」；文件夹行：「展开 / 收起」（搜索中禁用）。菜单打开/关闭与面板失焦联动复用 `WireContextMenuDismissTracking`；`_menuActionInvokedAt` 防止添加后误隐藏面板；`CategoryToast` 从 `RootView` 挪到外层内容 Grid 的 Row 1（`Margin` bottom 50 保持原来在底栏上方 8px 的位置），因此根视图/所有应用视图共用同一个 Toast。
- **图标与内存**：行图标/迷你图标/子项图标按需排队（`_allAppsPendingIcons`），滚动与展开时只对视口 ±140dip 内的可见项调用 `GetTransientIconForPathAsync`（面板本地 `_allAppsIconCache`，不污染全局 LRU），离开视图/关闭面板时 `ResetAllAppsState` 清空行树、队列、缓存并取消 CTS，`ShowRootView` 离开时触发 `requestMemoryTrim`。

### 3.8 Dock 悬停预览与 Aero Peek（2026-12-22）

- **悬停延时**：`DockPreviewHoverPolicy.HoverOpenDelayMs = 400`（对齐 Windows 任务栏缩略图 ~400ms 悬停延迟）；打开预览后再滑到别的运行应用 75ms 快切；离开 180ms 过桥宽限。
- **点击语义**：跟踪 `_activePopupOpenedByClick`。点击打开的预览，再点同一图标仍为收起；**悬停打开的预览**点击不再被吞掉——单窗口按普通点击激活/最小化，多窗口走 `DockManager.DecidePrimaryWindowAction`（活动窗口在前台则最小化，否则激活第一个未最小化窗口），与 Windows 任务栏一致。
- **Aero Peek（peekType 3）**：`WindowListPopup` 卡片/紧凑行悬停发出 `ThumbnailPeekStarted(hwnd)` / `ThumbnailPeekEnded` / `ThumbnailPeekCanceled`；`DockWindow` 在缩略图上停留 500ms 后经 `DwmPeekService.TrySetWindowPeek(true, targetHwnd, dockHwnd)` 调用 `dwmapi.dll` 序号 `#113`（`DwmpActivateLivePreview`，Win10+ 5 参数），透视该窗口。已在透视时跨到另一张缩略图立即切换（150ms 离开宽限覆盖卡片间隙）；点卡片/×/移出预览/关闭预览/隐藏 Dock/退出清理都会结束透视。
- **排除与开关**：`DockWindow`（`SourceInitialized`）与 `WindowListPopup`（`Show()` 后）设置 `DWMWA_EXCLUDED_FROM_PEEK (12) = 1` 保持透视时可见；启动前读取 `HKCU\Software\Microsoft\Windows\DWM\EnableAeroPeek`（缺省视为开启）；所有 DWM 调用 fail-soft 返回 false，不影响普通预览。
- **已知现象**：DWM 原生透视全系统生效，多显示器下其他屏会短暂显示桌面壁纸（Win10 蓝底），这是 Windows 原生 Aero Peek 行为，未做单屏隔离。
- **测试**：`DockPeekPolicyTests`（500ms 延迟、150ms 离开宽限、启动条件），全量 174 个测试通过。

### 3.9 Dock 胶囊滚轮切换虚拟桌面（2026-12-22）

- **触发**：鼠标停在 Dock 胶囊（`DockPill`）上滚动滚轮 → **上滚切到左侧（上一个）桌面，下滚切到右侧（下一个）桌面**，行为等同 `Ctrl+Win+←/→`；Windows 原生在首/尾桌面停止，不做循环。仅作用于 DeskGrid 自己的 Dock 胶囊，不响应原生任务栏。
- **捕获**：Dock 是 `WS_EX_NOACTIVATE`，WPF `MouseWheel` 在别的应用前台时不可靠，因此复用 `DesktopHostService` 常驻的 `WH_MOUSE_LL` 钩子（原用于空桌面双击与托盘 peek 点击）：回调里识别 `WM_MOUSEWHEEL`，取 `MSLLHOOKSTRUCT.pt` 屏幕坐标与 `mouseData >> 16` 带符号增量；忽略 `LLMHF_INJECTED` 注入事件；始终 `CallNextHookEx` 不吞事件；经 `BeginInvoke(DispatcherPriority.Input)` 抛 `GlobalMouseWheel` 事件到 UI 线程。
- **命中**：`App.OnGlobalMouseWheel` 先查 `_config.Dock.EnableWheelDesktopSwitch`，再遍历 `_dockWindows` 调 `DockWindow.IsScreenPointOnDockPill(x, y)`（实时 `DockPill` 物理矩形/缓存 `_cachedDockPillPhysicalRect`；`IsVisible && IsHitTestVisible` 且非软隐藏/托盘 peek/全屏隐藏；不用整个窗口，避开顶部 32 DIP headroom）。不在胶囊上则 `Reset()` 累积量。
- **策略**（`DockWheelSwitchPolicy` / `DockWheelSwitchAccumulator`，Core）：一格 ±120；触摸板等小增量累加到 120 才触发；滚动方向反转自然抵消；触发后消耗一格，余量保留；同一时间 300ms 冷却内吞掉（不排队），避免快速滑动连切多个桌面；`MapDirection` 正增量（上滚）→ `PreviousDesktop(-1)`，负增量 → `NextDesktop(+1)`。
- **切换**：`SystemShellActionService.SwitchVirtualDesktop(direction)` 用 `keybd_event` 依序按 `Win↓ → Ctrl↓ → ←/→↓↑ → Ctrl↑ → Win↑`（与该服务已有的 Win+R / Win+D / Win+B 模拟方式一致，无未公开 COM 依赖）。
- **设置**：`DockConfig.EnableWheelDesktopSwitch`（默认 `true`，旧配置缺省自动为 true；`FirstRunInitializer` 显式写入），设置 → Dock 栏「Dock 体验与动效」新增复选框 `WheelDesktopSwitchCheck`。
- **测试**：`DockWheelSwitchPolicyTests`（方向映射、小增量累积、300ms 冷却丢弃、反向抵消/Reset、默认值），全量 **179** 个通过。

---

## 4. 内存问题排查记录（2026-12-17）

用户反馈：运行一会内存从 ~30MB 涨到 70、140MB。实测用户运行的 `win-x64-standalone-3`（pid 19008）：WorkingSet ~143→165MB、Private ~183MB；空闲 CPU 低，RSS 偶发台阶波动。

诊断过程/结论：
- `dotnet-counters`（本机未安装诊断工具；另一台机子装在 `~/.dotnet-tools/`）：**托管 GC 堆仅 ~7.6MB**（gen0 106KB / gen1 763KB / gen2 5.8MB / LOH 1.2MB），`gc.heap.total_allocated ≈ 32–41 KB/s`，没有持续托管泄漏。
- `dotnet-gcdump` + `dotnet-dump`（`dumpheap -type StartPanelWindow` / `gcroot`）：堆里存在 **2 个已 `Close()`、gcroot 数为 0 的 `StartPanelWindow` 实例**（连同 TileEntry 列表等共 ~5KB 托管对象）。说明窗口 HWND 已销毁但对象未被回收；WPF 视觉树/位图背后的原生渲染资源随之滞留，因托管堆很小，gen2 GC 长时间不触发。
- GDI/USER 对象稳定（GDI 224 / USER 103），排除 GDI 句柄泄漏。
- 结论：主因是**关闭的开始面板（尤其是打开过 175 项"添加应用"选择页的实例）的 WPF 原生资源没被及时回收**，叠加无周期性工作集裁剪（对比 Lucent 2.x Tauri 版有 5 分钟定时裁剪 + 关闭弹窗后 1.5s 裁剪）。

已做修复（commit `0deea93`）：
1. `StartPanelWindow.ReleaseVisualReferences()`：`ClosePermanently()` 和 `OnWindowClosed` 清空 `PinnedPanel`/`PickerPanel` 子元素、`_rootEntries`/`_pickerEntries`/`_installedApps`。
2. `ShowRootView()` 从选择页返回时清空 `PickerPanel` 子元素与 `_pickerEntries`。
3. `App.ScheduleOverlayCleanup()`：`StartPanelWindow.Closed` 后 300ms 在后台线程 `GC.Collect(MaxGeneration, Forced, blocking:true, compacting:false)` → `GC.WaitForPendingFinalizers()` → 再 `GC.Collect` → `_memoryTrimmer.RequestTrim(200ms)`；1.5s 防抖。`_lastOverlayCleanupUtc` 在 UI 线程读写。
4. 开始/选择页图标请求改按实际 DIP 尺寸取最小像素桶（去掉 `Math.Max(64, ...)`）。
5. **待验证**：用户尚未反馈 `win-x64-standalone-4` 长时间内存表现。若仍上涨：下一步优先级（a）复用同一个 StartPanelWindow（隐藏而非 Close/重建）避免 WPF HwndSource 反复创建；（b）进一步缩小选择页图标加载（仅加载可视区/分页）；（c）排查 WPF/DWM 原生表面。
6. 追加优化（`a2911b6`，2026-12-18）：`ProcessMemoryTrimmer` 推迟被冷却期挡住的裁剪并在空闲时裁剪工作集；用户侧验证仍待做（同上）。

---

## 5. 下一步待办

### 5.1 第二步：拖到另一个应用上合并成文件夹（未实现，已评估）

目标（用户明确要求）：开始菜单网格里把一个图标拖到另一个图标上松手 → 合并成一个文件夹（像安卓/iOS）；点文件夹进入内页；能把文件夹里的应用拖出、把外部应用拖进；支持重命名/删除；不做文件夹嵌套（保持一层）。

建议实现路径（沿用现有代码结构）：
1. **数据模型** `StartMenuItem` 增加文件夹形态：如 `bool IsFolder` + `List<StartMenuItem> Children`（或 `Kind = Folder` 枚举；JSON 向下兼容，旧数据默认非文件夹/空 Children）。`StartMenuConfig.Items` 为根层；文件夹只允许一层（Sanitize 时过滤嵌套/空文件夹）。
2. **`StartMenuManager` 新操作**（+ 单测）：
   - `MergeIntoFolder(firstId, targetId)`（两顶层应用 → 新文件夹，id 新生成，DisplayName 默认「文件夹」或首个应用名；删除原两项并插入到目标位置；冲突时两者顺序）；
   - `RemoveItem(itemId)` 需支持根层/文件夹内子项查找；
   - `MoveItem(oldIndex, newIndex)` 仅根层；文件夹内排序用 `MoveChild(folderId, oldChildIndex, newChildIndex)`；
   - `MoveIntoFolder(itemId, folderId)` / `MoveOutOfFolder(folderId, childId, rootIndex)` / `RenameFolder(folderId, name)` / `RemoveFolderItem(folderId, childId)`；
   - 找到项的统一查找/定位函数，避免重复。
3. **UI**：
   - 文件夹格子：2×2 前 4 个子应用图标缩略（图标继续走缓存加载），名字用文件夹名；空文件夹不允许存在；
   - 点击文件夹进入内页：可在 `StartPanelWindow` 现有 `RootView`/`PickerView` 切换模式旁加第三种视图（或根视图内切换一个 `FolderView`），顶部「← 文件夹名」返回，网格、搜索、拖拽、右键移除复用根视图逻辑（把当前视图层级的 `Items` 列表抽象出来）；
   - 拖拽：在现有 `OnRootTileMousePress/Move/Up` 和 `ComputeFinalIndex` 基础上增加**合并区域判定**：指针在某个非自身格子的中心区域（例如中心 50% 区域）停留约 350ms 或直接松手 → 显示"合并"高亮（目标格子放大/环状强调，替换掉插入胶囊），松手调用 `MergeIntoFolder`；在格子边缘/空隙仍按现有插入排序；文件夹上松手：把应用加入该文件夹；文件夹内页里拖到返回区/空白处移回根层。注意要保持 `_isDragging` 期间不触发失焦关闭，动画复用 `AnimateTransformTo`/`AnimatePreviewsToRest`。
   - 右键菜单：文件夹「重命名…」「移除文件夹」；子项「移出文件夹 / 移除」。
4. **测试**：新增 `StartMenuManagerTests` 文件夹相关单测（合并、移动进出、排序、删除、Sanitize 兼容、JSON 往返），并跑全量测试。

### 5.2 偏好设置里加开始菜单自定义（✅ 已实现，2026-12-18）

已落地：设置 → 开始菜单（原生开始菜单开关 `UseCustomStartPanel` + 图标大小滑条 20–44，`IconSize` 经 `ClampIconSize`/`Sanitize` 钳制，含 4 个新增单测）。实现细节见 §3.6。

### 5.3 其他可选改进

- ~~`InstalledAppCatalog` 过滤 `.chm/.txt` 等帮助/卸载类链接~~（已实现于 `f600f9a`，见 §3.6）；分类排序（常见应用优先）仍为可选改进。
- 开始面板 `SyncLiveState()` 目前仅在 `App` 各处 `_controlCenterWindow?.SyncLiveState()` 后调用，处于可见且根视图时重载列表；若以后复用面板需更细粒度。
- 用户此前询问过 Lucent vs Lucent-Obsidian（旧版 Tauri/WebView2 与新版原生 Rust）内存差异；与本仓库无直接代码关联，仅作背景：Lucent 2.x 有每 5 分钟 `SetProcessWorkingSetSizeEx` / `EmptyWorkingSet` 定时裁剪 + 弹窗关闭销毁 WebView2 + V8 堆 48MB 限制，主进程小但 WebView2 子进程另计；本仓库可借鉴周期性裁剪/空闲释放（见 §4 后续）。

---

## 6. 已知坑 / 注意事项（给接手的 AI）
- **Dock 玻璃鼓包动效（分支 `dock-glass-wave`，2026-12-18）**：Dock 背景不再由 `DockOuterShadowRim/DockInnerShadowRim/DockShadowBackdrop/DockSheenBorder/DockPill` 的静态 Border 绘制，改由 `Controls/DockGlassSurface`（`FrameworkElement`，`IsHitTestVisible=False`）用 `StreamGeometry` 每帧生成轮廓：胶囊朝向屏幕内侧的边在指针位置叠加 raised-cosine 凸起（`DockGlassWaveCalculator`，幅度 `10*DockScale`、半宽 `84*DockScale`），中心与幅度由 `DockGlassWaveDynamics` 二阶弹簧驱动（进入时中心瞬间落在光标下、幅度回弹约 8%，离开平滑回落）；带同形状外/内阴影描边、随轮廓裁剪的对角高光、鼓包处径向高光与 1px 玻璃描边（支持拖入文件时的强调色边框 `DockGlassSurface.BorderBrush`）。`DockLayoutMetrics.ComputeTopBufferHeight` 已把 `ComputeHeadroom` 计入朝向屏幕内侧的缓冲（`TopBufferHeight` 恒为四边的内侧缓冲），防鼓包被窗口边缘裁切。动画只在变化时订阅 `CompositionTarget.Rendering`，静止后仅当指针悬停保留 160ms 轻量 watchdog，离开后 CPU 为 0%。`DockPill` 保留为透明命中/内容容器（`TryGetElementPhysicalBounds` 与右键菜单仍依赖它）。只改轮廓与高光，不做桌面折射。
- **安全退出卡住排查（2026-12-21）**：旧流程 `ShutdownSafely()` 在 UI 线程、`Shutdown()` 之前同步执行 `SafeRestoreSystemState()`，其中的 `TaskbarService.RestoreIfHidden()` 会抢 `TaskbarService._lock` 并同步调用 Explorer（`SHAppBarMessage`/`ShowWindow`/`SetWindowPos`）。Explorer 忙或卡住时 UI 线程被永久挂起（窗口保留在最后画面）；若此时每秒一次的 `EnforceHiddenTick` 定时器正持锁调 `SetWindowPos(Shell_TrayWnd)`，还会与 Explorer 形成死锁环。`OnExit` 里 `_taskbarService.Dispose()` 在 UI 线程再次抢同一把锁，`_trayController.Dispose()` → `Shell_NotifyIcon(NIM_DELETE)` 也是同步 Explorer 调用，且 `OnExit` 的大量 Dispose 无 try/catch。修复：`ShutdownSafely()` 幂等，UI 线程只做无锁清理（`StopBackgroundServicesBeforeExit` + 新增 `TaskbarService.RequestExitRestore()` 置退出标志并停强制隐藏定时器，`EnforceHiddenTick`/`HideTaskbar` 检查该标志）后立即 `Shutdown()` 关窗；阻塞的 `RestoreIfHidden` + `SetIconsVisible(true)` 挪到后台 `Task.Run(RestoreSystemStateCore)`，`OnExit` 在窗口已关闭后最多等 1200ms，超时保留 `taskbar_hidden.flag` 供下次启动恢复（不再在 UI 线程 Dispose `_taskbarService`）；`OnExit` 所有清理包 try/catch 并保证 `base.OnExit`；`NativeTrayIcon.Dispose` 的 `NIM_DELETE` 放到线程池最多等 300ms；`ProcessExit` 只做 400ms 有界等待；`DispatcherUnhandledException` 的恢复也改为后台执行不阻塞 UI。后续补充：托盘菜单「安全退出」改为等 `ContextMenu.Closed` 真正触发后再调用 `_onExit()`，并在点击时先 `SystemShellActionService.HideWindowImmediately(popupHwnd)`（Win32 `ShowWindow(SW_HIDE)` + `SetWindowPos(SWP_HIDEWINDOW)`）同步隐藏 Popup，避免菜单在退出阻塞期间残留 ~1 秒。
- **构建环境**：.NET 10 SDK 装在 `C:\Program Files\dotnet`（已在 PATH，直接 `dotnet`）；系统另有 .NET 6/8 运行时。 
- **publish 目标目录被占用**：用户可能正在运行旧的 `DeskGrid.exe`，`dotnet publish` 到同一 `-o` 目录会 `GenerateBundle` 失败；始终换新目录（`publish/win-x64-standalone-N`）。
- **单实例互斥**：`Local\DeskGrid_SingleInstance_Mutex_v1`，旧进程在跑时新 exe 会弹"DeskGrid 已在后台运行"。
- **开始按钮位置**：Dock XAML 里 `StartMenuButton` 已从 `SystemIconsPanel` 移到 `QuickToolsPanel` 第一个；QuickTools 计数从 3/4 改为 4/5，System 组 3/2 改为 2/1（`DockWindow.ComputeCurrentLayoutMetrics`），改布局时别忘同步 `DockLayoutMetrics` 的计数。
- **不要将开始菜单按钮改回右边**，也不要把开始面板改回贴左（用户明确纠偏过）。
- **WPF 触发器中不能用 Setter TargetName 指向模板内部命名的 `ScaleTransform`**（MC4111）；按下缩放用窗口资源 `SpTilePressScale` + Setter TargetName="Bd" Property="RenderTransform" 实现。
- **BackEase / PowerEase 反向动画要分离 Freezable 实例**（`AnimateTransformTo` 里 `MakeEase()` 每次新建）；改动画前先 `BeginAnimation(prop, null)` 并把当前动画值写回 base，否则会跳。
- **拖拽期间 Dock 的 `Deactivated` 不能隐藏面板**（`_isDragging` 等保护）；拖拽结束 250ms 内忽略 Click 防误启动。
- **配置 JSON 属性名** camelCase（见 `%APPDATA%\DeskGrid\config.json`）；`ConfigService.Save` 会校验 `Sanitize`，新字段必须在那里容错。
- 主题/材质：Win10 走 `DwmBackdropService.ApplyWin10AcrylicFallback`，Win11 走 `DWMWA_SYSTEMBACKDROP_TYPE`；`ApplyAcrylicPopupChrome` 是 ControlCenter 与开始面板共用的 Chrome 设置。
- 本地 UI 调试时直接运行 exe 会隐藏原生任务栏；通过托盘「安全退出」恢复；若进程异常退出，`taskbar_hidden.flag` 会在下次启动恢复。
- `publish/` 不在 git 跟踪中；`bin/` `obj/` 也已忽略。
- **测试命令**：`"$HOME/.dotnet/dotnet.exe" run --project tests/DeskGrid.Tests/DeskGrid.Tests.csproj -c Release --no-build`（本机 SDK 在 `C:\Users\V02141\.dotnet`，PATH 里的 `dotnet` 无 SDK）；当前 **174** 个测试（2026-12-22 实测全过）。
