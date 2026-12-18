<p align="center">
  <img src="assets/einkdock.png" alt="EInkDock 图标" width="96" height="96">
</p>

<h1 align="center">EInkDock</h1>

<p align="center">
  <strong>零依赖 Windows 11/10 墨水屏自动切换 &amp; 普通屏护眼控制中心</strong><br>
  插上墨水屏 → 瞬切清爽高对比阅读环境；拔掉回到笔记本屏 → 自动恢复深色护眼模式。
</p>

<p align="center">
  <a href="README.md">English</a> | <b>简体中文</b>
</p>

<p align="center">
  <img src="https://img.shields.io/badge/Windows-11%20%2F%2010%20x64-0078D4?style=flat-square&logo=windows" alt="Windows 11 / 10 x64">
  <img src="https://img.shields.io/badge/运行环境-.NET%20Framework%204.x%20(系统自带)-512BD4?style=flat-square" alt=".NET Framework 4.x">
  <img src="https://img.shields.io/badge/体积-~258%20KB%20单文件-2EA043?style=flat-square" alt="单文件绿色版">
  <img src="https://img.shields.io/badge/权限-无需管理员权限-informational?style=flat-square" alt="无需管理员">
  <img src="https://img.shields.io/badge/协议-MIT-blue?style=flat-square" alt="MIT 协议">
</p>

---

## 为什么做 EInkDock？

在 Windows 上把外接墨水屏（如大上 DASUNG Paperlike、文石 BOOX Mira / Mira Pro、大我 Bigme 等）和笔记本彩色 LCD 搭配使用时，日常切换非常繁琐：

- 墨水屏需要高对比度/浅色阅读、更大缩放、关闭透明与动画，但拔掉后回到笔记本屏幕却刺眼难受；
- 频繁手动开关 Windows 高对比度容易引发桌面图标白字白底、壁纸丢失、鼠标指针错乱或主题缓存残留；
- 普通 LCD 的护眼滤镜、压暗、硬件亮度与夜间模式分散在各处，切到墨水屏时又必须全部暂停以免干扰黑白显示。

**EInkDock** 用一个仅 **~258 KB 的绿色单文件 `.exe`** 搞定全部链路：**零第三方依赖、零联网、无需安装、无需管理员权限**。

---

## 界面预览

<p align="center">
  <img src="assets/screenshots/zh-eink.png" alt="墨水屏标签页" width="32%">
  <img src="assets/screenshots/zh-eyecare.png" alt="护眼标签页" width="32%">
  <img src="assets/screenshots/zh-settings.png" alt="设置标签页" width="32%">
</p>

---

## 核心特性

### 极速插拔自动切换 & 多品牌兼容
- **毫秒级热插拔响应**：监听 `WM_DISPLAYCHANGE` 事件即时唤醒扫描，支持 **极速模式**（`0.25s` 接入 / `1.2s` 断开）与 **稳健模式**（`0.8s` 接入 / `3.0s` 断开）自由切换。
- **开箱支持主流墨水屏**：默认自动识别 `DASUNG`、`Paperlike`、`BOOX / Onyx Mira`、`Bigme`、`Modos` 等常见墨水屏 EDID，也支持在 **设置 → 目标墨水屏** 下拉框中手动绑定任意显示器。
- **单阶段静默极速切主题**：合并多轮 Win32 `SystemParametersInfo` 调用为单次非阻塞广播，消除重复主题重载，并将 WMI / DDC-CI 硬件亮度调节转为异步队列，切屏更干脆。

### 墨水屏专项显示优化
- **双阅读配色方案**：支持 **浅色阅读**（干净明亮、去动画去透明）与 **黑白高对比**（纯黑白 `AeroLite` 高对比主题 + 实心黑色光标）。
- **独立缩放档位**：一键切换墨水屏 `100% / 125% / 150% / 175% / 200%` DPI 缩放，严格不影响笔记本主屏分辨率与缩放。
- **独立文字加黑（Gamma 曲线）**：提供 `关闭 / 适中 / 增强 / 锐利 / 浓黑` 5 档单调加黑曲线，仅作用于墨水屏，并为“浅色阅读”和“黑白高对比”分别记忆独立档位。
- **清晰灰度字体**：进入墨水屏自动将 RGB ClearType 切换为高对比灰度平滑（`FontSmoothingType=1, Contrast=2200`），有效消除彩色亚像素发虚；切回普通屏自动无损还原。
- **软件一键清残影**：针对目标墨水屏边界触发非阻塞黑→白快速全刷（`Ctrl+Alt+R`），不抢焦点、不影响鼠标点击。

### 原子级备份与防漂移保护
- **修改前完整快照**：首次修改前自动完整备份原始主题、视觉样式、壁纸原图（带 SHA-256 校验持久副本）、桌面文字颜色、光标方案、动画标志、缩放、Gamma 与字体设置。
- **零配置安全兜底**：无需预先导出自定义 `.theme`，默认即可无损回退至 Windows 内置标准主题（`aero.theme`）。
- **状态防漂移自愈**：自动检测并修复切主题后偶发的桌面标签白字白底或主题状态漂移；点击 **恢复并退出** 或关机时自动完整复原。

### 普通屏一体化护眼套件（切到墨水屏自动暂停）
- **5×5 色彩矩阵滤镜（Windows Magnification API）**：内置 **柔光 / 纸感 / 微绿 / 深夜** 4 种预设，平滑无闪烁，切入墨水屏自动完全暂停。
- **软件压暗遮罩**：在最低硬件背光基础上提供 `0%–75%` 额外软件压暗，满足深夜极暗办公需求。
- **硬件亮度联动（WMI + DDC/CI）**：支持笔记本内屏（WMI）与外接显示器（DDC/CI）硬件亮度自动联动，严格跳过墨水屏。
- **Windows 夜间模式与深色模式联动**：切到墨水屏自动关闭夜间模式；回到普通屏自动开启设定的暖色强度（`0–100`）与深色模式。
- **分时段护眼曲线**：支持 **标准 07:00–20:00**、**早休 07:00–19:00**、**晚睡 08:00–22:00** 三套全天自动过渡曲线。

### 原生 Windows 11 界面体验
- **紧凑三标签 Fluent 面板**：原生适配 Windows 11 深色/浅色主题、系统强调色与 DWM 圆角标题栏；开启黑白高对比时自动切换高可读纯黑白界面。
- **内置中英双语**：默认跟随系统语言，可在设置中即时无重启切换 `简体中文 / English`。

---

## 快速开始

1. 前往 [Releases](../../releases) 下载 **`EInkDock.exe`**（或便携压缩包）。
2. 直接双击运行（无需安装、无需管理员权限）。
3. 点击系统托盘图标打开面板：
   - 进入 **设置** 标签页，确认 **目标墨水屏** 为 `自动识别墨水屏`（若未自动识别，可在下拉列表中直接选择对应显示器，或点击 **刷新**）。
   - 打开 **自动切换**（按需打开 **开机启动**）。
4. 插拔墨水屏，享受全自动切换体验。

> **便携与安全存储**：配置与恢复快照默认保存在 `EInkDock.exe` 同目录的 `state/` 文件夹内；若程序放在只读目录（如 `Program Files`），将自动回退至 `%LocalAppData%\EInkDock\state`。

---

## 全局快捷键

| 快捷键 | 功能 |
| :--- | :--- |
| `Ctrl + Alt + I` | 切换 **墨水屏模式 / 普通屏模式** |
| `Ctrl + Alt + C` | 切换 **浅色阅读 / 黑白高对比** |
| `Ctrl + Alt + G` | 循环切换 **文字加黑** 档位（`关闭 → 适中 → 增强 → 锐利 → 浓黑`） |
| `Ctrl + Alt + E` | 循环切换 **普通屏护眼** 预设（`关闭 → 柔光 → 纸感 → 微绿 → 深夜`） |
| `Ctrl + Alt + R` | 触发 **墨水屏清残影**（黑 → 白全刷） |

---

## 命令行参数

```powershell
# 静默启动至托盘并开启自动切换（开机自启默认使用此参数）
.\EInkDock.exe --auto

# 启动并直接切入墨水屏模式 / 普通屏模式
.\EInkDock.exe --ink
.\EInkDock.exe --normal

# 恢复所有原始 Windows 设置并退出（同时会通知已运行实例执行恢复）
.\EInkDock.exe --restore

# 导出当前显示器与主题状态的只读诊断快照
.\EInkDock.exe --diagnose .\diag.xml
```

内置离线自动化验证套件（纯沙箱检验，不修改系统配置）：

```powershell
.\EInkDock.exe --verify-ui .\verify\ui
.\EInkDock.exe --verify-eyecare .\verify\eyecare
.\EInkDock.exe --verify-recovery .\verify\recovery
.\EInkDock.exe --verify-stability .\verify\stability
.\EInkDock.exe --verify-cursors .\verify\cursors
.\EInkDock.exe --verify-regressions .\verify\regressions
.\EInkDock.exe --verify-warmth .\verify\warmth
```

---

## 从源码编译

无需安装 Visual Studio 或额外 .NET SDK，直接使用 Windows 系统内置的 .NET Framework 4.x `csc.exe` 即可 2 秒完成编译：

```powershell
git clone https://github.com/Cheng120401/EInkDock.git
cd EInkDock
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Build.ps1
```

编译产物位于 `dist\EInkDock.exe`（~258 KB，x64）及对应的 `dist\EInkDock.exe.sha256` 校验文件。

---

## 安全说明与 SmartScreen 提示

- **完全透明可复现**：所有 Release 二进制均由 GitHub Actions 直接从 [`src/`](src/) 源码编译并附带 SHA-256 校验值。
- **零联网、零遥测**：程序不发起任何网络请求，也不索取管理员权限。
- 由于开源社区个人构建未购买付费 EV 代码签名证书，首次运行可能触发 Windows SmartScreen 拦截提示；你可以随时审查源码并通过 `scripts/Build.ps1` 在本地自行编译。

---

## 兼容设备与免责声明

自动检测内置常见墨水屏 EDID/设备前缀（**大上 DASUNG Paperlike**、**文石 BOOX Mira / Mira Pro**、**大我 Bigme**、**Modos** 等），手动选择模式可适配**任意**连接至 Windows 的外接显示器。

*本项目为独立开源软件，与 DASUNG（大上）、ONYX/BOOX（文石）、Bigme（大我）或 Microsoft 无任何从属、赞助或授权关系，文中涉及的产品名称与商标均归其各自权利人所有。*

---

## 致谢与开源协议

本项目基于 [MIT License](LICENSE) 开源。

Windows 夜间模式数据结构、独立 DPI 缩放与硬件亮度调节思路参考了开源社区公开技术资料，详见 [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)。
