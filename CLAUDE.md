# DeskGrid（本地定制分支）— AI 接手说明

这是从 [JINGSEN11/DeskGrid](https://github.com/JINGSEN11/DeskGrid) v0.3.6（MIT）fork 出来的本地定制版，核心工作分支是 **`start-panel`**。

**接手前先读这两个文件：**
- [DEVLOG.md](DEVLOG.md) — 开发日志、当前进展、已完成/未完成、设计决策、已知坑
- [FILE_INDEX.md](FILE_INDEX.md) — 文件索引（每个文件干什么、关键符号、改动点）

## 一句话现状

原生 WPF Dock 基础上新增了**自制开始面板**（独立应用列表、从已安装应用添加/移除、拖动排序带实时弹簧避让与液态玻璃浮起效果、运行按钮 + 电源四键 + 系统设置按钮、自定义分类标签（增/改/删分类、行内编辑命名、胶囊拖动排序、拖应用图标到胶囊标签归类，「应用」页只显示未分类应用，胶囊筛选条可横向滚动；点击回弹与网格入场动画；底栏左侧「＋ / 管理」，右侧「运行图标 + 系统设置 + 电源」；应用右键菜单（打开 / 以管理员身份运行 / 固定到任务栏 / 打开文件所在位置 / 行内重命名 / 从开始菜单移除））），并修复了开始面板关闭后的 WPF 原生内存滞留；开始菜单设置页已实现（原生开始菜单开关 + 图标大小 20–44）；Dock 胶囊上滚动鼠标滚轮可切换 Windows 虚拟桌面（上滚 = 左、下滚 = 右、不循环，设置 → Dock 栏可开关，`Dock.EnableWheelDesktopSwitch` 默认开）。**下一步待做：拖拽合并成文件夹（第二步）**。

## 环境与命令（重要）

- 系统：Windows 10 19045 x64；项目：C# / WPF / .NET 10（`net10.0-windows`），无第三方运行时依赖。
- .NET 10 SDK（10.0.405）在当前机器 `C:\Program Files\dotnet`，PATH 里的 `dotnet` 可直接使用（若在另一台机器上 SDK 在 `C:\Users\V02141\.dotnet`，则改用 `"$HOME/.dotnet/dotnet.exe"`）。
- 工作目录：`f:\gitclone\DeskGrid`（Git Bash 下 `/f/gitclone/DeskGrid`）。

```bash
# 构建（必须 0 warning / 0 error）
dotnet build DeskGrid.sln -c Release

# 测试（179 个，全部通过）
dotnet run --project tests/DeskGrid.Tests/DeskGrid.Tests.csproj -c Release --no-build

# 发布自包含单文件 exe（旧 exe 正在运行时换个新输出目录，否则 GenerateBundle 会失败）
dotnet publish src/DeskGrid.App/DeskGrid.App.csproj -c Release -r win-x64 \
  --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true \
  -p:EnableCompressionInSingleFile=true -p:PublishReadyToRun=false -p:DebugType=none -p:DebugSymbols=false \
  -o publish/win-x64-standalone-<new>
```

- 最新产物：`publish/win-x64-standalone-27/DeskGrid.exe`（~63MB，自包含单文件；`publish/` 被 .gitignore 忽略）。
- 上游状态：`main` / `origin/main` 已同步到 `upstream/main` `7920a46`（v0.3.8 + PR #2）；`start-panel` 已合并 `upstream/main`（`d0eb8a1`）。
- PR 分支：`pr/dock-peek-and-wheel-switch`（基于 `origin/main` `7920a46`，仅 cherry-pick `0d3f388` Aero Peek 与 `16500af` 滚轮切换虚拟桌面两个功能提交，对应 `71743d5`、`a7e667b`；不含 `fe02d45` / `09af90e` / `b07e929` 文档与配置更新提交；本地 179 测试通过，尚未 push）。
- 用户本机配置：`%APPDATA%\DeskGrid\config.json`（首次运行自动生成）。
- 改代码后先 build + 跑全部测试，再重新 publish 给用户试；提交只提交源码/测试/文档。

## 必须遵守的约束

1. **低内存优先**：不要用 `DropShadowEffect`、大位图、常驻动画循环；拖拽/面板动画是短时的，空闲 CPU 必须为 0%。关闭浮层要清引用并触发清理（见 DEVLOG 内存章节）。
2. **开始菜单列表与 Dock 固定项 (`Dock.PinnedItems`) 完全独立**，不要混用或自动同步。
3. **不改用户的数据/配置结构兼容性**：新字段必须能从旧 `config.json` 缺省加载，并在 `ConfigService.Sanitize` 做容错/裁剪。
4. **不要动 `DockWindow` 的原有拖拽/智能避让逻辑**，只通过现有回调接入开始面板。
5. UI 文案用简体中文（与现有新代码一致）；配色/圆角/玻璃材质跟随现有 Sp*/Cc* 主题 Brush 体系。
6. 不要自动 push；本地 commit 即可（commit 末尾保留 Co-Authored-By 行，见 git log）。
7. 设计类改动可先看用户级 skills：`gestures`（跟踪 1:1 / 松手弹性）、`animate`（ease-out/弹簧）、`make-interfaces-feel-better`（微细节）、`frontend-design`。
