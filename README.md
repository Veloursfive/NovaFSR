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
- **零残留、双地防丢与黑屏重启必恢复**：
  - 备份与状态文件持久化于系统目录 `%ProgramData%\NovaFSR\`（同步镜像至程序目录），移动 exe、升级新版或清理下载文件夹不再丢失原版备份；支持无状态文件时自动扫描匹配官方签名备份兜底恢复；
  - 可选挂载一次性 `SYSTEM` 开机自愈任务：异常掉驱动重启后自动还原官方原版驱动；
  - 恢复后自动核验 SHA256 与 Windows `WinVerifyTrust` 官方数字签名，并支持驱动更新防护。
- **AMD 独显型号修改（RX 560 伪装）与外部修改检测**：
  - 按 PCI 硬件 ID 与注册表驱动键精确锁定 AMD 独显，自动跳过核显与虚拟显卡；
  - 通过读取系统驱动 INF 溯源真实硬件型号，若检测到已被第三方工具修改将明确提醒先自行还原；
  - 支持一键还原原型号与「重启显卡驱动」（无需重启电脑即可生效）；
  - 自动核验并清理失效的旧 `gpu_spoof.json` 残留记录，修复换卡 / DDU / 外部还原后 PnP 实例 ID 变化导致的状态死锁问题。
- **三档互斥 FSR 4.1.2 模型切换（标准完整 / P5 Cyboman Exact 加速 / P4 Lite 高性能）**：
  - **Cyboman Exact（P5 补丁，推荐）**：**RX 6000 / 7000 / 9000 全系无损画质提帧**，通过离线 DXIL-IR 重写并外置轻量差量包 `cyboman_exact.pak`，保持与 AMD 官方 FSR 4.1.2 逐字节一致画质并降低升频 Pass 耗时（不支持的核显自动安全跳过）；
  - **FSR 4.1.2 Lite（P4 补丁，仅对 RX 6000 / 7000 有效）**：解除轻量版 SM 6.4 模型（`FSR4L-i8`）的掌机/核显白名单限制以极限提帧（**RX 9000** 原生 FP8 更快更清晰，切 INT8 Lite 会变糊且无提帧，请改选标准版或 Exact）；
  - 三档模式与 P2 公钥放行、P3 三角洲防闪退、模型水印及开机自愈 100% 兼容，一键恢复原版零残留。
- **一键超分模型水印开关（`MLSR-WATERMARK`）**：
  - 调用 AMD 驱动原生内置调试环境变量，**完全不修改游戏文件**，重启游戏后即可直观核验当前生效的模型标识：
    - 标准完整版：`FSR4`（RX 9000 FP8）/ `FSR4-i8`（RX 7000）/ `FSR4-i8-2`（RX 6000）
    - Cyboman Exact 加速：`FS4C`（RX 9000 FP8 · 实验性）/ `FSR4-C8`（RX 7000）/ `FSR4-C8-2`（RX 6000）
    - FSR 4.1.2 Lite：`FSR4L-i8`
  - 关闭时彻底删除环境变量不留残余。
- **实用稳定性工具集与客户端原地一键升级**：
  - 一键清理 AMD 着色器缓存、调整显卡超时阈值（`TdrDelay`）、拦截 Windows Update 自动推送驱动；
  - 拖放游戏目录检测 `amd_fidelityfx_*.dll` 签名，支持一键复制完整诊断信息；
  - 补丁生效期间支持托盘守护与游戏退出提醒，防止挂机忘关；
  - 内置 GitHub Releases 原地一键升级，无需卸载旧版本，完整继承配置与原版备份；若从 v1.3.x 升级后缺失 `cyboman_exact.pak`，点击顶部「检查更新」可自动下载补全。
- **现代 Steam 暗黑客户端风格 UI**：单文件绿色免安装，内置外置规则文件 `rules.json` 便于适配后续新驱动。

---

## 快速开始

### 方式一：直接下载成品（推荐）
1. **驱动要求：AMD Adrenalin 26.10.1 及以上版本。**
2. 前往右侧 **Releases** 下载最新压缩包 `NovaFSR_v1.4.1.zip`（含 `NovaFSR.exe`、`rules.json` 与 `cyboman_exact.pak`；已安装 v1.3.0+ 的用户可直接在软件顶部点击「检查更新」原地一键升级，若缺 `cyboman_exact.pak` 也可一键自动补全）。
3. **务必先完整解压到固定文件夹**（如桌面或 D 盘），切勿在压缩包预览窗口内直接运行。
4. 右键或直接双击运行 `NovaFSR.exe`（需要管理员权限以读写 `DriverStore`）。
5. 使用前请关闭 AMD Adrenalin 自动更新，并在软件内点击「禁止更新」拦截 Windows 自动推送驱动。
6. 点击 **「启用 FSR 4 补丁」**（推荐保持勾选「三角洲行动防闪退内核修复」与「重启自动恢复」）。
7. 进游戏后建议重新编译一次着色器；游玩结束后回到软件点击 **「恢复原版驱动」**。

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
│   ├── DriverEngine.cs   # AMD GPU 探测、PE 可执行节扫描、P2/P3 补丁、双地备份恢复与诊断导出
│   ├── GpuSpoofEngine.cs # AMD 独显型号修改（RX 560）、INF 真实型号检测、还原与驱动重载
│   ├── SelfUpdater.cs    # GitHub Releases 增量检查与客户端原地一键无缝升级
│   ├── NativeWin32.cs    # Win11 DWM 深色标题栏、WinVerifyTrust 签名核验、SetupAPI 与 SDDL
│   └── MainWindow.cs     # Steam 暗黑风格 WPF 原生界面与托盘防忘关守护
├── tools/                # 离线 DXIL 重写、cyboman_exact.pak 生成与回归验证脚本
├── cyboman_exact.pak     # P5 Cyboman Exact 轻量外置差量补丁包（Deflate ZIP）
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
