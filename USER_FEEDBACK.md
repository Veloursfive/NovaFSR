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
