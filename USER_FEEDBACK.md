# NovaFSR 用户反馈与待修复问题清单

用于汇总用户反馈的问题、根因定位与待修复项，方便后续集中排期修复。

## 总览

| 编号 | 反馈日期 | 涉及版本 | 模块 | 问题摘要 | 优先级 | 状态 |
| --- | --- | --- | --- | --- | --- | --- |
| FB-001 | 2026-12-23 | v1.4.1 | 改显卡型号 (`GpuSpoofEngine` / `MainWindow`) | 改显卡后黑屏很久很久 | 高 | 已修复 (v1.4.2) |
| FB-002 | 2026-12-23 | v1.4.1 | Exact 差量包定位 & 改显卡兼容性 (`DriverEngine` / `MainWindow`) | 先改显卡后提示缺少 cyboman_exact.pak（改之前正常） | 中高 | 已修复 (v1.4.2) |
| FB-003 | 2026-12-23 | v1.4.1 | 软件升级与桌面快捷方式 (`SelfUpdater` / `MainWindow` / `Program`) | 在线升级或下载新版后自动覆盖旧版本并支持桌面快捷方式 | 中 | 已实现 (v1.4.2) |
| FB-004 | 2026-12-25 | v1.5.0 | P6 质量档 1.0× vs 性能档 2.0× | 静态截图肉眼差距小但帧数差距大（161 vs 310 FPS） | 低 | 非 Bug（核验已生效） |
| FB-005 | 2026-12-25 | v1.5.0 | 驱动写入/恢复安全性、PE 校验、防污染、UI 禁用态 (`DriverEngine` / `MainWindow` / `TitaniumControls`) | 部分用户出现 Exact/Lite 同时变灰且无提示（RX 9070 GRE 诊断实锤为 DLL 中途截断损坏且坏备份污染） | 高 | 已修复 (v1.5.1) |
| FB-006 | 2026-12-25 | v1.5.1 | 最小化/仅驱动安装 (`DriverEngine` / `MainWindow`) | AMD 最小化安装或仅驱动安装时 `UMD\FsrOverride` 默认未开启（值为 2），游戏内 FSR 4 升频未触发 | 中高 | 已修复 (v1.5.2) |
| FB-007 | 2026-12-26 | v1.5.1 | 开机自愈计划任务 (`DriverEngine` / `MainWindow`) | 安全软件拦截 `schtasks.exe /Create` 导致「注册开机自愈计划任务异常：拒绝访问」 | 高 | 已修复 (v1.5.2) |
| FB-008 | 2026-12-26 | v1.5.1 | Win11 智能应用控制 (`DriverEngine` / `MainWindow`) | Win11 SAC 拦截加载未签名 `amdxcffx64.dll` 导致弹窗「此应用的一部分已被阻止」且 FSR 升频未激活 | 高 | 已修复 (v1.5.2) |
| FB-009 | 2026-12-26 | v1.5.1 | 核显干扰与双卡/状态污染恢复死循环 (`DriverEngine` / `MainWindow`) | Ryzen CPU 自带核显与独显并存（各自独立 DriverStore）导致误切与 `guard_state.json` 错位，点「恢复原版驱动」提示 SHA256 一致但仍亮黄灯 | 高 | 已修复 (v1.5.2) |
| FB-010 | 2026-12-27 | v1.5.2 | 单游戏配置覆盖与旧驱动残留 (`DriverEngine` / `MainWindow`) | 全局 `UMD\FsrOverride` 已开启且 SAC 已关闭，但 Adrenalin 单游戏 `User.blb` 覆盖 `FsrOverride=0` 或旧驱动残留导致游戏内 FSR 4 未生效（清理重装驱动后恢复） | 中高 | 已修复 (v1.5.3) |
| FB-011 | 2026-12-27 | v1.5.2 | 改显卡型号 (`GpuSpoofEngine` / `DriverEngine`) | RX 9070 XT（`DEV_7550` 多型号共用 ID）INF 原型号反查使用子串模糊匹配，可能误判为 `RX 9070` / `ModifiedExternally` 导致锁定改名功能 | 中 | 已修复 (v1.5.3) |
| FB-012 | 2026-12-27 | v1.5.2 | 字体渲染与 UI 细节 (`MainWindow` / `NativeWin32` / `TitaniumControls` / `KnobAcousticEngine` / `build.ps1`) | v1.5.2 字体发虚/有毛边刺眼（非 `MacGlass` 主题被强行套用全窗口透明 DWM 表面导致硬件 ClearType 静默失效，且上一版在无 ClearType 的 125% DPI 下切 `Display` 模式产生 1px 硬锯齿；叠加 20+ 处中文 UI 误绑 `Serif`/`Noto Serif SC`、无 hinting 字体抢占 `Microsoft YaHei UI`、旋钮 1px 偏移 `KnobScaleShadow` 白边重影及容器阴影/位图缓存）；另排查修复顶栏芯片底边重影、音效试听静音竞态、窄窗 5 芯片拥挤、外观切换丢失工具页状态及 `app.manifest` 版本失步 | 高 | 已修复 (v1.5.3) |

---

## [FB-001] 改显卡功能后黑屏很久很久

- **反馈日期**：2026-12-23
- **涉及版本**：v1.4.1
- **模块**：改显卡型号（`src/GpuSpoofEngine.cs` / `src/MainWindow.cs`）
- **状态**：已修复 (v1.4.2)
- **优先级**：高

### 问题现象
用户使用「改为 RX 560」并在弹窗选择立即重启显卡驱动后，屏幕黑屏极长时间（甚至疑死机/无法恢复）。

### 根因定位
1. **内核级 PnP 卸载→重载整张独显**：`src/GpuSpoofEngine.cs`（`RestartGpuDriver`，L649-L684）调用 `pnputil.exe /restart-device`，等价于在设备管理器里对主显卡执行「禁用 → 启用」，会走完卸载 `amdkmdag`、重新初始化 PCIe 设备与重建 WDDM/DWM 的完整流程，并非轻量显示重置。本机干净桌面 `guard.log` 实测单次耗时亦曾达 14 秒（`17:50:31` → `17:50:45`），远超 `src/MainWindow.cs`（L1680）弹窗提示的「闪黑 1~3 秒」。
2. **后台 GPU 句柄占用拖慢/阻塞卸载重建**：AMD Adrenalin 录制与 Overlay（`RadeonSoftware.exe`、即时重放、`AMD External Events Utility`）、Wallpaper Engine（动态壁纸）、OBS/录屏直播、Chromium 系应用硬件加速（浏览器/QQ/微信）、Afterburner + RTSS、未退出的游戏/反作弊模块以及 NovaFSR 自身 WPF 硬件加速窗口，都会在 PnP 停用/重建阶段拉长等待时间；若开启了「放宽驱动超时至 8s」（`TdrDelay=8`），触发 TDR 后等待时间会进一步放大。
3. **显示链路与多屏/双卡兼容性问题**：AMD `amdkmdag` 在高刷 + DP DSC / HDR / FreeSync、多屏异刷或核显+独显混合输出环境下，PnP 热重载需要重新执行链路训练、EDID 读取、HDCP/HDR/DSC 协商与 DWM 接管，极易长时间黑屏或无信号卡死。
4. **代码缺陷（超时失效 + 死锁隐患 + 交互误导）**：
   - `src/GpuSpoofEngine.cs`（L667-L671）中 `p.StandardOutput.ReadToEnd()` 与 `p.StandardError.ReadToEnd()` 写在 `p.WaitForExit(15000)` 之前，`ReadToEnd()` 会一直阻塞到进程退出，导致 15 秒超时完全失效，且双流同步读取存在输出缓冲区写满死锁的风险。
   - `src/MainWindow.cs`（L1679-L1685）默认引导用户执行热重载，且文案将黑屏时长低估为「1~3 秒」。

### 临时应对方案（客服回复口径）
- 改完显卡型号后，弹窗询问「是否现在立即重启显卡驱动」时**直接点「否」**，随后手动重启电脑生效（最稳妥）。
- 若确需热重载，请先退出游戏、动态壁纸、OBS/录屏、监控叠加层及浏览器等程序。
- 若已出现长时间黑屏无反应，可尝试按 `Win + Ctrl + Shift + B` 唤醒显示输出。

### 修复方案（已完成）
- [x] 修复 `GpuSpoofEngine.RestartGpuDriver` 与 `DriverEngine.RunProcess`：改用异步读流（`BeginOutputReadLine` / `BeginErrorReadLine`）并配合 `WaitForExit(20000)` / `WaitForExit(15000)`，超时时取消异步读并终止进程，彻底消除管道死锁与超时失效。
- [x] 调整 `MainWindow.cs` 生效交互：改完/还原型号后弹出深色弹窗 `ShowGpuSpoofEffectModal`，默认推荐「稍后手动重启（推荐）」与「立即重启电脑」，将热重载降级为次选项并如实标注可能黑屏 10~30 秒+及多屏/HDR/动态壁纸风险（附 `Win+Ctrl+Shift+B` 提示）。
- [x] 新增 `GpuSpoofEngine.DetectActiveGpuHeavyProcesses()`：热重载/生效前自动检测 Wallpaper Engine、OBS/直播录屏、Afterburner/RTSS 及游戏/反作弊等高占用 GPU 进程并在弹窗中警示。

---

## [FB-002] 先改显卡型号后提示缺少 cyboman_exact.pak（改之前正常）

- **反馈日期**：2026-12-23
- **涉及版本**：v1.4.1
- **模块**：Exact 差量包定位 & 改显卡兼容性（`src/DriverEngine.cs` / `src/MainWindow.cs` / `src/SelfUpdater.cs`）
- **状态**：已修复 (v1.4.2)
- **优先级**：中高

### 问题现象
用户反馈（RX 7900 XTX / 驱动 26.12.1 / NovaFSR v1.4.1）改显卡型号前 Exact 正常可用（显示 `全系无损提帧·RX7000 (水印 FSR4-C8)`）；先改显卡型号之后，Exact 变为不可用并提示 `缺少 cyboman_exact.pak（点顶部「检查更新」可一键补全）。`。

### 根因定位
1. **代码核实（改显卡逻辑本身不会删 `.pak`）**：全库排查 `GpuSpoofEngine.cs` 与所有文件删除/移动调用，改显卡操作完全不触碰 `cyboman_exact.pak`。UI 弹出 `缺少 cyboman_exact.pak（点顶部「检查更新」可一键补全）。`（`src/MainWindow.cs` L2139 / L2156）的唯一条件是 `cybo != null && !cybo.PakPresent`，而 `PakPresent` 仅由 `src/DriverEngine.cs` L1809 的 `File.Exists(Path.Combine(BaseDir, "cyboman_exact.pak"))` 决定——说明图 2 截屏时当前运行的 `NovaFSR.exe` 同级目录下确实不存在该 `.pak` 文件。
2. **核心产品短板：`cyboman_exact.pak` 未持久化到 `C:\ProgramData\NovaFSR\`**：当前 `backups / state / logs` 均已持久化到 `PersistentDataDir`（`src/DriverEngine.cs` L294-L307），但 `CybomanExactPakPath`（L280-L283）只认 `BaseDir` 同级目录。用户若把 `NovaFSR.exe` 单独拷/拖到桌面、或机内有多份 exe 副本，改显卡重启电脑/重新打开时点开了不含 `.pak` 的副本，就会表现为“状态/备份全在，唯独改完显卡后突然报缺 `.pak`”。
3. **潜在诱因（非标准压缩包临时目录被清理 / 杀软隔离）**：若用户从压缩包直接双击运行且压缩软件临时目录绕过了 `IsRunningFromTempArchive()`（`src/DriverEngine.cs` L700-L721），关掉压缩包窗口后未锁定的 `cyboman_exact.pak` 会被清理（运行中的 `NovaFSR.exe` 因文件锁未被删），刷新即报缺包；或安全软件隔离了 `.pak`。
4. **诊断信息缺失**：`src/DriverEngine.cs` L3613 仅打印 `Pak=False` 未打印实际 `ExePath` 与 `CybomanExactPakPath`，不便用户和开发者一眼定位多副本问题。
5. **顺带发现的「先改显卡再开 Exact」关联隐患**：对未收录在 `Rx6000DevIds` / `Rx7000DevIds`（`src/DriverEngine.cs` L1512-L1522）的细分 PCI `DEV_ID` 显卡（注：图 1 的 RX 7900 XTX `DEV_744C` 已在列表内，不属此项），改名为 RX 560 后 `DetectCybomanTargetArch` 的 `DisplayName` 正则兜底会失效，且尚未回退读取 `GpuSpoofRecord.OriginalInfName`。

### 临时应对方案（客服回复口径）
- 检查当前打开的 `NovaFSR.exe` 所在文件夹内是否有 `cyboman_exact.pak`（确认不是把 `NovaFSR.exe` 单独拷到了桌面，或重启后点开了另一份旧副本，也不要在压缩包里直接双击运行）。
- 或直接点击右上角「检查更新」一键自动补全 `cyboman_exact.pak`；若仍异常，点「复制诊断信息」发群核对。

### 修复方案（已完成）
- [x] `cyboman_exact.pak` 持久化缓存与多路径回退：新增 `LocalCybomanExactPakPath`、`PersistentCybomanExactPakPath`、`IsValidCybomanPakFile` 与 `SyncCybomanPakCacheIfAvailable()`，有效 `.pak` 自动同步到 `C:\ProgramData\NovaFSR\cyboman_exact.pak`，本地缺失时自动回退读取/恢复缓存；`SelfUpdater.DownloadMissingPak` 同步写入本地与 `ProgramData` 两处。
- [x] 增强排查可见性：在诊断报告（`DriverEngine.BuildDiagnosticReport`）中新增 `CybomanPakLocal`、`CybomanPakCache` 与 `ResolvedPak` 路径及存在状态输出。
- [x] 补强 `DetectCybomanTargetArch` 与 `IsRdna4Rx9000Gpu` 改名后识别：补充 RDNA 2 / RDNA 3 细分 `DEV_ID`（RX 6000 增补 10 个，RX 7000 增补 4 个），并在 `DEV_ID` 未命中时回退读取 `GpuSpoofRecord.OriginalInfName` / `OriginalDriverDesc`。
- [x] `MainWindow.CheckAndShowUpdateAsync` 改为校验 `IsValidCybomanPakFile(DriverEngine.CybomanExactPakPath)`，识别缺失或损坏的 `.pak`。

---

## [FB-003] 软件升级改善（自动覆盖旧版本 + 桌面快捷方式）

- **反馈日期**：2026-12-23
- **涉及版本**：v1.4.1
- **模块**：自动更新与安装管理（`src/SelfUpdater.cs` / `src/MainWindow.cs` / `src/Program.cs`）
- **状态**：已实现 (v1.4.2)
- **优先级**：中

### 需求内容
GitHub 在线升级或用户手动下载运行新版 `NovaFSR.exe` 后，自动识别并覆盖旧版本安装目录，同时提供创建/更新桌面快捷方式功能。

### 实现方案（已完成）
- [x] 同步 `src/Program.cs` 程序集版本为 `1.4.1.0`，并在 `SelfUpdater.IsRemoteNewer` 中标准化 2/3/4 段版本号比较（防止 `1.4.1` 与 `1.4.1.0` 误判升级）。
- [x] 新增持久化安装记录（`C:\ProgramData\NovaFSR\state\install_info.json`）与 `FindExistingOlderInstallation()`：从历史记录、用户/公共桌面 `NovaFSR.lnk`、开机自愈任务 XML 自动发现旧版本（排除临时目录、桌面根目录与开发源码目录）。
- [x] 启动检测到旧版本时弹出 `ShowMigrateOldVersionModal`，支持一键将当前新版（含 `rules.json` 与 `cyboman_exact.pak`）覆盖到旧目录、同步持久化缓存并从原目录重启。
- [x] 在线升级脚本 `BuildUpgradeScript` 增加占用进程清理、`PersistentCybomanExactPakPath` 同步、失败回滚与自动创建/更新桌面快捷方式选项；将 `SaveInstallRecord` 移至 `Process.Start` 之后确保状态准确。
- [x] 顶部工具栏新增「桌面快捷方式」按钮，升级与覆盖迁移弹窗默认勾选「自动创建/更新桌面快捷方式（NovaFSR）」。

> 已知限制：若旧版 `NovaFSR.exe` 已在托盘/后台运行，手动双击新版会因单实例互斥锁激活旧窗口而退出，需先退出旧版再运行新版触发覆盖迁移弹窗。

---

## [FB-004] 1.0× 质量优先与局内切性能优先画面差距小但帧数差很大

- **反馈日期**：2026-12-25
- **涉及版本**：v1.5.0
- **模块**：P6 质量档倍率（`src/DriverEngine.cs`）
- **状态**：非 Bug（已核验正常生效）
- **优先级**：低

### 结论
1. `amdxcffx64.dll` 内 `GetUpscaleRatioFromQualityMode`（RVA `0x13A0D0`）为全驱动唯一档位倍率表，P6 仅修改 `QUALITY` 分支（`1.5f → 1.0f`），`PERFORMANCE` 分支保持 `2.0f`。
2. 帧数从 `161 FPS → 310 FPS`（+92.5%）直接印证 `1.0×`（100% 像素）与 `2.0×`（25% 像素）均生效。
3. 对齐区域拉普拉斯锐度实测：手套网眼 `1.49×`、匕首刻纹 `1.35×`、棕榈树叶 `1.30×`、左侧墙面 `1.18×`、远处斜塔 `1.13×`（HUD 对照区 `0.94×`）。静态下 FSR 4 ML 多帧重建削弱了观感差距，动态拉枪与远点架枪场景差异明显。

---

## [FB-005] 右边两个模型键（Exact / Lite）同时或单个不可点击

- **反馈日期**：2026-12-25
- **涉及版本**：v1.5.0
- **模块**：`src/NativeWin32.cs` / `src/DriverEngine.cs` / `src/TitaniumControls.cs` / `src/MainWindow.cs`
- **状态**：已修复 (v1.5.1)
- **优先级**：高

### 根因定位
1. **非安全就地覆写**：`RestoreFileBytesAndSddl`（`FileMode.Create`）与 `ApplyPatch`（`SetLength`）直接截断原 `amdxcffx64.dll` 后再顺序写入，中断后留下头部 `.text` 完好、尾部 `.rdata/.data/.rsrc/.reloc` 缺失或零填充的残缺 DLL（诊断实锤 `DLL: v未知`、`Sig=False`、`Fsr4Lite=False`、`CybomanExact=0/102`、`QualityNativeAa=False`，而 20:28:15 同一文件 `Exact=True`、`P6=1.0x` 完全正常）。
2. **PE 扫描漏检截断**：`ParsePe64Layout` 将越界节区静默钳制为 0，`ScanAmdxcffx` 未做全节区与导出/资源/重定位目录完整性校验，将残缺 DLL 误判为 `OriginalPatchable`。
3. **坏备份污染锁死**：`ApplyPatch` 未拦截无版本/残缺 DLL，将其备份为 `amdxcffx64.unknown.<sha>.orig.dll` 并覆盖 `guard_state.json`，导致后续点击恢复一直写回坏备份。
4. **UI 哑巴禁用键**：`Exact` / `Lite` 变灰后 WPF 默认屏蔽 `ToolTip`，且无点击原因弹窗；P6 不可用时旋钮仍显示旧保存倍率 `1.0×`；刷新日志未记录 DLL 版本与各补丁状态摘要。

### 修复方案（已完成）
- [x] 新增 `NativeWin32.AtomicReplaceFile`（`MoveFileExW`）与 `GrantTemporaryAdminDirWrite`，将 `ApplyPatch`、`RestoreFileBytesAndSddl` 与备份创建全部改为同目录临时文件写入 + `Flush` + 完整性/SHA256 校验 + 安全替换。
- [x] 新增 `DriverEngine.ValidatePe64Integrity` 全节区及目录完整性校验、`PatchScanState.Corrupted` 状态与 `ApplyPatch` 防污染闸门（拦截 `Corrupted`、无版本号、以及已有有效签名原版备份时的无签名异常文件）。
- [x] 增强 `FindMatchingSignedOriginalBackup` 支持 PE 头指纹匹配（为丢失 `.rsrc` 版本资源的损坏 DLL 精准找回历史 WHQL 签名原版备份），新增 `RepairCorruptedDriver` 与 `CleanupCorruptedBackups`。
- [x] 修复 UI：`Exact`/`Lite` 与旋钮不可用时保留点击交互以弹出原因/补全/修复弹层，开启 `ToolTipService.SetShowOnDisabled`，损坏态启动自动弹出「一键修复原版驱动」，并增强日志与诊断报告（DLL 大小、备份列表、`boot_recover.log` 前置）。
- [x] 新增在线更新连通提示：检查更新、一键升级与缺 `.pak` 补全失败时明确提示需网络能连通 GitHub，否则请直接获取最新版压缩包覆盖安装。

---

## [FB-006] AMD 最小化安装 / 仅驱动程序下游戏内 FSR 4 未生效

- **反馈日期**：2026-12-25
- **涉及版本**：v1.5.1
- **模块**：`src/DriverEngine.cs` / `src/MainWindow.cs` / `src/Program.cs`
- **状态**：已修复 (v1.5.2)
- **优先级**：中高

### 根因定位
反汇编 `amdxc64.dll`（26.12.1）实锤：`UMD\FsrOverride` 缺省值为 `2`（INF 不写入），而 `UpdateFfxApiProvider` 入口严格判断 `== 1` 才转发请求给 `amdxcffx64.dll`。DDU 干净重装选择最小化安装/仅驱动安装且未通过 Adrenalin 打开 FSR 4 开关时，补丁虽已写入但游戏不会激活 FSR 4。

### 修复方案（已完成）
- [x] 新增 `DriverEngine.GetGpuFsrOverrideState` / `SetGpuFsrOverrideEnabled`（写入标准 `REG_BINARY` `31 00` / `30 00`）并在 `--status` 与诊断报告中输出。
- [x] 「硬件与工具」新增「驱动级 FSR 4 开关（`UMD\FsrOverride`）」状态显示与一键切换按钮。
- [x] 启用确认弹层检测到独显未开启 `FsrOverride` 时，提供默认勾选的「同步开启驱动级 FSR 4 开关」选项。

---

## [FB-007] 注册开机自愈计划任务异常：拒绝访问

- **反馈日期**：2026-12-26
- **涉及版本**：v1.5.1
- **模块**：`src/DriverEngine.cs` / `src/MainWindow.cs`
- **状态**：已修复 (v1.5.2)
- **优先级**：高

### 根因定位
国产安全软件/主动防御（火绒、360、电脑管家等）拦截未签名程序拉起 `schtasks.exe /Create` 子进程，导致抛出 `Win32Exception: 拒绝访问` 并阻塞补丁启用流程；且 `IsBootRecoveryTaskArmed()` 缺少异常保护。

### 修复方案（已完成）
- [x] 使用 `Schedule.Service` COM 反射接口优先执行查询、注册与删除计划任务，失败时再回退 `schtasks.exe`。
- [x] 加固 `IsBootRecoveryTaskArmed()` 异常保护（避免禁用 `schtasks.exe` 时启动异常）。
- [x] `OperationResult` 增加 `IsBootTaskBlocked`；计划任务注册仍被拦截时弹出提示并提供「跳过开机自愈并继续启用」降级选项。

---

## [FB-008] Win11 弹窗「此应用的一部分已被阻止」且 FSR 升频未激活

- **反馈日期**：2026-12-26
- **涉及版本**：v1.5.1
- **模块**：`src/DriverEngine.cs` / `src/MainWindow.cs` / `src/Program.cs`
- **状态**：已修复 (v1.5.2)
- **优先级**：高

### 根因定位
Windows 11「智能应用控制（Smart App Control / SAC）」在内核策略层直接拦截游戏进程加载签名临时失效的 `amdxcffx64.dll`，且不受 Defender 白名单豁免。

### 修复方案（已完成）
- [x] 新增 `DriverEngine.GetSmartAppControlState()` 只读检测 `HKLM\SYSTEM\CurrentControlSet\Control\CI\Policy\VerifiedAndReputablePolicyState`，并在 `--status` 与诊断报告中输出。
- [x] 启用确认弹层检测到 `On`（`1`）时展示醒目警告卡片及「打开 Windows 安全中心」一键跳转按钮；刷新日志与内置文档同步补充指引。

---

## [FB-009] 点击「恢复原版驱动」提示 SHA256 一致但仍亮黄灯（恢复死循环）

- **反馈日期**：2026-12-26
- **涉及版本**：v1.5.1
- **模块**：`src/DriverEngine.cs` / `src/MainWindow.cs`
- **状态**：已修复 (v1.5.2)
- **优先级**：高

### 根因定位
1. `ExecuteRestoreAsync()` 调用 `RestoreOriginal(false, 3)` 未传入当前选中显卡 `_selectedGpu`，双 AMD 显卡（核显+独显）且 `guard_state.json` 指向另一张干净卡时，直接返回「已是官方原版」而未恢复选中的补丁态独显。
2. `RestoreOriginal` 仅比对 `currentSha == state.OriginalSha256`，未同步核验 `WinVerifyTrust` 签名及扫描状态；若历史状态记录被污染也会卡死在该分支。
3. `HasRecoverableBackupFor` 未校验 `state.TargetPath` 是否对应当前选中显卡及备份文件数字签名。

### 修复方案（已完成）
- [x] **默认直接屏蔽 AMD 核显**：`DiscoverAmdGpus(includeIntegrated = false)` 默认过滤所有 APU/CPU 核显（硬件 `DEV_11/13/14/15/16/17/19/98/99*` 优先判定 + `DEV_73/74/75/66..6F*` 独显白名单防误杀 + 补全带空格/`(TM)` 核显命名正则），从源头消除 Ryzen 7000/9000 亮机核显与独显并存时的双卡误切和 `guard_state.json` 错位；同时 `RestoreOriginal` 仍静默扫描并顺手清理旧版本误打在核显上的残留补丁。
- [x] `RestoreOriginal` 增加 `preferredGpu` 参数并在 `ExecuteRestoreAsync()` 传入 `_selectedGpu`；若选中卡处于 `Patched`/`Corrupted` 且与 `state.TargetPath` 不同，直接针对选中卡自动匹配 WHQL 签名原版备份恢复。
- [x] 全分支闭环兜底：`currentSha == state.OriginalSha256`、`currentSha != state.PatchedSha256`、`backupSha != state.OriginalSha256` 全部接入 `HasAnyPatchResidual` 全子项残留校验与 `FindMatchingSignedOriginalBackup` 自动找回，彻底杜绝假恢复与状态死锁。
- [x] 加固 `HasRecoverableBackupFor` 路径匹配与签名校验，`ApplyPatch` 增加局部补丁残留防污染拦截，并在 `ExecuteFallbackRestoreWithBackup` 中同步更新 `PnpDeviceId`。

---

## [FB-010] 全局 `UMD\FsrOverride` 已开且 SAC 关闭，但游戏内 FSR 4 未生效（清理重装驱动后恢复）

- **反馈日期**：2026-12-27
- **涉及版本**：v1.5.2
- **模块**：单游戏配置覆盖检测与排障（`src/DriverEngine.cs` / `src/MainWindow.cs` / `使用说明.txt`）
- **状态**：已修复 (v1.5.3)
- **优先级**：中高

### 问题现象
用户反馈（RX 9070 XT `DEV_7550&SUBSYS_2435148C&REV_C0` / 驱动 26.12.1 / Win11 24H2 `26100.0` / NovaFSR v1.5.2）：诊断报告显示 `SmartAppControl: Off`、全局 `0002\UMD\FsrOverride: Enabled`，`guard.log` 确认补丁（`P2=0x219979` / `P3=True` / `P5=rx9000(102/102)` / `P6=1.0x`，且此前亦测过纯 `P2+P3`、`1.5x`）均正常写入 `u0206916.inf...\B026907\amdxcffx64.dll`（`v2.4.0.4541`），但游戏内 FSR 4 升频依旧无效；使用 AMD 驱动清理工具彻底卸载重装驱动后立刻恢复正常。

### 根因定位
1. **单游戏配置 `User.blb` 静默覆盖全局 `UMD\FsrOverride`（反汇编实锤）**：
   - 在 `amdxc64.dll` 函数 `0x26B1A0` 内，驱动先于 `0x26B453` 读取全局注册表 `HKLM\...\UMD\FsrOverride`（写入 `[rbx + 0x2B54]`），紧接着在 `0x26B8E4` / `0x26B8F1` → `0x26E4C0` → `0x26F0E0`（`0x26FA6B`）解析 `%LOCALAPPDATA%\ATI\ACE\APL\User.blb`（BWJE 二进制格式，记录对齐步长 `(vlen + 0x1B) & ~7`）里的单游戏配置；
   - 若该游戏在 Adrenalin 中固化了 `FsrOverride = "0x0300::0;;"`，会直接将 `[r14 + 0x2B54]` 覆盖回 `0`，随后 `UpdateFfxApiProvider` 包装器（`0x147D0F: cmp dword ptr [rax + 0x27AC], 1`）静默返回 `E_NOTIMPL (0x80004001)`，完全不调用 `amdxcffx64.dll`（若命中驱动内置 `atiapfxx.blb` 的 `FsrOvr_BListed = 1` 同理，位于 `0x26FBD8`）。
2. **旧驱动与配置残留污染（非核心补丁 Bug）**：
   - 该机原诊断报告可见独显 Class 注册表项已排至 `\0002`、双 DriverStore 共存（`u0206916` 独显 + `u0206915` 核显）、多次清理着色器缓存均跳过 24~54 个占用文件，且 `boot_recover.log` 记录 `20:54` / `23:38` / `00:08` 曾 3 次在打补丁后重启触发开机自愈还原（最后两次 `00:12` / `00:31` 期间未重启仍无效）。
   - 普通卸载/覆盖重装不会清除 `User.blb`，而 AMD Cleanup Utility / DDU 彻底清理重装将旧 `User.blb`、服务、缓存与注册表一并重置后立即恢复。
3. **v1.5.2 检测与诊断盲区**：
   - 当前仅检测/写入全局 `UMD\FsrOverride`，未解析 `%LOCALAPPDATA%\ATI\ACE\APL\User.blb` 中是否存在单游戏 `FsrOverride=0` 覆盖，导致报告全绿但实际被单游戏配置拦住；
   - 顺带核实 `amdxcffx64.dll` 在 P2（`0x21A579`）之前存在硬门禁 `0x21A556`（`cmp dword ptr [rsp + 0x68], 0x21b`，强制要求游戏 `amd_fidelityfx_dx12.dll` 签名公钥编码长度为 539 字节 / RSA-4096），而 `ScanGameDirectoryForFsr` 尚未标注非 RSA-4096 自签名 DLL 风险。

### 临时应对方案（客服回复口径）
- 打开 AMD Adrenalin →「游戏 → 游戏」重置对应游戏的配置文件，或退出 Adrenalin 后删除/重命名 `%LOCALAPPDATA%\ATI\ACE\APL\User.blb` 并重启 Adrenalin；
- 若仍无效，使用 **AMD Cleanup Utility** 或 **DDU** 彻底清理后重新安装 Adrenalin 26.10.1 及以上驱动（最小化/仅驱动安装需在 NovaFSR「工具」开启 `UMD\FsrOverride`）；
- 启用补丁后**不要重启电脑**（重启会触发开机自愈还原），并在「工具」开启「超分模型水印（`MLSR-WATERMARK`）」后彻底重启游戏与启动器核验水印。

### 修复方案（已完成）
- [x] `DriverEngine` 新增 `%LOCALAPPDATA%\ATI\ACE\APL\User.blb` 只读 BWJE 解析（检测 `FsrOverride=0` 的单游戏覆盖项，带 8 字节对齐扫描兜底）及 `BackupAndResetAdrenalinUserBlb()` 一键备份重置；结果输出至 `--status` 与诊断报告，并在启用确认页/工具页提供警告及一键操作按钮。
- [x] `NativeWin32.SignatureCheckResult` 与 `DriverEngine.ScanGameDirectoryForFsr` 增加签发证书公钥算法、位数与编码长度检测，明确标注非 RSA-4096（`0x21B` 字节）自签名 DLL 风险。
- [x] 在内置文档与 `使用说明.txt` 排障章节补充 `User.blb` 单游戏覆盖冲突与 AMD Cleanup Utility / DDU 干净重装驱动指引。

---

## [FB-011] RX 9070 XT（`DEV_7550`）被误判为 `RX 9070` / `ModifiedExternally`

- **反馈日期**：2026-12-27
- **涉及版本**：v1.5.2
- **模块**：改显卡型号（`src/GpuSpoofEngine.cs` / `src/DriverEngine.cs`）
- **状态**：已修复 (v1.5.3)
- **优先级**：中

### 问题现象
撼讯 PowerColor RX 9070 XT（`PCI\VEN_1002&DEV_7550&SUBSYS_2435148C&REV_C0`）在诊断报告中被显示为：
`Display: AMD Radeon RX 9070 XT | OrigHW: AMD Radeon RX 9070 | SpoofState: ModifiedExternally`。
该误判不影响 FSR 4 补丁识别与写入（`DriverEngine` 按硬件 `DEV_7550` 正常识别为 `rx9000`），但会导致 `CanSpoof=false`，从而在工具页锁死「改为 RX 560」功能。

### 根因定位
1. `src/GpuSpoofEngine.cs` 的 `FindInfStringKeyByHardwareId`（约 L869-L886）对 INF 设备行使用 `line.IndexOf(target, StringComparison.OrdinalIgnoreCase)` **子串模糊匹配**，而非解析逗号右侧完整 HWID 做精确匹配；对于 `DEV_7550`（RX 9070 XT / 9070 / 9070 GRE 共用同一 `DEV_ID`）的 `u0206916.inf`，一旦 `DeviceDesc` 回退到按 `MatchingDeviceId` 反查，容易串号误命中靠前的 `AMD Radeon RX 9070` 条目，进而让 `InspectGpu` 误判为 `ModifiedExternally`。
2. 诊断报告当前在 `SpoofState != Original` 时未打印原始 `InfPath`、`MatchingDeviceId`、`DeviceDesc`、`DriverDesc`、`HardwareInformation.AdapterString`，不便一眼区分是旧驱动脏注册表还是 INF 反查串号误判（待用户清理重装驱动后复核新报告即可进一步交叉验证）。

### 临时应对方案（客服回复口径）
- 若仅使用 FSR 4 补丁加速与倍率调整，可直接忽略该显示（补丁逻辑不受 `SpoofState` 影响）；
- 若需确认显卡是否为原装 RX 9070 XT，可用 GPU-Z 查看 Shaders 数量（4096 为 RX 9070 XT）；若之前有过改名或多次覆盖装驱动，可通过 AMD Cleanup Utility / DDU 干净重装驱动后复核。

### 修复方案（已完成）
- [x] 修复 `GpuSpoofEngine.FindInfStringKeyByHardwareId` 为剥离注释后解析 INF 设备行逗号右侧整段 HWID 做精确匹配（按 `SUBSYS+REV` > `matchingDevId` > `SUBSYS` > `DEV+REV` > `DEV` 优先级匹配），避免多型号共用 `DEV_ID` 时串号误判。
- [x] 增强 `DriverEngine.BuildDiagnosticReport`：在 `SpoofState != Original` 时附加输出原始 `InfPath`、`MatchingDeviceId`、`DeviceDesc`、`DriverDesc` 与 `HardwareInformation.AdapterString`。

---

## [FB-012] v1.5.2 字体模糊与主动排查发现的 UI/并发缺陷

- **反馈日期**：2026-12-27
- **涉及版本**：v1.5.2
- **模块**：UI 渲染、布局、音效与配置（`src/MainWindow.cs` / `src/NativeWin32.cs` / `src/TitaniumControls.cs` / `src/KnobAcousticEngine.cs` / `app.manifest`）
- **状态**：已修复 (v1.5.3)
- **优先级**：高

### 根因定位
1. **字体模糊与毛边刺眼（FB-012 核心，实机 Windows 11 2560×1440 125% / 120 DPI 实测与字库核查实锤）**：
   - **全局透明 DWM 表面静默禁用硬件 ClearType**：`MainWindow()` 与 `NativeWin32.ApplyWindowBackdrop` 对 Default / Hermes / Y2K 三套不透明主题仍无条件设置了 `GlassFrameThickness = -1`、`DwmExtendFrameIntoClientArea(-1)`、`CompositionTarget.BackgroundColor = Transparent`、`Window.Background = Transparent`，导致 WPF 在全窗口透明渲染目标上静默降级为灰度抗锯齿（v1.5.2 原版发虚的底层原因）。
   - **`TextFormattingMode.Display` 在无 ClearType 与 125% DPI 下严重退化**：上一版在未恢复不透明表面的情况下切换 `Display` 模式，在 125% DPI + 无 ClearType 表面上产生明显 1px 硬锯齿、毛边与笔画粗细不均，实机观感比原版 `Ideal` 更刺眼。
   - **中文被强行渲染成 `Noto Serif SC`（思源宋体）**：`TitaniumFonts.Serif` 原本将 `Noto Serif SC`、`Georgia` 排在 `Microsoft YaHei UI` 之前，且全项目 20+ 处中文 UI（如「启用 Exact 加速」「原版」「升频模型」「渲染倍率」、弹层/弹窗/文档标题）绑定了 `TitaniumFonts.Serif`；在装有 `Noto Serif SC` 的系统上，12–16px 宋体细横画与尖锐三角衬线在屏幕与彩色按钮上呈现明显毛刺与刺眼感。
   - **无 hinting 字体抢占微软雅黑回退**：`TitaniumFonts.Sans` 与 `TitaniumFonts.Mono` 优先引用无 TrueType hinting / `gasp` 表的内嵌 `AnthropicSans`/`AnthropicMono` 及 `Noto Sans SC`，在小号（11–14px）UI 文本下开 `Ideal` 偏虚、开 `Display` 锯齿刺眼。
   - **旋钮 `Viewbox` 内残留 1px 错位白边重影**：`TitaniumKnobControl` 中「渲染倍率」标签（`labelShadow`）与外圈刻度按钮（`CreateScaleLabelButton` 内 `sh`）仍叠加 1–1.2px 偏移的 `KnobScaleShadow` 文本层，在非整数缩放矩阵下呈现明显白边毛刺；叠加此前容器 `DropShadowEffect` 与 `BitmapCache` 导致整体发虚。
2. **主动排查发现的 5 个未知缺陷**：
   - `CreateRecessedHeaderChip` 外层 `bd` 设置 `Padding` 导致内层底部边框 `bot` 水平缩进产生底边重影残边；
   - `KnobAcousticEngine.PlayPreviewSequence` 在后台线程缓存并写回 `IsMuted`，试听期间切换静音复选框会出现竞态回滚；
   - 顶栏增加「赞助」至 5 个芯片后，在 `Width=680` 窄窗下存在挤压重叠风险；
   - 切换主题重建 UI 时丢失工具页游戏扫描结果卡片，且未同步 `_isBusy` 禁用态；
   - `app.manifest` 的 `assemblyIdentity version` 仍停留在 `1.2.1.0`。

### 修复方案（已完成）
- [x] **恢复非 `MacGlass` 主题不透明窗口表面与硬件 ClearType**：`NativeWin32.ApplyWindowBackdrop` 仅在 `enableAcrylic == true` 时传 `MARGINS(-1)`，不透明主题传 `MARGINS(0)`（Win11 下 `DWMWCP_ROUND` 仍保留系统圆角与阴影）；`MainWindow` 抽出 `ApplyWindowSurfaceAndTextMode()`（在构造、`OnWindowSourceInitialized`、`ApplyAppearanceChange` 调用）：Default / Hermes / Y2K 使用 `GlassFrameThickness = 0`（Win10 兜底 `0,0,0,1`）、不透明 `ChassisBrush()` 与对应不透明 `CompositionTarget.BackgroundColor`，启用 `TextFormattingMode.Ideal` + `TextRenderingMode.ClearType`；`MacGlass` 主题使用透明表面 + `TextFormattingMode.Ideal` + `TextRenderingMode.Grayscale`；全项目彻底移除 `TextFormattingMode.Display`、`TextHintingMode.Fixed` 与 `RenderOptions.SetClearTypeHint`。
- [x] **修复次级弹窗字体模式**：`CreateTitaniumModalWindow`（`AllowsTransparency = true`）改为 `TextFormattingMode.Ideal` + `TextRenderingMode.Grayscale`，移除 `TextFormattingMode.Display`。
- [x] **完整保留 Claude（Anthropic）字体家族**：`build.ps1` 重新打包全部 12 个 `AnthropicSans`/`AnthropicSerif`/`AnthropicMono` `.ttf` 字体；`TitaniumFonts` 恢复 `AnthropicSans` / `AnthropicSerif` / `AnthropicMono`（含 `Noto Sans SC` / `Noto Serif SC` / `Microsoft YaHei UI` 回退链），并恢复原版标题/按钮的 `TitaniumFonts.Serif` 视觉风格；移除 `brandText`/`_lcdDeviceName`/`_ratioText` 的局部 `Grayscale` 覆盖，统一继承窗口的 `Ideal + ClearType`（`MacGlass` 与弹窗下为 `Ideal + Grayscale`）。
- [x] **清除旋钮错位白边重影**：删除 `TitaniumKnobControl` 中「渲染倍率」下方的 `labelShadow` 与 `CreateScaleLabelButton` 中的 `sh` 偏移重影 `TextBlock`，并保留 `_lcdOuter`、`_overlaySheet`、`WrapTitaniumModalChrome` 兄弟阴影解耦、无 `BitmapCache` 与 `UseLayoutRounding`/`SnapsToDevicePixels`。
- [x] `CreateRecessedHeaderChip` 将 `Padding` 移至内层 `bot`，彻底消除底边内缩重影。
- [x] 移除 `KnobAcousticEngine.PlayPreviewSequence` 中读写 `IsMuted` 的竞态逻辑。
- [x] 顶栏「外观」右侧新增「赞助」芯片与双列像素级对齐收款码弹层（`512×512` 居中裁切 PNG，微信绿 `#07C160` + 支付宝蓝 `#1678FF`），并在 `ApplyResponsiveLayout` 增加 `width < 760` 窄窗芯片紧凑布局。
- [x] 缓存 `_lastDiagReports` 并在 `BuildToolsSheetContent` 重建时自动重绘；`ApplyAppearanceChange` 末尾同步 `_isBusy` 禁用态。
- [x] 同步 `app.manifest` 版本号至 `1.5.2.0`。
