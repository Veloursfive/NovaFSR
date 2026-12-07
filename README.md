# NovaFSR

> AMD FSR 4 驱动兼容与《三角洲行动》防闪退守护工具  
> **作者：时一Five** · **协议：GPL-3.0** · **问题反馈 / 交流 QQ 群：`1132943188`**

---

## 项目简介

部分采用 **AMD FSR 3.1 SDK** 的游戏（如《三角洲行动》等）使用了游戏厂商自签名的 `amd_fidelityfx_dx12.dll`，导致 AMD 官方驱动因公钥不匹配而拒绝将其自动升级至 **FSR 4**。同时，部分魔改客户端在驱动升级为 FSR 4 后会出现进图、切分辨率或全屏/无边框切换闪退。

**NovaFSR** 是一款纯原生、零外部运行库依赖的 Windows 桌面工具，提供一键式驱动兼容、防闪退内核修复与安全恢复机制：

- **不动游戏目录与游戏文件**：仅对本机 `DriverStore` 中的 `amdxcffx64.dll` 执行最小化动态修补，游戏目录保持 100% 原貌。
- **独家《三角洲行动》防闪退内核修复（P3 补丁）**：
  - 根因：`amdxcffx64.dll` 返回给游戏的上下文外层封装体仅 24 字节，而《三角洲行动》私有魔改的 `PPTZeroCopy` 代码会硬编码访问偏移 `+0x6B1F4` 与 `+0x40`，在进图、改分辨率、全屏↔无边框切换时触发越界读或 DEP 崩溃。
  - 修复：在不触碰 FSR 4.1.2 内部数据结构的前提下，将外层封装体安全扩展至 `0x6B200`，并通过 23 字节 `.text` 洁净跳板置位双重安全保护（`[ctx+0x6B1F4]=1` 且 `[ctx+0x40]=0`），同时覆盖 **RX 6000 / RX 7000 / RX 9000** 系列显卡。
- **零残留与黑屏重启必恢复**：
  - 启用前自动备份原版驱动文件与完整安全描述符（SDDL，精确保留 `TrustedInstaller` / `SYSTEM` / `AC` 权限）；
  - 可选挂载一次性 `SYSTEM` 开机自愈任务：若游玩期间发生黑屏、掉驱动或强制重启，下次开机登录桌面之前自动将原版驱动与权限 100% 恢复并自我清理；
  - 恢复后自动核验 SHA256 与 Windows `WinVerifyTrust` 官方数字签名；
  - 驱动更新防护：若用户升级了新版 AMD 驱动，自动识别并严禁使用旧备份覆盖新驱动。
- **实用稳定性工具集**：
  - 一键清理 AMD 着色器缓存（`DxCache` / `DxcCache` / `GLCache` / `D3DSCache`）；
  - 一键调整显卡超时阈值（`TdrDelay` 放宽至 8s / 恢复默认）；
  - 一键拦截 Windows Update 自动覆盖显卡驱动；
  - 拖放游戏目录即可检测 `amd_fidelityfx_*.dll` 版本与数字签名签发者；
  - 按真实 PCI 硬件 ID（`VEN_1002 & DEV_XXXX`）识别独显，支持多卡选择，兼容修改注册表显示名称。
- **现代 Steam 暗黑客户端风格 UI**：单文件绿色免安装，内置外置规则文件 `rules.json` 便于适配后续新驱动。

---

## 快速开始

### 方式一：直接下载成品（推荐）
1. 前往右侧 **Releases** 下载最新压缩包 `NovaFSR_v1.2.1_by_时一Five.zip`。
2. **务必先完整解压到固定文件夹**（如桌面或 D 盘），切勿在压缩包预览窗口内直接运行。
3. 右键或直接双击运行 `NovaFSR.exe`（需要管理员权限以读写 `DriverStore`）。
4. 使用前请关闭 AMD Adrenalin 自动更新，并在软件内点击「禁止更新」拦截 Windows 自动推送驱动。
5. 点击 **「启用 FSR 4 补丁」**（推荐保持勾选「三角洲行动防闪退内核修复」「重启自动恢复」「自动清理着色器缓存」）。
6. 进游戏后建议重新编译一次着色器；游玩结束后回到软件点击 **「恢复原版驱动」**。

### 方式二：自行从源码编译（零第三方依赖）
无需安装 Visual Studio 或 .NET SDK，使用 Windows 10/11 系统自带的 `.NET Framework 4.8` 编译器即可一键构建：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

编译完成后将在项目根目录生成单文件 `NovaFSR.exe`。

---

## 仓库结构

```text
.
├── src/
│   ├── Program.cs        # 程序入口、单实例互斥、--recover 开机自愈与 --status 诊断
│   ├── DriverEngine.cs   # AMD GPU 探测、PE 可执行节扫描、P2/P3 补丁与恢复引擎、缓存与 TDR 工具
│   ├── NativeWin32.cs    # Win11 DWM 深色标题栏、WinVerifyTrust 签名核验、Restart Manager 占用检测、SDDL 与 PE CheckSum
│   └── MainWindow.cs     # Steam 暗黑风格 WPF 原生界面
├── app.manifest          # UAC 管理员提权与 PerMonitorV2 高分屏清单
├── app.ico               # 应用矢量图标
├── rules.json            # 外置特征规则配置
├── build.ps1             # Windows 原生零依赖一键构建脚本
├── LICENSE               # GNU General Public License v3.0
└── README.md
```

---

## 风险提示与免责声明

1. **本项目仅供 AMD FSR 兼容性研究与学习使用，并非 AMD 官方或任何游戏厂商发布、认可或支持的工具。**
2. 启用补丁期间，系统驱动文件 `amdxcffx64.dll` 的官方数字签名将暂时失效；请务必在游玩结束后及时点击「恢复原版驱动」。
3. 尽管本工具不修改任何游戏文件、不注入游戏进程、不 Hook 游戏函数，但在包含内核级反作弊（如 ACE、EAC、BattlEye、Vanguard 等）的联网游戏中使用**并非零风险**。如游戏方收紧驱动签名校验策略，可能导致游戏闪退、掉线或账号处罚，一切后果由使用者自行承担。
4. 切换驱动版本或重装 AMD 显卡驱动后，请勿使用旧驱动备份覆盖新驱动。

---

## 开源协议与联系

- 本项目基于 **[GNU General Public License v3.0 (GPL-3.0)](LICENSE)** 协议开源。任何基于本项目的修改、二次开发或分发，均须同样以 GPL-3.0 协议开源并保留原作者署名（**时一Five**）。
- 问题反馈 / 技术交流 QQ 群：**`1132943188`**
