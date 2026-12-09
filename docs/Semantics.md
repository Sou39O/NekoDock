# NekoDock 语义索引

- 检索概念：`rg -nF '"<id>":' docs/Semantics.md`
- 跳转源码：`rg -nF 'S39O-<id>:' .`
- 校验门禁：`node "$HOME\.local\bin\semantics-check.mjs" .`

"app-lifecycle": 应用启动、单实例互斥、O(1) 零分配钩子热路径、系统托盘与后台统计录制引擎调度入口。实现单实例防重、加载配置与历史统计、预建监控键字典实现零 LINQ 分配热路径、多显示器复位、托盘 Logo 图标与 Ctrl+Alt+P 穿透提示。原理是在配置变更时原子重建 _monitoredLookup 哈希表并展开通用修饰键，使钩子回调保持 O(1) 查表开销。
  @RULE 退出前必须依次释放 InputHook、调用 StatsAndRecorder.Dispose 强制落盘统计、释放 NotifyIcon 与 Mutex。
  @REL input-hook
  @REL stats-recorder
  @REL overlay-window
  @REL settings-window

"input-hook": Win32 低级键盘与鼠标全局钩子模块，提供零延迟按下与松开事件流及一次性按键录制。实现 WH_KEYBOARD_LL 与 WH_MOUSE_LL 捕获、长按连发去重、全局穿透快捷键检测与防误录延迟录制。原理是用 HashSet 缓存当前按住的虚拟键码，仅在状态首次翻转时触发事件并立刻调用 CallNextHookEx 放行系统输入链。
  @RULE 钩子委托实例必须保存在类字段中直至 Dispose，不得传局部临时委托以防 GC 回收崩溃。
  @TRAP 录制模式下鼠标左键点击录制按钮本身会触发 WM_LBUTTONDOWN，必须保留 220ms 缓冲期避免误录左键。
  @REL keycode-catalog

"keycode-catalog": Win32 虚拟键码到键帽短标签、推荐宽度倍数与修饰键匹配的静态字典。实现键盘功能键、字母数字、小键盘、鼠标五键的默认展示元数据与左右修饰键兼容匹配。原理是按常见机械键盘键帽比例预置宽幅倍数，并在匹配阶段将通用修饰键映射至左右独立硬件键码。
  @REL input-hook
  @REL app-config

"kps-tier": 音游 COMBO 风格 KPS 档位与打击感特效参数表。实现按人体工学亚线性曲线（单键 3/5/7/9/11/13，四键 5/8/12/15/19/22）或用户自定义 6 档阈值计算速度等级，并返回对应极光画刷、辉光半径、弹射缩放倍率、冲击倾角与微震幅度。原理是用 f(k)=1+0.40*ln(k)+0.14*(sqrt(k)-1) 避免多指线性膨胀，且所有画刷在静态构造期冻结。
  @RULE 单键基线阈值固定为 3/5/7/9/11/13，自定义输入满 6 个正整数时优先覆盖自动曲线，所有画刷必须 Freeze。
  @REL overlay-window
  @REL stats-recorder

"layout-engine": 独立按键分布几何布局引擎，消除大背景底托后直接计算每个键帽的精确桌面坐标。实现天然物理键盘错位排布、一字横排、竖排、多行网格与猫耳微弧阶梯五种分布形状。原理是内置标准 ANSI 物理键盘行列坐标表与鼠标独立区，针对已选子集自动压缩空行、防宽键重叠并归一化原点。
  @RULE 每次按键列表、间距或分布形状变更后必须通过 LayoutEngine.Compute 重新生成坐标，不得硬编码像素位置。
  @REL app-config
  @REL overlay-window

"stats-recorder": 后台全键盘与指定键双口径历史总计、可配置周期临时计数器、实时 KPS 速率、分布统计与毫秒级操作流录制引擎。实现指定键与全键盘双滑动窗口计数与峰值 KPS、临时计数器三种模式（本次启动手动清零、空闲 N 秒自动归零、近 N 分钟滑动时间窗）、可选全键盘或仅指定键录制、短按自动合并为单击的简化模式、按口径隔离的分布统计以及 JSON/CSV 导出。原理是用 Stopwatch 毫秒时钟维护滑动窗口与按下条目引用（在阈值内松开时原地合并为 CLICK），并用独立后台定时器每 2 秒节流写入 nekodock.stats.json。
  @RULE 所有计数与录制状态访问必须持有内部锁以保障钩子线程与 UI 线程并发安全。
  @REL app-config
  @REL app-lifecycle
  @REL settings-window

"window-interop": Windows 悬浮层扩展样式与程序化矢量托盘图标工具。实现不抢焦点置顶、动态切换鼠标穿透、隐藏任务栏与 Alt+Tab 占位以及 GDI+ 绘制猫耳星芒托盘图标。原理是通过 GetWindowLong 与 SetWindowLong 组合 WS_EX_TOOLWINDOW、WS_EX_NOACTIVATE、WS_EX_LAYERED 与 WS_EX_TRANSPARENT 位掩码，并用 SetWindowPos 维持 HWND_TOPMOST。
  @RULE 必须在 Window.SourceInitialized 之后调用，确保窗口句柄已创建。
  @TRAP 通过 Bitmap.GetHicon 创建的原生句柄必须在克隆托管 Icon 后立即 DestroyIcon 防止句柄泄漏。
  @REL overlay-window

"app-config": NekoDock 配置数据模型、分布形状与计数角标枚举、内置键位预设及绿色便携 JSON 持久化层。实现键位列表、分布形状、主题、独立猫耳与星芒装饰、实时操作流参数、缩放透明度与窗体坐标的自动记忆及坏配置兜底。原理是先探测程序同目录写权限以优先便携存储，不可写时自动回退至用户 AppData 目录。
  @RULE 加载配置时必须对缩放、透明度、键距、列数与操作流时长做范围钳制。
  @REL theme-palette
  @REL layout-engine
  @REL stats-recorder

"theme-palette": 四套 Gemini 极简猫萌系调色板定义中心，统一管理静息态与按下高对比态画刷。实现星夜极光猫、奶霜蜜桃猫、薄荷星芒猫与黑猫极简主题的猫耳、星芒与键帽配色。原理是所有 SolidColorBrush 与 LinearGradientBrush 在构建时立即 Freeze，消除跨帧渲染开销并保证未按下与按下具备高对比度反差。
  @RULE 所有画刷必须在构建阶段调用 Freeze 冻结。
  @REL keycap-vm
  @REL overlay-window

"keycap-vm": 独立猫萌机械键帽与实时操作流气泡视图模型。实现按下与松开时的零延迟画刷切换、3.5px 物理下沉位移、逐键迷你猫耳联动亮色、微型计数角标、星芒角标与自适应字号。原理是直接暴露依赖 IsPressed 的只读计算属性并在状态翻转时一次性广播通知，避免时间动画引入视觉延迟。
  @RULE 按下状态反馈不得引入慢速补间延迟，必须随 IsPressed 翻转即时生效。
  @REL theme-palette
  @REL overlay-window

"overlay-window": 无大底托独立猫萌键帽悬浮主窗口。实现顶部左侧音游 COMBO 打击感大号 KPS 仪表、顶部中右侧斜切右下流光平行四边形左右进出向上渐隐倒瀑布、独立猫萌键帽画布、底部精简双统计胶囊与全自绘暗色右键菜单。原理是钩子回调经 DispatcherPriority.Send 派发零延迟翻转键帽状态并触发 BackEase COMBO 打击弹跳，同时用固定 154px 顶部舞台配显隐坐标补偿消除气泡流对键帽位置的位移影响。
  @RULE 窗口恢复坐标时必须按屏幕工作区做边界钳制，且右键菜单必须应用自绘 NekoContextMenu 样式不得回退系统白框。
  @REL keycap-vm
  @REL kps-tier
  @REL layout-engine
  @REL window-interop
  @REL stats-recorder

"settings-window": Keyviz 风格六栏动画设置中心，承载按键布局、外观配色、操作流录制、统计分布、窗口组件与关于页。实现全部自绘无白框暗色控件、切页淡入上浮动画、自由拖拽编辑联动、系统取色器自定义配色、多显示器选择、组件偏移微调、右下角 Gemini 娘透明剪影与关于页展示。原理是每项修改即时写回 AppConfig 联动主悬浮窗，且统计分布列表仅在统计页可见时重建以降低后台开销。
  @RULE 窗口关闭时必须停止统计刷新定时器、解绑录制事件并调用 InputHook.CancelCapture。
  @REL app-config
  @REL input-hook
  @REL stats-recorder
  @REL overlay-window
