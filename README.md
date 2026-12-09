<div align="center">

<img src="Assets/Images/nekodock-logo.png" alt="NekoDock Logo" width="112" />

# NekoDock

**零延迟、无大底托的 Windows「Gemini 猫萌系」桌面按键状态、COMBO 速率与操作流可视化小工具**

*Designed by Sou39O and Gemini* · [MIT License](LICENSE)

</div>

---

## ✨ 演示预览

<p align="center">
  <img src="docs/screenshots/overlay-demo.png" alt="NekoDock 悬浮实机效果" height="380" />
  &nbsp;&nbsp;
  <img src="docs/screenshots/settings-demo.png" alt="NekoDock 多栏设置中心" height="380" />
</p>

## 🚀 核心特性

- **0 延迟独立猫萌键帽**：基于 Win32 低级键鼠全局钩子（`WH_KEYBOARD_LL` / `WH_MOUSE_LL`），无大背景底托，按下瞬间物理下沉 + 高对比极光渐变 + 右上角四芒星点亮；支持为独立键帽戴上几何猫耳与微型计数角标。
- **6 种分布形状 & 自由拖拽编辑**：默认**天然物理键盘分布**（按真实键盘行列错位并自动压缩空行），另支持一字横排、猫耳微弧、多行网格、竖向侧条，以及**自定义自由拖拽编辑模式**（4px 网格磁吸对齐）。
- **音游 COMBO 打击感 KPS 仪表**：顶部左侧大号速度感 **Google Sans** 实时 KPS 读数，采用人体工学亚线性多指曲线（4 键自动落于 `5 / 8 / 12 / 15 / 19 / 22 KPS`，亦支持自定义 6 档阈值），不同档位触发渐进极光、弹射回弹与微震打击特效。
- **斜切右下流光倒瀑布操作流**：顶部中右侧半透明斜切平行四边形长条，左侧高速切入 + 右下流光扫过 + 向上渐隐 + 右侧流出消散，锁定高度绝不影响下方键帽位置。
- **双口径统计与毫秒级录制**：独立区分**仅指定键 / 全键盘**统计口径；支持历史总计（自动持久记忆）、可配置周期的临时计数器（本次启动 / 空闲自动归零 / 近 N 分钟滑动窗）、频次分布柱状图，以及操作流录制与 JSON / CSV 导出。
- **全自绘暗色多栏设置中心**：Keyviz 风格 6 栏导航 + 切页缓动动画，零原生白框控件，支持 4 套猫萌主题与自由取色自定义配色、多显示器切换、各组件位置微调与 `Ctrl + Alt + P` 一键鼠标穿透。

## 📦 构建与运行

需要 [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)（Windows 10 / 11）：

```powershell
# 校验语义索引（可选）
node "$HOME\.local\bin\semantics-check.mjs" .

# 发布轻量单文件 EXE
dotnet publish -c Release -r win-x64 --no-self-contained -o publish

# 启动
.\publish\NekoDock.exe
```

- 左键按住悬浮键帽可自由拖动位置，松手自动记忆。
- **右键悬浮键帽** 或 **双击系统托盘图标** 打开设置中心。
- 随时按 **`Ctrl + Alt + P`** 切换鼠标穿透模式。

## 📄 License

本项目基于 [MIT License](LICENSE) 开源。
