非常感谢提交这个 PR！自定义开始面板的交互和毛玻璃质感做得很用心，457fce4 对 Win10 托盘的降级修复也精准踩中了 v0.3.7 的兼容问题，而且零第三方依赖，非常契合 DeskGrid 的轻量路线 🙌

我拉到本地做了一轮 Review，顺手帮你把 70MB 内存飙升可能的原因 定位出来了，整理成清单方便你逐项排查：

1. 70MB 内存飙升的 3 个主因
底层 ShellIconService 的句柄释放是正常的，飙升主要是打开「添加应用（Picker）」时以下三点叠加导致的：

 Picker 无虚拟化 + 后台队列无法取消（最大头，瞬时 +30~50MB）
PickerPanel（WrapPanel）会一次性渲染 150–400+ 个应用的完整控件树并全量派发图标提取。
ShellIconService 投递 STA 队列时传的是 CancellationToken.None，关窗后排队任务仍在后台跑完，还会挤掉 Dock 的热缓存；200% DPI 下还会触发 256×256 SHIL_JUMBO 进入 LOH。
改法建议：Picker 改为按视口懒加载/虚拟化 + 限制并发；图标上限锁 48px 且不写入全局 LRU；给 STA 队列补上 CancellationToken 支持关窗即取消。
 InstalledAppCatalog 使用了 dynamic + Shell.Application（常驻 +15~30MB，GC 无法回收）
dynamic 会拉起 Microsoft.CSharp / DLR 常驻；Shell.Application 在 Task.Run（MTA）里跑会触发跨套间封送并常驻大量 Shell 原生 DLL。
改法建议：去掉 dynamic，改用 SHGetKnownFolderItem(FOLDERID_AppsFolder) + IEnumShellItems 并在短生命周期 STA 线程上枚举。
 清理策略与冷却期冲突
ScheduleOverlayCleanup() 连续两次 blocking: true 全量 GC 易导致关窗掉帧，且容易撞上 ProcessMemoryTrimmer 的 15s 冷却期；OnBrowseClick 关闭文件框后也缺一次 Trim。
改法建议：上面两点修完后去掉每次关窗的阻塞式 GC，仅在关闭 Picker / OpenFileDialog 后按需轻量 Trim 即可。
2. 合入前建议补齐的两个架构点（P0）
 增加配置开关，保留原生开始菜单：目前直接替换了原生开始按钮且移到最左侧，建议加个 StartMenu.UseCustomStartPanel 开关让用户自由切换。
 多屏混合 DPI & 左/右 Dock 定位：PositionNearDock() 在新窗体尚处主屏 DPI 时用了副屏 TransformFromDevice，不同缩放比下会弹错屏；另外目前只处理了上下停靠。建议参考 ControlCenterWindow / SystemTrayPopupWindow 传入 anchorDockPill 复用四边锚定逻辑。
咱们优先把 内存 和 功能开关 这两块搞定，多屏定位如果你没精力，也可以先推上来我接着一起补完！