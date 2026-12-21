# 规划：开始面板分类标签改版（胶囊筛选条）

> 分支：`start-panel` · 日期：2026-12-20
> 状态：迭代 1 + 迭代 2（含 2.1–2.5 修正）均已实施并验证：构建 0 警告 / 0 错误，156 测试通过，已发布 `publish/win-x64-standalone-16/DeskGrid.exe`（见 §6）
> 关联文档：[DEVLOG.md](../DEVLOG.md) · [FILE_INDEX.md](../FILE_INDEX.md)

## 1. 背景与目标

上一版分类页签采用「凸形双色页签栏」：深色页签条 + 选中页签与内容区共享浅色底块，同时把「移除 / 添加」按钮放在页签条右侧。审查发现：

- 浅色主题未选中页签文字沿用近白色（几乎不可见）；深色主题「＋新建分类」图标未设前景色（继承黑色，几乎不可见）。
- 选中页签与内容区是两层半透明叠加，合成色差不一致，接缝可见；内圆角不同心。
- 页签是横向 `StackPanel` 且无滚动/裁剪，最多 8 个分类时必然溢出，并与右侧按钮重叠。
- 页签是 `Border`，无 hover / pressed 状态、不可键盘聚焦；选中切换字重导致宽度抖动。
- 「添加应用」「移除」与分类标签同处一行，争夺宽度。

目标：**推翻「凸形双色页签」，改为安静的胶囊筛选条**；分类导航只占一条轻量行，网格与图标回到视觉主体；按钮移位彻底消除拥挤；保持低内存约束（无 `DropShadowEffect`、无常驻动画）。

## 2. 最终设计（已与用户确认）

### 2.1 布局（600×500）

```
┌──────────────────────────────────────────────────────┐
│  🔍 搜索应用...                                       │  ← 搜索框（不变，38 高）
│  ( 应用 ) ( 工作 ) ( 游戏 )                  ( ＋ )   │  ← 胶囊行 32 高；＋ 固定最右
│   ┌────┐ ┌────┐ ┌────┐ ┌────┐ ...                    │  ← 网格直接放在玻璃面上
│   └────┘ └────┘ └────┘ └────┘                        │
│  ──────────────────────────────────────────────────  │
│  [运行] │ [＋ 添加应用] [✎]        [⚙][🔒][🌙] | [↻][⏻] │  ← 底栏
└──────────────────────────────────────────────────────┘
```

- 删除：深色页签条、内容区着色底块（`SpTabStripBrush` / `SpTabActiveBrush` 等旧 token 一并移除）。
- `WrapPanel` 增加内边距 `6,4,4,4`，首列图标不贴边；网格仍为 8 列。

### 2.2 分类胶囊规格

- 控件：`RadioButton`（同一 `GroupName`），模板触发器驱动全部状态；可键盘聚焦、方向键切换。
- 尺寸：高 32、全圆角 16、左右内边距 14、胶囊间距 6、字号 12.5、名称 `MaxWidth=152`（可完整显示 12 个汉字）超长省略 + Tooltip。
- **选中不换字重**，避免页签宽度变化推动整行横移。

| 状态 | 深色主题 | 浅色主题 |
|---|---|---|
| 未选中 | `SpCardBrush` 底 + `SpCardBorderBrush` 边 + `SpTextSecondaryBrush` 字 | 同 token 体系（浅色对应值） |
| 悬停 | `SpCardHoverBrush` 底 + `SpTextPrimaryBrush` 字 | 同左 |
| 选中（`IsChecked`） | `SpChipActiveBrush`（`#330A84FF`）+ `SpChipActiveBorderBrush`（`#730A84FF`）+ 主文字 | 同左 |
| 键盘焦点 | 边框 `SpChipActiveBorderBrush` | 同左 |
| 拖拽悬停（`Tag="Drop"`） | `SpChipDropBrush` 实底 `#0A84FF` + 白字 | `#0068D1` 实底 + 白字 |
| 按下 | `Opactiy 0.8` | 同左 |

- 新增主题 token：`SpChipActiveBrush`、`SpChipActiveBorderBrush`、`SpChipDropBrush`（`ThemeBrushSet` 中 `ChipActive` / `ChipActiveBorder` / `ChipDrop`）。

### 2.3 按钮位置（方案 A）

- 底栏左侧：`[运行] │ [＋ 添加应用] [管理]`，右侧电源/设置组不变。
  - 「添加应用」沿用 `SpFooterButtonStyle`，文案「添加应用」，图标 `E710`。
  - 「移除」改为**「管理」**：铅笔图标 `E70F`，Tooltip「管理应用」/ 激活时「完成管理」；激活态改为强调色浅底 + 强调色描边（不再用危险红），删除角标仍为红色。样式 `SpRemoveModeToggleStyle` 改名/重做为 `SpManageToggleStyle`（32×32，圆角 8）。
- 顶部不再有添加/移除按钮，分类行只属于分类。
- 新建分类「＋」：固定在胶囊行最右的 32×32 圆形玻璃按钮（`SpCategoryAddStyle`，图标 `E710`，Tooltip「新建分类」），不随胶囊滚动消失；达到 8 个上限时沿用现有提示。

### 2.4 交互

- 点击胶囊切换分类：**只重绘网格、不重建胶囊**，焦点留在胶囊；**清空搜索框**；选中胶囊 `BringIntoView` 自动滚入视野。
- 胶囊区水平滚动：`ScrollViewer` 隐藏滚动条，鼠标滚轮在胶囊区时横向滚动；溢出时自然裁剪在固定「＋」按钮左侧。
- 右键分类胶囊：主题化菜单「重命名…」「删除分类」（沿用现有弹窗/确认逻辑）；Tooltip 显示完整名称 +「右键：重命名 / 删除」。
- 新建分类：输入名称 → 追加末尾并自动选中、滚入视野。
- 拖拽归类：指针悬停胶囊 → 胶囊切 `Tag="Drop"` 高亮（实底白字），网格预览归位；离开恢复排序预览；松手调用 `MoveItemToCategory`；Esc 取消；松手后清除所有胶囊的 `Drop` 标记。
- 空状态文案：
  - 「应用」页：「还没有应用。点击下方「添加应用」选择已安装的应用或浏览文件，也可以用鼠标拖动图标调整顺序。」
  - 自定义分类页：「这个分类还没有应用。切到「应用」页，把应用拖到上方的分类标签即可归类。」
- 无新增过渡动画；主题切换由资源引用/模板触发器自动跟随。

## 3. 技术改动清单

### 3.1 `src/DeskGrid.App/Views/StartPanelWindow.xaml`

1. 新增样式：`SpCategoryChipStyle`（RadioButton 胶囊）、`SpCategoryAddStyle`（圆形 ＋ 按钮）。
2. `SpRemoveModeToggleStyle` → `SpManageToggleStyle`（32×32、铅笔管理态强调色高亮）。
3. `RootView`：
   - Row 0 改为 `Grid`（`*` + `Auto`）：左 `ScrollViewer(CategoryTabScrollViewer)` 包 `StackPanel(CategoryTabPanel)`，右固定 `AddCategoryButton`。
   - Row 1 去掉着色 `Border`，`ScrollViewer` 直接承载 `WrapPanel`（加 Margin）与空提示。
   - Row 2 左侧改为 `StackPanel`：运行按钮 + 分隔线 + 添加应用按钮 + 管理切换按钮。

### 3.2 `src/DeskGrid.App/Views/StartPanelWindow.xaml.cs`

1. `ThemeBrushSet`：移除 `TabStrip/TabActive/TabText/TabDrop`，新增 `ChipActive/ChipActiveBorder/ChipDrop`；`ApplyThemeResources` 同步。
2. `CategoryTabRef` 简化为 `{ RadioButton Chip; string? CategoryId }`；移除 `IsAddTab` / `IsDropTarget`。
3. `ReloadStartItems(bool rebuildTabs = true)`：切换分类 / 排序 / 移除应用时传 `false`，只重绘网格，避免胶囊闪烁与焦点丢失；分类增删改名、打开面板、`SyncLiveState` 重建胶囊。
4. `RebuildCategoryTabs`：校验 `_selectedCategoryId` 仍存在否则回退 `null`；构建「应用」+ 各分类胶囊；不再构建尾部 ＋ 页签；末尾调用 `ScrollSelectedChipIntoView()`。
5. `AddCategoryChip` / `UpdateCategoryChipSelection` 替代原 `AddCategoryTab` / `ApplyCategorySelection`；删除手写画刷赋值逻辑。
6. 拖拽高亮：`SetDragTabHighlight(CategoryTabRef?)` 通过 `Chip.Tag = "Drop"` 切换；`UpdateDrag`、`OnRootTileMouseUp`、`CleanupDrag`、`FindDropTabAt` 同步改用 `Chip`。
7. 新增 `OnCategoryTabsMouseWheel`（滚轮横向滚动）、`ScrollSelectedChipIntoView`；`OnAddCategoryTabClick` 适配 XAML `Click` 签名。
8. `SelectCategoryTab`：更新 `_selectedCategoryId` → 清空搜索框 → 更新选中态 → `ReloadStartItems(rebuildTabs: false)` → 滚入视野。
9. 管理模式：`SetRemoveMode` / `ResetRemoveModeState` 更新 Tooltip 为「完成管理 / 管理应用」。
10. `ApplyFilter` 空状态文案更新。
11. `ShowCategoryPrompt`：`InputPromptDialog` 设 `Owner = this`、`WindowStartupLocation = CenterOwner`、传入最大长度 12。

### 3.3 小纰漏修复

- `src/DeskGrid.App/Views/InputPromptDialog.xaml.cs`：构造函数增加可选 `maxLength`，设置 `InputBox.MaxLength`（兼容现有调用）。
- `src/DeskGrid.Core/Services/ConfigService.cs` (`Sanitize`)：
  - 分类名 trim 后按 `StartMenuManager.MaxCategoryNameLength`（12）截断；
  - 空白或指向不存在分类的 `CategoryId` 统一置 `null`。

### 3.4 测试

- `tests/DeskGrid.Tests/StartMenuManagerTests.cs` 新增 1 个测试：`Sanitize` 截断超长分类名、空白 `CategoryId` 归 `null`。

### 3.5 文档

- 更新 `DEVLOG.md`、`FILE_INDEX.md`、`CLAUDE.md` 中关于分类页签的描述（凸形双色 → 胶囊筛选条；按钮位置；管理按钮）。

## 4. 验收标准

- [ ] `dotnet build DeskGrid.sln -c Release`：0 warning / 0 error。
- [ ] 全量测试通过（预计 153 个）。
- [ ] 深浅主题下：所有分类胶囊文字可读；选中态、hover、按下、键盘焦点可辨。
- [ ] 8 个 12 字分类：胶囊可横向滚动（滚轮），不遮挡右侧固定「＋」按钮，选中/新建胶囊自动滚入视野。
- [ ] 点击胶囊切换分类时搜索框清空、网格更新、胶囊不重建/不抖动。
- [ ] 右键胶囊可重命名/删除；输入框出现在面板正上方，最多输入 12 字；删除后应用回到「应用」页。
- [ ] 拖动应用到胶囊：胶囊实底白字高亮；松手归类；离开恢复预览；Esc 取消。
- [ ] 底栏：运行 │ 添加应用 / 管理（铅笔图标，激活态强调色浅底）；管理模式下点红色角标可移除；添加/移除按钮不再出现在顶部分类行。
- [ ] 重新发布 `publish/win-x64-standalone-10/DeskGrid.exe`。

## 6. 迭代 2（2026-12-20，已确认）

> 迭代 2.5 变更：分类数达到 8 个上限时不再弹 MessageBox（会因失焦把面板关掉），改为复用同一胶囊 Toast 提示「最多只能创建 8 个分类」（无撤销按钮，约 3 秒自动消失）。

> 迭代 2.4 变更：删除分类改为**无确认框立即删除 + 胶囊 Toast 撤销**（底栏上方居中：「已删除「xxx」 · 撤销」，5 秒自动消失，淡入/缩放/上浮短动画；一次性 `DispatcherTimer`，隐藏/关闭/新 Toast 时清理；`RemoveCategoryWithSnapshot`/`RestoreCategory` 恢复分类原位置与仍未分类的受影响条目并保存，撤销后自动选中恢复的分类；满 8 个分类上限时提示无法撤销）。

> 迭代 2.3 修正：① 右键「删除分类」确认框不再被菜单 `Closed` 的失焦隐藏顶掉：删除期间置 `_isModalOpen`、确认框指定 Owner=面板、菜单 `Closed` 的失焦关闭延后到 Dispatcher Background 并检查 `_isModalOpen`/`_editingCategoryId`；② 再次点击当前已选中的自定义分类胶囊触发行内重命名（名字全选），Tooltip 改为「再次点击重命名 · 右键更多」。

> 迭代 2.2 修正：点击胶囊的 duang 改为只动画模板里的胶囊底 `Bd`（缩放 0.86/0.90 → 1.14/1.08 → 0.955/0.98 → 1，380ms 关键帧）与强调色光晕 `Halo`（缩放 0.88 → 1.18 → 1，透明度 0 → 0.9 → 0），文字 `ContentPresenter` 作为同级不参与缩放，避免字形被压扁/发糊/变粗；胶囊行 ScrollViewer 四周留 4/5px 给光晕溢出。

> 迭代 2.1 修正：① 胶囊排序松手后的 FLIP 改为按「静止槽位 + 当前视觉偏移」记录松手位置，并在测量新槽位前清掉旧 RenderTransform（修复从原位置跳入的割裂感）；② 底栏添加应用改为纯 `＋` 图标按钮（`SpFooterIconButtonStyle`，32×32，Tooltip 保留「添加已安装的应用」）。

在迭代 1 基础上增加：

1. **点击切换动画（A+B）**
   - A：点击胶囊时胶囊做一次 `Scale 0.92 → 1` 的 `BackEase`（Amplitude 0.38，约 240ms）回弹；`RenderTransformOrigin=0.5,0.5`，播完清动画并恢复 Identity。
   - B：切换分类/新建分类后，前 8 个可见应用格依次入场（`Opacity 0→1` 160ms + `Scale 0.92→1` `BackEase` 230ms + `TranslateY 6→0` 200ms，错峰 14ms）；只走 `RenderTransform`/`Opacity`，不动布局；尊重 `SystemParameters.ClientAreaAnimation`；与拖拽冲突时由 `EnsureTranslate`/清动画接管。
2. **行内新建 / 重命名分类（取消弹窗）**
   - 点「＋」：直接创建默认名（「新分类」/「新分类 N」）的分类胶囊并选中，胶囊内切换为无边框 `TextBox`（预填默认名、全选、聚焦），Enter 或失焦提交、Esc 还原原名；空白提交保持原名；不重建胶囊（原地换回 `TextBlock`），避免点击其他胶囊时丢事件。
   - 右键「重命名…」同样进入行内编辑（先选中该分类）。
   - 删除分类仍用现有确认框。`InputPromptDialog` 不再被分类功能使用（恢复原样）。
   - 行内编辑时 Esc 取消编辑而不是关闭面板；空格手动插入避免触发 RadioButton 切换；输入受 12 字 `MaxLength` 限制。
3. **分类胶囊拖动排序 + duang**
   - 仅自定义分类胶囊可拖（「应用」固定首位）；超过 6px 进入拖动。
   - 拖动中胶囊跟手 1:1 平移并弹性放大到 1.06（拾起 `BackEase`），`Tag="Drag"` 显示强调色描边，提升 ZIndex；其余胶囊按目标顺序实时让位（`TranslateTransform` + `BackEase` 过冲，可重定向）。
   - 松手：调用新增的 `StartMenuManager.MoveCategory(oldIndex, newIndex)`（持久化 + 测试）；视觉上原地重排子元素并做 FLIP 落定（被拖胶囊 `BackEase` 240ms 弹入＋缩放回到 1，其余 `PowerEase` 190ms 回正）；未移动/取消则弹性归位。
   - 拖动结束 250ms 内忽略 Click 防误切换；`ReloadStartItems`、`HidePanel`、`ClosePermanently`、Esc 均会正确提交/取消编辑与拖拽。

新增测试：`MoveCategory_ReordersAndClampsAndPersists`（合计 154 个）。

## 5. 不做的事（本次范围外）

- 不改变 `StartMenuManager.MoveItemToCategory` 的落位语义（仍保持全局顺序，不强制追加到末尾）。
- 不重绘 `InputPromptDialog` / `MessageBox` 的整体视觉风格（仅修 Owner / 居中 / 长度限制）。
- 不改 Dock、数据模型字段、配置文件结构；不引入任何阴影特效或常驻动画。
