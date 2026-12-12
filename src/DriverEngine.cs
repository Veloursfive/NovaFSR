using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Management;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace NovaFSR
{
    public enum PatchScanState
    {
        OriginalPatchable,
        Patched,
        UnsupportedPattern,
        FileNotFound,
        Error
    }

    public class PatternRule
    {
        public string Name { get; set; }
        public string Type { get; set; } // "direct" or "anchored"
        public string Pattern { get; set; }
        public int PatchDelta { get; set; }
        public string AnchorPattern { get; set; }
        public string SubPattern { get; set; }
        public int WindowBytes { get; set; }
        public string OriginalBytes { get; set; }
        public string PatchedBytes { get; set; }
    }

    public class DeltaForceCrashFixSite
    {
        public bool Available { get; set; }
        public bool AlreadyPatched { get; set; }
        public int WrapperSizeImmRaw { get; set; }   // +1 of mov edx, 0x18 (BA 18 00 00 00 -> BA 00 B2 06 00)
        public int HookSiteRaw { get; set; }         // 5-byte: 48 89 1E EB 3B (mov [rsi], rbx; jmp epilogue)
        public int CaveRaw { get; set; }             // 16-byte aligned zero slack in .text
        public uint HookSiteRva { get; set; }
        public uint ReturnTargetRva { get; set; }    // target of original EB xx (e.g. 0x21881C)
        public uint CaveRva { get; set; }
        public int TextSectionHeaderOff { get; set; }
        public uint TextOriginalVirtualSize { get; set; }
        public uint TextNewVirtualSize { get; set; }
        public string StatusSummary { get; set; }
    }

    public class Fsr4LiteProviderPatchEntry
    {
        public string ProviderName { get; set; }
        public bool IsLite { get; set; }
        public uint CanProvideRva { get; set; }
        public int CanProvideRaw { get; set; }
        public bool AlreadyPatched { get; set; }
    }

    public class Fsr4LiteModelSite
    {
        public bool Available { get; set; }
        public bool AlreadyPatched { get; set; }
        public List<Fsr4LiteProviderPatchEntry> Entries { get; set; }
        public string StatusSummary { get; set; }
    }

    public class PatchScanResult
    {
        public PatchScanState State { get; set; }
        public int PatchOffset { get; set; }
        public string SectionName { get; set; }
        public string RuleName { get; set; }
        public byte[] OriginalBytes { get; set; }
        public byte[] PatchedBytes { get; set; }
        public string Message { get; set; }
        public DeltaForceCrashFixSite CrashFix { get; set; }
        public Fsr4LiteModelSite LiteModel { get; set; }
    }

    public class AmdGpuInfo
    {
        public string DisplayName { get; set; }
        public string PnpDeviceId { get; set; }
        public string HardwareDevId { get; set; }
        public string DriverVersion { get; set; }         // Internal WMI version (for precise update tracking)
        public string FriendlyDriverVersion { get; set; } // Human-readable Adrenalin version e.g. 26.11.2
        public string Status { get; set; }
        public bool IsLikelyIntegrated { get; set; }
        public string AmdxcffxPath { get; set; }
        public string FileVersion { get; set; }
        public long FileSize { get; set; }
        public string Sha256 { get; set; }
        public SignatureCheckResult Signature { get; set; }
        public PatchScanResult Scan { get; set; }

        public string ShownDriverVersion
        {
            get { return !string.IsNullOrWhiteSpace(FriendlyDriverVersion) ? FriendlyDriverVersion : DriverVersion; }
        }

        public string ComboLabel
        {
            get
            {
                string tag = IsLikelyIntegrated ? "核显" : "独显";
                string st = string.Equals(Status, "OK", StringComparison.OrdinalIgnoreCase) ? "" : (" [" + Status + "]");
                return string.Format("{0}  [{1}]  驱动 {2}{3}",
                    DisplayName, tag, ShownDriverVersion, st);
            }
        }

        public override string ToString()
        {
            return ComboLabel;
        }
    }

    public class GuardState
    {
        public bool PendingRecovery { get; set; }
        public string TargetPath { get; set; }
        public string PnpDeviceId { get; set; }
        public string DriverVersion { get; set; }
        public string FileVersion { get; set; }
        public string OriginalSha256 { get; set; }
        public string PatchedSha256 { get; set; }
        public string OriginalSddl { get; set; }
        public string BackupRelPath { get; set; }
        public int PatchOffset { get; set; }
        public string RuleName { get; set; }
        public string PatchedAtUtc { get; set; }
        public bool BootTaskArmed { get; set; }
    }

    public class UserSettings
    {
        public bool RiskAcknowledged { get; set; }
        public bool EnableBootSelfHeal { get; set; }
        public bool AutoCleanShaderCache { get; set; }
        public bool EnableDeltaForceCrashFix { get; set; }
        public bool EnableFsr4LiteModel { get; set; }
        public string SelectedPnpDeviceId { get; set; }

        public static UserSettings CreateDefault()
        {
            return new UserSettings
            {
                RiskAcknowledged = false,
                EnableBootSelfHeal = true,
                AutoCleanShaderCache = false,
                EnableDeltaForceCrashFix = true,
                EnableFsr4LiteModel = false,
                SelectedPnpDeviceId = ""
            };
        }
    }

    public class ShaderCacheCleanResult
    {
        public int DeletedFiles { get; set; }
        public int SkippedFiles { get; set; }
        public long FreedBytes { get; set; }
        public string Summary { get; set; }
    }

    public class OperationResult
    {
        public bool Success { get; set; }
        public string Message { get; set; }
        public List<LockingProcessInfo> LockingProcesses { get; set; }

        public static OperationResult Ok(string msg)
        {
            return new OperationResult { Success = true, Message = msg };
        }

        public static OperationResult Fail(string msg, List<LockingProcessInfo> locks = null)
        {
            return new OperationResult { Success = false, Message = msg, LockingProcesses = locks };
        }
    }

    public class GameFsrDllReport
    {
        public string FileName { get; set; }
        public string RelativePath { get; set; }
        public string FileVersion { get; set; }
        public bool SignatureValid { get; set; }
        public string SignerName { get; set; }
        public string Verdict { get; set; }
        public bool IsVendorSignedCandidate { get; set; }
    }

    public class DriverUpdateGuardInfo
    {
        public bool WuDriverUpdatesBlocked { get; set; }
        public bool AdrenalinInstalled { get; set; }
        public string Summary { get; set; }
    }

    public static class DriverEngine
    {
        public const string AppName = "NovaFSR";
        public const string AppVersion = "1.3.2";
        public const string AuthorName = "时一Five";
        public const string BootTaskName = @"\NovaFSR_BootSelfHeal";

        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 10 * 1024 * 1024 };
        private static readonly object StateLock = new object();
        private static GuardState _inMemoryState;

        public static string BaseDir
        {
            get { return AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\'); }
        }

        public static string ExePath
        {
            get { return Process.GetCurrentProcess().MainModule.FileName; }
        }

        /// <summary>
        /// Persistent machine-wide data root (%ProgramData%\NovaFSR) so moving/upgrading NovaFSR.exe
        /// or cleaning temp/download folders never loses guard_state.json or original driver backups.
        /// </summary>
        public static string PersistentDataDir
        {
            get
            {
                try
                {
                    string progData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
                    if (!string.IsNullOrWhiteSpace(progData))
                        return Path.Combine(progData, AppName);
                }
                catch { }
                return BaseDir;
            }
        }

        public static string LegacyStateDir { get { return Path.Combine(BaseDir, "state"); } }
        public static string LegacyBackupDir { get { return Path.Combine(BaseDir, "backups"); } }
        public static string LegacyStateFile { get { return Path.Combine(LegacyStateDir, "guard_state.json"); } }

        public static string StateDir { get { return Path.Combine(PersistentDataDir, "state"); } }
        public static string BackupDir { get { return Path.Combine(PersistentDataDir, "backups"); } }
        public static string LogsDir { get { return Path.Combine(PersistentDataDir, "logs"); } }
        public static string StateFile { get { return Path.Combine(StateDir, "guard_state.json"); } }
        public static string StateBackupFile { get { return Path.Combine(StateDir, "guard_state.json.bak"); } }
        public static string SettingsFile { get { return Path.Combine(StateDir, "settings.json"); } }
        public static string LegacySettingsFile { get { return Path.Combine(LegacyStateDir, "settings.json"); } }
        public static string RulesFile { get { return Path.Combine(BaseDir, "rules.json"); } }

        // ==================== State & Settings (Dual-Location, Crash-Safe & Lock-Tolerant) ====================
        internal static string ReadTextSharedWithRetry(string path)
        {
            Exception lastEx = null;
            for (int attempt = 0; attempt < 3; attempt++)
            {
                try
                {
                    using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    using (var sr = new StreamReader(fs, Encoding.UTF8))
                    {
                        return sr.ReadToEnd();
                    }
                }
                catch (FileNotFoundException) { return null; }
                catch (DirectoryNotFoundException) { return null; }
                catch (Exception ex)
                {
                    lastEx = ex;
                    if (attempt < 2) Thread.Sleep(120);
                }
            }
            if (lastEx != null)
                AppendLog("guard.log", "ReadTextSharedWithRetry failed for " + path + ": " + lastEx.Message);
            return null;
        }

        internal static void WriteTextAtomicDurable(string targetPath, string content)
        {
            string dir = Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            string tmp = targetPath + ".tmp." + Guid.NewGuid().ToString("N").Substring(0, 8);
            try
            {
                byte[] bytes = new UTF8Encoding(false).GetBytes(content);
                using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    fs.Write(bytes, 0, bytes.Length);
                    fs.Flush(true);
                }

                Exception lastEx = null;
                for (int attempt = 0; attempt < 3; attempt++)
                {
                    try
                    {
                        if (File.Exists(targetPath))
                            File.Replace(tmp, targetPath, null);
                        else
                            File.Move(tmp, targetPath);
                        return;
                    }
                    catch (Exception ex)
                    {
                        lastEx = ex;
                        if (attempt < 2) Thread.Sleep(150);
                    }
                }

                // Fallback for filesystems/AV scanners where File.Replace fails transiently
                try
                {
                    File.Copy(tmp, targetPath, true);
                    return;
                }
                catch
                {
                    if (lastEx != null) throw lastEx;
                    throw;
                }
            }
            finally
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
            }
        }

        private static GuardState TryLoadStateFromFile(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                return null;
            try
            {
                string raw = ReadTextSharedWithRetry(path);
                if (string.IsNullOrWhiteSpace(raw)) return null;
                var s = Json.Deserialize<GuardState>(raw);
                if (s != null && !string.IsNullOrWhiteSpace(s.TargetPath))
                    return s;
            }
            catch (Exception ex)
            {
                AppendLog("guard.log", "LoadState parse failed (" + path + "): " + ex.Message);
            }
            return null;
        }

        public static GuardState LoadState()
        {
            lock (StateLock)
            {
                string[] candidates = new[]
                {
                    StateFile,
                    StateBackupFile,
                    LegacyStateFile,
                    LegacyStateFile + ".bak"
                };

                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (string path in candidates)
                {
                    if (string.IsNullOrWhiteSpace(path)) continue;
                    string full;
                    try { full = Path.GetFullPath(path); } catch { full = path; }
                    if (!seen.Add(full)) continue;

                    var loaded = TryLoadStateFromFile(full);
                    if (loaded != null)
                    {
                        _inMemoryState = loaded;
                        // Self-heal primary ProgramData state if loaded from .bak or legacy directory
                        if (!string.Equals(full, Path.GetFullPath(StateFile), StringComparison.OrdinalIgnoreCase))
                        {
                            try { SaveState(loaded); } catch { }
                        }
                        return loaded;
                    }
                }

                if (_inMemoryState != null && !string.IsNullOrWhiteSpace(_inMemoryState.TargetPath))
                {
                    AppendLog("guard.log", "LoadState recovered from in-memory snapshot after disk state vanished.");
                    try { SaveState(_inMemoryState); } catch { }
                    return _inMemoryState;
                }

                return null;
            }
        }

        public static void SaveState(GuardState state)
        {
            if (state == null) return;
            lock (StateLock)
            {
                _inMemoryState = state;
                string json = Json.Serialize(state);

                Exception primaryEx = null;
                try
                {
                    WriteTextAtomicDurable(StateFile, json);
                    try { WriteTextAtomicDurable(StateBackupFile, json); } catch { }
                }
                catch (Exception ex)
                {
                    primaryEx = ex;
                    AppendLog("guard.log", "SaveState primary failed: " + ex.Message);
                }

                // Also mirror to legacy exe-local state folder when different (for portability / old backups)
                try
                {
                    if (!string.Equals(Path.GetFullPath(LegacyStateFile), Path.GetFullPath(StateFile), StringComparison.OrdinalIgnoreCase))
                    {
                        WriteTextAtomicDurable(LegacyStateFile, json);
                    }
                }
                catch (Exception ex)
                {
                    if (primaryEx != null)
                        throw new IOException("无法写入补丁状态文件：" + primaryEx.Message + " / " + ex.Message, ex);
                }
            }
        }

        public static UserSettings LoadSettings()
        {
            string[] candidates = new[] { SettingsFile, LegacySettingsFile };
            foreach (string path in candidates)
            {
                try
                {
                    if (!File.Exists(path)) continue;
                    string raw = ReadTextSharedWithRetry(path);
                    if (string.IsNullOrWhiteSpace(raw)) continue;
                    var s = Json.Deserialize<UserSettings>(raw);
                    if (s != null)
                    {
                        if (raw.IndexOf("EnableDeltaForceCrashFix", StringComparison.OrdinalIgnoreCase) < 0)
                            s.EnableDeltaForceCrashFix = true;
                        return s;
                    }
                }
                catch { }
            }
            return UserSettings.CreateDefault();
        }

        public static void SaveSettings(UserSettings settings)
        {
            try
            {
                string json = Json.Serialize(settings);
                WriteTextAtomicDurable(SettingsFile, json);
            }
            catch { }
        }

        public static void AppendLog(string logFileName, string line)
        {
            try
            {
                Directory.CreateDirectory(LogsDir);
                string path = Path.Combine(LogsDir, logFileName);
                string stamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                File.AppendAllText(path, "[" + stamp + "] " + line + Environment.NewLine, Encoding.UTF8);
            }
            catch { }
        }

        // ==================== SHA256 ====================
        public static string ComputeSha256(string filePath)
        {
            using (var sha = SHA256.Create())
            using (var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                byte[] hash = sha.ComputeHash(fs);
                var sb = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++)
                    sb.AppendFormat("{0:X2}", hash[i]);
                return sb.ToString();
            }
        }

        // ==================== GPU Discovery (PCI Hardware-First, Registry-Name Spoof Safe) ====================
        public static List<AmdGpuInfo> DiscoverAmdGpus()
        {
            var list = new List<AmdGpuInfo>();
            string friendlyAdrenalinVer = ReadFriendlyAdrenalinVersion();
            try
            {
                using (var searcher = new ManagementObjectSearcher(
                    "SELECT Name, PNPDeviceID, DriverVersion, Status, InstalledDisplayDrivers FROM Win32_VideoController"))
                {
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        string pnp = Convert.ToString(obj["PNPDeviceID"]) ?? "";
                        if (!pnp.StartsWith("PCI\\VEN_1002", StringComparison.OrdinalIgnoreCase))
                            continue;

                        string name = Convert.ToString(obj["Name"]) ?? "AMD Radeon GPU";
                        string driverVer = Convert.ToString(obj["DriverVersion"]) ?? "未知";
                        string status = Convert.ToString(obj["Status"]) ?? "Unknown";
                        string installed = Convert.ToString(obj["InstalledDisplayDrivers"]) ?? "";

                        string devId = "DEV_????";
                        var m = Regex.Match(pnp, @"DEV_([0-9A-Fa-f]{4})", RegexOptions.IgnoreCase);
                        if (m.Success) devId = "DEV_" + m.Groups[1].Value.ToUpperInvariant();

                        string dllPath = FindAmdxcffxFromInstalledDrivers(installed);
                        var gpu = new AmdGpuInfo
                        {
                            DisplayName = name,
                            PnpDeviceId = pnp,
                            HardwareDevId = devId,
                            DriverVersion = driverVer,
                            FriendlyDriverVersion = friendlyAdrenalinVer,
                            Status = status,
                            IsLikelyIntegrated = DetectLikelyIntegrated(devId, name),
                            AmdxcffxPath = dllPath ?? ""
                        };

                        if (!string.IsNullOrEmpty(dllPath) && File.Exists(dllPath))
                        {
                            var fi = new FileInfo(dllPath);
                            gpu.FileSize = fi.Length;
                            gpu.FileVersion = FileVersionInfo.GetVersionInfo(dllPath).FileVersion ?? "未知";
                            gpu.Sha256 = ComputeSha256(dllPath);
                            gpu.Signature = NativeWin32.VerifyFileSignature(dllPath);
                            gpu.Scan = ScanAmdxcffx(dllPath);
                        }
                        else
                        {
                            gpu.FileVersion = "未找到";
                            gpu.Sha256 = "";
                            gpu.Signature = new SignatureCheckResult { IsValid = false, StatusText = "未找到 amdxcffx64.dll" };
                            gpu.Scan = new PatchScanResult { State = PatchScanState.FileNotFound, Message = "当前显卡驱动目录中不存在 amdxcffx64.dll（驱动过旧或不支持 FSR 4 组件）" };
                        }

                        list.Add(gpu);
                    }
                }
            }
            catch { }

            // Sort: Active OK + Discrete GPU + Has amdxcffx64.dll first!
            list.Sort((a, b) =>
            {
                int scoreA = ScoreGpuPriority(a);
                int scoreB = ScoreGpuPriority(b);
                return scoreB.CompareTo(scoreA);
            });

            return list;
        }

        private static string ReadFriendlyAdrenalinVersion()
        {
            // 1. AMD Install Manager (Adrenalin 25.x / 26.x+ stores e.g. "26.11.2")
            string[] regPaths = new[]
            {
                @"SOFTWARE\AMD\AMDInstallManager\CheckForUpdates\GraphicsDriverConsumer",
                @"SOFTWARE\AMD\AMDInstallManager\CheckForUpdates\GraphicsDriverOptional"
            };
            foreach (string path in regPaths)
            {
                try
                {
                    using (var key = Registry.LocalMachine.OpenSubKey(path))
                    {
                        if (key == null) continue;
                        string v = Convert.ToString(key.GetValue("VersionCurrentlyInstalled")) ?? "";
                        if (IsShortMarketingVersion(v)) return v.Trim();
                    }
                }
                catch { }
            }

            // 2. Classic RadeonSoftwareVersion under SOFTWARE\AMD\CN or Display Class keys
            try
            {
                using (var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\AMD\CN"))
                {
                    if (key != null)
                    {
                        string v = Convert.ToString(key.GetValue("RadeonSoftwareVersion")) ?? "";
                        if (IsShortMarketingVersion(v)) return v.Trim();
                    }
                }
            }
            catch { }

            try
            {
                using (var cls = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}"))
                {
                    if (cls != null)
                    {
                        foreach (string sub in cls.GetSubKeyNames())
                        {
                            if (sub.Length != 4) continue;
                            using (var sk = cls.OpenSubKey(sub))
                            {
                                if (sk == null) continue;
                                string v = Convert.ToString(sk.GetValue("RadeonSoftwareVersion")) ?? "";
                                if (IsShortMarketingVersion(v)) return v.Trim();
                            }
                        }
                    }
                }
            }
            catch { }

            return "";
        }

        private static bool IsShortMarketingVersion(string v)
        {
            return !string.IsNullOrWhiteSpace(v) && Regex.IsMatch(v.Trim(), @"^\d{2}\.\d{1,2}\.\d{1,2}(\.\d{1,2})?$");
        }

        public static bool IsRunningFromTempArchive()
        {
            try
            {
                string full = Path.GetFullPath(BaseDir).ToLowerInvariant();
                string temp = Path.GetFullPath(Path.GetTempPath()).TrimEnd('\\').ToLowerInvariant();
                if (full.StartsWith(temp + "\\") || full == temp)
                    return true;
                string[] tempHints = new[]
                {
                    @"\rar$ex", @"\7zo", @"\temp1_", @"\bnz.",
                    @"\360zip", @"\haozip", @"\kuaizip", @"\bandizip",
                    @"\wzse", @"\winzip", @"\appdata\local\temp\"
                };
                foreach (string h in tempHints)
                {
                    if (full.Contains(h))
                        return true;
                }
            }
            catch { }
            return false;
        }

        private static int ScoreGpuPriority(AmdGpuInfo g)
        {
            int s = 0;
            if (string.Equals(g.Status, "OK", StringComparison.OrdinalIgnoreCase)) s += 100;
            if (!g.IsLikelyIntegrated) s += 50;
            if (!string.IsNullOrEmpty(g.AmdxcffxPath)) s += 30;
            if (g.Scan != null && (g.Scan.State == PatchScanState.OriginalPatchable || g.Scan.State == PatchScanState.Patched)) s += 20;
            return s;
        }

        private static bool DetectLikelyIntegrated(string devId, string name)
        {
            // Heuristic by known AMD APU PCI Device ID prefixes (11xx/13xx/14xx/15xx/16xx/19xx are Ryzen/Phoenix/Raphael/Strix iGPUs)
            if (devId.StartsWith("DEV_15") || devId.StartsWith("DEV_16") ||
                devId.StartsWith("DEV_13") || devId.StartsWith("DEV_14") ||
                devId.StartsWith("DEV_11") || devId.StartsWith("DEV_19"))
                return true;
            if (name.IndexOf("Radeon(TM) Graphics", StringComparison.OrdinalIgnoreCase) >= 0 ||
                Regex.IsMatch(name, @"Radeon\s+(610|660|680|740|760|780|880|890)M\b", RegexOptions.IgnoreCase))
                return true;
            return false;
        }

        private static string FindAmdxcffxFromInstalledDrivers(string installed)
        {
            if (string.IsNullOrWhiteSpace(installed)) return null;
            var checkedDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string rawPart in installed.Split(new[] { ',', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string p = rawPart.Trim();
                if (string.IsNullOrEmpty(p)) continue;
                string dir = Path.GetDirectoryName(p);
                if (string.IsNullOrEmpty(dir) || !checkedDirs.Add(dir)) continue;

                string candidate = Path.Combine(dir, "amdxcffx64.dll");
                if (File.Exists(candidate))
                    return Path.GetFullPath(candidate);
            }
            return null;
        }

        // ==================== PE Executable Section Parser & Pattern Scanner ====================
        private struct PeSectionRange
        {
            public string Name;
            public int HeaderOffset;
            public uint VirtualAddress;
            public uint VirtualSize;
            public int RawOffset;
            public int RawSize;
            public uint Characteristics;
        }

        private static bool ParsePe64Layout(byte[] data, out ulong imageBase, out List<PeSectionRange> allSections)
        {
            imageBase = 0;
            allSections = new List<PeSectionRange>();
            if (data == null || data.Length < 0x100) return false;
            if (data[0] != 'M' || data[1] != 'Z') return false;

            int peOff = BitConverter.ToInt32(data, 0x3C);
            if (peOff <= 0 || peOff + 24 + 32 >= data.Length) return false;
            if (data[peOff] != 'P' || data[peOff + 1] != 'E' || data[peOff + 2] != 0 || data[peOff + 3] != 0)
                return false;

            ushort numSections = BitConverter.ToUInt16(data, peOff + 6);
            ushort optHeaderSize = BitConverter.ToUInt16(data, peOff + 20);
            int optOff = peOff + 24;
            if (optHeaderSize < 32 || optOff + optHeaderSize > data.Length) return false;

            ushort magic = BitConverter.ToUInt16(data, optOff);
            if (magic != 0x20B) return false; // PE32+ (x64)
            imageBase = BitConverter.ToUInt64(data, optOff + 24);

            int secTableOff = optOff + optHeaderSize;
            for (int i = 0; i < numSections; i++)
            {
                int off = secTableOff + i * 40;
                if (off + 40 > data.Length) break;

                uint virtSize = BitConverter.ToUInt32(data, off + 8);
                uint virtAddr = BitConverter.ToUInt32(data, off + 12);
                uint rawSize = BitConverter.ToUInt32(data, off + 16);
                uint rawPtr = BitConverter.ToUInt32(data, off + 20);
                uint chars = BitConverter.ToUInt32(data, off + 36);

                string name = Encoding.ASCII.GetString(data, off, 8).TrimEnd('\0');
                int clampedSize = rawPtr < (uint)data.Length
                    ? (int)Math.Min(rawSize, (uint)data.Length - rawPtr)
                    : 0;
                allSections.Add(new PeSectionRange
                {
                    Name = name,
                    HeaderOffset = off,
                    VirtualAddress = virtAddr,
                    VirtualSize = virtSize,
                    RawOffset = (int)rawPtr,
                    RawSize = clampedSize,
                    Characteristics = chars
                });
            }
            return allSections.Count > 0;
        }

        private static int PeRvaToRaw(List<PeSectionRange> sections, uint rva)
        {
            for (int i = 0; i < sections.Count; i++)
            {
                var s = sections[i];
                uint span = Math.Max(s.VirtualSize, (uint)s.RawSize);
                if (rva >= s.VirtualAddress && rva < s.VirtualAddress + span)
                {
                    uint delta = rva - s.VirtualAddress;
                    if (delta < (uint)s.RawSize)
                        return s.RawOffset + (int)delta;
                    return -1;
                }
            }
            return -1;
        }

        private static bool PeRawToRva(List<PeSectionRange> sections, int raw, out uint rva)
        {
            for (int i = 0; i < sections.Count; i++)
            {
                var s = sections[i];
                if (raw >= s.RawOffset && raw < s.RawOffset + s.RawSize)
                {
                    rva = s.VirtualAddress + (uint)(raw - s.RawOffset);
                    return true;
                }
            }
            rva = 0;
            return false;
        }

        private static bool IsRvaInExecutableSection(List<PeSectionRange> sections, uint rva, int minRemainingBytes)
        {
            for (int i = 0; i < sections.Count; i++)
            {
                var s = sections[i];
                if ((s.Characteristics & 0x20000000U) == 0 || s.RawSize <= 0) continue;
                if (rva >= s.VirtualAddress && rva + (uint)minRemainingBytes <= s.VirtualAddress + (uint)s.RawSize)
                    return true;
            }
            return false;
        }

        private static int FindBytesExact(byte[] data, int start, int length, byte[] needle, int stride)
        {
            if (needle == null || needle.Length == 0 || length < needle.Length) return -1;
            int end = start + length - needle.Length;
            byte b0 = needle[0];
            for (int i = start; i <= end; i += stride)
            {
                if (data[i] != b0) continue;
                bool ok = true;
                for (int j = 1; j < needle.Length; j++)
                {
                    if (data[i + j] != needle[j]) { ok = false; break; }
                }
                if (ok) return i;
            }
            return -1;
        }

        private static List<PeSectionRange> GetExecutableSections(byte[] data)
        {
            var sections = new List<PeSectionRange>();
            if (data == null || data.Length < 0x100) return sections;
            if (data[0] != 'M' || data[1] != 'Z') return sections;

            int peOff = BitConverter.ToInt32(data, 0x3C);
            if (peOff <= 0 || peOff + 24 >= data.Length) return sections;
            if (data[peOff] != 'P' || data[peOff + 1] != 'E' || data[peOff + 2] != 0 || data[peOff + 3] != 0)
                return sections;

            ushort numSections = BitConverter.ToUInt16(data, peOff + 6);
            ushort optHeaderSize = BitConverter.ToUInt16(data, peOff + 20);
            int secTableOff = peOff + 24 + optHeaderSize;

            for (int i = 0; i < numSections; i++)
            {
                int off = secTableOff + i * 40;
                if (off + 40 > data.Length) break;

                uint virtSize = BitConverter.ToUInt32(data, off + 8);
                uint virtAddr = BitConverter.ToUInt32(data, off + 12);
                uint rawSize = BitConverter.ToUInt32(data, off + 16);
                uint rawPtr = BitConverter.ToUInt32(data, off + 20);
                uint chars = BitConverter.ToUInt32(data, off + 36);

                // IMAGE_SCN_MEM_EXECUTE = 0x20000000
                if ((chars & 0x20000000U) != 0 && rawSize > 0 && rawPtr < (uint)data.Length)
                {
                    string name = Encoding.ASCII.GetString(data, off, 8).TrimEnd('\0');
                    int clampedSize = (int)Math.Min(rawSize, (uint)data.Length - rawPtr);
                    sections.Add(new PeSectionRange
                    {
                        Name = name,
                        HeaderOffset = off,
                        VirtualAddress = virtAddr,
                        VirtualSize = virtSize,
                        RawOffset = (int)rawPtr,
                        RawSize = clampedSize,
                        Characteristics = chars
                    });
                }
            }
            return sections;
        }

        // P4: FSR 4.1.2 Lite (FSR4L-i8) Model Override
        //   Full provider CanProvide(): xor al, al; ret (return false)
        //   Lite provider CanProvide(): test rdx, rdx; setne al; ret (return device != nullptr)
        private static readonly byte[] Fsr4FullDisableBytes = new byte[] { 0x32, 0xC0, 0xC3 };
        private static readonly byte[] Fsr4LiteAllowBytes = new byte[] { 0x48, 0x85, 0xD2, 0x0F, 0x95, 0xC0, 0xC3 };

        private static bool ResolveMsvcRttiVtablesBatch(
            byte[] data,
            ulong imageBase,
            List<PeSectionRange> allSections,
            string[] rttiNames,
            out int[] vtableRaws)
        {
            int count = rttiNames.Length;
            vtableRaws = new int[count];
            uint[] tdRvas = new uint[count];
            for (int i = 0; i < count; i++) vtableRaws[i] = -1;

            // Step 1: Locate TypeDescriptor strings in .data (tiny ~700KB) first, then .rdata fallback
            int foundTd = 0;
            for (int i = 0; i < count; i++)
            {
                byte[] nameBytes = Encoding.ASCII.GetBytes(rttiNames[i] + "\0");
                int namePos = -1;
                for (int pass = 0; pass < 2 && namePos < 0; pass++)
                {
                    string targetSec = (pass == 0) ? ".data" : ".rdata";
                    for (int sIdx = 0; sIdx < allSections.Count; sIdx++)
                    {
                        var s = allSections[sIdx];
                        if (s.RawSize <= 0 || !string.Equals(s.Name, targetSec, StringComparison.OrdinalIgnoreCase))
                            continue;
                        int hit = FindBytesExact(data, s.RawOffset, s.RawSize, nameBytes, 1);
                        if (hit >= 16)
                        {
                            namePos = hit;
                            break;
                        }
                    }
                }
                if (namePos >= 16)
                {
                    uint rva;
                    if (PeRawToRva(allSections, namePos - 16, out rva))
                    {
                        tdRvas[i] = rva;
                        foundTd++;
                    }
                }
            }
            if (foundTd == 0) return false;

            // Step 2: Single pass over .rdata (4-byte aligned) to resolve all CompleteObjectLocators at once
            ulong[] colVas = new ulong[count];
            int foundCol = 0;
            for (int sIdx = 0; sIdx < allSections.Count; sIdx++)
            {
                var s = allSections[sIdx];
                if (s.RawSize < 24 || !string.Equals(s.Name, ".rdata", StringComparison.OrdinalIgnoreCase))
                    continue;

                int start = s.RawOffset;
                int end = start + s.RawSize - 12;
                uint vaBase = s.VirtualAddress;
                for (int pos = start + 12; pos <= end; pos += 4)
                {
                    uint val = BitConverter.ToUInt32(data, pos);
                    for (int k = 0; k < count; k++)
                    {
                        if (colVas[k] != 0 || tdRvas[k] == 0 || val != tdRvas[k]) continue;

                        int colRaw = pos - 12;
                        if (colRaw < start || colRaw + 24 > start + s.RawSize) continue;
                        uint sig = BitConverter.ToUInt32(data, colRaw);
                        uint offset = BitConverter.ToUInt32(data, colRaw + 4);
                        uint pself = BitConverter.ToUInt32(data, colRaw + 20);
                        uint colRva = vaBase + (uint)(colRaw - start);
                        if (sig == 1 && offset == 0 && pself == colRva)
                        {
                            colVas[k] = imageBase + colRva;
                            foundCol++;
                        }
                    }
                    if (foundCol == foundTd) break;
                }
            }
            if (foundCol == 0) return false;

            // Step 3: Single pass over .rdata (8-byte aligned) to resolve all vtable[-1] -> colVa pointers at once
            int foundVt = 0;
            for (int sIdx = 0; sIdx < allSections.Count; sIdx++)
            {
                var s = allSections[sIdx];
                if (s.RawSize < 40 || !string.Equals(s.Name, ".rdata", StringComparison.OrdinalIgnoreCase))
                    continue;

                int start = s.RawOffset;
                int end = start + s.RawSize - 40;
                for (int pos = start; pos <= end; pos += 8)
                {
                    ulong val = BitConverter.ToUInt64(data, pos);
                    for (int k = 0; k < count; k++)
                    {
                        if (vtableRaws[k] >= 0 || colVas[k] == 0 || val != colVas[k]) continue;
                        vtableRaws[k] = pos + 8;
                        foundVt++;
                    }
                    if (foundVt == foundCol) break;
                }
            }

            return foundVt > 0;
        }

        /// <summary>
        /// Dynamically locates FSR 4.1.2 Full & Lite providers via MSVC x64 RTTI vtables (zero hardcoded offsets),
        /// cross-verifying that all providers share ffxProvider_FSR4_Common::CreateContext (vtable slot 3) before
        /// exposing slot 2 (CanProvide) for forcing the lightweight SM 6.4 FSR4L-i8 model on all AMD GPUs.
        /// </summary>
        private static Fsr4LiteModelSite ScanFsr4LiteModel(byte[] data)
        {
            var site = new Fsr4LiteModelSite
            {
                Available = false,
                AlreadyPatched = false,
                Entries = new List<Fsr4LiteProviderPatchEntry>(),
                StatusSummary = "当前驱动不包含 FSR 4.1.2 Lite 模型"
            };

            ulong imageBase;
            List<PeSectionRange> allSections;
            if (!ParsePe64Layout(data, out imageBase, out allSections))
                return site;

            var specs = new[]
            {
                Tuple.Create(".?AVffxProvider_FSR4Lite_Int8@@", "FSR4Lite_Int8", true),
                Tuple.Create(".?AVffxProvider_FSR4@@", "FSR4_FP8", false),
                Tuple.Create(".?AVffxProvider_FSR4_Int8@@", "FSR4_Int8", false),
                Tuple.Create(".?AVffxProvider_FSR4_Int8_Navi2@@", "FSR4_Int8_Navi2", false)
            };

            string[] rttiNames = new string[specs.Length];
            for (int i = 0; i < specs.Length; i++) rttiNames[i] = specs[i].Item1;

            int[] vtRaws;
            if (!ResolveMsvcRttiVtablesBatch(data, imageBase, allSections, rttiNames, out vtRaws))
                return site;

            ulong commonCreateCtxVa = 0;
            uint liteCanProvideRva = 0;
            bool hasLite = false;
            int fullCount = 0;

            for (int i = 0; i < specs.Length; i++)
            {
                string shortName = specs[i].Item2;
                bool isLite = specs[i].Item3;
                int vtRaw = vtRaws[i];

                if (vtRaw < 0)
                {
                    if (isLite) return site; // Driver has no FSR 4.1.2 Lite model
                    continue;
                }

                ulong fn0 = BitConverter.ToUInt64(data, vtRaw + 0);
                ulong fn1 = BitConverter.ToUInt64(data, vtRaw + 8);
                ulong fn2 = BitConverter.ToUInt64(data, vtRaw + 16); // CanProvide
                ulong fn3 = BitConverter.ToUInt64(data, vtRaw + 24); // ffxProvider_FSR4_Common::CreateContext
                if (fn0 <= imageBase || fn1 <= imageBase || fn2 <= imageBase || fn3 <= imageBase)
                    return site;

                uint rva0 = (uint)(fn0 - imageBase);
                uint rva1 = (uint)(fn1 - imageBase);
                uint rva2 = (uint)(fn2 - imageBase);
                uint rva3 = (uint)(fn3 - imageBase);
                if (!IsRvaInExecutableSection(allSections, rva0, 4) ||
                    !IsRvaInExecutableSection(allSections, rva1, 4) ||
                    !IsRvaInExecutableSection(allSections, rva2, 16) ||
                    !IsRvaInExecutableSection(allSections, rva3, 4))
                    return site;

                if (isLite)
                {
                    commonCreateCtxVa = fn3;
                    liteCanProvideRva = rva2;
                    hasLite = true;
                }
                else
                {
                    // Guard against future vtable layout changes: every FSR4 provider must share Common::CreateContext at slot 3
                    if (fn3 != commonCreateCtxVa)
                    {
                        site.StatusSummary = "驱动虚表结构已变更，已安全禁用 Lite 切换";
                        return site;
                    }
                    if (rva2 == liteCanProvideRva)
                    {
                        site.StatusSummary = "驱动 CanProvide 入口重叠，已安全禁用 Lite 切换";
                        return site;
                    }
                    fullCount++;
                }

                int canProvideRaw = PeRvaToRaw(allSections, rva2);
                if (canProvideRaw < 0 || canProvideRaw + 16 > data.Length)
                    return site;

                bool entryPatched = isLite
                    ? BytesMatchAt(data, canProvideRaw, Fsr4LiteAllowBytes)
                    : BytesMatchAt(data, canProvideRaw, Fsr4FullDisableBytes);

                site.Entries.Add(new Fsr4LiteProviderPatchEntry
                {
                    ProviderName = shortName,
                    IsLite = isLite,
                    CanProvideRva = rva2,
                    CanProvideRaw = canProvideRaw,
                    AlreadyPatched = entryPatched
                });
            }

            if (!hasLite || fullCount == 0)
                return site;

            int patchedCount = 0;
            for (int i = 0; i < site.Entries.Count; i++)
                if (site.Entries[i].AlreadyPatched) patchedCount++;

            if (patchedCount > 0 && patchedCount < site.Entries.Count)
            {
                site.Available = false;
                site.AlreadyPatched = false;
                site.StatusSummary = "检测到不完整的 Lite 补丁状态，请先恢复原版驱动";
                return site;
            }

            site.Available = true;
            site.AlreadyPatched = (patchedCount == site.Entries.Count);
            site.StatusSummary = site.AlreadyPatched
                ? string.Format("已生效（强制 FSR4L-i8 · 屏蔽 {0} 个满血入口）", fullCount)
                : string.Format("就绪（FSR4L-i8 @ 0x{0:X} · 共 {1} 个入口）", liteCanProvideRva, site.Entries.Count);
            return site;
        }

        /// <summary>
        /// Dynamically locates amdxcffx64.dll's Upscaler ExternalCreateContext wrapper allocation
        /// (mov edx, 0x18 -> 0x6B200) and its 5-byte success-store site (mov [rsi], rbx; jmp epilogue),
        /// redirecting through a 23-byte .text trampoline that sets [wrapper+0x40]=0 and [wrapper+0x6B1F4]=1.
        /// This leaves all FSR 4.1.2 internal structures 100% untouched while preventing Delta Force's
        /// hardcoded PPTZeroCopy struct-cast crash across resolution / fullscreen / map transitions.
        /// </summary>
        private static DeltaForceCrashFixSite ScanDeltaForceCrashFix(byte[] data, List<PeSectionRange> execSections)
        {
            var site = new DeltaForceCrashFixSite { Available = false, StatusSummary = "当前驱动未适配防闪退补丁" };
            if (execSections == null || execSections.Count == 0) return site;

            // Anchor 1: Wrapper allocation in Upscaler ExternalCreateContext
            //   BA ?? ?? ?? 00 48 85 C9 74 13 4C 8B 41 08 48 8B 09 41 FF D0 48 C7 00 00 00 00 00
            byte[] allocPat, allocMask, storeOrigPat, storeOrigMask, storePatchedPat, storePatchedMask;
            ParseMaskPattern("BA ?? ?? ?? 00 48 85 C9 74 13 4C 8B 41 08 48 8B 09 41 FF D0 48 C7 00 00 00 00 00", out allocPat, out allocMask);
            // Anchor 2 (within 0x160 bytes after Anchor 1): FF 50 18 8B F8 85 C0 75 05 [48 89 1E EB ??]
            ParseMaskPattern("FF 50 18 8B F8 85 C0 75 05 48 89 1E EB ??", out storeOrigPat, out storeOrigMask);
            ParseMaskPattern("FF 50 18 8B F8 85 C0 75 05 E9 ?? ?? ?? ??", out storePatchedPat, out storePatchedMask);

            byte[] origSize = new byte[] { 0x18, 0x00, 0x00, 0x00 };    // 24 bytes
            byte[] patchedSize = new byte[] { 0x00, 0xB2, 0x06, 0x00 }; // 0x6B200 bytes

            foreach (var sec in execSections)
            {
                var hits = SearchInRange(data, sec.RawOffset, sec.RawSize, allocPat, allocMask);
                var valid = new List<Tuple<int, bool>>();
                foreach (int h in hits)
                {
                    if (BytesMatchAt(data, h + 1, origSize)) valid.Add(Tuple.Create(h, false));
                    else if (BytesMatchAt(data, h + 1, patchedSize)) valid.Add(Tuple.Create(h, true));
                }
                if (valid.Count != 1) continue;

                int allocRaw = valid[0].Item1;
                bool isPatched = valid[0].Item2;
                int winLen = Math.Min(0x160, (sec.RawOffset + sec.RawSize) - allocRaw);

                if (!isPatched)
                {
                    var sHits = SearchInRange(data, allocRaw, winLen, storeOrigPat, storeOrigMask);
                    if (sHits.Count != 1) continue;

                    int hookRaw = sHits[0] + 9; // points right at `48 89 1E EB xx`
                    sbyte shortDisp = unchecked((sbyte)data[hookRaw + 4]);
                    uint hookRva = sec.VirtualAddress + (uint)(hookRaw - sec.RawOffset);
                    uint retTargetRva = (uint)((long)(hookRva + 5) + shortDisp);

                    int rawEndOfUsed = sec.RawOffset + (int)sec.VirtualSize;
                    int caveRaw = (rawEndOfUsed + 15) & ~15;
                    int secRawEnd = sec.RawOffset + sec.RawSize;
                    if (caveRaw + 32 > secRawEnd) continue;

                    bool allZero = true;
                    for (int k = 0; k < 32; k++)
                    {
                        if (data[caveRaw + k] != 0) { allZero = false; break; }
                    }
                    if (!allZero) continue;

                    uint caveRva = sec.VirtualAddress + (uint)(caveRaw - sec.RawOffset);
                    uint newVirtSize = (uint)((caveRaw - sec.RawOffset) + 32);

                    return new DeltaForceCrashFixSite
                    {
                        Available = true,
                        AlreadyPatched = false,
                        WrapperSizeImmRaw = allocRaw + 1,
                        HookSiteRaw = hookRaw,
                        CaveRaw = caveRaw,
                        HookSiteRva = hookRva,
                        ReturnTargetRva = retTargetRva,
                        CaveRva = caveRva,
                        TextSectionHeaderOff = sec.HeaderOffset,
                        TextOriginalVirtualSize = sec.VirtualSize,
                        TextNewVirtualSize = Math.Max(sec.VirtualSize, newVirtSize),
                        StatusSummary = string.Format("就绪（封装体扩展 0x6B200 · 桩点 0x{0:X}）", caveRva)
                    };
                }
                else
                {
                    var sHits = SearchInRange(data, allocRaw, winLen, storePatchedPat, storePatchedMask);
                    if (sHits.Count != 1) continue;

                    int hookRaw = sHits[0] + 9;
                    uint hookRva = sec.VirtualAddress + (uint)(hookRaw - sec.RawOffset);
                    int rel = BitConverter.ToInt32(data, hookRaw + 1);
                    uint caveRva = (uint)((long)(hookRva + 5) + rel);
                    int caveRaw = sec.RawOffset + (int)(caveRva - sec.VirtualAddress);

                    // Verify stub contains both: mov qword [rbx+0x40],0 and mov byte [rbx+0x6B1F4],1
                    byte[] stubHead = new byte[]
                    {
                        0x48, 0xC7, 0x43, 0x40, 0x00, 0x00, 0x00, 0x00,
                        0xC6, 0x83, 0xF4, 0xB1, 0x06, 0x00, 0x01,
                        0x48, 0x89, 0x1E, 0xE9
                    };
                    if (caveRaw >= sec.RawOffset && caveRaw + 23 <= sec.RawOffset + sec.RawSize &&
                        BytesMatchAt(data, caveRaw, stubHead))
                    {
                        int backRel = BitConverter.ToInt32(data, caveRaw + 19);
                        uint retRva = (uint)((long)(caveRva + 23) + backRel);
                        return new DeltaForceCrashFixSite
                        {
                            Available = true,
                            AlreadyPatched = true,
                            WrapperSizeImmRaw = allocRaw + 1,
                            HookSiteRaw = hookRaw,
                            CaveRaw = caveRaw,
                            HookSiteRva = hookRva,
                            ReturnTargetRva = retRva,
                            CaveRva = caveRva,
                            TextSectionHeaderOff = sec.HeaderOffset,
                            TextOriginalVirtualSize = sec.VirtualSize,
                            TextNewVirtualSize = sec.VirtualSize,
                            StatusSummary = string.Format("已生效（封装体扩展 0x6B200 · 桩点 0x{0:X}）", caveRva)
                        };
                    }
                }
            }

            return site;
        }

        private static byte[] BuildDeltaForceCrashFixStub(uint returnTargetRva, uint caveRva)
        {
            // 23-byte clean trampoline inside .text:
            //   48 C7 43 40 00 00 00 00    mov qword ptr [rbx + 0x40], 0
            //   C6 83 F4 B1 06 00 01       mov byte ptr [rbx + 0x6B1F4], 1
            //   48 89 1E                   mov [rsi], rbx
            //   E9 <rel32>                 jmp returnTargetRva
            byte[] stub = new byte[23];
            byte[] prefix = new byte[]
            {
                0x48, 0xC7, 0x43, 0x40, 0x00, 0x00, 0x00, 0x00,
                0xC6, 0x83, 0xF4, 0xB1, 0x06, 0x00, 0x01,
                0x48, 0x89, 0x1E,
                0xE9
            };
            Buffer.BlockCopy(prefix, 0, stub, 0, prefix.Length);
            int relBack = (int)((long)returnTargetRva - (long)(caveRva + 23));
            Buffer.BlockCopy(BitConverter.GetBytes(relBack), 0, stub, 19, 4);
            return stub;
        }

        private static List<PatternRule> LoadPatternRules()
        {
            try
            {
                if (File.Exists(RulesFile))
                {
                    string raw = File.ReadAllText(RulesFile, Encoding.UTF8);
                    var doc = Json.Deserialize<Dictionary<string, object>>(raw);
                    var listObj = doc != null && doc.ContainsKey("rules") ? doc["rules"] as System.Collections.IEnumerable : null;
                    if (listObj != null)
                    {
                        var parsed = new List<PatternRule>();
                        foreach (var item in listObj)
                        {
                            var d = item as Dictionary<string, object>;
                            if (d == null) continue;
                            parsed.Add(new PatternRule
                            {
                                Name = GetDictStr(d, "name", "外置规则"),
                                Type = GetDictStr(d, "type", "direct"),
                                Pattern = GetDictStr(d, "pattern", ""),
                                PatchDelta = GetDictInt(d, "patchDelta", 0),
                                AnchorPattern = GetDictStr(d, "anchorPattern", ""),
                                SubPattern = GetDictStr(d, "subPattern", ""),
                                WindowBytes = GetDictInt(d, "windowBytes", 160),
                                OriginalBytes = GetDictStr(d, "originalBytes", "85 C0"),
                                PatchedBytes = GetDictStr(d, "patchedBytes", "31 C0")
                            });
                        }
                        if (parsed.Count > 0) return parsed;
                    }
                }
            }
            catch { }

            // Built-in default rules fallback
            return new List<PatternRule>
            {
                new PatternRule
                {
                    Name = "主代码特征（AMD RSA-539 公钥比对）",
                    Type = "direct",
                    Pattern = "81 7C 24 68 1B 02 00 00 48 8B 75 80 75 ?? 41 B8 1B 02 00 00 48 8D 15 ?? ?? ?? ?? 48 8B CE E8 ?? ?? ?? ?? ?? ?? 41 0F 44 ??",
                    PatchDelta = 35,
                    OriginalBytes = "85 C0",
                    PatchedBytes = "31 C0"
                },
                new PatternRule
                {
                    Name = "备用代码特征（公钥长度 0x21B + test/cmove）",
                    Type = "anchored",
                    AnchorPattern = "41 B8 1B 02 00 00",
                    SubPattern = "?? ?? 41 0F 44",
                    WindowBytes = 160,
                    OriginalBytes = "85 C0",
                    PatchedBytes = "31 C0"
                }
            };
        }

        private static string GetDictStr(Dictionary<string, object> d, string key, string def)
        {
            object v;
            return d.TryGetValue(key, out v) && v != null ? Convert.ToString(v) : def;
        }

        private static int GetDictInt(Dictionary<string, object> d, string key, int def)
        {
            object v;
            if (d.TryGetValue(key, out v) && v != null)
            {
                int r;
                if (int.TryParse(Convert.ToString(v), out r)) return r;
            }
            return def;
        }

        private static void ParseMaskPattern(string text, out byte[] pattern, out byte[] mask)
        {
            string[] parts = text.Trim().Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            pattern = new byte[parts.Length];
            mask = new byte[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                if (parts[i] == "??" || parts[i] == "?")
                {
                    pattern[i] = 0;
                    mask[i] = 0;
                }
                else
                {
                    pattern[i] = Convert.ToByte(parts[i], 16);
                    mask[i] = 1;
                }
            }
        }

        private static byte[] ParseExactHex(string text)
        {
            string[] parts = text.Trim().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            byte[] res = new byte[parts.Length];
            for (int i = 0; i < parts.Length; i++)
                res[i] = Convert.ToByte(parts[i], 16);
            return res;
        }

        private static List<int> SearchInRange(byte[] data, int start, int length, byte[] pat, byte[] mask)
        {
            var hits = new List<int>();
            if (pat.Length == 0 || length < pat.Length) return hits;
            int end = start + length - pat.Length;
            byte p0 = pat[0];
            bool m0 = mask[0] != 0;

            for (int i = start; i <= end; i++)
            {
                if (m0 && data[i] != p0) continue;
                bool ok = true;
                for (int j = 1; j < pat.Length; j++)
                {
                    if (mask[j] != 0 && data[i + j] != pat[j])
                    {
                        ok = false;
                        break;
                    }
                }
                if (ok) hits.Add(i);
            }
            return hits;
        }

        private static bool BytesMatchAt(byte[] data, int offset, byte[] target)
        {
            if (offset < 0 || offset + target.Length > data.Length) return false;
            for (int i = 0; i < target.Length; i++)
                if (data[offset + i] != target[i]) return false;
            return true;
        }

        public static PatchScanResult ScanAmdxcffx(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
                return new PatchScanResult { State = PatchScanState.FileNotFound, Message = "文件不存在" };

            try
            {
                byte[] data = File.ReadAllBytes(filePath);
                var execSections = GetExecutableSections(data);
                if (execSections.Count == 0)
                {
                    return new PatchScanResult
                    {
                        State = PatchScanState.Error,
                        Message = "PE 结构无效或未找到可执行代码节"
                    };
                }

                var rules = LoadPatternRules();
                foreach (var rule in rules)
                {
                    byte[] origBytes = ParseExactHex(rule.OriginalBytes);
                    byte[] patchBytes = ParseExactHex(rule.PatchedBytes);
                    if (origBytes.Length == 0 || origBytes.Length != patchBytes.Length) continue;

                    var candidates = new Dictionary<int, Tuple<bool, string>>();

                    if (string.Equals(rule.Type, "direct", StringComparison.OrdinalIgnoreCase))
                    {
                        byte[] pat, mask;
                        ParseMaskPattern(rule.Pattern, out pat, out mask);
                        foreach (var sec in execSections)
                        {
                            int secEnd = sec.RawOffset + sec.RawSize;
                            foreach (int hit in SearchInRange(data, sec.RawOffset, sec.RawSize, pat, mask))
                            {
                                int off = hit + rule.PatchDelta;
                                if (off < sec.RawOffset || off + origBytes.Length > secEnd) continue;
                                if (BytesMatchAt(data, off, origBytes))
                                    candidates[off] = Tuple.Create(false, sec.Name);
                                else if (BytesMatchAt(data, off, patchBytes))
                                    candidates[off] = Tuple.Create(true, sec.Name);
                            }
                        }
                    }
                    else if (string.Equals(rule.Type, "anchored", StringComparison.OrdinalIgnoreCase))
                    {
                        byte[] aPat, aMask, sPat, sMask;
                        ParseMaskPattern(rule.AnchorPattern, out aPat, out aMask);
                        ParseMaskPattern(rule.SubPattern, out sPat, out sMask);
                        int winLen = rule.WindowBytes > 0 ? rule.WindowBytes : 160;

                        foreach (var sec in execSections)
                        {
                            int secEnd = sec.RawOffset + sec.RawSize;
                            foreach (int anchor in SearchInRange(data, sec.RawOffset, sec.RawSize, aPat, aMask))
                            {
                                int searchLen = Math.Min(winLen, secEnd - anchor);
                                foreach (int subHit in SearchInRange(data, anchor, searchLen, sPat, sMask))
                                {
                                    if (BytesMatchAt(data, subHit, origBytes))
                                        candidates[subHit] = Tuple.Create(false, sec.Name);
                                    else if (BytesMatchAt(data, subHit, patchBytes))
                                        candidates[subHit] = Tuple.Create(true, sec.Name);
                                }
                            }
                        }
                    }

                    if (candidates.Count == 1)
                    {
                        var crashFix = ScanDeltaForceCrashFix(data, execSections);
                        var liteModel = ScanFsr4LiteModel(data);
                        foreach (var kv in candidates)
                        {
                            bool alreadyPatched = kv.Value.Item1;
                            string secName = kv.Value.Item2;
                            return new PatchScanResult
                            {
                                State = alreadyPatched ? PatchScanState.Patched : PatchScanState.OriginalPatchable,
                                PatchOffset = kv.Key,
                                SectionName = secName,
                                RuleName = rule.Name,
                                OriginalBytes = origBytes,
                                PatchedBytes = patchBytes,
                                CrashFix = crashFix,
                                LiteModel = liteModel,
                                Message = string.Format("{0} · {1} 节偏移 0x{2:X}", rule.Name, secName, kv.Key)
                            };
                        }
                    }
                    else if (candidates.Count > 1)
                    {
                        // Ambiguous match in this rule -> try next or fail safely
                        continue;
                    }
                }

                return new PatchScanResult
                {
                    State = PatchScanState.UnsupportedPattern,
                    Message = "未在 PE 可执行代码节中定位到唯一的 AMD 公钥比对指令，为保安全已拒绝修改。"
                };
            }
            catch (Exception ex)
            {
                return new PatchScanResult
                {
                    State = PatchScanState.Error,
                    Message = "扫描失败: " + ex.Message
                };
            }
        }

        // ==================== Boot Self-Healing Scheduled Task (SYSTEM, AtStartup) ====================
        public static bool IsBootRecoveryTaskArmed()
        {
            int code;
            string stdout, stderr;
            RunProcess("schtasks.exe", "/Query /TN \"" + BootTaskName + "\"", out code, out stdout, out stderr);
            return code == 0;
        }

        public static bool ArmBootRecoveryTask(out string error)
        {
            error = "";
            string tempXml = Path.Combine(Path.GetTempPath(), "NovaFSR_BootTask_" + Guid.NewGuid().ToString("N") + ".xml");
            try
            {
                string escapedExe = System.Security.SecurityElement.Escape(ExePath);
                string xml =
                    "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n" +
                    "<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\r\n" +
                    "  <RegistrationInfo>\r\n" +
                    "    <Author>时一Five (NovaFSR)</Author>\r\n" +
                    "    <Description>NovaFSR 一次性开机自愈任务：在黑屏掉驱动或异常重启后，自动恢复官方原版驱动并清除本任务。</Description>\r\n" +
                    "  </RegistrationInfo>\r\n" +
                    "  <Triggers>\r\n" +
                    "    <BootTrigger>\r\n" +
                    "      <Enabled>true</Enabled>\r\n" +
                    "    </BootTrigger>\r\n" +
                    "  </Triggers>\r\n" +
                    "  <Principals>\r\n" +
                    "    <Principal id=\"Author\">\r\n" +
                    "      <UserId>S-1-5-18</UserId>\r\n" +
                    "      <RunLevel>HighestAvailable</RunLevel>\r\n" +
                    "    </Principal>\r\n" +
                    "  </Principals>\r\n" +
                    "  <Settings>\r\n" +
                    "    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>\r\n" +
                    "    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>\r\n" +
                    "    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>\r\n" +
                    "    <AllowHardTerminate>true</AllowHardTerminate>\r\n" +
                    "    <StartWhenAvailable>true</StartWhenAvailable>\r\n" +
                    "    <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>\r\n" +
                    "    <AllowStartOnDemand>true</AllowStartOnDemand>\r\n" +
                    "    <Enabled>true</Enabled>\r\n" +
                    "    <Hidden>false</Hidden>\r\n" +
                    "    <ExecutionTimeLimit>PT5M</ExecutionTimeLimit>\r\n" +
                    "    <Priority>4</Priority>\r\n" +
                    "  </Settings>\r\n" +
                    "  <Actions Context=\"Author\">\r\n" +
                    "    <Exec>\r\n" +
                    "      <Command>" + escapedExe + "</Command>\r\n" +
                    "      <Arguments>--recover</Arguments>\r\n" +
                    "    </Exec>\r\n" +
                    "  </Actions>\r\n" +
                    "</Task>\r\n";

                File.WriteAllText(tempXml, xml, Encoding.Unicode);

                int code;
                string stdout, stderr;
                RunProcess("schtasks.exe", "/Create /TN \"" + BootTaskName + "\" /XML \"" + tempXml + "\" /F", out code, out stdout, out stderr);
                if (code != 0)
                {
                    error = "注册开机自愈计划任务失败: " + (string.IsNullOrWhiteSpace(stderr) ? stdout : stderr).Trim();
                    return false;
                }
                return true;
            }
            catch (Exception ex)
            {
                error = "注册开机自愈计划任务异常: " + ex.Message;
                return false;
            }
            finally
            {
                try { if (File.Exists(tempXml)) File.Delete(tempXml); } catch { }
            }
        }

        public static void DisarmBootRecoveryTask()
        {
            try
            {
                int code;
                string stdout, stderr;
                RunProcess("schtasks.exe", "/Delete /TN \"" + BootTaskName + "\" /F", out code, out stdout, out stderr);
                RunProcess("schtasks.exe", "/Delete /TN \"\\FSR4Guard_BootSelfHeal\" /F", out code, out stdout, out stderr);
            }
            catch { }
        }

        private static void RunProcess(string fileName, string args, out int exitCode, out string stdout, out string stderr)
        {
            var psi = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = args,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            using (var p = Process.Start(psi))
            {
                stdout = p.StandardOutput.ReadToEnd();
                stderr = p.StandardError.ReadToEnd();
                p.WaitForExit(15000);
                exitCode = p.HasExited ? p.ExitCode : -1;
            }
        }

        // ==================== Apply Temporary Patch (P2 PublicKey + P3 DeltaForce Fix + P4 FSR 4.1.2 Lite) ====================
        public static OperationResult ApplyPatch(AmdGpuInfo gpu, bool enableBootSelfHeal, bool enableDeltaForceCrashFix = true, bool enableFsr4LiteModel = false)
        {
            if (gpu == null || string.IsNullOrWhiteSpace(gpu.AmdxcffxPath) || !File.Exists(gpu.AmdxcffxPath))
                return OperationResult.Fail("未找到有效的 amdxcffx64.dll 文件。");

            if (!NativeWin32.IsAdministrator())
                return OperationResult.Fail("需要管理员权限才能操作 DriverStore 驱动文件。");

            string targetPath = Path.GetFullPath(gpu.AmdxcffxPath);

            // 1. Check locking processes via Restart Manager
            var locks = NativeWin32.GetLockingProcesses(targetPath);
            if (locks.Count > 0)
            {
                return OperationResult.Fail("目标驱动文件正被以下进程占用，请先关闭后重试。", locks);
            }

            // 2. Fresh scan
            var scan = ScanAmdxcffx(targetPath);
            if (scan.State == PatchScanState.Patched)
            {
                var existingState = LoadState();
                if (existingState != null && !string.IsNullOrWhiteSpace(existingState.TargetPath) &&
                    File.Exists(ResolveBackupPath(existingState.BackupRelPath)))
                {
                    return OperationResult.Ok("检测到该驱动文件当前已处于补丁状态，且本地原版备份完好，无需重复写入。");
                }
                string discoveredBackup = FindMatchingSignedOriginalBackup(targetPath);
                if (!string.IsNullOrEmpty(discoveredBackup))
                {
                    return OperationResult.Ok("检测到该驱动文件当前已处于补丁状态，已关联到本地原版备份，游玩结束后可直接点击恢复。");
                }
                return OperationResult.Fail("检测到驱动文件当前已处于补丁状态，但未找到本工具的原版备份文件。请先找回原备份目录，或覆盖安装官方 AMD 驱动后再启用。");
            }
            if (scan.State != PatchScanState.OriginalPatchable)
                return OperationResult.Fail("无法应用补丁：" + scan.Message);

            // 3. Verify original signature & compute SHA256
            string origSha = ComputeSha256(targetPath);
            string fileVer = FileVersionInfo.GetVersionInfo(targetPath).FileVersion ?? "unknown";
            string safeVer = Regex.Replace(fileVer, @"[^0-9A-Za-z._-]", "_");
            string backupFileName = string.Format("amdxcffx64.{0}.{1}.orig.dll", safeVer, origSha.Substring(0, 16));
            string backupRelPath = Path.Combine("backups", backupFileName);
            string backupFullPath = Path.Combine(BackupDir, backupFileName);

            // 4. Create & verify backup before touching DriverStore (primary in %ProgramData%\NovaFSR\backups, mirrored to exe-local backups)
            Directory.CreateDirectory(BackupDir);
            if (!File.Exists(backupFullPath))
            {
                File.Copy(targetPath, backupFullPath, false);
            }
            string backupSha = ComputeSha256(backupFullPath);
            if (!string.Equals(backupSha, origSha, StringComparison.OrdinalIgnoreCase))
            {
                return OperationResult.Fail("已有备份文件的 SHA256 与当前原版驱动不一致，已停止写入以防数据损坏。");
            }

            try
            {
                string legacyBackupFull = Path.Combine(LegacyBackupDir, backupFileName);
                if (!string.Equals(Path.GetFullPath(legacyBackupFull), Path.GetFullPath(backupFullPath), StringComparison.OrdinalIgnoreCase))
                {
                    Directory.CreateDirectory(LegacyBackupDir);
                    if (!File.Exists(legacyBackupFull))
                        File.Copy(backupFullPath, legacyBackupFull, false);
                }
            }
            catch { }

            // 5. Capture exact original SDDL (Owner=TrustedInstaller/SYSTEM + original DACL)
            string origSddl;
            try
            {
                origSddl = NativeWin32.CaptureFileSddl(targetPath);
            }
            catch (Exception ex)
            {
                return OperationResult.Fail("备份原文件安全权限 (SDDL) 失败：" + ex.Message);
            }

            // 6. Save pending recovery state & arm SYSTEM boot recovery task BEFORE mutating the file
            bool applyCrashFix = enableDeltaForceCrashFix && scan.CrashFix != null && scan.CrashFix.Available && !scan.CrashFix.AlreadyPatched;
            bool applyLiteModel = enableFsr4LiteModel && scan.LiteModel != null && scan.LiteModel.Available && !scan.LiteModel.AlreadyPatched;
            string ruleSummary = scan.RuleName;
            if (applyCrashFix) ruleSummary += " + 三角洲防闪退(P3)";
            if (applyLiteModel) ruleSummary += " + FSR 4.1.2 Lite(P4)";
            var state = new GuardState
            {
                PendingRecovery = true,
                TargetPath = targetPath,
                PnpDeviceId = gpu.PnpDeviceId,
                DriverVersion = gpu.DriverVersion,
                FileVersion = fileVer,
                OriginalSha256 = origSha,
                PatchedSha256 = "",
                OriginalSddl = origSddl,
                BackupRelPath = backupRelPath,
                PatchOffset = scan.PatchOffset,
                RuleName = ruleSummary,
                PatchedAtUtc = DateTime.UtcNow.ToString("o"),
                BootTaskArmed = false
            };

            if (enableBootSelfHeal)
            {
                string taskErr;
                if (!ArmBootRecoveryTask(out taskErr))
                    return OperationResult.Fail(taskErr);
                state.BootTaskArmed = true;
            }
            SaveState(state);

            // 7. Apply P2 (+ optional P3 DeltaForce PPTZeroCopy safe-skip) + PE CheckSum update
            bool wrote = false;
            FileAttributes origAttrs = File.GetAttributes(targetPath);
            try
            {
                NativeWin32.GrantTemporaryAdminFullControl(targetPath);
                if ((origAttrs & FileAttributes.ReadOnly) != 0)
                    File.SetAttributes(targetPath, origAttrs & ~FileAttributes.ReadOnly);

                using (var fs = new FileStream(targetPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    // Verify P2 original bytes
                    fs.Seek(scan.PatchOffset, SeekOrigin.Begin);
                    byte[] verifyBuf = new byte[scan.OriginalBytes.Length];
                    if (fs.Read(verifyBuf, 0, verifyBuf.Length) != verifyBuf.Length)
                        throw new IOException("无法读取补丁偏移处的原始字节。");
                    for (int i = 0; i < verifyBuf.Length; i++)
                    {
                        if (verifyBuf[i] != scan.OriginalBytes[i])
                            throw new InvalidOperationException("写入前二次校验失败，目标字节与预期不符。");
                    }

                    // Write P2 (Public Key bypass)
                    fs.Seek(scan.PatchOffset, SeekOrigin.Begin);
                    fs.Write(scan.PatchedBytes, 0, scan.PatchedBytes.Length);

                    // Write P3 (DeltaForce PPTZeroCopy Safe-Skip: expand 24-byte ExternalContext wrapper -> 0x6B200,
                    // set [wrapper+0x40]=0 and [wrapper+0x6B1F4]=1 via clean 23-byte .text trampoline)
                    if (applyCrashFix)
                    {
                        var cf = scan.CrashFix;
                        byte[] newSize = new byte[] { 0x00, 0xB2, 0x06, 0x00 }; // 0x6B200
                        fs.Seek(cf.WrapperSizeImmRaw, SeekOrigin.Begin);
                        fs.Write(newSize, 0, 4);

                        byte[] stub = BuildDeltaForceCrashFixStub(cf.ReturnTargetRva, cf.CaveRva);
                        fs.Seek(cf.CaveRaw, SeekOrigin.Begin);
                        fs.Write(stub, 0, stub.Length);

                        byte[] jmpHook = new byte[5];
                        jmpHook[0] = 0xE9;
                        int relFwd = (int)((long)cf.CaveRva - (long)(cf.HookSiteRva + 5));
                        Buffer.BlockCopy(BitConverter.GetBytes(relFwd), 0, jmpHook, 1, 4);
                        fs.Seek(cf.HookSiteRaw, SeekOrigin.Begin);
                        fs.Write(jmpHook, 0, jmpHook.Length);

                        // Expand .text VirtualSize inside existing RawSize so PE headers cover the trampoline
                        if (cf.TextNewVirtualSize > cf.TextOriginalVirtualSize)
                        {
                            fs.Seek(cf.TextSectionHeaderOff + 8, SeekOrigin.Begin);
                            fs.Write(BitConverter.GetBytes(cf.TextNewVirtualSize), 0, 4);
                        }
                    }

                    // Write P4 (Force FSR 4.1.2 Lite SM 6.4 model for all AMD GPUs: disable full providers & allow FSR4Lite_Int8)
                    if (applyLiteModel)
                    {
                        foreach (var entry in scan.LiteModel.Entries)
                        {
                            byte[] patchData = entry.IsLite ? Fsr4LiteAllowBytes : Fsr4FullDisableBytes;
                            fs.Seek(entry.CanProvideRaw, SeekOrigin.Begin);
                            fs.Write(patchData, 0, patchData.Length);
                        }
                    }

                    // Recalculate and update PE OptionalHeader.CheckSum for image header consistency
                    int csOff;
                    uint newCs;
                    if (NativeWin32.TryComputePeCheckSum(fs, out csOff, out newCs))
                    {
                        byte[] csBytes = BitConverter.GetBytes(newCs);
                        fs.Seek(csOff, SeekOrigin.Begin);
                        fs.Write(csBytes, 0, 4);
                    }

                    fs.Flush(true);
                    wrote = true;
                }
            }
            catch (Exception ex)
            {
                if (!wrote)
                {
                    state.PendingRecovery = false;
                    state.BootTaskArmed = false;
                    SaveState(state);
                    DisarmBootRecoveryTask();
                }
                return OperationResult.Fail("写入补丁失败：" + ex.Message, NativeWin32.GetLockingProcesses(targetPath));
            }
            finally
            {
                try { File.SetAttributes(targetPath, origAttrs); } catch { }
                try { NativeWin32.ApplyFileSddl(targetPath, origSddl); } catch { }
            }

            // 8. Verify post-patch hash and bytes (P2, P3 and P4 if enabled)
            string newSha = ComputeSha256(targetPath);
            var postScan = ScanAmdxcffx(targetPath);
            bool crashFixOk = !applyCrashFix || (postScan.CrashFix != null && postScan.CrashFix.AlreadyPatched);
            bool liteModelOk = !applyLiteModel || (postScan.LiteModel != null && postScan.LiteModel.AlreadyPatched);
            if (string.Equals(newSha, origSha, StringComparison.OrdinalIgnoreCase) ||
                postScan.State != PatchScanState.Patched || !crashFixOk || !liteModelOk)
            {
                RestoreOriginal(false);
                return OperationResult.Fail("补丁写入后校验未通过，已自动回滚至官方原版。");
            }

            state.PatchedSha256 = newSha;
            SaveState(state);
            AppendLog("guard.log", string.Format("Applied patch P2=0x{0:X}, P3_CrashFix={1}, P4_Fsr4Lite={2} -> {3} | BootTask={4}",
                scan.PatchOffset, applyCrashFix, applyLiteModel, targetPath, state.BootTaskArmed));

            var extras = new List<string>();
            if (applyCrashFix) extras.Add("三角洲防闪退内核修复");
            if (applyLiteModel) extras.Add("FSR 4.1.2 Lite 高性能模型");
            else if (enableFsr4LiteModel) extras.Add("当前驱动不含 4.1.2 Lite，已使用默认模型");
            string extraText = extras.Count > 0 ? ("（" + string.Join(" · ", extras.ToArray()) + "）") : "";

            return OperationResult.Ok(string.Format("FSR 4 补丁已生效{0}{1}",
                extraText,
                state.BootTaskArmed ? "，重启自愈已就绪。" : "。"));
        }

        // ==================== Restore Original Driver (Driver-Update Aware, Backup-Auto-Discovery & Boot-Safe) ====================
        public static bool HasRecoverableBackupFor(AmdGpuInfo gpu)
        {
            if (gpu == null || string.IsNullOrWhiteSpace(gpu.AmdxcffxPath))
                return false;

            var state = LoadState();
            if (state != null && !string.IsNullOrWhiteSpace(state.TargetPath))
            {
                string bp = ResolveBackupPath(state.BackupRelPath);
                if (!string.IsNullOrEmpty(bp) && File.Exists(bp))
                    return true;
            }
            return !string.IsNullOrEmpty(FindMatchingSignedOriginalBackup(gpu.AmdxcffxPath));
        }

        private static string TryReadBootTaskExeDir()
        {
            try
            {
                int code;
                string stdout, stderr;
                RunProcess("schtasks.exe", "/Query /TN \"" + BootTaskName + "\" /XML", out code, out stdout, out stderr);
                if (code == 0 && !string.IsNullOrWhiteSpace(stdout))
                {
                    var m = Regex.Match(stdout, @"<Command>\s*([^<]+?)\s*</Command>", RegexOptions.IgnoreCase);
                    if (m.Success)
                    {
                        string exe = System.Net.WebUtility.HtmlDecode(m.Groups[1].Value.Trim()).Trim('"');
                        string dir = Path.GetDirectoryName(exe);
                        if (!string.IsNullOrWhiteSpace(dir) && Directory.Exists(dir))
                            return dir;
                    }
                }
            }
            catch { }
            return "";
        }

        private static List<string> CollectCandidateBackupDirs()
        {
            var result = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            Action<string> addDir = d =>
            {
                if (string.IsNullOrWhiteSpace(d)) return;
                try
                {
                    string full = Path.GetFullPath(d).TrimEnd('\\');
                    if (seen.Add(full) && Directory.Exists(full))
                        result.Add(full);
                }
                catch { }
            };

            addDir(BackupDir);
            addDir(LegacyBackupDir);

            string taskDir = TryReadBootTaskExeDir();
            if (!string.IsNullOrEmpty(taskDir))
                addDir(Path.Combine(taskDir, "backups"));

            // Scan sibling / parent / common user directories for legacy NovaFSR folders (depth <= 2)
            var searchRoots = new List<string>();
            try
            {
                var p1 = Directory.GetParent(BaseDir);
                if (p1 != null)
                {
                    searchRoots.Add(p1.FullName);
                    if (p1.Parent != null) searchRoots.Add(p1.Parent.FullName);
                }
            }
            catch { }

            try { searchRoots.Add(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)); } catch { }
            try { searchRoots.Add(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)); } catch { }
            try
            {
                string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                if (!string.IsNullOrWhiteSpace(userProfile))
                    searchRoots.Add(Path.Combine(userProfile, "Downloads"));
            }
            catch { }

            var visitedRoots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string root in searchRoots)
            {
                if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root)) continue;
                string fullRoot;
                try { fullRoot = Path.GetFullPath(root); } catch { continue; }
                if (!visitedRoots.Add(fullRoot)) continue;

                try
                {
                    foreach (string sub in Directory.GetDirectories(fullRoot))
                    {
                        string name = Path.GetFileName(sub) ?? "";
                        if (name.IndexOf("novafsr", StringComparison.OrdinalIgnoreCase) < 0 &&
                            name.IndexOf("fsr", StringComparison.OrdinalIgnoreCase) < 0)
                            continue;

                        addDir(Path.Combine(sub, "backups"));
                        try
                        {
                            foreach (string sub2 in Directory.GetDirectories(sub))
                                addDir(Path.Combine(sub2, "backups"));
                        }
                        catch { }
                    }
                }
                catch { }
            }

            return result;
        }

        private static bool IsValidSignedOriginalCandidate(string candidatePath, string targetVer, string safeVer, bool allowPlainName)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(candidatePath) || !File.Exists(candidatePath))
                    return false;

                string fname = Path.GetFileName(candidatePath) ?? "";
                string fVer = FileVersionInfo.GetVersionInfo(candidatePath).FileVersion ?? "";
                bool verMatch = !string.IsNullOrWhiteSpace(targetVer) &&
                    string.Equals(fVer, targetVer, StringComparison.OrdinalIgnoreCase);

                if (!verMatch && !allowPlainName && !string.IsNullOrWhiteSpace(safeVer))
                    verMatch = fname.IndexOf("." + safeVer + ".", StringComparison.OrdinalIgnoreCase) >= 0;

                if (!verMatch) return false;

                var sig = NativeWin32.VerifyFileSignature(candidatePath);
                if (!sig.IsValid) return false;

                var sc = ScanAmdxcffx(candidatePath);
                return sc.State == PatchScanState.OriginalPatchable;
            }
            catch
            {
                return false;
            }
        }

        private static string FindSignedOriginalInAmdInstallerCache(string targetVer, string safeVer)
        {
            string amdRoot = @"C:\AMD";
            if (!Directory.Exists(amdRoot)) return "";

            var found = new List<string>();
            SearchAmdCacheRecursive(amdRoot, 0, 7, targetVer, safeVer, found);
            if (found.Count == 0) return "";
            return found[0];
        }

        private static void SearchAmdCacheRecursive(string dir, int depth, int maxDepth, string targetVer, string safeVer, List<string> found)
        {
            if (depth > maxDepth || found.Count > 0) return;
            try
            {
                string direct = Path.Combine(dir, "amdxcffx64.dll");
                if (File.Exists(direct) && IsValidSignedOriginalCandidate(direct, targetVer, safeVer, allowPlainName: true))
                {
                    found.Add(direct);
                    return;
                }

                foreach (string sub in Directory.GetDirectories(dir))
                {
                    if (found.Count > 0) return;
                    if ((File.GetAttributes(sub) & FileAttributes.ReparsePoint) != 0) continue;
                    SearchAmdCacheRecursive(sub, depth + 1, maxDepth, targetVer, safeVer, found);
                }
            }
            catch { }
        }

        private static string FindMatchingSignedOriginalBackup(string targetDllPath)
        {
            if (string.IsNullOrWhiteSpace(targetDllPath) || !File.Exists(targetDllPath))
                return "";

            string targetVer = "";
            try { targetVer = FileVersionInfo.GetVersionInfo(targetDllPath).FileVersion ?? ""; } catch { }
            string safeVer = Regex.Replace(targetVer, @"[^0-9A-Za-z._-]", "_");

            var matched = new List<string>();
            foreach (string fullDir in CollectCandidateBackupDirs())
            {
                string[] files;
                try { files = Directory.GetFiles(fullDir, "amdxcffx64.*.orig.dll"); }
                catch { continue; }

                foreach (string f in files)
                {
                    if (IsValidSignedOriginalCandidate(f, targetVer, safeVer, allowPlainName: false))
                        matched.Add(f);
                }
            }

            if (matched.Count > 0)
            {
                string best = matched[0];
                DateTime bestTime = File.GetLastWriteTimeUtc(best);
                for (int i = 1; i < matched.Count; i++)
                {
                    DateTime t = File.GetLastWriteTimeUtc(matched[i]);
                    if (t > bestTime)
                    {
                        best = matched[i];
                        bestTime = t;
                    }
                }
                return best;
            }

            // Ultimate rescue: check C:\AMD official installer extraction cache for an exact-version WHQL-signed amdxcffx64.dll
            return FindSignedOriginalInAmdInstallerCache(targetVer, safeVer);
        }

        public static OperationResult RestoreFromManualBackupFile(AmdGpuInfo gpu, string backupFilePath, int maxRetrySeconds = 3)
        {
            if (gpu == null || string.IsNullOrWhiteSpace(gpu.AmdxcffxPath) || !File.Exists(gpu.AmdxcffxPath))
                return OperationResult.Fail("未定位到目标显卡的 amdxcffx64.dll。");
            if (string.IsNullOrWhiteSpace(backupFilePath) || !File.Exists(backupFilePath))
                return OperationResult.Fail("所选备份文件不存在。");
            if (!NativeWin32.IsAdministrator())
                return OperationResult.Fail("需要管理员权限才能恢复驱动文件。");

            string targetPath = Path.GetFullPath(gpu.AmdxcffxPath);
            string targetVer = "";
            try { targetVer = FileVersionInfo.GetVersionInfo(targetPath).FileVersion ?? ""; } catch { }
            string backupVer = "";
            try { backupVer = FileVersionInfo.GetVersionInfo(backupFilePath).FileVersion ?? ""; } catch { }

            if (!string.IsNullOrWhiteSpace(targetVer) && !string.Equals(targetVer, backupVer, StringComparison.OrdinalIgnoreCase))
            {
                return OperationResult.Fail(string.Format("所选文件版本不匹配（当前驱动为 v{0}，所选文件为 v{1}），为防驱动异常已拒绝写回。", targetVer, backupVer));
            }

            var sig = NativeWin32.VerifyFileSignature(backupFilePath);
            if (!sig.IsValid)
                return OperationResult.Fail("所选文件未通过官方数字签名校验（" + sig.StatusText + "），已拒绝写回。");

            var sc = ScanAmdxcffx(backupFilePath);
            if (sc.State != PatchScanState.OriginalPatchable)
                return OperationResult.Fail("所选文件并非未修改的官方原版 amdxcffx64.dll，已拒绝写回。");

            return ExecuteFallbackRestoreWithBackup("guard.log", targetPath, backupFilePath, maxRetrySeconds, "手动指定原版备份");
        }

        private static OperationResult ExecuteFallbackRestoreWithBackup(string logName, string targetPath, string backupFull, int maxRetrySeconds, string sourceLabel)
        {
            string fallbackSddl = "";
            try { fallbackSddl = NativeWin32.CaptureFileSddl(targetPath); } catch { }

            DateTime deadline = DateTime.UtcNow.AddSeconds(Math.Max(0, maxRetrySeconds));
            List<LockingProcessInfo> locks = NativeWin32.GetLockingProcesses(targetPath);
            while (locks.Count > 0 && DateTime.UtcNow < deadline)
            {
                Thread.Sleep(500);
                locks = NativeWin32.GetLockingProcesses(targetPath);
            }
            if (locks.Count > 0)
            {
                AppendLog(logName, "Fallback restore blocked by locking processes: " + locks.Count);
                return OperationResult.Fail("驱动文件仍被占用，暂时无法写回原版，请关闭占用进程后重试。", locks);
            }

            string expectedSha = ComputeSha256(backupFull);
            try
            {
                RestoreFileBytesAndSddl(targetPath, backupFull, fallbackSddl);
            }
            catch (Exception ex)
            {
                AppendLog(logName, "Fallback restore failed: " + ex.Message);
                return OperationResult.Fail("通过原版备份恢复文件失败：" + ex.Message, NativeWin32.GetLockingProcesses(targetPath));
            }

            string restoredSha = ComputeSha256(targetPath);
            if (!string.Equals(restoredSha, expectedSha, StringComparison.OrdinalIgnoreCase))
            {
                AppendLog(logName, "Fallback post-restore SHA256 mismatch!");
                return OperationResult.Fail("恢复后 SHA256 校验失败，请检查文件状态或重装官方驱动。");
            }

            var restoredSig = NativeWin32.VerifyFileSignature(targetPath);
            DisarmBootRecoveryTask();
            string msg = restoredSig.IsValid
                ? "已通过" + sourceLabel + "恢复官方原版驱动（SHA256 与 WHQL 数字签名双重校验通过）。"
                : "已通过" + sourceLabel + "恢复原版字节（SHA256 校验通过；签名状态：" + restoredSig.StatusText + "）。";
            AppendLog(logName, "Fallback restore SUCCESS (" + sourceLabel + "): " + msg);
            return OperationResult.Ok(msg);
        }

        private static OperationResult TryRestoreFromDiscoveredBackup(string logName, List<AmdGpuInfo> activeGpus, int maxRetrySeconds)
        {
            AmdGpuInfo patchedGpu = null;
            foreach (var g in activeGpus)
            {
                if (g.Scan != null && g.Scan.State == PatchScanState.Patched && !string.IsNullOrWhiteSpace(g.AmdxcffxPath))
                {
                    patchedGpu = g;
                    break;
                }
            }

            if (patchedGpu == null)
            {
                DisarmBootRecoveryTask();
                return OperationResult.Ok("当前驱动文件已是官方原版，无需恢复（已清理残留保护状态）。");
            }

            string targetPath = Path.GetFullPath(patchedGpu.AmdxcffxPath);
            string backupFull = FindMatchingSignedOriginalBackup(targetPath);
            if (string.IsNullOrEmpty(backupFull) || !File.Exists(backupFull))
            {
                // IMPORTANT: Do NOT disarm boot task while driver is still patched!
                AppendLog(logName, "Restore failed: guard_state.json missing AND no matching signed original backup found for " + targetPath);
                return OperationResult.Fail(
                    "未找到本工具的补丁记录（guard_state.json）与原版备份文件。\n\n" +
                    "常见原因：曾在压缩包内直接运行、删除了旧版文件夹，或原版备份目录被清理。\n\n" +
                    "解决方法：\n" +
                    "1. 若电脑中仍保留旧版原备份文件（amdxcffx64.*.orig.dll），可手动选择它恢复；\n" +
                    "2. 若已彻底删除备份，请重新运行一次 AMD 官方驱动安装包覆盖安装即可恢复原版。");
            }

            AppendLog(logName, "guard_state.json missing, auto-discovered signed original backup: " + backupFull);
            string label = backupFull.StartsWith(@"C:\AMD", StringComparison.OrdinalIgnoreCase)
                ? "本机 C:\\AMD 官方安装缓存"
                : "本地原版备份";
            return ExecuteFallbackRestoreWithBackup(logName, targetPath, backupFull, maxRetrySeconds, label);
        }

        public static OperationResult RestoreOriginal(bool isBootRecover, int maxRetrySeconds = 0)
        {
            string logName = isBootRecover ? "boot_recover.log" : "guard.log";
            var state = LoadState();
            var activeGpus = DiscoverAmdGpus();

            if (state == null || string.IsNullOrWhiteSpace(state.TargetPath))
            {
                return TryRestoreFromDiscoveredBackup(logName, activeGpus, maxRetrySeconds);
            }

            // Check if the user updated their AMD driver to a newer DriverStore directory!
            AmdGpuInfo matchedActive = null;
            foreach (var g in activeGpus)
            {
                if (!string.IsNullOrEmpty(state.PnpDeviceId) &&
                    string.Equals(g.PnpDeviceId, state.PnpDeviceId, StringComparison.OrdinalIgnoreCase))
                {
                    matchedActive = g;
                    break;
                }
            }
            if (matchedActive == null && activeGpus.Count > 0)
                matchedActive = activeGpus[0];

            bool driverUpdated = matchedActive != null &&
                !string.IsNullOrEmpty(matchedActive.AmdxcffxPath) &&
                !string.Equals(Path.GetFullPath(matchedActive.AmdxcffxPath), Path.GetFullPath(state.TargetPath), StringComparison.OrdinalIgnoreCase);

            if (driverUpdated && matchedActive.Signature != null && matchedActive.Signature.IsValid)
            {
                // NEVER touch the new driver! Optionally clean up old DriverStore file only if it still exists and matches PatchedSha256.
                AppendLog(logName, "Driver update detected! Active=" + matchedActive.AmdxcffxPath + " (Valid), Old=" + state.TargetPath);
                if (File.Exists(state.TargetPath))
                {
                    try
                    {
                        string oldSha = ComputeSha256(state.TargetPath);
                        string backupPath = ResolveBackupPath(state.BackupRelPath);
                        if (!string.IsNullOrEmpty(state.PatchedSha256) &&
                            string.Equals(oldSha, state.PatchedSha256, StringComparison.OrdinalIgnoreCase) &&
                            File.Exists(backupPath) &&
                            string.Equals(ComputeSha256(backupPath), state.OriginalSha256, StringComparison.OrdinalIgnoreCase))
                        {
                            RestoreFileBytesAndSddl(state.TargetPath, backupPath, state.OriginalSddl);
                        }
                    }
                    catch { }
                }

                state.PendingRecovery = false;
                state.BootTaskArmed = false;
                SaveState(state);
                DisarmBootRecoveryTask();
                return OperationResult.Ok("检测到显卡驱动已更新至新版本（" + matchedActive.ShownDriverVersion + "），当前新版驱动为官方原版且数字签名有效，已安全保留新驱动并清理旧状态。");
            }

            if (driverUpdated && matchedActive.Scan != null && matchedActive.Scan.State == PatchScanState.Patched)
            {
                return TryRestoreFromDiscoveredBackup(logName, activeGpus, maxRetrySeconds);
            }

            string targetPath = state.TargetPath;
            if (!File.Exists(targetPath))
            {
                state.PendingRecovery = false;
                state.BootTaskArmed = false;
                SaveState(state);
                DisarmBootRecoveryTask();
                return OperationResult.Ok("旧驱动路径已不存在（可能已被驱动更新清理），已清理恢复状态。");
            }

            string currentSha = ComputeSha256(targetPath);
            if (string.Equals(currentSha, state.OriginalSha256, StringComparison.OrdinalIgnoreCase))
            {
                // Already original bytes; ensure SDDL & boot task are clean
                if (!string.IsNullOrWhiteSpace(state.OriginalSddl))
                {
                    try { NativeWin32.ApplyFileSddl(targetPath, state.OriginalSddl); } catch { }
                }
                state.PendingRecovery = false;
                state.BootTaskArmed = false;
                SaveState(state);
                DisarmBootRecoveryTask();
                AppendLog(logName, "Target already matches original SHA256. Disarmed boot task.");
                return OperationResult.Ok("当前驱动文件已是官方原版（SHA256 一致），已清理保护状态。");
            }

            if (!string.IsNullOrWhiteSpace(state.PatchedSha256) &&
                !string.Equals(currentSha, state.PatchedSha256, StringComparison.OrdinalIgnoreCase))
            {
                // File changed externally (neither original nor our patched hash)
                var sigNow = NativeWin32.VerifyFileSignature(targetPath);
                if (sigNow.IsValid)
                {
                    state.PendingRecovery = false;
                    state.BootTaskArmed = false;
                    SaveState(state);
                    DisarmBootRecoveryTask();
                    return OperationResult.Ok("当前驱动文件已更新为官方有效签名版本，已拒绝使用旧备份覆盖并清理状态。");
                }
                return OperationResult.Fail("当前驱动文件哈希与原版及补丁记录均不匹配，为防意外已拒绝盲目覆盖。建议重装官方 AMD 驱动。");
            }

            string backupFull = ResolveBackupPath(state.BackupRelPath);
            if (!File.Exists(backupFull))
                return OperationResult.Fail("未找到原始备份文件：" + backupFull + "。请重新安装官方 AMD 驱动恢复。");

            string backupSha = ComputeSha256(backupFull);
            if (!string.Equals(backupSha, state.OriginalSha256, StringComparison.OrdinalIgnoreCase))
                return OperationResult.Fail("备份文件 SHA256 校验失败，备份可能已损坏，已拒绝写回。");

            // Wait for file unlock if retry requested (e.g., right after game exits or during boot)
            DateTime deadline = DateTime.UtcNow.AddSeconds(Math.Max(0, maxRetrySeconds));
            List<LockingProcessInfo> locks = NativeWin32.GetLockingProcesses(targetPath);
            while (locks.Count > 0 && DateTime.UtcNow < deadline)
            {
                Thread.Sleep(500);
                locks = NativeWin32.GetLockingProcesses(targetPath);
            }
            if (locks.Count > 0)
            {
                AppendLog(logName, "Restore blocked by locking processes: " + locks.Count);
                return OperationResult.Fail("驱动文件仍被占用，暂时无法写回原版，请关闭占用进程后重试。", locks);
            }

            try
            {
                RestoreFileBytesAndSddl(targetPath, backupFull, state.OriginalSddl);
            }
            catch (Exception ex)
            {
                AppendLog(logName, "Restore failed: " + ex.Message);
                return OperationResult.Fail("恢复原版文件失败：" + ex.Message, NativeWin32.GetLockingProcesses(targetPath));
            }

            string restoredSha = ComputeSha256(targetPath);
            if (!string.Equals(restoredSha, state.OriginalSha256, StringComparison.OrdinalIgnoreCase))
            {
                AppendLog(logName, "Post-restore SHA256 mismatch!");
                return OperationResult.Fail("恢复后 SHA256 校验失败，请检查文件状态或重装官方驱动。");
            }

            var restoredSig = NativeWin32.VerifyFileSignature(targetPath);
            state.PendingRecovery = false;
            state.BootTaskArmed = false;
            SaveState(state);
            DisarmBootRecoveryTask();

            string msg = restoredSig.IsValid
                ? "已恢复官方原版驱动与原始系统权限（SHA256 与 WHQL 数字签名双重校验通过）。"
                : "已恢复原版文件字节与权限（SHA256 校验通过；签名状态：" + restoredSig.StatusText + "）。";

            AppendLog(logName, "Restore SUCCESS: " + msg);
            return OperationResult.Ok(msg);
        }

        private static void RestoreFileBytesAndSddl(string targetPath, string backupFull, string originalSddl)
        {
            FileAttributes origAttrs = File.Exists(targetPath) ? File.GetAttributes(targetPath) : FileAttributes.Normal;
            NativeWin32.GrantTemporaryAdminFullControl(targetPath);
            try
            {
                if ((origAttrs & FileAttributes.ReadOnly) != 0)
                    File.SetAttributes(targetPath, origAttrs & ~FileAttributes.ReadOnly);

                // Streamed 1MB buffered copy with physical disk flush (avoids 85MB LOH spike)
                byte[] buffer = new byte[1024 * 1024];
                using (var src = new FileStream(backupFull, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (var dst = new FileStream(targetPath, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    int bytesRead;
                    while ((bytesRead = src.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        dst.Write(buffer, 0, bytesRead);
                    }
                    dst.Flush(true);
                }
            }
            finally
            {
                try { File.SetAttributes(targetPath, origAttrs); } catch { }
                if (!string.IsNullOrWhiteSpace(originalSddl))
                {
                    NativeWin32.ApplyFileSddl(targetPath, originalSddl);
                }
            }
        }

        private static string ResolveBackupPath(string relOrAbs)
        {
            if (string.IsNullOrWhiteSpace(relOrAbs)) return "";
            if (Path.IsPathRooted(relOrAbs) && File.Exists(relOrAbs))
                return relOrAbs;

            string fileName = Path.GetFileName(relOrAbs);
            string[] candidates = new[]
            {
                Path.Combine(BackupDir, fileName),
                Path.Combine(PersistentDataDir, relOrAbs),
                Path.Combine(BaseDir, relOrAbs),
                Path.Combine(LegacyBackupDir, fileName)
            };

            foreach (string c in candidates)
            {
                if (!string.IsNullOrWhiteSpace(c) && File.Exists(c))
                    return c;
            }
            return Path.Combine(BackupDir, fileName);
        }

        // ==================== Windows Driver Auto-Update Guard ====================
        public static DriverUpdateGuardInfo CheckDriverAutoUpdateStatus()
        {
            bool wuBlocked = false;
            try
            {
                using (var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate"))
                {
                    if (key != null)
                    {
                        object v = key.GetValue("ExcludeWUDriversInQualityUpdate");
                        if (v is int && (int)v == 1)
                            wuBlocked = true;
                    }
                }
            }
            catch { }

            bool adrenalin = false;
            try
            {
                adrenalin = File.Exists(@"C:\Program Files\AMD\CNext\CNext\RadeonSoftware.exe") ||
                            Process.GetProcessesByName("RadeonSoftware").Length > 0;
            }
            catch { }

            string summary = wuBlocked
                ? "已拦截 Windows 自动推送驱动（请同时在 Adrenalin 中关闭自动更新）"
                : "Windows 当前允许自动更新驱动（建议开启拦截，并关闭 Adrenalin 自动更新）";

            return new DriverUpdateGuardInfo
            {
                WuDriverUpdatesBlocked = wuBlocked,
                AdrenalinInstalled = adrenalin,
                Summary = summary
            };
        }

        public static OperationResult SetWuDriverUpdatesBlocked(bool block)
        {
            try
            {
                using (var key = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate"))
                {
                    if (block)
                        key.SetValue("ExcludeWUDriversInQualityUpdate", 1, RegistryValueKind.DWord);
                    else
                        key.DeleteValue("ExcludeWUDriversInQualityUpdate", false);
                }
                return OperationResult.Ok(block
                    ? "已设置系统策略：禁止 Windows Update 自动覆盖驱动。请同时在 AMD Adrenalin → 设置 → 系统 中关闭「自动检查更新」。"
                    : "已恢复 Windows Update 驱动更新默认策略。");
            }
            catch (Exception ex)
            {
                return OperationResult.Fail("修改 Windows Update 驱动策略失败：" + ex.Message);
            }
        }

        // ==================== Game Directory FSR 3.1 Signature Diagnostic ====================
        public static List<GameFsrDllReport> ScanGameDirectoryForFsr(string rootDir)
        {
            var results = new List<GameFsrDllReport>();
            if (string.IsNullOrWhiteSpace(rootDir) || !Directory.Exists(rootDir))
                return results;

            var rootFull = Path.GetFullPath(rootDir).TrimEnd('\\');
            ScanDirRecursive(rootFull, rootFull, 0, 6, results);
            return results;
        }

        private static void ScanDirRecursive(string root, string current, int depth, int maxDepth, List<GameFsrDllReport> results)
        {
            if (depth > maxDepth) return;
            try
            {
                foreach (string file in Directory.GetFiles(current, "*.dll"))
                {
                    string name = Path.GetFileName(file);
                    string lower = name.ToLowerInvariant();
                    if (!lower.Contains("fidelityfx") && !lower.Contains("ffx_fsr3"))
                        continue;

                    var sig = NativeWin32.VerifyFileSignature(file);
                    string ver = "";
                    try { ver = FileVersionInfo.GetVersionInfo(file).FileVersion ?? ""; } catch { }

                    string signer = !string.IsNullOrWhiteSpace(sig.SignerCommonName) ? sig.SignerCommonName : sig.SignerSubject;
                    bool isAmd = !string.IsNullOrEmpty(signer) &&
                        (signer.IndexOf("Advanced Micro Devices", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         signer.IndexOf("AMD", StringComparison.OrdinalIgnoreCase) >= 0);

                    bool vendorCandidate = sig.IsValid && !isAmd;
                    string verdict;
                    if (!sig.IsValid)
                        verdict = "无有效签名 / 已被修改（可能被驱动拦截）";
                    else if (isAmd)
                        verdict = "AMD 官方签名（驱动原生识别，通常无需本工具）";
                    else
                        verdict = "厂商自签名 FSR 3.1（适用本工具！）";

                    string rel = file.StartsWith(root, StringComparison.OrdinalIgnoreCase)
                        ? file.Substring(root.Length).TrimStart('\\')
                        : name;

                    results.Add(new GameFsrDllReport
                    {
                        FileName = name,
                        RelativePath = rel,
                        FileVersion = string.IsNullOrWhiteSpace(ver) ? "未知" : ver,
                        SignatureValid = sig.IsValid,
                        SignerName = string.IsNullOrWhiteSpace(signer) ? "无签名" : signer,
                        Verdict = verdict,
                        IsVendorSignedCandidate = vendorCandidate
                    });
                }

                foreach (string sub in Directory.GetDirectories(current))
                {
                    var attrs = File.GetAttributes(sub);
                    if ((attrs & FileAttributes.ReparsePoint) != 0) continue; // Skip symlinks/junctions
                    ScanDirRecursive(root, sub, depth + 1, maxDepth, results);
                }
            }
            catch { }
        }

        // ==================== FSR 4 Upscaler Watermark (MLSR-WATERMARK Env Var) ====================
        private const string WatermarkEnvName = "MLSR-WATERMARK";
        private const string MachineEnvRegPath = @"SYSTEM\CurrentControlSet\Control\Session Manager\Environment";
        private const string UserEnvRegPath = @"Environment";

        public static bool IsFsr4WatermarkEnabled()
        {
            try
            {
                using (var key = Registry.LocalMachine.OpenSubKey(MachineEnvRegPath))
                {
                    if (key != null)
                    {
                        object v = key.GetValue(WatermarkEnvName);
                        if (v != null && !string.IsNullOrEmpty(Convert.ToString(v)))
                            return true;
                    }
                }
            }
            catch { }

            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(UserEnvRegPath))
                {
                    if (key != null)
                    {
                        object v = key.GetValue(WatermarkEnvName);
                        if (v != null && !string.IsNullOrEmpty(Convert.ToString(v)))
                            return true;
                    }
                }
            }
            catch { }

            return false;
        }

        public static OperationResult SetFsr4WatermarkEnabled(bool enable)
        {
            try
            {
                if (enable)
                {
                    using (var key = Registry.LocalMachine.CreateSubKey(MachineEnvRegPath))
                    {
                        if (key == null)
                            return OperationResult.Fail("无法打开系统环境变量注册表键。");
                        key.SetValue(WatermarkEnvName, "1", RegistryValueKind.String);
                    }
                    // Also clean any stale user-level override so disabling later is always single-source clean
                    try
                    {
                        using (var ukey = Registry.CurrentUser.OpenSubKey(UserEnvRegPath, true))
                        {
                            if (ukey != null) ukey.DeleteValue(WatermarkEnvName, false);
                        }
                    }
                    catch { }
                }
                else
                {
                    // Must DELETE the variable completely; amdxcffx64.dll checks presence via getenv_s length != 0
                    using (var key = Registry.LocalMachine.OpenSubKey(MachineEnvRegPath, true))
                    {
                        if (key != null) key.DeleteValue(WatermarkEnvName, false);
                    }
                    try
                    {
                        using (var ukey = Registry.CurrentUser.OpenSubKey(UserEnvRegPath, true))
                        {
                            if (ukey != null) ukey.DeleteValue(WatermarkEnvName, false);
                        }
                    }
                    catch { }
                }

                // Update current process environment and notify Explorer / newly launched processes
                try { Environment.SetEnvironmentVariable(WatermarkEnvName, enable ? "1" : null, EnvironmentVariableTarget.Process); } catch { }
                NativeWin32.BroadcastEnvironmentChange();

                AppendLog("guard.log", "Fsr4Watermark=" + enable);
                return OperationResult.Ok(enable
                    ? "已开启 FSR 4 超分水印（MLSR-WATERMARK=1）。完全不修改游戏文件；请重启游戏启动器与游戏，开启 FSR 后即可看到当前模型标识（如 FSR4-i8-2 / FSR4L-i8）。"
                    : "已关闭 FSR 4 超分水印（已彻底移除 MLSR-WATERMARK）。重启游戏后水印消失。");
            }
            catch (Exception ex)
            {
                return OperationResult.Fail("修改超分水印环境变量失败：" + ex.Message);
            }
        }

        // ==================== Anti-Crash Utilities (Shader Cache & TDR Timeout) ====================
        public static ShaderCacheCleanResult ClearAmdShaderCaches()
        {
            var res = new ShaderCacheCleanResult();
            string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string[] dirs = new[]
            {
                Path.Combine(localApp, @"AMD\DxCache"),
                Path.Combine(localApp, @"AMD\DxcCache"),
                Path.Combine(localApp, @"AMD\GLCache"),
                Path.Combine(localApp, @"D3DSCache")
            };

            foreach (string dir in dirs)
            {
                if (!Directory.Exists(dir)) continue;
                CleanDirectoryFiles(dir, res);
            }

            double mb = res.FreedBytes / (1024.0 * 1024.0);
            res.Summary = res.DeletedFiles > 0
                ? string.Format("已清理 {0} 个旧着色器缓存文件（释放 {1:F1} MB）{2}",
                    res.DeletedFiles, mb, res.SkippedFiles > 0 ? string.Format("，跳过 {0} 个占用中文件", res.SkippedFiles) : "")
                : (res.SkippedFiles > 0
                    ? string.Format("未清理新文件（{0} 个缓存文件正在被系统占用）", res.SkippedFiles)
                    : "着色器缓存目录已干净，无需清理。");
            AppendLog("guard.log", "ShaderCacheClean: " + res.Summary);
            return res;
        }

        private static void CleanDirectoryFiles(string dir, ShaderCacheCleanResult res)
        {
            try
            {
                foreach (string file in Directory.GetFiles(dir))
                {
                    try
                    {
                        var fi = new FileInfo(file);
                        long sz = fi.Length;
                        fi.IsReadOnly = false;
                        fi.Delete();
                        res.DeletedFiles++;
                        res.FreedBytes += sz;
                    }
                    catch
                    {
                        res.SkippedFiles++;
                    }
                }
                foreach (string sub in Directory.GetDirectories(dir))
                {
                    if ((File.GetAttributes(sub) & FileAttributes.ReparsePoint) != 0) continue;
                    CleanDirectoryFiles(sub, res);
                }
            }
            catch { }
        }

        public static int GetTdrDelaySeconds()
        {
            try
            {
                using (var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\GraphicsDrivers"))
                {
                    if (key != null)
                    {
                        object v = key.GetValue("TdrDelay");
                        if (v is int && (int)v > 0)
                            return (int)v;
                    }
                }
            }
            catch { }
            return 2; // Windows default is 2 seconds
        }

        public static OperationResult SetTdrDelayGuard(bool enableExtended)
        {
            try
            {
                using (var key = Registry.LocalMachine.CreateSubKey(@"SYSTEM\CurrentControlSet\Control\GraphicsDrivers"))
                {
                    if (enableExtended)
                        key.SetValue("TdrDelay", 8, RegistryValueKind.DWord);
                    else
                        key.DeleteValue("TdrDelay", false);
                }
                return OperationResult.Ok(enableExtended
                    ? "已将显卡驱动超时阈值 (TdrDelay) 放宽至 8 秒（重启电脑后生效，可降低高负载掉驱动闪退）。"
                    : "已恢复 Windows 默认显卡超时阈值（2 秒，重启电脑后生效）。");
            }
            catch (Exception ex)
            {
                return OperationResult.Fail("修改 TdrDelay 失败：" + ex.Message);
            }
        }

        // ==================== Diagnostics Export ====================
        public static string BuildDiagnosticReport(List<AmdGpuInfo> cachedGpus = null)
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== NovaFSR Diagnostic Report ===");
            sb.AppendLine("Version: v" + AppVersion + " | Time: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine("OS: " + Environment.OSVersion + " | 64Bit: " + Environment.Is64BitOperatingSystem + " | Admin: " + NativeWin32.IsAdministrator());
            sb.AppendLine("ExePath: " + ExePath);
            sb.AppendLine("PersistentDataDir: " + PersistentDataDir);
            sb.AppendLine("BootTaskArmed: " + IsBootRecoveryTaskArmed() + " | TdrDelay: " + GetTdrDelaySeconds() + "s | WuBlocked: " + CheckDriverAutoUpdateStatus().WuDriverUpdatesBlocked + " | Watermark: " + IsFsr4WatermarkEnabled());

            var state = LoadState();
            sb.AppendLine("GuardState: " + (state == null ? "NONE" : string.Format("Pending={0}, Target={1}, Backup={2}, PatchedAt={3}",
                state.PendingRecovery, state.TargetPath, state.BackupRelPath, state.PatchedAtUtc)));

            var spoofRec = GpuSpoofEngine.LoadSpoofRecord();
            sb.AppendLine("GpuSpoofRecord: " + (spoofRec == null ? "NONE" : string.Format("{0} -> {1} ({2})",
                spoofRec.OriginalInfName, spoofRec.SpoofedName, spoofRec.PnpDeviceId)));

            var gpus = cachedGpus ?? DiscoverAmdGpus();
            sb.AppendLine("AMD GPUs (" + gpus.Count + "):");
            foreach (var g in gpus)
            {
                var sp = GpuSpoofEngine.InspectGpu(g);
                sb.AppendLine("  - Display: " + g.DisplayName + " | OrigHW: " + (sp.OriginalHardwareName ?? "?") + " | SpoofState: " + sp.State);
                sb.AppendLine("    PNP: " + g.PnpDeviceId + " | iGPU=" + g.IsLikelyIntegrated + " | Status=" + g.Status + " | Driver=" + g.ShownDriverVersion + " (" + g.DriverVersion + ")");
                sb.AppendLine("    DLL: " + g.AmdxcffxPath + " | v" + g.FileVersion + " | SHA256=" + (string.IsNullOrEmpty(g.Sha256) ? "NONE" : g.Sha256.Substring(0, Math.Min(16, g.Sha256.Length))));
                sb.AppendLine("    Sig: Valid=" + (g.Signature != null && g.Signature.IsValid) + " (" + (g.Signature != null ? g.Signature.StatusText : "") + ")");
                sb.AppendLine("    Scan: " + (g.Scan != null ? (g.Scan.State + " | " + g.Scan.Message) : "null"));
                if (g.Scan != null && g.Scan.CrashFix != null)
                    sb.AppendLine("    CrashFix: Avail=" + g.Scan.CrashFix.Available + " | Patched=" + g.Scan.CrashFix.AlreadyPatched);
                if (g.Scan != null && g.Scan.LiteModel != null)
                    sb.AppendLine("    Fsr4Lite: Avail=" + g.Scan.LiteModel.Available + " | Patched=" + g.Scan.LiteModel.AlreadyPatched + " | " + g.Scan.LiteModel.StatusSummary);
            }

            var dxgiList = NativeWin32.QueryDxgiAdapterSummaries();
            if (dxgiList.Count > 0)
            {
                sb.AppendLine("DXGI Adapters (" + dxgiList.Count + "):");
                foreach (string line in dxgiList)
                    sb.AppendLine("  - " + line);
            }

            AppendRecentLogTail(sb, "guard.log", 25);
            AppendRecentLogTail(sb, "boot_recover.log", 15);
            return sb.ToString();
        }

        private static void AppendRecentLogTail(StringBuilder sb, string fileName, int maxLines)
        {
            string path = Path.Combine(LogsDir, fileName);
            if (!File.Exists(path)) return;
            try
            {
                string raw = ReadTextSharedWithRetry(path);
                if (string.IsNullOrWhiteSpace(raw)) return;
                string[] lines = raw.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
                int start = Math.Max(0, lines.Length - maxLines);
                sb.AppendLine("--- " + fileName + " (last " + (lines.Length - start) + ") ---");
                for (int i = start; i < lines.Length; i++)
                    sb.AppendLine(lines[i]);
            }
            catch { }
        }
    }
}
