using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Management;
using System.Reflection;
using System.Runtime.InteropServices;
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
        Corrupted,
        Error
    }

    public enum Fsr4ModelMode
    {
        Default = 0,
        CybomanExact = 1,
        Lite = 2
    }

    public enum SmartAppControlState
    {
        NotApplicable = -1,
        Off = 0,
        On = 1,
        Evaluation = 2
    }

    public enum FsrOverrideState
    {
        Unknown = 0,
        Missing = 1,
        Disabled = 2,
        Enabled = 3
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

    public class CybomanExactSite
    {
        public bool PakPresent { get; set; }
        public string PakPath { get; set; }
        public string TargetArch { get; set; }
        public string TargetArchLabel { get; set; }
        public bool Available { get; set; }
        public bool AlreadyPatched { get; set; }
        public bool PartialOrMismatch { get; set; }
        public int TotalShaders { get; set; }
        public int MatchedOriginalShaders { get; set; }
        public int MatchedPatchedShaders { get; set; }
        public int DataRefCount { get; set; }
        public string StatusSummary { get; set; }
    }

    public class QualityNativeAaSite
    {
        public bool Available { get; set; }
        public bool SupportsCustomRatios { get; set; }
        public bool AlreadyPatched { get; set; }
        public bool AllModesPatched { get; set; }
        public float ActiveRatio { get; set; }
        public int ActivePercent { get; set; }
        public int PatchRawOffset { get; set; }
        public uint PatchRva { get; set; }
        public byte OriginalByte { get; set; }
        public byte PatchedByte { get; set; }
        public int QualityDisp32Raw { get; set; }
        public uint QualityInsNextRva { get; set; }
        public int[] BranchDisp32Raw { get; set; }
        public uint[] BranchInsNextRva { get; set; }
        public uint[] BranchOrigFloatRva { get; set; }
        public uint NativeFloatRva { get; set; }
        public uint OriginalFloatRva { get; set; }
        public int FloatSlotRaw { get; set; }
        public uint FloatSlotRva { get; set; }
        public int TextSectionHeaderOff { get; set; }
        public uint TextOriginalVirtualSize { get; set; }
        public uint TextNewVirtualSize { get; set; }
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
        public CybomanExactSite CybomanExact { get; set; }
        public QualityNativeAaSite QualityNativeAa { get; set; }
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
        public string LastAutoRecoveredUtc { get; set; }
    }

    public class UserSettings
    {
        public bool RiskAcknowledged { get; set; }
        public bool EnableBootSelfHeal { get; set; }
        public bool AutoCleanShaderCache { get; set; }
        public bool EnableDeltaForceCrashFix { get; set; }
        public bool EnableQualityNativeAa { get; set; }
        public double QualityScaleRatio { get; set; }
        public int RenderScalePercent { get; set; }
        public int SettingsSchemaVersion { get; set; }
        public bool EnableFsr4LiteModel { get; set; }
        public string Fsr4ModelMode { get; set; }
        public string SelectedPnpDeviceId { get; set; }
        public string WallpaperPath { get; set; }
        public int AmbientPresetIndex { get; set; }
        public double WallpaperBlurRadius { get; set; }
        public double GlassDarkness { get; set; }
        public string UiTheme { get; set; }
        public bool MuteKnobSound { get; set; }
        public string AccentColorKey { get; set; }
        public string CustomWallpaperPath { get; set; }
        public double CustomWallpaperOpacity { get; set; }

        public int GetEffectiveScalePercent()
        {
            if (RenderScalePercent >= DriverEngine.MinScalePercent && RenderScalePercent <= DriverEngine.MaxScalePercent)
                return DriverEngine.ClampScalePercent(RenderScalePercent);
            if (QualityScaleRatio >= 0.99 && QualityScaleRatio <= 3.05)
                return DriverEngine.ScaleRatioToPercent((float)QualityScaleRatio);
            return EnableQualityNativeAa ? 100 : DriverEngine.DefaultScalePercent;
        }

        public void SetEffectiveScalePercent(int pct)
        {
            int clamped = DriverEngine.ClampScalePercent(pct);
            RenderScalePercent = clamped;
            QualityScaleRatio = DriverEngine.PercentToScaleRatio(clamped);
            EnableQualityNativeAa = (clamped >= 100);
        }

        public float GetEffectiveQualityRatio()
        {
            return DriverEngine.PercentToScaleRatio(GetEffectiveScalePercent());
        }

        public Fsr4ModelMode GetEffectiveModelMode()
        {
            if (!string.IsNullOrWhiteSpace(Fsr4ModelMode))
            {
                if (string.Equals(Fsr4ModelMode, "CybomanExact", StringComparison.OrdinalIgnoreCase))
                    return NovaFSR.Fsr4ModelMode.CybomanExact;
                if (string.Equals(Fsr4ModelMode, "Lite", StringComparison.OrdinalIgnoreCase))
                    return NovaFSR.Fsr4ModelMode.Lite;
                return NovaFSR.Fsr4ModelMode.Default;
            }
            return EnableFsr4LiteModel ? NovaFSR.Fsr4ModelMode.Lite : NovaFSR.Fsr4ModelMode.Default;
        }

        public void SetEffectiveModelMode(Fsr4ModelMode mode)
        {
            Fsr4ModelMode = mode.ToString();
            EnableFsr4LiteModel = (mode == NovaFSR.Fsr4ModelMode.Lite);
        }

        public static UserSettings CreateDefault()
        {
            return new UserSettings
            {
                RiskAcknowledged = false,
                EnableBootSelfHeal = false,
                AutoCleanShaderCache = false,
                EnableDeltaForceCrashFix = true,
                EnableQualityNativeAa = false,
                QualityScaleRatio = 1.5,
                RenderScalePercent = DriverEngine.DefaultScalePercent,
                SettingsSchemaVersion = 2,
                EnableFsr4LiteModel = false,
                Fsr4ModelMode = "Default",
                SelectedPnpDeviceId = "",
                WallpaperPath = "",
                AmbientPresetIndex = 0,
                WallpaperBlurRadius = 18.0,
                GlassDarkness = 0.48,
                UiTheme = "Default",
                MuteKnobSound = false,
                AccentColorKey = "Auto",
                CustomWallpaperPath = "",
                CustomWallpaperOpacity = 0.45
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
        public bool IsBootTaskBlocked { get; set; }

        public static OperationResult Ok(string msg)
        {
            return new OperationResult { Success = true, Message = msg };
        }

        public static OperationResult Fail(string msg, List<LockingProcessInfo> locks = null, bool isBootTaskBlocked = false)
        {
            return new OperationResult { Success = false, Message = msg, LockingProcesses = locks, IsBootTaskBlocked = isBootTaskBlocked };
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
        public int PublicKeyBits { get; set; }
        public bool IsNonRsa4096Risk { get; set; }
    }

    public class UserBlbFsrOverrideEntry
    {
        public string ProfileName { get; set; }
        public string RawValue { get; set; }
        public bool IsDisabled { get; set; }
    }

    public class UserBlbInspectionResult
    {
        public string FilePath { get; set; }
        public bool Exists { get; set; }
        public bool ParsedOk { get; set; }
        public int TotalEntries { get; set; }
        public List<UserBlbFsrOverrideEntry> DisabledProfiles { get; set; }
        public string Summary { get; set; }

        public UserBlbInspectionResult()
        {
            DisabledProfiles = new List<UserBlbFsrOverrideEntry>();
        }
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
        public const string AppVersion = "1.5.3";
        public const string AuthorName = "时一Five";
        public const string BootTaskName = @"\NovaFSR_BootSelfHeal";

        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 10 * 1024 * 1024 };
        private static readonly object StateLock = new object();
        private static GuardState _inMemoryState;

        public static string BaseDir
        {
            get
            {
                try
                {
                    string loc = typeof(DriverEngine).Assembly.Location;
                    if (!string.IsNullOrWhiteSpace(loc))
                    {
                        string dir = Path.GetDirectoryName(loc);
                        if (!string.IsNullOrWhiteSpace(dir))
                            return dir.TrimEnd('\\');
                    }
                }
                catch { }
                return AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
            }
        }

        public static string LocalCybomanExactPakPath
        {
            get { return Path.Combine(BaseDir, "cyboman_exact.pak"); }
        }

        public static string PersistentCybomanExactPakPath
        {
            get { return Path.Combine(PersistentDataDir, "cyboman_exact.pak"); }
        }

        public static string CybomanExactPakPath
        {
            get
            {
                string local = LocalCybomanExactPakPath;
                if (File.Exists(local)) return local;
                string pers = PersistentCybomanExactPakPath;
                if (File.Exists(pers)) return pers;
                return local;
            }
        }

        public static bool IsValidCybomanPakFile(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return false;
            try
            {
                using (var z = ZipFile.OpenRead(path))
                {
                    return z.GetEntry("manifest.json") != null;
                }
            }
            catch
            {
                return false;
            }
        }

        public static void SyncCybomanPakCacheIfAvailable()
        {
            try
            {
                string local = LocalCybomanExactPakPath;
                string pers = PersistentCybomanExactPakPath;
                if (string.Equals(Path.GetFullPath(local), Path.GetFullPath(pers), StringComparison.OrdinalIgnoreCase))
                    return;

                bool localValid = IsValidCybomanPakFile(local);
                if (localValid)
                {
                    var localFi = new FileInfo(local);
                    bool needSync = !File.Exists(pers);
                    if (!needSync)
                    {
                        var persFi = new FileInfo(pers);
                        if (persFi.Length != localFi.Length ||
                            Math.Abs((localFi.LastWriteTimeUtc - persFi.LastWriteTimeUtc).TotalSeconds) > 2.0)
                        {
                            needSync = true;
                        }
                    }

                    if (needSync)
                    {
                        Directory.CreateDirectory(PersistentDataDir);
                        string tmp = pers + ".tmp." + Guid.NewGuid().ToString("N").Substring(0, 8);
                        try
                        {
                            File.Copy(local, tmp, true);
                            try { File.SetLastWriteTimeUtc(tmp, localFi.LastWriteTimeUtc); } catch { }
                            if (File.Exists(pers)) File.Replace(tmp, pers, null);
                            else File.Move(tmp, pers);
                        }
                        catch
                        {
                            try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                            throw;
                        }
                    }
                    return;
                }

                // Local missing (or invalid): restore best-effort from valid persistent cache
                if (!File.Exists(local) && IsValidCybomanPakFile(pers))
                {
                    try
                    {
                        var persFi = new FileInfo(pers);
                        string localDir = Path.GetDirectoryName(local);
                        if (!string.IsNullOrEmpty(localDir))
                        {
                            string tmp = local + ".tmp." + Guid.NewGuid().ToString("N").Substring(0, 8);
                            try
                            {
                                File.Copy(pers, tmp, true);
                                try { File.SetLastWriteTimeUtc(tmp, persFi.LastWriteTimeUtc); } catch { }
                                if (!File.Exists(local)) File.Move(tmp, local);
                                else File.Delete(tmp);
                            }
                            catch
                            {
                                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                            }
                        }
                    }
                    catch { }
                }
            }
            catch (Exception ex)
            {
                AppendLog("guard.log", "SyncCybomanPakCacheIfAvailable warning: " + ex.Message);
            }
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
        public static string WallpaperDir { get { return Path.Combine(PersistentDataDir, "wallpaper"); } }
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

        public static bool PendingDisarmMigratedBootTask;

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
                        if (raw.IndexOf("QualityScaleRatio", StringComparison.OrdinalIgnoreCase) < 0)
                            s.QualityScaleRatio = s.EnableQualityNativeAa ? 1.0 : 1.5;
                        if (raw.IndexOf("RenderScalePercent", StringComparison.OrdinalIgnoreCase) < 0)
                            s.RenderScalePercent = s.GetEffectiveScalePercent();
                        else
                            s.RenderScalePercent = ClampScalePercent(s.RenderScalePercent);
                        bool needSaveMigration = false;
                        if (s.SettingsSchemaVersion < 2)
                        {
                            s.EnableBootSelfHeal = false;
                            s.SettingsSchemaVersion = 2;
                            needSaveMigration = true;
                            PendingDisarmMigratedBootTask = true;
                        }
                        if (raw.IndexOf("WallpaperBlurRadius", StringComparison.OrdinalIgnoreCase) < 0)
                            s.WallpaperBlurRadius = 18.0;
                        if (raw.IndexOf("GlassDarkness", StringComparison.OrdinalIgnoreCase) < 0)
                            s.GlassDarkness = 0.48;
                        if (s.WallpaperBlurRadius < 0.0) s.WallpaperBlurRadius = 0.0;
                        if (s.WallpaperBlurRadius > 48.0) s.WallpaperBlurRadius = 48.0;
                        if (s.GlassDarkness < 0.20) s.GlassDarkness = 0.20;
                        if (s.GlassDarkness > 0.85) s.GlassDarkness = 0.85;
                        if (s.AmbientPresetIndex < 0 || s.AmbientPresetIndex > 3) s.AmbientPresetIndex = 0;
                        if (string.IsNullOrWhiteSpace(s.Fsr4ModelMode))
                            s.SetEffectiveModelMode(s.EnableFsr4LiteModel ? Fsr4ModelMode.Lite : Fsr4ModelMode.Default);
                        if (string.IsNullOrWhiteSpace(s.UiTheme))
                            s.UiTheme = "Default";
                        if (string.IsNullOrWhiteSpace(s.AccentColorKey))
                            s.AccentColorKey = "Auto";
                        if (s.CustomWallpaperPath == null)
                            s.CustomWallpaperPath = "";
                        if (raw.IndexOf("CustomWallpaperOpacity", StringComparison.OrdinalIgnoreCase) < 0)
                            s.CustomWallpaperOpacity = 0.45;
                        if (s.CustomWallpaperOpacity < 0.15) s.CustomWallpaperOpacity = 0.15;
                        if (s.CustomWallpaperOpacity > 0.85) s.CustomWallpaperOpacity = 0.85;
                        if (needSaveMigration)
                            SaveSettings(s);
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

        // ==================== GPU Discovery (PCI Hardware-First, Registry-Name Spoof Safe, iGPU Filtered by Default) ====================
        public static List<AmdGpuInfo> DiscoverAmdGpus(bool includeIntegrated = false)
        {
            SyncCybomanPakCacheIfAvailable();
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
                        string devId = "DEV_????";
                        var m = Regex.Match(pnp, @"DEV_([0-9A-Fa-f]{4})", RegexOptions.IgnoreCase);
                        if (m.Success) devId = "DEV_" + m.Groups[1].Value.ToUpperInvariant();

                        bool isIntegrated = DetectLikelyIntegrated(devId, name);
                        if (isIntegrated && !includeIntegrated)
                            continue;

                        string driverVer = Convert.ToString(obj["DriverVersion"]) ?? "未知";
                        string status = Convert.ToString(obj["Status"]) ?? "Unknown";
                        string installed = Convert.ToString(obj["InstalledDisplayDrivers"]) ?? "";

                        string dllPath = FindAmdxcffxFromInstalledDrivers(installed);
                        var gpu = new AmdGpuInfo
                        {
                            DisplayName = name,
                            PnpDeviceId = pnp,
                            HardwareDevId = devId,
                            DriverVersion = driverVer,
                            FriendlyDriverVersion = friendlyAdrenalinVer,
                            Status = status,
                            IsLikelyIntegrated = isIntegrated,
                            AmdxcffxPath = dllPath ?? ""
                        };

                        if (!string.IsNullOrEmpty(dllPath) && File.Exists(dllPath))
                        {
                            var fi = new FileInfo(dllPath);
                            gpu.FileSize = fi.Length;
                            gpu.FileVersion = FileVersionInfo.GetVersionInfo(dllPath).FileVersion ?? "未知";
                            gpu.Sha256 = ComputeSha256(dllPath);
                            gpu.Signature = NativeWin32.VerifyFileSignature(dllPath);
                            string archLabel, skipReason;
                            string targetArch = DetectCybomanTargetArch(gpu, out archLabel, out skipReason);
                            gpu.Scan = ScanAmdxcffx(dllPath, targetArch, skipReason);
                            if (gpu.Scan != null && gpu.Scan.State == PatchScanState.OriginalPatchable &&
                                (gpu.Signature == null || !gpu.Signature.IsValid) &&
                                (string.IsNullOrWhiteSpace(gpu.FileVersion) ||
                                 string.Equals(gpu.FileVersion, "未知", StringComparison.OrdinalIgnoreCase) ||
                                 string.Equals(gpu.FileVersion, "unknown", StringComparison.OrdinalIgnoreCase)))
                            {
                                gpu.Scan.State = PatchScanState.Corrupted;
                                gpu.Scan.Message = "驱动文件缺少版本资源且数字签名无效，疑似截断或已损坏。";
                            }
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

        public static bool DetectLikelyIntegrated(string devId, string name)
        {
            string dev = (devId ?? "").Trim().ToUpperInvariant();
            string nm = (name ?? "").Trim();

            // 1. Hardware PCI Device ID rules first (immune to registry name spoofing):
            //    AMD APU / iGPU families (Ryzen 2000-9000 / Raphael 164E / Granite Ridge 13C0 / Phoenix 15BF / Rembrandt 1681 / Strix 150E / Strix Halo 1586 / legacy 98xx-99xx)
            if (dev.StartsWith("DEV_11") || dev.StartsWith("DEV_13") ||
                dev.StartsWith("DEV_14") || dev.StartsWith("DEV_15") ||
                dev.StartsWith("DEV_16") || dev.StartsWith("DEV_17") ||
                dev.StartsWith("DEV_19") || dev.StartsWith("DEV_98") ||
                dev.StartsWith("DEV_99"))
            {
                return true;
            }

            //    AMD Discrete Radeon GPUs (RX 400-500 / Vega / RX 5000 / RX 6000 / RX 7000 / RX 9000, including laptop RX 6600M / RX 7600S)
            if (dev.StartsWith("DEV_73") || dev.StartsWith("DEV_74") ||
                dev.StartsWith("DEV_75") || dev.StartsWith("DEV_66") ||
                dev.StartsWith("DEV_67") || dev.StartsWith("DEV_68") ||
                dev.StartsWith("DEV_69") || dev.StartsWith("DEV_6F"))
            {
                return false;
            }

            // 2. Fallback name heuristics for unrecognized future PCI IDs:
            //    Matches "AMD Radeon(TM) Graphics", "AMD Radeon (TM) Graphics", "AMD Radeon(TM) 610M..890M", "Radeon 8050S/8060S", Vega iGPUs
            if (Regex.IsMatch(nm, @"\bRadeon\s*(\(TM\))?\s*(PRO\s+)?Graphics\b", RegexOptions.IgnoreCase))
                return true;
            if (!Regex.IsMatch(nm, @"\bRX\s+\d{3,4}", RegexOptions.IgnoreCase) &&
                Regex.IsMatch(nm, @"\bRadeon\s*(\(TM\))?\s*((610|660|680|740|760|780|840|860|880|890)M|80[456]0S|Vega\s+\d{1,2}\s+Graphics)\b", RegexOptions.IgnoreCase))
            {
                return true;
            }
            return false;
        }

        /// <summary>
        /// Checks whether any filtered-out AMD integrated GPUs exist on the system, and whether any of them
        /// still carries a legacy Patched/Corrupted amdxcffx64.dll from older NovaFSR versions.
        /// </summary>
        public static bool InspectFilteredIntegratedGpus(out int count, out bool anyNeedsRestore)
        {
            count = 0;
            anyNeedsRestore = false;
            try
            {
                var all = DiscoverAmdGpus(includeIntegrated: true);
                for (int i = 0; i < all.Count; i++)
                {
                    if (!all[i].IsLikelyIntegrated) continue;
                    count++;
                    if (HasAnyPatchResidual(all[i].Scan))
                        anyNeedsRestore = true;
                }
            }
            catch { }
            return count > 0;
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

        public const int MinScalePercent = 33;
        public const int MaxScalePercent = 100;
        public const int DefaultScalePercent = 67;

        public static int ClampScalePercent(int pct)
        {
            if (pct < MinScalePercent) return MinScalePercent;
            if (pct > MaxScalePercent) return MaxScalePercent;
            return pct;
        }

        public static float PercentToScaleRatio(int pct)
        {
            int c = ClampScalePercent(pct);
            if (c == 33) return 3.0f;
            if (c == 50) return 2.0f;
            if (c == 67) return 1.5f;
            if (c == 100) return 1.0f;
            return (float)(100.0 / c);
        }

        public static int ScaleRatioToPercent(float ratio)
        {
            if (ratio <= 1.005f) return 100;
            if (ratio >= 2.99f) return 33;
            return ClampScalePercent((int)Math.Round(100.0 / ratio));
        }

        public static float NormalizeQualityScaleRatio(double ratio)
        {
            return PercentToScaleRatio(ScaleRatioToPercent((float)ratio));
        }

        private static QualityNativeAaSite ScanQualityToNativeAa(byte[] data, List<PeSectionRange> execSections)
        {
            var site = new QualityNativeAaSite
            {
                Available = false,
                SupportsCustomRatios = false,
                AlreadyPatched = false,
                AllModesPatched = false,
                ActiveRatio = 1.5f,
                ActivePercent = DefaultScalePercent,
                StatusSummary = "当前驱动未适配全档位渲染比例覆写"
            };
            if (data == null || execSections == null || execSections.Count == 0)
                return site;

            ulong imageBase;
            List<PeSectionRange> allSections;
            if (!ParsePe64Layout(data, out imageBase, out allSections))
                return site;

            byte[] pat, mask;
            ParseMaskPattern("85 C9 74 ?? 83 E9 01 74 ?? 83 E9 01 74 ?? 83 E9 01 74 ?? 83 F9 01 74 ?? 0F 57 C0 C3", out pat, out mask);

            var valid = new List<QualityNativeAaSite>();
            int[] dispOffsets = new int[] { 3, 8, 13, 18, 23 };
            foreach (var sec in execSections)
            {
                int secEnd = sec.RawOffset + sec.RawSize;
                var hits = SearchInRange(data, sec.RawOffset, sec.RawSize, pat, mask);
                foreach (int h in hits)
                {
                    if (h + 24 >= secEnd) continue;

                    int[] tRaw = new int[5];
                    bool targetsInBounds = true;
                    for (int bi = 0; bi < 5; bi++)
                    {
                        sbyte d = unchecked((sbyte)data[h + dispOffsets[bi]]);
                        tRaw[bi] = h + dispOffsets[bi] + 1 + d;
                        if (tRaw[bi] < sec.RawOffset || tRaw[bi] + 9 > secEnd)
                        {
                            targetsInBounds = false;
                            break;
                        }
                    }
                    if (!targetsInBounds) continue;

                    int t0Raw = tRaw[0];
                    int t1Raw = tRaw[1];

                    // Target 0 (NATIVE-AA): movss xmm0, [rip+disp32]; ret
                    if (data[t0Raw] != 0xF3 || data[t0Raw + 1] != 0x0F || data[t0Raw + 2] != 0x10 || data[t0Raw + 3] != 0x05 || data[t0Raw + 8] != 0xC3)
                        continue;

                    uint t0Rva = sec.VirtualAddress + (uint)(t0Raw - sec.RawOffset);
                    uint c0Rva = (uint)((long)(t0Rva + 8) + BitConverter.ToInt32(data, t0Raw + 4));
                    int c0Raw = PeRvaToRaw(allSections, c0Rva);
                    if (c0Raw < 0 || c0Raw + 4 > data.Length) continue;
                    uint c0Bits = BitConverter.ToUInt32(data, c0Raw);

                    int newDisp1 = t0Raw - (h + 9);
                    if (newDisp1 < -128 || newDisp1 > 127) continue;

                    int patchRaw = h + 8;
                    uint patchRva = sec.VirtualAddress + (uint)(patchRaw - sec.RawOffset);

                    if (t1Raw == t0Raw && c0Bits == 0x3F800000u)
                    {
                        // Legacy v1.4.3 patched: je Quality jumped straight to NativeAA (1.0f)
                        valid.Add(new QualityNativeAaSite
                        {
                            Available = true,
                            SupportsCustomRatios = false,
                            AlreadyPatched = true,
                            AllModesPatched = false,
                            ActiveRatio = 1.0f,
                            ActivePercent = 100,
                            PatchRawOffset = patchRaw,
                            PatchRva = patchRva,
                            OriginalByte = 0,
                            PatchedByte = unchecked((byte)(sbyte)newDisp1),
                            StatusSummary = string.Format("已生效（旧版质量档 100% · 1.00× · RVA 0x{0:X}）", patchRva)
                        });
                        continue;
                    }

                    // Validate all 5 targets are movss xmm0, [rip+disp32]; ret
                    bool allMovssOk = true;
                    uint[] tRva = new uint[5];
                    uint[] insNextRva = new uint[5];
                    int[] dispRaw = new int[5];
                    uint[] cRva = new uint[5];
                    int[] cRaw = new int[5];
                    uint[] cBits = new uint[5];
                    float[] cVal = new float[5];
                    for (int bi = 0; bi < 5; bi++)
                    {
                        int tr = tRaw[bi];
                        if (data[tr] != 0xF3 || data[tr + 1] != 0x0F || data[tr + 2] != 0x10 || data[tr + 3] != 0x05 || data[tr + 8] != 0xC3)
                        {
                            allMovssOk = false;
                            break;
                        }
                        tRva[bi] = sec.VirtualAddress + (uint)(tr - sec.RawOffset);
                        dispRaw[bi] = tr + 4;
                        insNextRva[bi] = tRva[bi] + 8;
                        cRva[bi] = (uint)((long)insNextRva[bi] + BitConverter.ToInt32(data, tr + 4));
                        cRaw[bi] = PeRvaToRaw(allSections, cRva[bi]);
                        if (cRaw[bi] < 0 || cRaw[bi] + 4 > data.Length)
                        {
                            allMovssOk = false;
                            break;
                        }
                        cBits[bi] = BitConverter.ToUInt32(data, cRaw[bi]);
                        cVal[bi] = BitConverter.ToSingle(data, cRaw[bi]);
                    }
                    if (!allMovssOk) continue;

                    bool allOrigMatch =
                        cBits[0] == 0x3F800000u && // 1.0f (NATIVE-AA)
                        cBits[1] == 0x3FC00000u && // 1.5f (QUALITY)
                        cBits[2] == 0x3FD9999Au && // 1.7f (BALANCED)
                        cBits[3] == 0x40000000u && // 2.0f (PERFORMANCE)
                        cBits[4] == 0x40400000u;   // 3.0f (ULTRA_PERFORMANCE)

                    if (allOrigMatch)
                    {
                        // Reserve .text slack [32..47] (P3 uses [0..31]) for 4-byte "NFSA" magic + float32 ratio
                        int slackBase = ((sec.RawOffset + (int)sec.VirtualSize) + 15) & ~15;
                        int slotRaw = slackBase + 32;
                        bool supportsCustom = false;
                        if (slotRaw >= sec.RawOffset && slotRaw + 16 <= secEnd)
                        {
                            bool allZero = true;
                            for (int k = 0; k < 16; k++)
                            {
                                if (data[slotRaw + k] != 0) { allZero = false; break; }
                            }
                            supportsCustom = allZero;
                        }

                        uint slotRva = sec.VirtualAddress + (uint)(slotRaw - sec.RawOffset);
                        uint newVirtSize = Math.Max(sec.VirtualSize, (uint)((slotRaw - sec.RawOffset) + 16));

                        valid.Add(new QualityNativeAaSite
                        {
                            Available = true,
                            SupportsCustomRatios = supportsCustom,
                            AlreadyPatched = false,
                            AllModesPatched = false,
                            ActiveRatio = 1.5f,
                            ActivePercent = DefaultScalePercent,
                            PatchRawOffset = patchRaw,
                            PatchRva = patchRva,
                            OriginalByte = data[patchRaw],
                            PatchedByte = unchecked((byte)(sbyte)newDisp1),
                            QualityDisp32Raw = dispRaw[1],
                            QualityInsNextRva = insNextRva[1],
                            BranchDisp32Raw = dispRaw,
                            BranchInsNextRva = insNextRva,
                            BranchOrigFloatRva = cRva,
                            NativeFloatRva = cRva[0],
                            OriginalFloatRva = cRva[1],
                            FloatSlotRaw = slotRaw,
                            FloatSlotRva = slotRva,
                            TextSectionHeaderOff = sec.HeaderOffset,
                            TextOriginalVirtualSize = sec.VirtualSize,
                            TextNewVirtualSize = newVirtSize,
                            StatusSummary = supportsCustom
                                ? "就绪（支持全档 33%–100% 自定义）"
                                : "就绪（仅支持 100%）"
                        });
                        continue;
                    }

                    // New v1.5.3 all-modes unified patch: all 5 branches point to same "NFSA" slot (or same 1.0f constant)
                    bool allSameTarget = (cRva[0] == cRva[1] && cRva[1] == cRva[2] && cRva[2] == cRva[3] && cRva[3] == cRva[4]);
                    bool isNfsaSlot = (cRaw[1] >= 4 &&
                        data[cRaw[1] - 4] == 0x4E && data[cRaw[1] - 3] == 0x46 &&
                        data[cRaw[1] - 2] == 0x53 && data[cRaw[1] - 1] == 0x41);
                    if (allSameTarget && cVal[1] >= 0.99f && cVal[1] <= 3.05f && (isNfsaSlot || cBits[1] == 0x3F800000u))
                    {
                        bool supportsCustom = isNfsaSlot;
                        if (!supportsCustom)
                        {
                            int slackBase = ((sec.RawOffset + (int)sec.VirtualSize) + 15) & ~15;
                            int slotRaw = slackBase + 32;
                            if (slotRaw >= sec.RawOffset && slotRaw + 16 <= secEnd)
                            {
                                bool allZero = true;
                                for (int k = 0; k < 16; k++)
                                {
                                    if (data[slotRaw + k] != 0) { allZero = false; break; }
                                }
                                supportsCustom = allZero;
                            }
                        }
                        int pct = ScaleRatioToPercent(cVal[1]);
                        valid.Add(new QualityNativeAaSite
                        {
                            Available = true,
                            SupportsCustomRatios = supportsCustom,
                            AlreadyPatched = true,
                            AllModesPatched = true,
                            ActiveRatio = cVal[1],
                            ActivePercent = pct,
                            PatchRawOffset = patchRaw,
                            PatchRva = patchRva,
                            QualityDisp32Raw = dispRaw[1],
                            QualityInsNextRva = insNextRva[1],
                            BranchDisp32Raw = dispRaw,
                            BranchInsNextRva = insNextRva,
                            BranchOrigFloatRva = cRva,
                            NativeFloatRva = cRva[0],
                            OriginalFloatRva = cRva[1],
                            StatusSummary = string.Format("已生效（全档统一 {0}% · {1:0.00}× · RVA 0x{2:X}）", pct, cVal[1], tRva[1] + 4)
                        });
                        continue;
                    }

                    // Legacy v1.5.0–1.5.2 patched: only QUALITY branch redirected to 1.0f or "NFSR" slot
                    if (cBits[0] == 0x3F800000u && cVal[1] >= 0.99f && cVal[1] < 1.495f)
                    {
                        bool isKnownNative = (cRva[1] == cRva[0]);
                        bool isNfsrSlot = (cRaw[1] >= 4 &&
                            data[cRaw[1] - 4] == 0x4E && data[cRaw[1] - 3] == 0x46 &&
                            data[cRaw[1] - 2] == 0x53 && data[cRaw[1] - 1] == 0x52);
                        if (!isKnownNative && !isNfsrSlot)
                            continue;

                        int pct = ScaleRatioToPercent(cVal[1]);
                        valid.Add(new QualityNativeAaSite
                        {
                            Available = true,
                            SupportsCustomRatios = true,
                            AlreadyPatched = true,
                            AllModesPatched = false,
                            ActiveRatio = cVal[1],
                            ActivePercent = pct,
                            PatchRawOffset = patchRaw,
                            PatchRva = patchRva,
                            QualityDisp32Raw = dispRaw[1],
                            QualityInsNextRva = insNextRva[1],
                            BranchDisp32Raw = dispRaw,
                            BranchInsNextRva = insNextRva,
                            BranchOrigFloatRva = cRva,
                            NativeFloatRva = cRva[0],
                            OriginalFloatRva = cRva[1],
                            StatusSummary = string.Format("已生效（旧版质量档 {0}% · {1:0.00}× · RVA 0x{2:X}）", pct, cVal[1], tRva[1] + 4)
                        });
                    }
                }
            }

            if (valid.Count == 1)
                return valid[0];

            return site;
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

        // ==================== P5: Cyboman FSR 4.1.2 Exact (DXIL Shader Acceleration) ====================
        private class CybomanManifest
        {
            public int format_version { get; set; }
            public string pack_id { get; set; }
            public string target_driver_file_version { get; set; }
            public string created_from_sha256 { get; set; }
            public Dictionary<string, CybomanTargetManifest> targets { get; set; }
        }

        private class CybomanTargetManifest
        {
            public string arch_name { get; set; }
            public string shader_model { get; set; }
            public int shader_count { get; set; }
            public int data_ref_count { get; set; }
            public List<CybomanShaderEntry> entries { get; set; }
        }

        private class CybomanShaderEntry
        {
            public string orig_hash { get; set; }
            public string pass_name { get; set; }
            public int orig_size { get; set; }
            public int new_size { get; set; }
            public string new_hash { get; set; }
            public string new_sha256 { get; set; }
            public string entry_path { get; set; }
        }

        private struct PeFullSection
        {
            public string Name;
            public uint VirtualSize;
            public uint VirtualAddress;
            public uint RawSize;
            public uint RawOffset;
        }

        private struct DxbcDataRef
        {
            public int DataOffset;
            public int BlobOffset;
            public int Size;
        }

        private static readonly HashSet<string> Rx6000DevIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "DEV_73BF", "DEV_73AF", "DEV_73DF", "DEV_73EF", "DEV_73FF",
            "DEV_7422", "DEV_7423", "DEV_7424", "DEV_743F",
            "DEV_73E0", "DEV_73E1", "DEV_73E3",
            "DEV_73A1", "DEV_73A3", "DEV_73A5", "DEV_73AB", "DEV_73AE", "DEV_73B4",
            "DEV_73D2", "DEV_73D5", "DEV_73DB"
        };

        private static readonly HashSet<string> Rx7000DevIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "DEV_744C", "DEV_7448", "DEV_7449", "DEV_744A", "DEV_745E",
            "DEV_7470", "DEV_7479", "DEV_747E",
            "DEV_7480", "DEV_7481", "DEV_7483", "DEV_7489"
        };

        private static string ResolveEffectiveGpuNameForArch(AmdGpuInfo gpu)
        {
            if (gpu == null) return "";
            string disp = (gpu.DisplayName ?? "").Trim();
            try
            {
                var rec = GpuSpoofEngine.LoadSpoofRecord();
                if (rec != null &&
                    !string.IsNullOrWhiteSpace(gpu.PnpDeviceId) &&
                    string.Equals(rec.PnpDeviceId, gpu.PnpDeviceId, StringComparison.OrdinalIgnoreCase))
                {
                    if (!string.IsNullOrWhiteSpace(rec.OriginalInfName))
                        return rec.OriginalInfName.Trim();
                    if (!string.IsNullOrWhiteSpace(rec.OriginalDriverDesc))
                        return rec.OriginalDriverDesc.Trim();
                }
            }
            catch { }
            return disp;
        }

        public static bool IsRdna4Rx9000Gpu(AmdGpuInfo gpu)
        {
            if (gpu == null) return false;
            string dev = (gpu.HardwareDevId ?? "").Trim().ToUpperInvariant();
            if (dev.StartsWith("DEV_75", StringComparison.OrdinalIgnoreCase)) return true;
            string name = (gpu.DisplayName ?? "").Trim();
            if (Regex.IsMatch(name, @"RX\s*9\d{3}", RegexOptions.IgnoreCase)) return true;
            string effName = ResolveEffectiveGpuNameForArch(gpu);
            return !string.Equals(effName, name, StringComparison.Ordinal) &&
                Regex.IsMatch(effName, @"RX\s*9\d{3}", RegexOptions.IgnoreCase);
        }

        private static bool IsAsciiIdentByte(byte b)
        {
            return (b >= (byte)'0' && b <= (byte)'9') ||
                   (b >= (byte)'A' && b <= (byte)'Z') ||
                   (b >= (byte)'a' && b <= (byte)'z') ||
                   b == (byte)'-' || b == (byte)'_';
        }

        private static bool TryPatchCybomanWatermarkInPlace(byte[] peBytes, List<PeFullSection> sections, string targetArch, out string appliedWatermark)
        {
            appliedWatermark = "";
            string origText = null;
            string replText = null;
            if (string.Equals(targetArch, "rx6000", StringComparison.OrdinalIgnoreCase))
            {
                origText = "FSR4-i8-2\0";
                replText = "FSR4-C8-2\0";
            }
            else if (string.Equals(targetArch, "rx7000", StringComparison.OrdinalIgnoreCase))
            {
                origText = "FSR4-i8\0";
                replText = "FSR4-C8\0";
            }
            else if (string.Equals(targetArch, "rx9000", StringComparison.OrdinalIgnoreCase))
            {
                origText = "FSR4\0";
                replText = "FS4C\0";
            }
            if (origText == null || origText.Length != replText.Length) return false;

            byte[] origPat = Encoding.ASCII.GetBytes(origText);
            byte[] replBytes = Encoding.ASCII.GetBytes(replText);
            var hits = new List<int>();
            for (int si = 0; si < sections.Count; si++)
            {
                var s = sections[si];
                if (s.Name != ".rdata" || s.RawSize < origPat.Length) continue;
                int start = (int)s.RawOffset;
                int end = Math.Min(peBytes.Length, start + (int)s.RawSize) - origPat.Length;
                for (int i = start; i <= end; i++)
                {
                    if (peBytes[i] != origPat[0]) continue;
                    if (i > start && IsAsciiIdentByte(peBytes[i - 1])) continue;
                    bool ok = true;
                    for (int k = 1; k < origPat.Length; k++)
                    {
                        if (peBytes[i + k] != origPat[k]) { ok = false; break; }
                    }
                    if (ok) hits.Add(i);
                }
            }
            if (hits.Count != 1) return false;
            Buffer.BlockCopy(replBytes, 0, peBytes, hits[0], replBytes.Length);
            appliedWatermark = replText.TrimEnd('\0');
            return true;
        }

        public static string DetectCybomanTargetArch(AmdGpuInfo gpu, out string archLabel, out string skipReason)
        {
            archLabel = "";
            skipReason = "";
            if (gpu == null)
            {
                skipReason = "未检测到 AMD 显卡";
                return "";
            }

            string dev = (gpu.HardwareDevId ?? "").Trim().ToUpperInvariant();
            string name = (gpu.DisplayName ?? "").Trim();

            // Hardware PCI DEV_ID first (immune to registry GPU name spoofing)
            if (dev.StartsWith("DEV_75", StringComparison.OrdinalIgnoreCase))
            {
                archLabel = "RX 9000 (RDNA 4 / FP8)";
                skipReason = "";
                return "rx9000";
            }
            if (Rx7000DevIds.Contains(dev))
            {
                archLabel = "RX 7000 (RDNA 3 / SM 6.6)";
                return "rx7000";
            }
            if (Rx6000DevIds.Contains(dev))
            {
                archLabel = "RX 6000 (RDNA 2 / SM 6.4)";
                return "rx6000";
            }

            if (gpu.IsLikelyIntegrated)
            {
                archLabel = "AMD 核显";
                skipReason = "当前为核显，暂不支持 Cyboman Exact 独显加速包（已安全跳过）";
                return "";
            }

            // Fallback by original hardware name / display name when DEV_ID is unfamiliar
            string origName = ResolveEffectiveGpuNameForArch(gpu);
            string[] candidateNames = string.Equals(origName, name, StringComparison.Ordinal)
                ? new[] { name }
                : new[] { origName, name };
            foreach (string cname in candidateNames)
            {
                if (string.IsNullOrWhiteSpace(cname)) continue;
                if (Regex.IsMatch(cname, @"RX\s*9\d{3}", RegexOptions.IgnoreCase))
                {
                    archLabel = "RX 9000 (RDNA 4 / FP8)";
                    skipReason = "";
                    return "rx9000";
                }
                if (Regex.IsMatch(cname, @"RX\s*7\d{3}", RegexOptions.IgnoreCase))
                {
                    archLabel = "RX 7000 (RDNA 3 / SM 6.6)";
                    return "rx7000";
                }
                if (Regex.IsMatch(cname, @"RX\s*6\d{3}", RegexOptions.IgnoreCase))
                {
                    archLabel = "RX 6000 (RDNA 2 / SM 6.4)";
                    return "rx6000";
                }
            }

            archLabel = "未识别独显";
            skipReason = "当前显卡架构暂不支持 Cyboman Exact 加速包（仅支持 RX 6000 / RX 7000 / RX 9000 独显）";
            return "";
        }

        private static bool TryParsePe64(byte[] d, out int pe, out ushort nsec, out int opt, out ulong imageBase,
            out uint sectAlign, out uint fileAlign, out uint sizeOfHeaders, out int dirs, out int secTable,
            out List<PeFullSection> sections)
        {
            pe = 0; nsec = 0; opt = 0; imageBase = 0; sectAlign = 0; fileAlign = 0; sizeOfHeaders = 0; dirs = 0; secTable = 0;
            sections = new List<PeFullSection>();
            if (d == null || d.Length < 0x200 || d[0] != (byte)'M' || d[1] != (byte)'Z') return false;
            pe = BitConverter.ToInt32(d, 0x3C);
            if (pe <= 0 || pe + 0x100 > d.Length) return false;
            if (d[pe] != (byte)'P' || d[pe + 1] != (byte)'E' || d[pe + 2] != 0 || d[pe + 3] != 0) return false;
            nsec = BitConverter.ToUInt16(d, pe + 6);
            ushort osz = BitConverter.ToUInt16(d, pe + 20);
            opt = pe + 24;
            if (BitConverter.ToUInt16(d, opt) != 0x20B) return false;
            imageBase = BitConverter.ToUInt64(d, opt + 24);
            sectAlign = BitConverter.ToUInt32(d, opt + 32);
            fileAlign = BitConverter.ToUInt32(d, opt + 36);
            sizeOfHeaders = BitConverter.ToUInt32(d, opt + 60);
            dirs = opt + 112;
            secTable = opt + osz;
            if (secTable + 40 * nsec > d.Length) return false;
            for (int k = 0; k < nsec; k++)
            {
                int o = secTable + 40 * k;
                string name = Encoding.ASCII.GetString(d, o, 8).TrimEnd('\0');
                sections.Add(new PeFullSection
                {
                    Name = name,
                    VirtualSize = BitConverter.ToUInt32(d, o + 8),
                    VirtualAddress = BitConverter.ToUInt32(d, o + 12),
                    RawSize = BitConverter.ToUInt32(d, o + 16),
                    RawOffset = BitConverter.ToUInt32(d, o + 20)
                });
            }
            return true;
        }

        private static int VaToFileOffset(ulong vaAddr, ulong imageBase, List<PeFullSection> sections)
        {
            if (vaAddr < imageBase) return -1;
            ulong rva64 = vaAddr - imageBase;
            if (rva64 > int.MaxValue) return -1;
            uint rva = (uint)rva64;
            for (int i = 0; i < sections.Count; i++)
            {
                var s = sections[i];
                if (rva >= s.VirtualAddress && rva < s.VirtualAddress + s.RawSize)
                    return (int)(s.RawOffset + (rva - s.VirtualAddress));
            }
            return -1;
        }

        private static string BytesToLowerHex(byte[] buf, int offset, int count)
        {
            var sb = new StringBuilder(count * 2);
            for (int i = 0; i < count; i++)
                sb.AppendFormat("{0:x2}", buf[offset + i]);
            return sb.ToString();
        }

        private static Dictionary<string, List<DxbcDataRef>> ScanDxbcDataTable(byte[] d, ulong imageBase, List<PeFullSection> sections, out PeFullSection dataSec)
        {
            var map = new Dictionary<string, List<DxbcDataRef>>(StringComparer.OrdinalIgnoreCase);
            dataSec = new PeFullSection();
            bool foundData = false;
            for (int i = 0; i < sections.Count; i++)
            {
                if (sections[i].Name == ".data") { dataSec = sections[i]; foundData = true; break; }
            }
            if (!foundData) return map;

            int dlo = (int)dataSec.RawOffset;
            int dhi = Math.Min(d.Length, dlo + (int)dataSec.RawSize);
            for (int off = dlo; off <= dhi - 16; off += 8)
            {
                ulong sz64 = BitConverter.ToUInt64(d, off);
                if (sz64 < 256 || sz64 > 2000000) continue;
                ulong ptr = BitConverter.ToUInt64(d, off + 8);
                if (ptr < imageBase || ptr >= imageBase + 0x20000000UL) continue;
                int foff = VaToFileOffset(ptr, imageBase, sections);
                int sz = (int)sz64;
                if (foff < 0 || foff + sz > d.Length) continue;
                if (d[foff] != (byte)'D' || d[foff + 1] != (byte)'X' || d[foff + 2] != (byte)'B' || d[foff + 3] != (byte)'C') continue;
                if (BitConverter.ToUInt32(d, foff + 24) != (uint)sz) continue;
                string hash = BytesToLowerHex(d, foff + 4, 16);
                List<DxbcDataRef> list;
                if (!map.TryGetValue(hash, out list))
                {
                    list = new List<DxbcDataRef>();
                    map[hash] = list;
                }
                list.Add(new DxbcDataRef { DataOffset = off, BlobOffset = foff, Size = sz });
            }
            return map;
        }

        private static HashSet<uint> CollectDir64RelocRvas(byte[] d, int dirs, List<PeFullSection> sections)
        {
            var rvas = new HashSet<uint>();
            uint relocRva = BitConverter.ToUInt32(d, dirs + 8 * 5);
            uint relocSz = BitConverter.ToUInt32(d, dirs + 8 * 5 + 4);
            if (relocRva == 0 || relocSz == 0) return rvas;
            int off = -1;
            for (int i = 0; i < sections.Count; i++)
            {
                var s = sections[i];
                if (relocRva >= s.VirtualAddress && relocRva < s.VirtualAddress + s.RawSize)
                {
                    off = (int)(s.RawOffset + (relocRva - s.VirtualAddress));
                    break;
                }
            }
            if (off < 0) return rvas;
            int end = Math.Min(d.Length, off + (int)relocSz);
            while (off + 8 <= end)
            {
                uint pageRva = BitConverter.ToUInt32(d, off);
                uint blkSz = BitConverter.ToUInt32(d, off + 4);
                if (blkSz < 8 || off + (int)blkSz > end) break;
                int n = (int)((blkSz - 8) / 2);
                for (int i = 0; i < n; i++)
                {
                    ushort entry = BitConverter.ToUInt16(d, off + 8 + 2 * i);
                    if ((entry >> 12) == 10) // IMAGE_REL_BASED_DIR64
                        rvas.Add(pageRva + (uint)(entry & 0xFFF));
                }
                off += (int)blkSz;
            }
            return rvas;
        }

        private static CybomanManifest TryLoadCybomanManifest(string pakPath)
        {
            if (string.IsNullOrWhiteSpace(pakPath) || !File.Exists(pakPath)) return null;
            try
            {
                using (var zf = ZipFile.OpenRead(pakPath))
                {
                    var entry = zf.GetEntry("manifest.json");
                    if (entry == null) return null;
                    using (var sr = new StreamReader(entry.Open(), Encoding.UTF8))
                    {
                        return Json.Deserialize<CybomanManifest>(sr.ReadToEnd());
                    }
                }
            }
            catch
            {
                return null;
            }
        }

        private static CybomanExactSite ScanCybomanExact(byte[] data, string targetArch, string skipReason)
        {
            string pakPath = CybomanExactPakPath;
            var site = new CybomanExactSite
            {
                PakPath = pakPath,
                PakPresent = File.Exists(pakPath),
                TargetArch = targetArch ?? "",
                TargetArchLabel = targetArch == "rx6000" ? "RX 6000 (RDNA 2 / SM 6.4)" : (targetArch == "rx7000" ? "RX 7000 (RDNA 3 / SM 6.6)" : (targetArch == "rx9000" ? "RX 9000 (RDNA 4 / FP8)" : "")),
                Available = false,
                AlreadyPatched = false,
                StatusSummary = "未检测到 cyboman_exact.pak 差量包"
            };

            if (!site.PakPresent)
                return site;

            var manifest = TryLoadCybomanManifest(pakPath);
            if (manifest == null || manifest.targets == null || manifest.targets.Count == 0)
            {
                site.StatusSummary = "cyboman_exact.pak 清单解析失败";
                return site;
            }

            int pe, opt, dirs, secTable;
            ushort nsec;
            ulong imageBase;
            uint sectAlign, fileAlign, sizeOfHeaders;
            List<PeFullSection> sections;
            if (!TryParsePe64(data, out pe, out nsec, out opt, out imageBase, out sectAlign, out fileAlign, out sizeOfHeaders, out dirs, out secTable, out sections))
            {
                site.StatusSummary = "PE64 结构解析失败";
                return site;
            }

            PeFullSection dataSec;
            var dxbcMap = ScanDxbcDataTable(data, imageBase, sections, out dataSec);
            bool hasFsr4Sec = false;
            for (int i = 0; i < sections.Count; i++)
                if (sections[i].Name == ".fsr4") { hasFsr4Sec = true; break; }

            // If targetArch is omitted or unsupported, still detect whether ANY target pack is already patched
            if (string.IsNullOrEmpty(targetArch) || !manifest.targets.ContainsKey(targetArch))
            {
                if (hasFsr4Sec)
                {
                    foreach (var kv in manifest.targets)
                    {
                        var t = kv.Value;
                        if (t == null || t.entries == null || t.entries.Count == 0) continue;
                        int mp = 0, refs = 0;
                        foreach (var e in t.entries)
                        {
                            List<DxbcDataRef> rlist;
                            if (dxbcMap.TryGetValue(e.new_hash, out rlist) && rlist.Count > 0 && rlist[0].Size == e.new_size)
                            {
                                mp++;
                                refs += rlist.Count;
                            }
                        }
                        if (mp == t.entries.Count)
                        {
                            site.TargetArch = kv.Key;
                            site.TargetArchLabel = t.arch_name ?? kv.Key;
                            site.Available = true;
                            site.AlreadyPatched = true;
                            site.TotalShaders = t.entries.Count;
                            site.MatchedPatchedShaders = mp;
                            site.DataRefCount = refs;
                            site.StatusSummary = string.Format("已生效（{0} · {1} 个着色器 / {2} 处引用）", kv.Key.ToUpperInvariant(), mp, refs);
                            return site;
                        }
                    }
                }
                site.StatusSummary = !string.IsNullOrEmpty(skipReason)
                    ? skipReason
                    : "当前显卡架构暂不支持 Cyboman Exact 加速包（仅支持 RX 6000 / RX 7000 / RX 9000 独显）";
                return site;
            }

            var target = manifest.targets[targetArch];
            if (target == null || target.entries == null || target.entries.Count == 0)
            {
                site.StatusSummary = "差量包缺少目标架构条目：" + targetArch;
                return site;
            }

            int origMatched = 0, patchedMatched = 0, refCount = 0;
            foreach (var e in target.entries)
            {
                List<DxbcDataRef> rOrig, rNew;
                bool hasO = dxbcMap.TryGetValue(e.orig_hash, out rOrig) && rOrig.Count > 0 && rOrig[0].Size == e.orig_size;
                bool hasN = dxbcMap.TryGetValue(e.new_hash, out rNew) && rNew.Count > 0 && rNew[0].Size == e.new_size;
                if (hasN) { patchedMatched++; refCount += rNew.Count; }
                else if (hasO) { origMatched++; refCount += rOrig.Count; }
            }

            site.TotalShaders = target.entries.Count;
            site.MatchedOriginalShaders = origMatched;
            site.MatchedPatchedShaders = patchedMatched;
            site.DataRefCount = refCount;
            if (!string.IsNullOrEmpty(target.arch_name)) site.TargetArchLabel = target.arch_name;

            if (patchedMatched == target.entries.Count && origMatched == 0 && hasFsr4Sec)
            {
                site.Available = true;
                site.AlreadyPatched = true;
                site.StatusSummary = string.Format("已生效（{0} · {1} 个着色器 / {2} 处引用）", targetArch.ToUpperInvariant(), patchedMatched, refCount);
            }
            else if (origMatched == target.entries.Count && patchedMatched == 0 && !hasFsr4Sec)
            {
                site.Available = true;
                site.AlreadyPatched = false;
                site.StatusSummary = string.Format("就绪（{0} · {1} 个着色器 / {2} 处引用 · 驱动 {3}）", targetArch.ToUpperInvariant(), origMatched, refCount, manifest.target_driver_file_version ?? "");
            }
            else if (patchedMatched > 0 || hasFsr4Sec)
            {
                site.Available = false;
                site.PartialOrMismatch = true;
                site.StatusSummary = string.Format("检测到不完整或错配的 Cyboman Exact 状态（已注入 {0}/{1}），请先恢复原版驱动", patchedMatched, target.entries.Count);
            }
            else
            {
                site.Available = false;
                site.StatusSummary = string.Format("当前驱动版本与 cyboman_exact.pak 不匹配（匹配 {0}/{1}，需驱动 {2}）", origMatched, target.entries.Count, manifest.target_driver_file_version ?? "2.4.0.4541");
            }
            return site;
        }

        private static byte[] ApplyCybomanExactBuffer(byte[] origData, string pakPath, string targetArch,
            out int inPlaceCount, out int movedCount, out int totalRefs, out string error)
        {
            inPlaceCount = 0; movedCount = 0; totalRefs = 0; error = "";
            if (string.IsNullOrWhiteSpace(pakPath) || !File.Exists(pakPath))
            {
                error = "未找到 cyboman_exact.pak 差量包。";
                return null;
            }

            int pe, opt, dirs, secTable;
            ushort nsec;
            ulong imageBase;
            uint sectAlign, fileAlign, sizeOfHeaders;
            List<PeFullSection> sections;
            if (!TryParsePe64(origData, out pe, out nsec, out opt, out imageBase, out sectAlign, out fileAlign, out sizeOfHeaders, out dirs, out secTable, out sections))
            {
                error = "PE64 头解析失败。";
                return null;
            }
            for (int i = 0; i < sections.Count; i++)
            {
                if (sections[i].Name == ".fsr4")
                {
                    error = "目标 DLL 已包含 .fsr4 节区，请先恢复原版驱动。";
                    return null;
                }
            }

            var relocRvas = CollectDir64RelocRvas(origData, dirs, sections);
            PeFullSection dataSec;
            var dxbcMap = ScanDxbcDataTable(origData, imageBase, sections, out dataSec);
            if (dataSec.RawSize == 0)
            {
                error = "未找到 .data 节区。";
                return null;
            }

            var replBlobs = new Dictionary<string, Tuple<CybomanShaderEntry, byte[]>>(StringComparer.OrdinalIgnoreCase);
            CybomanTargetManifest target;
            using (var zf = ZipFile.OpenRead(pakPath))
            {
                var me = zf.GetEntry("manifest.json");
                if (me == null) { error = "cyboman_exact.pak 缺少 manifest.json。"; return null; }
                CybomanManifest manifest;
                using (var sr = new StreamReader(me.Open(), Encoding.UTF8))
                    manifest = Json.Deserialize<CybomanManifest>(sr.ReadToEnd());
                if (manifest == null || manifest.targets == null || !manifest.targets.TryGetValue(targetArch, out target) || target == null || target.entries == null)
                {
                    error = "cyboman_exact.pak 不含架构分区：" + targetArch;
                    return null;
                }
                using (var sha = SHA256.Create())
                {
                    foreach (var e in target.entries)
                    {
                        var ze = zf.GetEntry(e.entry_path);
                        if (ze == null) { error = "差量包缺少着色器条目：" + e.entry_path; return null; }
                        byte[] blob;
                        using (var zs = ze.Open())
                        using (var ms = new MemoryStream())
                        {
                            zs.CopyTo(ms);
                            blob = ms.ToArray();
                        }
                        if (blob.Length != e.new_size || blob.Length < 32 ||
                            blob[0] != (byte)'D' || blob[1] != (byte)'X' || blob[2] != (byte)'B' || blob[3] != (byte)'C' ||
                            BitConverter.ToUInt32(blob, 24) != (uint)blob.Length)
                        {
                            error = "着色器容器格式校验失败：" + e.entry_path;
                            return null;
                        }
                        string actualHash = BytesToLowerHex(blob, 4, 16);
                        if (!string.Equals(actualHash, e.new_hash, StringComparison.OrdinalIgnoreCase))
                        {
                            error = "着色器 DXBC 哈希校验失败：" + e.entry_path;
                            return null;
                        }
                        byte[] digest = sha.ComputeHash(blob);
                        var sb = new StringBuilder(64);
                        for (int k = 0; k < digest.Length; k++) sb.AppendFormat("{0:X2}", digest[k]);
                        if (!string.Equals(sb.ToString(), e.new_sha256, StringComparison.OrdinalIgnoreCase))
                        {
                            error = "着色器 SHA256 校验失败：" + e.entry_path;
                            return null;
                        }
                        replBlobs[e.orig_hash] = Tuple.Create(e, blob);
                    }
                }
            }

            // Verify all orig_hash entries exist in .data and all pointer RVAs are covered by .reloc
            var refsToPatch = new List<Tuple<string, List<DxbcDataRef>, byte[]>>();
            foreach (var kv in replBlobs)
            {
                List<DxbcDataRef> rlist;
                if (!dxbcMap.TryGetValue(kv.Key, out rlist) || rlist.Count == 0)
                {
                    error = "驱动中未找到预期着色器哈希：" + kv.Key;
                    return null;
                }
                int expectedOrigSize = kv.Value.Item1.orig_size;
                for (int i = 0; i < rlist.Count; i++)
                {
                    if (rlist[i].Size != expectedOrigSize)
                    {
                        error = "驱动着色器长度与清单不一致：" + kv.Key;
                        return null;
                    }
                    uint ptrRva = dataSec.VirtualAddress + (uint)(rlist[i].DataOffset + 8 - (int)dataSec.RawOffset);
                    if (!relocRvas.Contains(ptrRva))
                    {
                        error = string.Format("重定位表未覆盖 .data 指针 RVA 0x{0:X} ({1})", ptrRva, kv.Key);
                        return null;
                    }
                }
                refsToPatch.Add(Tuple.Create(kv.Key, rlist, kv.Value.Item2));
                totalRefs += rlist.Count;
            }

            // Copy base buffer and strip trailing SecurityDir
            int baseLen = origData.Length;
            uint secDirOff = BitConverter.ToUInt32(origData, dirs + 8 * 4);
            uint secDirSize = BitConverter.ToUInt32(origData, dirs + 8 * 4 + 4);
            if (secDirOff != 0)
            {
                if ((long)secDirOff + secDirSize == origData.Length)
                    baseLen = (int)secDirOff;
            }
            byte[] work = new byte[baseLen];
            Buffer.BlockCopy(origData, 0, work, 0, baseLen);
            // Clear SecurityDir (RVA=0, Size=0)
            Array.Clear(work, dirs + 8 * 4, 8);

            var appended = new MemoryStream();
            var moved = new List<Tuple<List<DxbcDataRef>, int, int>>(); // (rlist, offInFsr4, newSize)

            foreach (var item in refsToPatch)
            {
                var rlist = item.Item2;
                byte[] newBlob = item.Item3;
                int origSz = rlist[0].Size;
                if (newBlob.Length <= origSz)
                {
                    var writtenBlobs = new HashSet<int>();
                    for (int i = 0; i < rlist.Count; i++)
                    {
                        int bo = rlist[i].BlobOffset;
                        if (writtenBlobs.Add(bo))
                        {
                            Buffer.BlockCopy(newBlob, 0, work, bo, newBlob.Length);
                            if (origSz > newBlob.Length)
                                Array.Clear(work, bo + newBlob.Length, origSz - newBlob.Length);
                        }
                        Buffer.BlockCopy(BitConverter.GetBytes((ulong)newBlob.Length), 0, work, rlist[i].DataOffset, 8);
                    }
                    inPlaceCount++;
                }
                else
                {
                    while ((appended.Length % 16) != 0) appended.WriteByte(0);
                    int offInFsr4 = (int)appended.Length;
                    appended.Write(newBlob, 0, newBlob.Length);
                    moved.Add(Tuple.Create(rlist, offInFsr4, newBlob.Length));
                    movedCount++;
                }
            }

            byte[] appBytes = appended.ToArray();
            if (appBytes.Length == 0)
            {
                string wmOnly;
                TryPatchCybomanWatermarkInPlace(work, sections, targetArch, out wmOnly);
                return work;
            }

            if (secTable + 40 * (nsec + 1) > sizeOfHeaders)
            {
                error = "PE 节区头表无足够空间追加 .fsr4 节区。";
                return null;
            }

            uint maxVaEnd = 0, maxRawEnd = 0;
            for (int i = 0; i < sections.Count; i++)
            {
                uint ve = sections[i].VirtualAddress + sections[i].VirtualSize;
                if (ve > maxVaEnd) maxVaEnd = ve;
                uint re = sections[i].RawOffset + sections[i].RawSize;
                if (re > maxRawEnd) maxRawEnd = re;
            }
            uint newVa = ((maxVaEnd + sectAlign - 1) / sectAlign) * sectAlign;
            uint rawBase = Math.Max(maxRawEnd, (uint)work.Length);
            uint newRawOff = ((rawBase + fileAlign - 1) / fileAlign) * fileAlign;
            uint newRawSize = (((uint)appBytes.Length + fileAlign - 1) / fileAlign) * fileAlign;
            uint newSizeOfImage = ((newVa + (uint)appBytes.Length + sectAlign - 1) / sectAlign) * sectAlign;

            byte[] finalBuf = new byte[newRawOff + newRawSize];
            Buffer.BlockCopy(work, 0, finalBuf, 0, work.Length);
            Buffer.BlockCopy(appBytes, 0, finalBuf, (int)newRawOff, appBytes.Length);

            // Write .fsr4 section header
            int shOff = secTable + 40 * nsec;
            Array.Clear(finalBuf, shOff, 40);
            byte[] secName = Encoding.ASCII.GetBytes(".fsr4");
            Buffer.BlockCopy(secName, 0, finalBuf, shOff, secName.Length);
            Buffer.BlockCopy(BitConverter.GetBytes((uint)appBytes.Length), 0, finalBuf, shOff + 8, 4);
            Buffer.BlockCopy(BitConverter.GetBytes(newVa), 0, finalBuf, shOff + 12, 4);
            Buffer.BlockCopy(BitConverter.GetBytes(newRawSize), 0, finalBuf, shOff + 16, 4);
            Buffer.BlockCopy(BitConverter.GetBytes(newRawOff), 0, finalBuf, shOff + 20, 4);
            Buffer.BlockCopy(BitConverter.GetBytes(0x40000040u), 0, finalBuf, shOff + 36, 4); // CNT_INITIALIZED_DATA | MEM_READ

            // Update NumberOfSections, SizeOfImage, SizeOfInitializedData
            Buffer.BlockCopy(BitConverter.GetBytes((ushort)(nsec + 1)), 0, finalBuf, pe + 6, 2);
            Buffer.BlockCopy(BitConverter.GetBytes(newSizeOfImage), 0, finalBuf, opt + 56, 4);
            uint oldInitData = BitConverter.ToUInt32(finalBuf, opt + 8);
            Buffer.BlockCopy(BitConverter.GetBytes(oldInitData + newRawSize), 0, finalBuf, opt + 8, 4);

            // Update all moved .data [size, ptr] entries
            foreach (var m in moved)
            {
                ulong newPtr = imageBase + newVa + (ulong)m.Item2;
                byte[] szBytes = BitConverter.GetBytes((ulong)m.Item3);
                byte[] ptrBytes = BitConverter.GetBytes(newPtr);
                foreach (var r in m.Item1)
                {
                    Buffer.BlockCopy(szBytes, 0, finalBuf, r.DataOffset, 8);
                    Buffer.BlockCopy(ptrBytes, 0, finalBuf, r.DataOffset + 8, 8);
                }
            }
            string wm;
            TryPatchCybomanWatermarkInPlace(finalBuf, sections, targetArch, out wm);
            return finalBuf;
        }

        // ==================== PE64 Integrity Check & Header Fingerprint ====================
        private struct PeHeaderFingerprint
        {
            public uint TimeDateStamp;
            public uint SizeOfCode;
            public uint AddressOfEntryPoint;
            public uint SizeOfImage;
        }

        private static bool IsMissingVersionString(string v)
        {
            if (string.IsNullOrWhiteSpace(v)) return true;
            string t = v.Trim();
            return string.Equals(t, "未知", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(t, "unknown", StringComparison.OrdinalIgnoreCase);
        }

        public static bool ValidatePe64Integrity(byte[] data, out string reason)
        {
            reason = "";
            if (data == null || data.Length < 0x400)
            {
                reason = string.Format("PE 文件过小或被截断（当前 {0} 字节）", data == null ? 0 : data.Length);
                return false;
            }
            if (data[0] != 'M' || data[1] != 'Z')
            {
                reason = "缺少有效的 MZ 文件头";
                return false;
            }

            int peOff = BitConverter.ToInt32(data, 0x3C);
            if (peOff <= 0 || peOff + 24 + 160 > data.Length)
            {
                reason = "PE 头偏移越界或文件被截断";
                return false;
            }
            if (data[peOff] != 'P' || data[peOff + 1] != 'E' || data[peOff + 2] != 0 || data[peOff + 3] != 0)
            {
                reason = "缺少有效的 PE 签名";
                return false;
            }

            ushort numSections = BitConverter.ToUInt16(data, peOff + 6);
            ushort optHeaderSize = BitConverter.ToUInt16(data, peOff + 20);
            int optOff = peOff + 24;
            if (numSections == 0 || numSections > 96)
            {
                reason = string.Format("PE 节区数量异常（{0}）", numSections);
                return false;
            }
            if (optHeaderSize < 160 || optOff + optHeaderSize > data.Length)
            {
                reason = "PE 可选头长度异常或文件被截断";
                return false;
            }

            ushort magic = BitConverter.ToUInt16(data, optOff);
            if (magic != 0x20B)
            {
                reason = string.Format("非 PE32+ (x64) 格式（magic=0x{0:X4}）", magic);
                return false;
            }

            uint sizeOfHeaders = BitConverter.ToUInt32(data, optOff + 60);
            uint numRvaAndSizes = BitConverter.ToUInt32(data, optOff + 108);
            int secTableOff = optOff + optHeaderSize;
            long secTableEnd = (long)secTableOff + 40L * numSections;
            if (secTableEnd > data.Length || (sizeOfHeaders > 0 && secTableEnd > sizeOfHeaders))
            {
                reason = "PE 节区表越界或文件头部损坏";
                return false;
            }

            long fileLen = data.Length;
            var allSections = new List<PeSectionRange>(numSections);
            for (int i = 0; i < numSections; i++)
            {
                int off = secTableOff + i * 40;
                uint virtSize = BitConverter.ToUInt32(data, off + 8);
                uint virtAddr = BitConverter.ToUInt32(data, off + 12);
                uint rawSize = BitConverter.ToUInt32(data, off + 16);
                uint rawPtr = BitConverter.ToUInt32(data, off + 20);
                uint chars = BitConverter.ToUInt32(data, off + 36);
                string name = Encoding.ASCII.GetString(data, off, 8).TrimEnd('\0');

                if (rawSize > 0)
                {
                    long rawEnd = (long)rawPtr + (long)rawSize;
                    if (rawPtr == 0 || rawEnd > fileLen)
                    {
                        reason = string.Format("驱动文件被截断：节区 {0} 预期结束于 0x{1:X}，实际文件仅 0x{2:X} 字节（{3:0.0} MB）",
                            name, rawEnd, fileLen, fileLen / (1024.0 * 1024.0));
                        return false;
                    }
                }

                allSections.Add(new PeSectionRange
                {
                    Name = name,
                    HeaderOffset = off,
                    VirtualAddress = virtAddr,
                    VirtualSize = virtSize,
                    RawOffset = (int)rawPtr,
                    RawSize = (int)rawSize,
                    Characteristics = chars
                });
            }

            int dirsOff = optOff + 112;
            // DataDirectory[4]: Security directory (file offset, NOT RVA)
            if (numRvaAndSizes > 4 && dirsOff + 8 * 5 <= optOff + optHeaderSize)
            {
                uint secOff = BitConverter.ToUInt32(data, dirsOff + 8 * 4);
                uint secSz = BitConverter.ToUInt32(data, dirsOff + 8 * 4 + 4);
                if (secOff != 0)
                {
                    long secEnd = (long)secOff + (long)secSz;
                    if (secEnd > fileLen)
                    {
                        reason = string.Format("驱动文件尾部签名表被截断（预期结束于 0x{0:X}，实际 0x{1:X} 字节）", secEnd, fileLen);
                        return false;
                    }
                }
            }

            // DataDirectory[0]: Export directory must be present and non-zero if declared
            if (numRvaAndSizes > 0 && dirsOff + 8 <= optOff + optHeaderSize)
            {
                uint expRva = BitConverter.ToUInt32(data, dirsOff);
                uint expSz = BitConverter.ToUInt32(data, dirsOff + 4);
                if (expRva != 0 && expSz >= 40)
                {
                    int expRaw = PeRvaToRaw(allSections, expRva);
                    if (expRaw < 0 || (long)expRaw + 40L > fileLen)
                    {
                        reason = "驱动导出表 (Export Directory) 缺失或越界，文件已损坏";
                        return false;
                    }
                    uint numberOfFunctions = BitConverter.ToUInt32(data, expRaw + 20);
                    uint addrOfFunctions = BitConverter.ToUInt32(data, expRaw + 28);
                    if (numberOfFunctions == 0 || addrOfFunctions == 0)
                    {
                        reason = "驱动导出表内容为空（疑似尾部零填充损坏）";
                        return false;
                    }
                }
            }

            // DataDirectory[2]: Resource directory must be present and non-zero if declared (catches missing FileVersion / zeroed tail)
            if (numRvaAndSizes > 2 && dirsOff + 8 * 3 <= optOff + optHeaderSize)
            {
                uint rsrcRva = BitConverter.ToUInt32(data, dirsOff + 8 * 2);
                uint rsrcSz = BitConverter.ToUInt32(data, dirsOff + 8 * 2 + 4);
                if (rsrcRva != 0 && rsrcSz >= 16)
                {
                    int rsrcRaw = PeRvaToRaw(allSections, rsrcRva);
                    if (rsrcRaw < 0 || (long)rsrcRaw + (long)rsrcSz > fileLen)
                    {
                        reason = "驱动资源节 (.rsrc) 缺失或越界，文件已损坏";
                        return false;
                    }
                    ushort numNamed = BitConverter.ToUInt16(data, rsrcRaw + 12);
                    ushort numId = BitConverter.ToUInt16(data, rsrcRaw + 14);
                    if ((numNamed + numId) == 0)
                    {
                        reason = "驱动资源表 (.rsrc) 内容为空（疑似尾部零填充损坏）";
                        return false;
                    }
                }
            }

            // DataDirectory[5]: Base relocation directory must be valid and non-zero if declared
            if (numRvaAndSizes > 5 && dirsOff + 8 * 6 <= optOff + optHeaderSize)
            {
                uint relocRva = BitConverter.ToUInt32(data, dirsOff + 8 * 5);
                uint relocSz = BitConverter.ToUInt32(data, dirsOff + 8 * 5 + 4);
                if (relocRva != 0 && relocSz >= 8)
                {
                    int relocRaw = PeRvaToRaw(allSections, relocRva);
                    if (relocRaw < 0 || (long)relocRaw + (long)relocSz > fileLen)
                    {
                        reason = "驱动重定位表 (.reloc) 缺失或越界，文件已损坏";
                        return false;
                    }
                    uint blkSz = BitConverter.ToUInt32(data, relocRaw + 4);
                    if (blkSz < 8 || blkSz > relocSz)
                    {
                        reason = "驱动重定位表 (.reloc) 首块损坏（疑似尾部零填充损坏）";
                        return false;
                    }
                }
            }

            return true;
        }

        public static bool ValidatePe64FileIntegrity(string filePath, out string reason)
        {
            reason = "";
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            {
                reason = "文件不存在";
                return false;
            }
            try
            {
                byte[] data = File.ReadAllBytes(filePath);
                return ValidatePe64Integrity(data, out reason);
            }
            catch (Exception ex)
            {
                reason = "读取文件失败：" + ex.Message;
                return false;
            }
        }

        private static bool TryReadPeHeaderFingerprint(string filePath, out PeHeaderFingerprint fp)
        {
            fp = new PeHeaderFingerprint();
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
                return false;
            try
            {
                byte[] hdr = new byte[4096];
                int read = 0;
                using (var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    read = fs.Read(hdr, 0, hdr.Length);
                }
                if (read < 0x100 || hdr[0] != 'M' || hdr[1] != 'Z') return false;
                int peOff = BitConverter.ToInt32(hdr, 0x3C);
                if (peOff <= 0 || peOff + 24 + 64 > read) return false;
                if (hdr[peOff] != 'P' || hdr[peOff + 1] != 'E' || hdr[peOff + 2] != 0 || hdr[peOff + 3] != 0)
                    return false;
                int optOff = peOff + 24;
                if (BitConverter.ToUInt16(hdr, optOff) != 0x20B) return false;
                fp.TimeDateStamp = BitConverter.ToUInt32(hdr, peOff + 8);
                fp.SizeOfCode = BitConverter.ToUInt32(hdr, optOff + 4);
                fp.AddressOfEntryPoint = BitConverter.ToUInt32(hdr, optOff + 16);
                fp.SizeOfImage = BitConverter.ToUInt32(hdr, optOff + 56);
                return fp.TimeDateStamp != 0 && fp.SizeOfCode > 0;
            }
            catch
            {
                return false;
            }
        }

        // ==================== Atomic Driver File Write / Replace Helpers ====================
        private static void CleanupStaleTempFiles(string parentDir)
        {
            if (string.IsNullOrWhiteSpace(parentDir) || !Directory.Exists(parentDir)) return;
            try
            {
                string[] tmps = Directory.GetFiles(parentDir, "amdxcffx64.novafsr.*.tmp");
                for (int i = 0; i < tmps.Length; i++)
                {
                    try { File.Delete(tmps[i]); } catch { }
                }
            }
            catch { }
        }

        private static string CreateSiblingTempFile(string targetPath, out string origDirSddl, out bool dirSddlModified)
        {
            string parentDir = Path.GetDirectoryName(targetPath);
            if (string.IsNullOrWhiteSpace(parentDir))
                throw new InvalidOperationException("无法确定目标目录：" + targetPath);

            origDirSddl = "";
            dirSddlModified = false;
            string tmpPath = Path.Combine(parentDir, "amdxcffx64.novafsr." + Guid.NewGuid().ToString("N").Substring(0, 8) + ".tmp");

            try
            {
                using (var fs = new FileStream(tmpPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    fs.Flush();
                }
                return tmpPath;
            }
            catch (UnauthorizedAccessException)
            {
                origDirSddl = NativeWin32.CaptureFileSddl(parentDir);
                dirSddlModified = true;
                NativeWin32.GrantTemporaryAdminDirWrite(parentDir);
                using (var fs = new FileStream(tmpPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    fs.Flush();
                }
                return tmpPath;
            }
        }

        private static void WriteBytesAtomicallyToDriverFile(
            string targetPath,
            byte[] bytes,
            bool recomputePeCheckSum,
            string restoreFileSddl,
            Func<string, string> preReplaceTempValidator,
            out string actualSha256)
        {
            actualSha256 = "";
            string parentDir = Path.GetDirectoryName(targetPath);
            FileAttributes origAttrs = File.Exists(targetPath) ? File.GetAttributes(targetPath) : FileAttributes.Normal;
            if (string.IsNullOrWhiteSpace(restoreFileSddl) && File.Exists(targetPath))
            {
                try { restoreFileSddl = NativeWin32.CaptureFileSddl(targetPath); } catch { }
            }

            string origDirSddl = "";
            bool dirSddlModified = false;
            bool fileSddlModified = false;
            string tmpPath = "";
            try
            {
                tmpPath = CreateSiblingTempFile(targetPath, out origDirSddl, out dirSddlModified);
                using (var fs = new FileStream(tmpPath, FileMode.Create, FileAccess.ReadWrite, FileShare.None))
                {
                    fs.Write(bytes, 0, bytes.Length);
                    if (recomputePeCheckSum)
                    {
                        int csOff;
                        uint newCs;
                        if (NativeWin32.TryComputePeCheckSum(fs, out csOff, out newCs))
                        {
                            byte[] csBytes = BitConverter.GetBytes(newCs);
                            fs.Seek(csOff, SeekOrigin.Begin);
                            fs.Write(csBytes, 0, 4);
                        }
                    }
                    fs.Flush(true);
                }

                long expectedLen = bytes.LongLength;
                if (new FileInfo(tmpPath).Length != expectedLen)
                    throw new IOException("临时驱动文件写入长度校验失败。");

                if (preReplaceTempValidator != null)
                {
                    string vErr = preReplaceTempValidator(tmpPath);
                    if (!string.IsNullOrEmpty(vErr))
                        throw new InvalidDataException(vErr);
                }

                actualSha256 = ComputeSha256(tmpPath);

                NativeWin32.GrantTemporaryAdminFullControl(targetPath);
                fileSddlModified = true;
                if ((origAttrs & FileAttributes.ReadOnly) != 0)
                    File.SetAttributes(targetPath, origAttrs & ~FileAttributes.ReadOnly);

                NativeWin32.AtomicReplaceFile(tmpPath, targetPath);
                tmpPath = "";
            }
            finally
            {
                if (!string.IsNullOrEmpty(tmpPath))
                {
                    try { if (File.Exists(tmpPath)) File.Delete(tmpPath); } catch { }
                }
                CleanupStaleTempFiles(parentDir);

                if (fileSddlModified && File.Exists(targetPath))
                {
                    try { File.SetAttributes(targetPath, origAttrs); } catch { }
                    if (!string.IsNullOrWhiteSpace(restoreFileSddl))
                    {
                        try { NativeWin32.ApplyFileSddl(targetPath, restoreFileSddl); } catch { }
                    }
                }
                if (dirSddlModified && !string.IsNullOrWhiteSpace(origDirSddl))
                {
                    try { NativeWin32.ApplyFileSddl(parentDir, origDirSddl); } catch { }
                }
            }
        }

        private static void CopyFileAtomicallyToDriverFile(
            string targetPath,
            string sourceFilePath,
            string expectedSha256,
            string restoreFileSddl)
        {
            string parentDir = Path.GetDirectoryName(targetPath);
            FileAttributes origAttrs = File.Exists(targetPath) ? File.GetAttributes(targetPath) : FileAttributes.Normal;
            if (string.IsNullOrWhiteSpace(restoreFileSddl) && File.Exists(targetPath))
            {
                try { restoreFileSddl = NativeWin32.CaptureFileSddl(targetPath); } catch { }
            }

            long expectedLen = new FileInfo(sourceFilePath).Length;
            string origDirSddl = "";
            bool dirSddlModified = false;
            bool fileSddlModified = false;
            string tmpPath = "";
            try
            {
                tmpPath = CreateSiblingTempFile(targetPath, out origDirSddl, out dirSddlModified);
                byte[] buffer = new byte[1024 * 1024];
                using (var src = new FileStream(sourceFilePath, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (var dst = new FileStream(tmpPath, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    int bytesRead;
                    while ((bytesRead = src.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        dst.Write(buffer, 0, bytesRead);
                    }
                    dst.Flush(true);
                }

                if (new FileInfo(tmpPath).Length != expectedLen)
                    throw new IOException("临时恢复文件写入长度不完整，已中止替换。");

                string tmpSha = ComputeSha256(tmpPath);
                if (!string.IsNullOrWhiteSpace(expectedSha256) &&
                    !string.Equals(tmpSha, expectedSha256, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidDataException("临时恢复文件 SHA256 校验不一致，已中止替换。");
                }

                NativeWin32.GrantTemporaryAdminFullControl(targetPath);
                fileSddlModified = true;
                if ((origAttrs & FileAttributes.ReadOnly) != 0)
                    File.SetAttributes(targetPath, origAttrs & ~FileAttributes.ReadOnly);

                NativeWin32.AtomicReplaceFile(tmpPath, targetPath);
                tmpPath = "";
            }
            finally
            {
                if (!string.IsNullOrEmpty(tmpPath))
                {
                    try { if (File.Exists(tmpPath)) File.Delete(tmpPath); } catch { }
                }
                CleanupStaleTempFiles(parentDir);

                if (fileSddlModified && File.Exists(targetPath))
                {
                    try { File.SetAttributes(targetPath, origAttrs); } catch { }
                    if (!string.IsNullOrWhiteSpace(restoreFileSddl))
                    {
                        try { NativeWin32.ApplyFileSddl(targetPath, restoreFileSddl); } catch { }
                    }
                }
                if (dirSddlModified && !string.IsNullOrWhiteSpace(origDirSddl))
                {
                    try { NativeWin32.ApplyFileSddl(parentDir, origDirSddl); } catch { }
                }
            }
        }

        private static void WriteBackupAtomically(string srcPath, string destPath, string expectedSha256)
        {
            string dir = Path.GetDirectoryName(destPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            string tmpPath = destPath + "." + Guid.NewGuid().ToString("N").Substring(0, 6) + ".tmp";
            try
            {
                byte[] buffer = new byte[1024 * 1024];
                using (var src = new FileStream(srcPath, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (var dst = new FileStream(tmpPath, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    int bytesRead;
                    while ((bytesRead = src.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        dst.Write(buffer, 0, bytesRead);
                    }
                    dst.Flush(true);
                }
                string tmpSha = ComputeSha256(tmpPath);
                if (!string.Equals(tmpSha, expectedSha256, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("创建原版备份后 SHA256 校验失败。");
                NativeWin32.AtomicReplaceFile(tmpPath, destPath);
                tmpPath = "";
            }
            finally
            {
                if (!string.IsNullOrEmpty(tmpPath))
                {
                    try { if (File.Exists(tmpPath)) File.Delete(tmpPath); } catch { }
                }
            }
        }

        public static PatchScanResult ScanAmdxcffx(string filePath, string cybomanArch = null, string cybomanSkipReason = null)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
                return new PatchScanResult { State = PatchScanState.FileNotFound, Message = "文件不存在" };

            try
            {
                byte[] data = File.ReadAllBytes(filePath);
                string corruptReason;
                if (!ValidatePe64Integrity(data, out corruptReason))
                {
                    return new PatchScanResult
                    {
                        State = PatchScanState.Corrupted,
                        Message = corruptReason
                    };
                }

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
                        var cybomanExact = ScanCybomanExact(data, cybomanArch, cybomanSkipReason);
                        var qualityNativeAa = ScanQualityToNativeAa(data, execSections);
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
                                CybomanExact = cybomanExact,
                                QualityNativeAa = qualityNativeAa,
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

        // ==================== Boot Self-Healing Scheduled Task (SYSTEM, AtStartup; COM-first + schtasks fallback) ====================
        private static void ReleaseComSafe(object obj)
        {
            if (obj == null) return;
            try
            {
                if (Marshal.IsComObject(obj))
                    Marshal.FinalReleaseComObject(obj);
            }
            catch { }
        }

        private static Exception UnwrapInvocationException(Exception ex)
        {
            Exception cur = ex;
            while (cur is TargetInvocationException && cur.InnerException != null)
                cur = cur.InnerException;
            return cur;
        }

        private static string UnwrapComExceptionMessage(Exception ex)
        {
            Exception inner = UnwrapInvocationException(ex);
            if (inner == null) return "未知错误";
            var comEx = inner as COMException;
            if (comEx != null)
                return string.Format("{0} (0x{1:X8})", comEx.Message, comEx.ErrorCode);
            return inner.Message;
        }

        private static bool IsComFileNotFound(Exception ex)
        {
            Exception inner = UnwrapInvocationException(ex);
            if (inner is FileNotFoundException || inner is DirectoryNotFoundException)
                return true;
            var comEx = inner as COMException;
            if (comEx != null)
            {
                int hr = comEx.ErrorCode;
                if (hr == unchecked((int)0x80070002) || hr == unchecked((int)0x80070003))
                    return true;
            }
            return false;
        }

        private static bool TryQueryBootTaskViaCom(out bool exists)
        {
            exists = false;
            object svc = null;
            object folder = null;
            object task = null;
            try
            {
                Type t = Type.GetTypeFromProgID("Schedule.Service");
                if (t == null) return false;
                svc = Activator.CreateInstance(t);
                t.InvokeMember("Connect", BindingFlags.InvokeMethod, null, svc, new object[0]);
                folder = t.InvokeMember("GetFolder", BindingFlags.InvokeMethod, null, svc, new object[] { "\\" });
                string shortName = BootTaskName.TrimStart('\\');
                task = folder.GetType().InvokeMember("GetTask", BindingFlags.InvokeMethod, null, folder, new object[] { shortName });
                exists = (task != null);
                return true;
            }
            catch (Exception ex)
            {
                if (IsComFileNotFound(ex))
                {
                    exists = false;
                    return true;
                }
                AppendLog("guard.log", "COM Task Scheduler query failed: " + UnwrapComExceptionMessage(ex));
                return false;
            }
            finally
            {
                ReleaseComSafe(task);
                ReleaseComSafe(folder);
                ReleaseComSafe(svc);
            }
        }

        private static bool TryRegisterBootTaskViaCom(string xml, out string comError)
        {
            comError = "";
            object svc = null;
            object folder = null;
            object task = null;
            try
            {
                Type t = Type.GetTypeFromProgID("Schedule.Service");
                if (t == null)
                {
                    comError = "Schedule.Service 不可用";
                    return false;
                }
                svc = Activator.CreateInstance(t);
                t.InvokeMember("Connect", BindingFlags.InvokeMethod, null, svc, new object[0]);
                folder = t.InvokeMember("GetFolder", BindingFlags.InvokeMethod, null, svc, new object[] { "\\" });
                string shortName = BootTaskName.TrimStart('\\');
                // 6 = TASK_CREATE_OR_UPDATE, 5 = TASK_LOGON_SERVICE_ACCOUNT (S-1-5-18 SYSTEM)
                task = folder.GetType().InvokeMember(
                    "RegisterTask",
                    BindingFlags.InvokeMethod,
                    null,
                    folder,
                    new object[] { shortName, xml, 6, "S-1-5-18", null, 5, null });
                return task != null;
            }
            catch (Exception ex)
            {
                comError = UnwrapComExceptionMessage(ex);
                return false;
            }
            finally
            {
                ReleaseComSafe(task);
                ReleaseComSafe(folder);
                ReleaseComSafe(svc);
            }
        }

        private static bool TryDeleteBootTaskViaCom(string taskName)
        {
            object svc = null;
            object folder = null;
            try
            {
                Type t = Type.GetTypeFromProgID("Schedule.Service");
                if (t == null) return false;
                svc = Activator.CreateInstance(t);
                t.InvokeMember("Connect", BindingFlags.InvokeMethod, null, svc, new object[0]);
                folder = t.InvokeMember("GetFolder", BindingFlags.InvokeMethod, null, svc, new object[] { "\\" });
                folder.GetType().InvokeMember("DeleteTask", BindingFlags.InvokeMethod, null, folder, new object[] { taskName.TrimStart('\\'), 0 });
                return true;
            }
            catch (Exception ex)
            {
                if (IsComFileNotFound(ex))
                    return true;
                AppendLog("guard.log", "COM Task Scheduler delete failed (" + taskName + "): " + UnwrapComExceptionMessage(ex));
                return false;
            }
            finally
            {
                ReleaseComSafe(folder);
                ReleaseComSafe(svc);
            }
        }

        public static bool TryReadBootTaskXml(out string xml)
        {
            xml = "";
            object svc = null;
            object folder = null;
            object task = null;
            try
            {
                Type t = Type.GetTypeFromProgID("Schedule.Service");
                if (t != null)
                {
                    svc = Activator.CreateInstance(t);
                    t.InvokeMember("Connect", BindingFlags.InvokeMethod, null, svc, new object[0]);
                    folder = t.InvokeMember("GetFolder", BindingFlags.InvokeMethod, null, svc, new object[] { "\\" });
                    task = folder.GetType().InvokeMember("GetTask", BindingFlags.InvokeMethod, null, folder, new object[] { BootTaskName.TrimStart('\\') });
                    if (task != null)
                    {
                        object xmlObj = task.GetType().InvokeMember("Xml", BindingFlags.GetProperty, null, task, new object[0]);
                        xml = Convert.ToString(xmlObj) ?? "";
                        return !string.IsNullOrWhiteSpace(xml);
                    }
                }
            }
            catch (Exception ex)
            {
                if (IsComFileNotFound(ex))
                    return false;
            }
            finally
            {
                ReleaseComSafe(task);
                ReleaseComSafe(folder);
                ReleaseComSafe(svc);
            }

            try
            {
                int code;
                string stdout, stderr;
                RunProcess("schtasks.exe", "/Query /TN \"" + BootTaskName + "\" /XML", out code, out stdout, out stderr);
                if (code == 0 && !string.IsNullOrWhiteSpace(stdout))
                {
                    xml = stdout;
                    return true;
                }
            }
            catch { }
            return false;
        }

        public static bool IsBootRecoveryTaskArmed()
        {
            bool exists;
            if (TryQueryBootTaskViaCom(out exists))
                return exists;

            try
            {
                int code;
                string stdout, stderr;
                RunProcess("schtasks.exe", "/Query /TN \"" + BootTaskName + "\"", out code, out stdout, out stderr);
                return code == 0;
            }
            catch (Exception ex)
            {
                AppendLog("guard.log", "schtasks query failed: " + ex.Message);
                return false;
            }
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

                string comErr;
                if (TryRegisterBootTaskViaCom(xml, out comErr))
                {
                    AppendLog("guard.log", "Boot recovery task armed via Task Scheduler COM.");
                    return true;
                }
                AppendLog("guard.log", "COM Task Scheduler register failed, falling back to schtasks.exe: " + comErr);

                string fallbackErr = "";
                try
                {
                    File.WriteAllText(tempXml, xml, Encoding.Unicode);
                    int code;
                    string stdout, stderr;
                    RunProcess("schtasks.exe", "/Create /TN \"" + BootTaskName + "\" /XML \"" + tempXml + "\" /F", out code, out stdout, out stderr);
                    if (code == 0)
                        return true;
                    fallbackErr = (string.IsNullOrWhiteSpace(stderr) ? stdout : stderr).Trim();
                }
                catch (Exception fex)
                {
                    fallbackErr = fex.Message;
                }

                error = "注册开机自愈计划任务被拒绝（COM: " + comErr + " / schtasks: " + fallbackErr + "），可能被安全软件拦截。";
                return false;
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

        private static void DisarmSingleBootTask(string taskName)
        {
            if (TryDeleteBootTaskViaCom(taskName))
                return;
            try
            {
                int code;
                string stdout, stderr;
                RunProcess("schtasks.exe", "/Delete /TN \"" + taskName + "\" /F", out code, out stdout, out stderr);
            }
            catch { }
        }

        public static void DisarmBootRecoveryTask()
        {
            try
            {
                DisarmSingleBootTask(BootTaskName);
                DisarmSingleBootTask(@"\FSR4Guard_BootSelfHeal");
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
            using (var p = new Process { StartInfo = psi })
            {
                var outSb = new StringBuilder();
                var errSb = new StringBuilder();
                object ioLock = new object();

                p.OutputDataReceived += (s, e) =>
                {
                    if (e.Data != null) { lock (ioLock) { outSb.AppendLine(e.Data); } }
                };
                p.ErrorDataReceived += (s, e) =>
                {
                    if (e.Data != null) { lock (ioLock) { errSb.AppendLine(e.Data); } }
                };

                p.Start();
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();

                bool exited = p.WaitForExit(15000);
                if (exited)
                {
                    p.WaitForExit();
                    exitCode = p.ExitCode;
                }
                else
                {
                    try { p.CancelOutputRead(); } catch { }
                    try { p.CancelErrorRead(); } catch { }
                    try { if (!p.HasExited) p.Kill(); } catch { }
                    exitCode = -1;
                }

                lock (ioLock)
                {
                    stdout = outSb.ToString();
                    stderr = errSb.ToString();
                }
            }
        }

        // ==================== Core In-Memory Patch Builder (Shared by ApplyPatch & Offline Verification) ====================
        private static byte[] BuildPatchedDriverBytes(byte[] origData, PatchScanResult scan, bool applyCrashFix, bool applyLiteModel,
            bool applyCybomanExact, string cybomanArch, bool applyAllModesScale, int targetScalePercent, out int cyboInPlace, out int cyboMoved, out int cyboRefs, out string error)
        {
            cyboInPlace = 0; cyboMoved = 0; cyboRefs = 0; error = "";
            if (origData == null || scan == null || scan.OriginalBytes == null || scan.PatchedBytes == null)
            {
                error = "补丁上下文无效。";
                return null;
            }
            if (scan.PatchOffset < 0 || scan.PatchOffset + scan.OriginalBytes.Length > origData.Length ||
                !BytesMatchAt(origData, scan.PatchOffset, scan.OriginalBytes))
            {
                error = "写入前二次校验失败，目标字节与预期不符。";
                return null;
            }

            byte[] buf = new byte[origData.Length];
            Buffer.BlockCopy(origData, 0, buf, 0, origData.Length);

            // P2 (Public Key bypass)
            Buffer.BlockCopy(scan.PatchedBytes, 0, buf, scan.PatchOffset, scan.PatchedBytes.Length);

            // P3 (DeltaForce PPTZeroCopy Safe-Skip)
            if (applyCrashFix)
            {
                var cf = scan.CrashFix;
                byte[] newSize = new byte[] { 0x00, 0xB2, 0x06, 0x00 }; // 0x6B200
                Buffer.BlockCopy(newSize, 0, buf, cf.WrapperSizeImmRaw, 4);

                byte[] stub = BuildDeltaForceCrashFixStub(cf.ReturnTargetRva, cf.CaveRva);
                Buffer.BlockCopy(stub, 0, buf, cf.CaveRaw, stub.Length);

                byte[] jmpHook = new byte[5];
                jmpHook[0] = 0xE9;
                int relFwd = (int)((long)cf.CaveRva - (long)(cf.HookSiteRva + 5));
                Buffer.BlockCopy(BitConverter.GetBytes(relFwd), 0, jmpHook, 1, 4);
                Buffer.BlockCopy(jmpHook, 0, buf, cf.HookSiteRaw, jmpHook.Length);

                if (cf.TextNewVirtualSize > cf.TextOriginalVirtualSize)
                {
                    Buffer.BlockCopy(BitConverter.GetBytes(cf.TextNewVirtualSize), 0, buf, cf.TextSectionHeaderOff + 8, 4);
                }
            }

            // P6 (All-modes unified 33%..100% override via movss RIP-relative redirection on all 5 branches)
            if (applyAllModesScale)
            {
                var naa = scan.QualityNativeAa;
                int clampedPct = ClampScalePercent(targetScalePercent);
                float targetRatio = PercentToScaleRatio(clampedPct);
                if (naa == null || !naa.Available || naa.AlreadyPatched ||
                    naa.BranchDisp32Raw == null || naa.BranchDisp32Raw.Length != 5 ||
                    naa.BranchInsNextRva == null || naa.BranchInsNextRva.Length != 5 ||
                    naa.BranchOrigFloatRva == null || naa.BranchOrigFloatRva.Length != 5)
                {
                    error = "全档位渲染比例目标校验失败。";
                    return null;
                }

                for (int bi = 0; bi < 5; bi++)
                {
                    int rawOff = naa.BranchDisp32Raw[bi];
                    if (rawOff <= 0 || rawOff + 4 > buf.Length)
                    {
                        error = "全档位渲染比例分支偏移越界。";
                        return null;
                    }
                    int expectedOrigDisp = (int)((long)naa.BranchOrigFloatRva[bi] - (long)naa.BranchInsNextRva[bi]);
                    int currentDisp = BitConverter.ToInt32(buf, rawOff);
                    if (currentDisp != expectedOrigDisp)
                    {
                        error = string.Format("全档位渲染比例分支 {0} movss 位移校验失败，已中止写入。", bi);
                        return null;
                    }
                }

                if (naa.SupportsCustomRatios && naa.FloatSlotRaw > 0 && naa.FloatSlotRaw + 8 <= buf.Length)
                {
                    // Write "NFSA" magic + IEEE-754 float32 ratio into reserved .text slack [32..39]
                    buf[naa.FloatSlotRaw] = 0x4E;     // 'N'
                    buf[naa.FloatSlotRaw + 1] = 0x46; // 'F'
                    buf[naa.FloatSlotRaw + 2] = 0x53; // 'S'
                    buf[naa.FloatSlotRaw + 3] = 0x41; // 'A'
                    Buffer.BlockCopy(BitConverter.GetBytes(targetRatio), 0, buf, naa.FloatSlotRaw + 4, 4);

                    uint slotFloatRva = naa.FloatSlotRva + 4;
                    for (int bi = 0; bi < 5; bi++)
                    {
                        int slotDisp = (int)((long)slotFloatRva - (long)naa.BranchInsNextRva[bi]);
                        Buffer.BlockCopy(BitConverter.GetBytes(slotDisp), 0, buf, naa.BranchDisp32Raw[bi], 4);
                    }

                    uint curVsz = BitConverter.ToUInt32(buf, naa.TextSectionHeaderOff + 8);
                    uint mergedVsz = Math.Max(curVsz, naa.TextNewVirtualSize);
                    if (mergedVsz > curVsz)
                    {
                        Buffer.BlockCopy(BitConverter.GetBytes(mergedVsz), 0, buf, naa.TextSectionHeaderOff + 8, 4);
                    }
                }
                else if (clampedPct >= 100)
                {
                    for (int bi = 0; bi < 5; bi++)
                    {
                        int nativeDisp = (int)((long)naa.NativeFloatRva - (long)naa.BranchInsNextRva[bi]);
                        Buffer.BlockCopy(BitConverter.GetBytes(nativeDisp), 0, buf, naa.BranchDisp32Raw[bi], 4);
                    }
                }
                else
                {
                    error = "当前驱动缺少自定义渲染比例常量槽位（.text slack 空间不足）。";
                    return null;
                }
            }

            // P4 (FSR 4.1.2 Lite) vs P5 (Cyboman Exact) - mutually exclusive
            if (applyLiteModel)
            {
                foreach (var entry in scan.LiteModel.Entries)
                {
                    byte[] patchData = entry.IsLite ? Fsr4LiteAllowBytes : Fsr4FullDisableBytes;
                    Buffer.BlockCopy(patchData, 0, buf, entry.CanProvideRaw, patchData.Length);
                }
            }
            else if (applyCybomanExact)
            {
                string cyboErr;
                byte[] expanded = ApplyCybomanExactBuffer(buf, CybomanExactPakPath, cybomanArch,
                    out cyboInPlace, out cyboMoved, out cyboRefs, out cyboErr);
                if (expanded == null)
                {
                    error = "Cyboman Exact 着色器注入失败：" + cyboErr;
                    return null;
                }
                buf = expanded;
            }

            return buf;
        }

        /// <summary>Offline regression helper: applies P2+(P3)+(P4 or P5)+(P6 all-modes scale percent) to a standalone temporary DLL copy without touching DriverStore.</summary>
        public static OperationResult ApplyPatchToStandaloneCopy(string filePath, string cybomanArch, bool enableDeltaForceCrashFix, Fsr4ModelMode modelMode, bool enableQualityNativeAa = false, float qualityScaleRatio = 1.5f, int scalePercent = 0)
        {
            var scan = ScanAmdxcffx(filePath, cybomanArch, null);
            if (scan.State != PatchScanState.OriginalPatchable)
                return OperationResult.Fail("无法修补测试副本：" + scan.Message);

            int effectivePercent = (scalePercent >= MinScalePercent && scalePercent <= MaxScalePercent)
                ? ClampScalePercent(scalePercent)
                : (enableQualityNativeAa ? 100 : ScaleRatioToPercent(qualityScaleRatio));
            float effectiveRatio = PercentToScaleRatio(effectivePercent);

            bool applyCrashFix = enableDeltaForceCrashFix && scan.CrashFix != null && scan.CrashFix.Available && !scan.CrashFix.AlreadyPatched;
            bool applyLiteModel = modelMode == Fsr4ModelMode.Lite && scan.LiteModel != null && scan.LiteModel.Available && !scan.LiteModel.AlreadyPatched;
            bool applyCybomanExact = modelMode == Fsr4ModelMode.CybomanExact && scan.CybomanExact != null && scan.CybomanExact.Available && !scan.CybomanExact.AlreadyPatched;
            bool applyAllModesScale = scan.QualityNativeAa != null && scan.QualityNativeAa.Available && !scan.QualityNativeAa.AlreadyPatched;

            if (modelMode == Fsr4ModelMode.CybomanExact && !applyCybomanExact)
                return OperationResult.Fail("Cyboman Exact 不可用：" + (scan.CybomanExact != null ? scan.CybomanExact.StatusSummary : "null"));
            if (!applyAllModesScale)
                return OperationResult.Fail("全档位渲染比例不可用：" + (scan.QualityNativeAa != null ? scan.QualityNativeAa.StatusSummary : "null"));
            if (effectivePercent < 100 && !scan.QualityNativeAa.SupportsCustomRatios)
                return OperationResult.Fail("当前驱动不支持 33%–99% 自定义渲染比例槽位");

            byte[] origData = File.ReadAllBytes(filePath);
            int inPlace, moved, refs;
            string err;
            byte[] patched = BuildPatchedDriverBytes(origData, scan, applyCrashFix, applyLiteModel, applyCybomanExact, cybomanArch,
                applyAllModesScale, effectivePercent, out inPlace, out moved, out refs, out err);
            if (patched == null) return OperationResult.Fail(err);

            string tmpSha;
            try
            {
                WriteBytesAtomicallyToDriverFile(
                    filePath,
                    patched,
                    true,
                    null,
                    tmpPath =>
                    {
                        string integrityErr;
                        if (!ValidatePe64FileIntegrity(tmpPath, out integrityErr))
                            return "临时补丁文件 PE 完整性校验失败：" + integrityErr;
                        return "";
                    },
                    out tmpSha);
            }
            catch (Exception ex)
            {
                return OperationResult.Fail("写入测试副本失败：" + ex.Message);
            }

            var post = ScanAmdxcffx(filePath, cybomanArch, null);
            bool cfOk = !applyCrashFix || (post.CrashFix != null && post.CrashFix.AlreadyPatched);
            bool liteOk = !applyLiteModel || (post.LiteModel != null && post.LiteModel.AlreadyPatched);
            bool cyboOk = !applyCybomanExact || (post.CybomanExact != null && post.CybomanExact.AlreadyPatched);
            bool naaOk = !applyAllModesScale || (post.QualityNativeAa != null && post.QualityNativeAa.AlreadyPatched && post.QualityNativeAa.AllModesPatched && post.QualityNativeAa.ActivePercent == effectivePercent);
            if (post.State != PatchScanState.Patched || !cfOk || !liteOk || !cyboOk || !naaOk)
                return OperationResult.Fail("写入后重扫校验失败");
            return OperationResult.Ok(string.Format("OK: mode={0}, cf={1}, lite={2}, cybo={3}, allModes={4}, pct={5}%, ratio={6:0.00}x (inPlace={7}, moved={8}, refs={9})",
                modelMode, applyCrashFix, applyLiteModel, applyCybomanExact, post.QualityNativeAa.AllModesPatched, effectivePercent, effectiveRatio, inPlace, moved, refs));
        }

        public static bool ReconcileDriverUpdateState(List<AmdGpuInfo> activeGpus, out string notice)
        {
            notice = "";
            var state = LoadState();
            if (state == null || !state.PendingRecovery)
                return false;
            if (activeGpus == null || activeGpus.Count == 0)
                return false;
            if (HasAnyPatchedOrCorruptedGpu(activeGpus))
                return false;

            AmdGpuInfo matched = null;
            if (!string.IsNullOrEmpty(state.PnpDeviceId))
            {
                for (int i = 0; i < activeGpus.Count; i++)
                {
                    if (string.Equals(activeGpus[i].PnpDeviceId, state.PnpDeviceId, StringComparison.OrdinalIgnoreCase))
                    {
                        matched = activeGpus[i];
                        break;
                    }
                }
                if (matched == null)
                    return false;
            }
            else
            {
                matched = activeGpus[0];
            }
            if (matched == null || string.IsNullOrWhiteSpace(matched.AmdxcffxPath))
                return false;

            bool pathChanged = !string.IsNullOrWhiteSpace(state.TargetPath) &&
                !string.Equals(Path.GetFullPath(matched.AmdxcffxPath), Path.GetFullPath(state.TargetPath), StringComparison.OrdinalIgnoreCase);
            bool reinstalledClean = !pathChanged &&
                matched.Signature != null && matched.Signature.IsValid &&
                !HasAnyPatchResidual(matched.Scan) &&
                (string.IsNullOrEmpty(state.PatchedSha256) || !string.Equals(matched.Sha256, state.PatchedSha256, StringComparison.OrdinalIgnoreCase));

            if (!pathChanged && !reinstalledClean)
                return false;

            state.PendingRecovery = false;
            state.BootTaskArmed = false;
            state.PatchedSha256 = "";
            state.LastAutoRecoveredUtc = "";
            SaveState(state);
            DisarmBootRecoveryTask();

            notice = string.Format("检测到 AMD 驱动已升级或重装（{0}），已自动切换至官方原版状态。", matched.ShownDriverVersion);
            AppendLog("guard.log", string.Format("Reconciled driver update/reinstall: version={0}, pathChanged={1}, reinstalledClean={2}",
                matched.ShownDriverVersion, pathChanged, reinstalledClean));
            return true;
        }

        public static OperationResult SyncBootRecoveryTaskForCurrentState(bool enableBootSelfHeal)
        {
            var state = LoadState();
            if (!enableBootSelfHeal)
            {
                DisarmBootRecoveryTask();
                if (state != null)
                {
                    state.BootTaskArmed = false;
                    SaveState(state);
                }
                return OperationResult.Ok("已关闭开机自动还原，重启/关机后补丁将持续生效，直到手动恢复或更新驱动。");
            }

            bool isPatched = (state != null && state.PendingRecovery);
            if (!isPatched)
            {
                var gpus = DiscoverAmdGpus(includeIntegrated: false);
                isPatched = HasAnyPatchedOrCorruptedGpu(gpus);
            }
            if (!isPatched)
                return OperationResult.Ok("已开启开机自动还原（将在下次启用补丁时自动注册）。");

            string err;
            if (!ArmBootRecoveryTask(out err))
                return OperationResult.Fail(err, null, true);

            if (state != null)
            {
                state.BootTaskArmed = true;
                SaveState(state);
            }
            return OperationResult.Ok("已注册开机自动还原任务：下次重启电脑将自动恢复官方原版驱动。");
        }

        // ==================== Apply / Hot Re-patch (P2 PublicKey + P3 DeltaForce Fix + P4 Lite / P5 Cyboman Exact + P6 All-Modes Scale) ====================
        public static OperationResult ApplyPatch(AmdGpuInfo gpu, bool enableBootSelfHeal, bool enableDeltaForceCrashFix = true, bool enableFsr4LiteModel = false, Fsr4ModelMode? modelModeOverride = null, bool enableQualityNativeAa = false, float qualityScaleRatio = 1.5f, int scalePercent = 0)
        {
            if (gpu == null || string.IsNullOrWhiteSpace(gpu.AmdxcffxPath) || !File.Exists(gpu.AmdxcffxPath))
                return OperationResult.Fail("未找到有效的 amdxcffx64.dll 文件。");

            if (!NativeWin32.IsAdministrator())
                return OperationResult.Fail("需要管理员权限才能操作 DriverStore 驱动文件。");

            if (gpu.IsLikelyIntegrated)
                return OperationResult.Fail("已自动屏蔽 AMD 核显：不支持在核显上启用 NovaFSR 驱动补丁，请选择 AMD 独立显卡。");

            Fsr4ModelMode effectiveMode = modelModeOverride.HasValue
                ? modelModeOverride.Value
                : (enableFsr4LiteModel ? Fsr4ModelMode.Lite : Fsr4ModelMode.Default);

            int effectivePercent = (scalePercent >= MinScalePercent && scalePercent <= MaxScalePercent)
                ? ClampScalePercent(scalePercent)
                : (enableQualityNativeAa ? 100 : ScaleRatioToPercent(qualityScaleRatio));
            float effectiveRatio = PercentToScaleRatio(effectivePercent);

            string targetPath = Path.GetFullPath(gpu.AmdxcffxPath);

            // 1. Check locking processes via Restart Manager
            var locks = NativeWin32.GetLockingProcesses(targetPath);
            if (locks.Count > 0)
            {
                return OperationResult.Fail("目标驱动文件正被以下进程占用，请先关闭后重试。", locks);
            }

            // 2. Fresh scan (with Cyboman target arch detection)
            string archLabel, skipReason;
            string targetArch = DetectCybomanTargetArch(gpu, out archLabel, out skipReason);
            var scan = ScanAmdxcffx(targetPath, targetArch, skipReason);
            bool isHotRepatch = (scan.State == PatchScanState.Patched);

            if (scan.State == PatchScanState.Corrupted)
                return OperationResult.Fail("检测到当前 amdxcffx64.dll 文件不完整或已损坏，已阻止写入补丁与覆盖备份。\n\n请先点击「一键修复损坏驱动」或覆盖安装官方 AMD 驱动。\n详情：" + scan.Message);
            if (!isHotRepatch && scan.State != PatchScanState.OriginalPatchable)
                return OperationResult.Fail("无法应用补丁：" + scan.Message);
            if (!isHotRepatch && HasAnyPatchResidual(scan))
                return OperationResult.Fail("检测到当前 amdxcffx64.dll 含有局部补丁残留（如 .fsr4 节区或子补丁），为防止污染原版备份已阻止写入，请先恢复或覆盖安装官方原版驱动。");

            string backupFullPath = "";
            string backupRelPath = "";
            string origSha = "";
            string fileVer = "";
            string origSddl = "";
            PatchScanResult sourceScan = scan;
            byte[] origBytes;

            if (isHotRepatch)
            {
                // Locate and verify clean WHQL-signed original backup as immutable source for hot re-patching
                var existingState = LoadState();
                bool existingStateMatchesTarget = existingState != null &&
                    !string.IsNullOrWhiteSpace(existingState.TargetPath) &&
                    string.Equals(Path.GetFullPath(existingState.TargetPath), targetPath, StringComparison.OrdinalIgnoreCase);

                string candidate = "";
                if (existingStateMatchesTarget)
                {
                    string bp = ResolveBackupPath(existingState.BackupRelPath);
                    string bErr;
                    if (!string.IsNullOrEmpty(bp) && File.Exists(bp) &&
                        ValidatePe64FileIntegrity(bp, out bErr) &&
                        NativeWin32.VerifyFileSignature(bp).IsValid &&
                        (string.IsNullOrEmpty(existingState.OriginalSha256) ||
                         string.Equals(ComputeSha256(bp), existingState.OriginalSha256, StringComparison.OrdinalIgnoreCase)))
                    {
                        candidate = bp;
                    }
                }
                if (string.IsNullOrEmpty(candidate))
                    candidate = FindMatchingSignedOriginalBackup(targetPath);

                if (string.IsNullOrEmpty(candidate) || !File.Exists(candidate))
                {
                    return OperationResult.Fail("当前驱动处于补丁态，但未找到经过 WHQL 签名校验的原版备份文件，无法直接切换配置。请先找回原版备份目录或覆盖安装官方 AMD 驱动。");
                }

                string bIntegrityErr;
                if (!ValidatePe64FileIntegrity(candidate, out bIntegrityErr) || !NativeWin32.VerifyFileSignature(candidate).IsValid)
                {
                    return OperationResult.Fail("所匹配的原版备份完整性或签名校验未通过，已阻止热切换：" + bIntegrityErr);
                }

                var origScan = ScanAmdxcffx(candidate, targetArch, skipReason);
                if (origScan.State != PatchScanState.OriginalPatchable || HasAnyPatchResidual(origScan))
                {
                    return OperationResult.Fail("所匹配的原版备份文件并非干净原版（状态：" + origScan.State + "），已阻止热切换。");
                }

                backupFullPath = Path.GetFullPath(candidate);
                if (string.Equals(Path.GetDirectoryName(backupFullPath), Path.GetFullPath(BackupDir), StringComparison.OrdinalIgnoreCase))
                    backupRelPath = Path.Combine("backups", Path.GetFileName(backupFullPath));
                else
                    backupRelPath = backupFullPath;

                origBytes = File.ReadAllBytes(backupFullPath);
                origSha = ComputeSha256(backupFullPath);
                try { fileVer = (FileVersionInfo.GetVersionInfo(backupFullPath).FileVersion ?? "").Trim(); } catch { }
                if (IsMissingVersionString(fileVer) && existingStateMatchesTarget && !string.IsNullOrWhiteSpace(existingState.FileVersion))
                    fileVer = existingState.FileVersion;

                if (existingStateMatchesTarget && !string.IsNullOrWhiteSpace(existingState.OriginalSddl))
                {
                    origSddl = existingState.OriginalSddl;
                }
                else
                {
                    try { origSddl = NativeWin32.CaptureFileSddl(targetPath); }
                    catch (Exception ex) { return OperationResult.Fail("读取文件安全权限 (SDDL) 失败：" + ex.Message); }
                }

                sourceScan = origScan;
            }
            else
            {
                // 3. Anti-pollution gate: refuse missing FileVersion or unsigned DLL when a signed original backup exists
                string rawFileVer = "";
                try { rawFileVer = FileVersionInfo.GetVersionInfo(targetPath).FileVersion ?? ""; } catch { }
                if (IsMissingVersionString(rawFileVer))
                {
                    return OperationResult.Fail("检测到当前 amdxcffx64.dll 缺少版本信息（疑似截断或已损坏），已阻止将其存为原版备份与写入补丁。请先点击「一键修复损坏驱动」或重装官方 AMD 驱动。");
                }
                var origSig = NativeWin32.VerifyFileSignature(targetPath);
                if (!origSig.IsValid)
                {
                    string existingSignedBackup = FindMatchingSignedOriginalBackup(targetPath);
                    if (!string.IsNullOrEmpty(existingSignedBackup))
                    {
                        return OperationResult.Fail("检测到当前 amdxcffx64.dll 数字签名无效，且本机已保留匹配的官方 WHQL 签名原版备份。为避免坏文件污染备份，已阻止写入补丁，请先恢复/修复至官方原版后再启用。");
                    }
                }

                origSha = ComputeSha256(targetPath);
                fileVer = rawFileVer.Trim();
                string safeVer = Regex.Replace(fileVer, @"[^0-9A-Za-z._-]", "_");
                string backupFileName = string.Format("amdxcffx64.{0}.{1}.orig.dll", safeVer, origSha.Substring(0, 16));
                backupRelPath = Path.Combine("backups", backupFileName);
                backupFullPath = Path.Combine(BackupDir, backupFileName);

                // 4. Create & verify backup atomically before touching DriverStore (primary in %ProgramData%\NovaFSR\backups, mirrored to exe-local backups)
                Directory.CreateDirectory(BackupDir);
                if (!File.Exists(backupFullPath))
                {
                    try { WriteBackupAtomically(targetPath, backupFullPath, origSha); }
                    catch (Exception ex) { return OperationResult.Fail("创建原版驱动备份失败：" + ex.Message); }
                }
                else
                {
                    string bIntegrityErr;
                    if (!ValidatePe64FileIntegrity(backupFullPath, out bIntegrityErr))
                    {
                        try { WriteBackupAtomically(targetPath, backupFullPath, origSha); }
                        catch (Exception ex) { return OperationResult.Fail("已有备份损坏且重新备份失败：" + ex.Message); }
                    }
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
                            WriteBackupAtomically(backupFullPath, legacyBackupFull, origSha);
                    }
                }
                catch { }

                // 5. Capture exact original SDDL (Owner=TrustedInstaller/SYSTEM + original DACL)
                try
                {
                    origSddl = NativeWin32.CaptureFileSddl(targetPath);
                }
                catch (Exception ex)
                {
                    return OperationResult.Fail("备份原文件安全权限 (SDDL) 失败：" + ex.Message);
                }

                origBytes = File.ReadAllBytes(targetPath);
            }

            // 6. Prepare patched image in memory BEFORE mutating DriverStore (atomic safety)
            bool applyCrashFix = enableDeltaForceCrashFix && sourceScan.CrashFix != null && sourceScan.CrashFix.Available && !sourceScan.CrashFix.AlreadyPatched;
            bool applyLiteModel = effectiveMode == Fsr4ModelMode.Lite && sourceScan.LiteModel != null && sourceScan.LiteModel.Available && !sourceScan.LiteModel.AlreadyPatched;
            bool applyCybomanExact = effectiveMode == Fsr4ModelMode.CybomanExact && sourceScan.CybomanExact != null && sourceScan.CybomanExact.Available && !sourceScan.CybomanExact.AlreadyPatched;
            bool applyAllModesScale = sourceScan.QualityNativeAa != null && sourceScan.QualityNativeAa.Available && !sourceScan.QualityNativeAa.AlreadyPatched;
            if (applyAllModesScale && effectivePercent < 100 && !sourceScan.QualityNativeAa.SupportsCustomRatios)
            {
                return OperationResult.Fail("当前驱动缺少自定义渲染比例槽位（仅支持 100% 渲染比例），请将旋钮调至 100% 后重试。");
            }

            int cyboInPlace, cyboMoved, cyboRefs;
            string buildErr;
            byte[] patchedBytes = BuildPatchedDriverBytes(origBytes, sourceScan, applyCrashFix, applyLiteModel, applyCybomanExact, targetArch,
                applyAllModesScale, effectivePercent, out cyboInPlace, out cyboMoved, out cyboRefs, out buildErr);
            if (patchedBytes == null)
                return OperationResult.Fail(buildErr);

            string ruleSummary = sourceScan.RuleName;
            if (applyCrashFix) ruleSummary += " + 三角洲防闪退(P3)";
            if (applyLiteModel) ruleSummary += " + FSR 4.1.2 Lite(P4)";
            if (applyCybomanExact) ruleSummary += " + Cyboman Exact(P5:" + targetArch + ")";
            if (applyAllModesScale) ruleSummary += string.Format(" + 全档{0}%(P6)", effectivePercent);
            var prevState = LoadState();
            bool prevStateMatchesTarget = prevState != null &&
                !string.IsNullOrWhiteSpace(prevState.TargetPath) &&
                string.Equals(Path.GetFullPath(prevState.TargetPath), targetPath, StringComparison.OrdinalIgnoreCase);
            bool wasBootTaskArmed = IsBootRecoveryTaskArmed();
            bool armedInThisAttempt = false;

            var state = new GuardState
            {
                PendingRecovery = true,
                TargetPath = targetPath,
                PnpDeviceId = gpu.PnpDeviceId,
                DriverVersion = gpu.DriverVersion,
                FileVersion = fileVer,
                OriginalSha256 = origSha,
                PatchedSha256 = (prevStateMatchesTarget && isHotRepatch) ? prevState.PatchedSha256 : "",
                OriginalSddl = origSddl,
                BackupRelPath = backupRelPath,
                PatchOffset = sourceScan.PatchOffset,
                RuleName = ruleSummary,
                PatchedAtUtc = DateTime.UtcNow.ToString("o"),
                BootTaskArmed = false,
                LastAutoRecoveredUtc = ""
            };

            if (isHotRepatch)
            {
                // For hot re-patch, never mutate state.json or disarm existing boot task before atomic replace succeeds
                if (enableBootSelfHeal && !wasBootTaskArmed)
                {
                    string taskErr;
                    if (!ArmBootRecoveryTask(out taskErr))
                        return OperationResult.Fail(taskErr, null, true);
                    armedInThisAttempt = true;
                }
                state.BootTaskArmed = enableBootSelfHeal;
            }
            else
            {
                if (enableBootSelfHeal)
                {
                    string taskErr;
                    if (!ArmBootRecoveryTask(out taskErr))
                        return OperationResult.Fail(taskErr, null, true);
                    armedInThisAttempt = true;
                    state.BootTaskArmed = true;
                }
                else
                {
                    DisarmBootRecoveryTask();
                    state.BootTaskArmed = false;
                }
                SaveState(state);
            }

            // 7. Write patched buffer atomically to sibling temp file, validate BEFORE atomic replace, then recompute & verify
            string newSha = "";
            bool replaced = false;
            bool tempValidationFailed = false;
            string validationFailReason = "";
            try
            {
                WriteBytesAtomicallyToDriverFile(
                    targetPath,
                    patchedBytes,
                    true,
                    origSddl,
                    tmpPath =>
                    {
                        string integrityErr;
                        if (!ValidatePe64FileIntegrity(tmpPath, out integrityErr))
                        {
                            tempValidationFailed = true;
                            validationFailReason = "补丁临时文件 PE 完整性校验失败：" + integrityErr;
                            return validationFailReason;
                        }
                        var tmpScan = ScanAmdxcffx(tmpPath, targetArch, skipReason);
                        bool tmpCrashOk = !applyCrashFix || (tmpScan.CrashFix != null && tmpScan.CrashFix.AlreadyPatched);
                        bool tmpLiteOk = !applyLiteModel || (tmpScan.LiteModel != null && tmpScan.LiteModel.AlreadyPatched);
                        bool tmpCyboOk = !applyCybomanExact || (tmpScan.CybomanExact != null && tmpScan.CybomanExact.AlreadyPatched);
                        bool tmpNaaOk = !applyAllModesScale || (tmpScan.QualityNativeAa != null && tmpScan.QualityNativeAa.AlreadyPatched && tmpScan.QualityNativeAa.AllModesPatched && tmpScan.QualityNativeAa.ActivePercent == effectivePercent);
                        if (tmpScan.State != PatchScanState.Patched || !tmpCrashOk || !tmpLiteOk || !tmpCyboOk || !tmpNaaOk)
                        {
                            tempValidationFailed = true;
                            validationFailReason = "补丁临时文件写入后校验未通过，已中止替换（原驱动未被修改）。";
                            return validationFailReason;
                        }
                        return "";
                    },
                    out newSha);
                replaced = true;
            }
            catch (Exception ex)
            {
                if (!replaced)
                {
                    if (!isHotRepatch)
                    {
                        state.PendingRecovery = false;
                        state.BootTaskArmed = false;
                        SaveState(state);
                        DisarmBootRecoveryTask();
                    }
                    else if (armedInThisAttempt)
                    {
                        DisarmBootRecoveryTask();
                    }
                }
                if (tempValidationFailed)
                    return OperationResult.Fail(validationFailReason);
                return OperationResult.Fail("写入补丁失败（原驱动未受影响）：" + ex.Message, NativeWin32.GetLockingProcesses(targetPath));
            }

            // 8. Final post-replace sanity check
            string finalSha = ComputeSha256(targetPath);
            if (string.Equals(finalSha, origSha, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(finalSha, newSha, StringComparison.OrdinalIgnoreCase))
            {
                RestoreOriginal(false);
                return OperationResult.Fail("补丁替换后哈希核验未通过，已自动回滚至官方原版。");
            }

            if (isHotRepatch && !enableBootSelfHeal && wasBootTaskArmed)
            {
                DisarmBootRecoveryTask();
            }
            state.BootTaskArmed = enableBootSelfHeal;
            state.PatchedSha256 = finalSha;
            SaveState(state);
            AppendLog("guard.log", string.Format("{0} patch P2=0x{1:X}, P3_CrashFix={2}, P4_Fsr4Lite={3}, P5_CybomanExact={4}({5},inPlace={6},moved={7},refs={8}), P6_AllModes={9}%({10:0.00}x) -> {11} | BootTask={12}",
                isHotRepatch ? "Re-applied" : "Applied",
                sourceScan.PatchOffset, applyCrashFix, applyLiteModel, applyCybomanExact, targetArch, cyboInPlace, cyboMoved, cyboRefs,
                effectivePercent, effectiveRatio, targetPath, state.BootTaskArmed));

            var extras = new List<string>();
            if (applyCrashFix) extras.Add("三角洲防闪退内核修复");
            if (applyCybomanExact) extras.Add(string.Format("Cyboman Exact 加速 ({0} · {1} 个着色器)", targetArch.ToUpperInvariant(), cyboInPlace + cyboMoved));
            else if (effectiveMode == Fsr4ModelMode.CybomanExact) extras.Add("Cyboman Exact 已跳过：" + (sourceScan.CybomanExact != null ? sourceScan.CybomanExact.StatusSummary : skipReason));
            if (applyLiteModel) extras.Add("FSR 4.1.2 Lite 高性能模型");
            else if (effectiveMode == Fsr4ModelMode.Lite) extras.Add("当前驱动不含 4.1.2 Lite，已使用默认模型");
            if (applyAllModesScale) extras.Add(string.Format("全档统一 {0}% ({1:0.00}×)", effectivePercent, effectiveRatio));
            else extras.Add("全档渲染比例当前驱动未适配已跳过");
            string extraText = extras.Count > 0 ? ("（" + string.Join(" · ", extras.ToArray()) + "）") : "";

            string shortModelName = effectiveMode == Fsr4ModelMode.CybomanExact ? "Exact" : (effectiveMode == Fsr4ModelMode.Lite ? "Lite" : "原版");
            if (isHotRepatch)
            {
                string scalePart = applyAllModesScale
                    ? string.Format(" · 全档 {0}% ({1:0.00}×)", effectivePercent, effectiveRatio)
                    : "";
                return OperationResult.Ok(string.Format("已切换至 {0}{1}{2}{3}",
                    shortModelName, scalePart, extraText,
                    state.BootTaskArmed ? "，开机自动还原已开启。" : "，重启后持久生效。"));
            }
            return OperationResult.Ok(string.Format("FSR 4 补丁已生效{0}{1}",
                extraText,
                state.BootTaskArmed ? "，开机自动还原已就绪。" : "，重启/关机后持久生效。"));
        }

        // ==================== Restore Original Driver (Driver-Update Aware, Backup-Auto-Discovery & Boot-Safe) ====================
        public static bool HasRecoverableBackupFor(AmdGpuInfo gpu)
        {
            if (gpu == null || string.IsNullOrWhiteSpace(gpu.AmdxcffxPath))
                return false;

            if (gpu.Scan != null && gpu.Scan.State == PatchScanState.Corrupted)
                return !string.IsNullOrEmpty(FindMatchingSignedOriginalBackup(gpu.AmdxcffxPath));

            var state = LoadState();
            if (state != null && !string.IsNullOrWhiteSpace(state.TargetPath) &&
                string.Equals(Path.GetFullPath(state.TargetPath), Path.GetFullPath(gpu.AmdxcffxPath), StringComparison.OrdinalIgnoreCase))
            {
                string bp = ResolveBackupPath(state.BackupRelPath);
                string integrityErr;
                if (!string.IsNullOrEmpty(bp) && File.Exists(bp) &&
                    ValidatePe64FileIntegrity(bp, out integrityErr) &&
                    NativeWin32.VerifyFileSignature(bp).IsValid)
                {
                    return true;
                }
            }
            return !string.IsNullOrEmpty(FindMatchingSignedOriginalBackup(gpu.AmdxcffxPath));
        }

        public static string FindRepairableBackupFor(AmdGpuInfo gpu)
        {
            if (gpu == null || string.IsNullOrWhiteSpace(gpu.AmdxcffxPath))
                return "";
            return FindMatchingSignedOriginalBackup(gpu.AmdxcffxPath);
        }

        private static string TryReadBootTaskExeDir()
        {
            try
            {
                string xml;
                if (TryReadBootTaskXml(out xml) && !string.IsNullOrWhiteSpace(xml))
                {
                    var m = Regex.Match(xml, @"<Command>\s*([^<]+?)\s*</Command>", RegexOptions.IgnoreCase);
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

        private static bool IsValidSignedOriginalCandidate(string candidatePath, string targetVer, string safeVer, bool allowPlainName, bool requireVerMatch)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(candidatePath) || !File.Exists(candidatePath))
                    return false;

                string fname = Path.GetFileName(candidatePath) ?? "";
                string fVer = "";
                try { fVer = FileVersionInfo.GetVersionInfo(candidatePath).FileVersion ?? ""; } catch { }
                if (IsMissingVersionString(fVer)) return false;

                if (requireVerMatch)
                {
                    bool verMatch = !string.IsNullOrWhiteSpace(targetVer) &&
                        string.Equals(fVer, targetVer, StringComparison.OrdinalIgnoreCase);

                    if (!verMatch && !allowPlainName && !string.IsNullOrWhiteSpace(safeVer))
                        verMatch = fname.IndexOf("." + safeVer + ".", StringComparison.OrdinalIgnoreCase) >= 0;

                    if (!verMatch) return false;
                }

                string integrityErr;
                if (!ValidatePe64FileIntegrity(candidatePath, out integrityErr))
                    return false;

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
            SearchAmdCacheRecursive(amdRoot, 0, 7, targetVer, safeVer, true, null, found);
            if (found.Count == 0) return "";
            return found[0];
        }

        private static void SearchAmdCacheRecursive(
            string dir, int depth, int maxDepth,
            string targetVer, string safeVer, bool requireVerMatch,
            PeHeaderFingerprint? fingerprintFilter, List<string> found)
        {
            if (depth > maxDepth || found.Count > 0) return;
            try
            {
                string direct = Path.Combine(dir, "amdxcffx64.dll");
                if (File.Exists(direct))
                {
                    bool fpOk = true;
                    if (fingerprintFilter.HasValue)
                    {
                        PeHeaderFingerprint cfp;
                        fpOk = TryReadPeHeaderFingerprint(direct, out cfp) &&
                               cfp.TimeDateStamp == fingerprintFilter.Value.TimeDateStamp &&
                               cfp.SizeOfCode == fingerprintFilter.Value.SizeOfCode &&
                               cfp.AddressOfEntryPoint == fingerprintFilter.Value.AddressOfEntryPoint;
                    }
                    if (fpOk && IsValidSignedOriginalCandidate(direct, targetVer, safeVer, allowPlainName: true, requireVerMatch: requireVerMatch))
                    {
                        found.Add(direct);
                        return;
                    }
                }

                foreach (string sub in Directory.GetDirectories(dir))
                {
                    if (found.Count > 0) return;
                    if ((File.GetAttributes(sub) & FileAttributes.ReparsePoint) != 0) continue;
                    SearchAmdCacheRecursive(sub, depth + 1, maxDepth, targetVer, safeVer, requireVerMatch, fingerprintFilter, found);
                }
            }
            catch { }
        }

        private static string PickNewestFile(List<string> files)
        {
            if (files == null || files.Count == 0) return "";
            string best = files[0];
            DateTime bestTime = File.GetLastWriteTimeUtc(best);
            for (int i = 1; i < files.Count; i++)
            {
                DateTime t = File.GetLastWriteTimeUtc(files[i]);
                if (t > bestTime)
                {
                    best = files[i];
                    bestTime = t;
                }
            }
            return best;
        }

        public static string FindMatchingSignedOriginalBackup(string targetDllPath)
        {
            if (string.IsNullOrWhiteSpace(targetDllPath) || !File.Exists(targetDllPath))
                return "";

            string targetVer = "";
            try { targetVer = FileVersionInfo.GetVersionInfo(targetDllPath).FileVersion ?? ""; } catch { }
            if (IsMissingVersionString(targetVer)) targetVer = "";
            string safeVer = Regex.Replace(targetVer, @"[^0-9A-Za-z._-]", "_");

            var candidateDirs = CollectCandidateBackupDirs();

            // Pass 1: exact FileVersion match (when target DLL still has a readable version resource)
            if (!string.IsNullOrWhiteSpace(targetVer))
            {
                var matched = new List<string>();
                foreach (string fullDir in candidateDirs)
                {
                    string[] files;
                    try { files = Directory.GetFiles(fullDir, "amdxcffx64.*.orig.dll"); }
                    catch { continue; }

                    foreach (string f in files)
                    {
                        if (IsValidSignedOriginalCandidate(f, targetVer, safeVer, allowPlainName: false, requireVerMatch: true))
                            matched.Add(f);
                    }
                }
                if (matched.Count > 0) return PickNewestFile(matched);

                string cachedMatch = FindSignedOriginalInAmdInstallerCache(targetVer, safeVer);
                if (!string.IsNullOrEmpty(cachedMatch)) return cachedMatch;
            }

            // Pass 2: PE header fingerprint match (recovers truncated/zero-tailed DLLs whose .rsrc FileVersion is lost!)
            PeHeaderFingerprint targetFp;
            bool hasTargetFp = TryReadPeHeaderFingerprint(targetDllPath, out targetFp);
            if (hasTargetFp)
            {
                var fpMatched = new List<string>();
                foreach (string fullDir in candidateDirs)
                {
                    string[] files;
                    try { files = Directory.GetFiles(fullDir, "amdxcffx64.*.orig.dll"); }
                    catch { continue; }

                    foreach (string f in files)
                    {
                        PeHeaderFingerprint cfp;
                        if (!TryReadPeHeaderFingerprint(f, out cfp)) continue;
                        if (cfp.TimeDateStamp != targetFp.TimeDateStamp ||
                            cfp.SizeOfCode != targetFp.SizeOfCode ||
                            cfp.AddressOfEntryPoint != targetFp.AddressOfEntryPoint)
                            continue;
                        if (IsValidSignedOriginalCandidate(f, "", "", allowPlainName: false, requireVerMatch: false))
                            fpMatched.Add(f);
                    }
                }
                if (fpMatched.Count > 0) return PickNewestFile(fpMatched);

                string amdRoot = @"C:\AMD";
                if (Directory.Exists(amdRoot))
                {
                    var foundFp = new List<string>();
                    SearchAmdCacheRecursive(amdRoot, 0, 7, "", "", false, targetFp, foundFp);
                    if (foundFp.Count > 0) return foundFp[0];
                }
            }

            // Pass 3: if target header itself is completely unreadable/empty (< 0x400), accept only if backup dirs have a unique version
            string targetIntegrityErr;
            if (!hasTargetFp && !ValidatePe64FileIntegrity(targetDllPath, out targetIntegrityErr))
            {
                var validAll = new List<string>();
                var distinctVers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (string fullDir in candidateDirs)
                {
                    string[] files;
                    try { files = Directory.GetFiles(fullDir, "amdxcffx64.*.orig.dll"); }
                    catch { continue; }

                    foreach (string f in files)
                    {
                        if (IsValidSignedOriginalCandidate(f, "", "", allowPlainName: false, requireVerMatch: false))
                        {
                            string fv = "";
                            try { fv = (FileVersionInfo.GetVersionInfo(f).FileVersion ?? "").Trim(); } catch { }
                            if (!string.IsNullOrEmpty(fv)) distinctVers.Add(fv);
                            validAll.Add(f);
                        }
                    }
                }
                if (distinctVers.Count == 1 && validAll.Count > 0)
                    return PickNewestFile(validAll);
            }

            return "";
        }

        public static int CleanupCorruptedBackups()
        {
            int removed = 0;
            string[] dirs = new[] { BackupDir, LegacyBackupDir };
            var seenDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string dir in dirs)
            {
                if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir)) continue;
                string fullDir;
                try { fullDir = Path.GetFullPath(dir).TrimEnd('\\'); } catch { continue; }
                if (!seenDirs.Add(fullDir)) continue;

                string[] files;
                try { files = Directory.GetFiles(fullDir, "amdxcffx64.*.orig.dll"); }
                catch { continue; }

                foreach (string f in files)
                {
                    try
                    {
                        string fname = Path.GetFileName(f) ?? "";
                        string integrityErr;
                        bool corrupted = !ValidatePe64FileIntegrity(f, out integrityErr);
                        bool unknownUnsigned = fname.IndexOf(".unknown.", StringComparison.OrdinalIgnoreCase) >= 0 &&
                                               !NativeWin32.VerifyFileSignature(f).IsValid;
                        if (corrupted || unknownUnsigned)
                        {
                            File.Delete(f);
                            removed++;
                            AppendLog("guard.log", "Cleaned corrupted/unknown backup: " + f +
                                (corrupted ? (" (" + integrityErr + ")") : " (unknown & unsigned)"));
                        }
                    }
                    catch { }
                }
            }
            return removed;
        }

        public static OperationResult RepairCorruptedDriver(AmdGpuInfo gpu, int maxRetrySeconds = 3)
        {
            if (gpu == null || string.IsNullOrWhiteSpace(gpu.AmdxcffxPath) || !File.Exists(gpu.AmdxcffxPath))
                return OperationResult.Fail("未定位到目标显卡的 amdxcffx64.dll。");
            if (!NativeWin32.IsAdministrator())
                return OperationResult.Fail("需要管理员权限才能修复驱动文件。");

            string targetPath = Path.GetFullPath(gpu.AmdxcffxPath);
            string backupFull = FindMatchingSignedOriginalBackup(targetPath);
            if (string.IsNullOrEmpty(backupFull) || !File.Exists(backupFull))
            {
                return OperationResult.Fail(
                    "未在本机备份目录或 C:\\AMD 安装缓存中找到与该显卡匹配的 WHQL 签名原版驱动。\n\n" +
                    "解决方法：\n" +
                    "1. 点击「手动选择原版备份」，选择一份官方原版 amdxcffx64.dll；\n" +
                    "2. 或重新运行 AMD 官方驱动安装包覆盖/修复安装（推荐）。");
            }

            string label = backupFull.StartsWith(@"C:\AMD", StringComparison.OrdinalIgnoreCase)
                ? "本机 C:\\AMD 官方安装缓存"
                : "本地 WHQL 签名原版备份";
            int cleaned = 0;
            var res = ExecuteFallbackRestoreWithBackup("guard.log", targetPath, backupFull, maxRetrySeconds, label, out cleaned);
            if (!res.Success)
                return res;

            var postSig = NativeWin32.VerifyFileSignature(targetPath);
            var postScan = ScanAmdxcffx(targetPath);
            if (!postSig.IsValid || postScan.State != PatchScanState.OriginalPatchable)
            {
                return OperationResult.Fail("修复写回后校验未达到官方原版状态（签名：" + postSig.StatusText + "，扫描：" + postScan.State + "），请覆盖安装官方 AMD 驱动。");
            }

            if (cleaned > 0)
            {
                return OperationResult.Ok(res.Message + string.Format("\n同时已自动清理 {0} 个已损坏/无效的旧备份文件。", cleaned));
            }
            return res;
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

            string bErr;
            if (!ValidatePe64FileIntegrity(backupFilePath, out bErr))
                return OperationResult.Fail("所选文件已损坏（" + bErr + "），已拒绝写回。");

            var sc = ScanAmdxcffx(backupFilePath);
            if (sc.State != PatchScanState.OriginalPatchable)
                return OperationResult.Fail("所选文件并非未修改的官方原版 amdxcffx64.dll，已拒绝写回。");

            int unusedCleaned;
            return ExecuteFallbackRestoreWithBackup("guard.log", targetPath, backupFilePath, maxRetrySeconds, "手动指定原版备份", out unusedCleaned);
        }

        private static OperationResult ExecuteFallbackRestoreWithBackup(string logName, string targetPath, string backupFull, int maxRetrySeconds, string sourceLabel)
        {
            int unusedCleaned;
            return ExecuteFallbackRestoreWithBackup(logName, targetPath, backupFull, maxRetrySeconds, sourceLabel, out unusedCleaned);
        }

        private static OperationResult ExecuteFallbackRestoreWithBackup(string logName, string targetPath, string backupFull, int maxRetrySeconds, string sourceLabel, out int cleanedBackups, List<AmdGpuInfo> activeGpus = null)
        {
            cleanedBackups = 0;
            string bErr;
            if (!ValidatePe64FileIntegrity(backupFull, out bErr))
            {
                AppendLog(logName, "Fallback restore aborted: backup corrupted: " + backupFull + " (" + bErr + ")");
                return OperationResult.Fail("所选原版备份自身已损坏（" + bErr + "），已拒绝写回。");
            }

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
                RestoreFileBytesAndSddl(targetPath, backupFull, fallbackSddl, expectedSha);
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
            try
            {
                var st = LoadState();
                if (st != null)
                {
                    st.PendingRecovery = false;
                    st.BootTaskArmed = false;
                    st.PatchedSha256 = "";
                    st.OriginalSha256 = expectedSha;
                    st.TargetPath = targetPath;
                    try
                    {
                        var gpusNow = activeGpus ?? DiscoverAmdGpus();
                        string fullTarget = Path.GetFullPath(targetPath);
                        for (int i = 0; i < gpusNow.Count; i++)
                        {
                            var ag = gpusNow[i];
                            if (!string.IsNullOrWhiteSpace(ag.AmdxcffxPath) &&
                                string.Equals(Path.GetFullPath(ag.AmdxcffxPath), fullTarget, StringComparison.OrdinalIgnoreCase))
                            {
                                st.PnpDeviceId = ag.PnpDeviceId;
                                break;
                            }
                        }
                    }
                    catch { }
                    try
                    {
                        string fv = FileVersionInfo.GetVersionInfo(targetPath).FileVersion ?? "";
                        if (!IsMissingVersionString(fv)) st.FileVersion = fv;
                    }
                    catch { }
                    if (string.Equals(Path.GetDirectoryName(backupFull), BackupDir, StringComparison.OrdinalIgnoreCase))
                        st.BackupRelPath = Path.Combine("backups", Path.GetFileName(backupFull));
                    else
                        st.BackupRelPath = backupFull;
                    st.LastAutoRecoveredUtc = string.Equals(logName, "boot_recover.log", StringComparison.OrdinalIgnoreCase)
                        ? DateTime.UtcNow.ToString("o")
                        : "";
                    SaveState(st);
                }
            }
            catch { }
            DisarmBootRecoveryTask();
            cleanedBackups = CleanupCorruptedBackups();
            string msg = restoredSig.IsValid
                ? "已通过" + sourceLabel + "恢复官方原版驱动（SHA256 与 WHQL 数字签名双重校验通过）。"
                : "已通过" + sourceLabel + "恢复原版字节（SHA256 校验通过；签名状态：" + restoredSig.StatusText + "）。";
            AppendLog(logName, "Fallback restore SUCCESS (" + sourceLabel + "): " + msg);
            return OperationResult.Ok(msg);
        }

        public static bool HasAnyPatchResidual(PatchScanResult sc)
        {
            if (sc == null) return false;
            if (sc.State == PatchScanState.Patched || sc.State == PatchScanState.Corrupted)
                return true;
            if (sc.CrashFix != null && sc.CrashFix.AlreadyPatched)
                return true;
            if (sc.LiteModel != null && sc.LiteModel.AlreadyPatched)
                return true;
            if (sc.CybomanExact != null && (sc.CybomanExact.AlreadyPatched || sc.CybomanExact.PartialOrMismatch))
                return true;
            if (sc.QualityNativeAa != null && sc.QualityNativeAa.AlreadyPatched)
                return true;
            return false;
        }

        private static bool IsGpuPatchedOrCorrupted(AmdGpuInfo gpu)
        {
            return gpu != null &&
                HasAnyPatchResidual(gpu.Scan) &&
                !string.IsNullOrWhiteSpace(gpu.AmdxcffxPath);
        }

        private static bool HasAnyPatchedOrCorruptedGpu(List<AmdGpuInfo> activeGpus)
        {
            if (activeGpus == null) return false;
            for (int i = 0; i < activeGpus.Count; i++)
            {
                if (IsGpuPatchedOrCorrupted(activeGpus[i]))
                    return true;
            }
            return false;
        }

        private static AmdGpuInfo FindMatchingActiveGpu(List<AmdGpuInfo> activeGpus, AmdGpuInfo preferredGpu)
        {
            if (activeGpus == null || preferredGpu == null) return null;
            if (!string.IsNullOrWhiteSpace(preferredGpu.PnpDeviceId))
            {
                for (int i = 0; i < activeGpus.Count; i++)
                {
                    if (string.Equals(activeGpus[i].PnpDeviceId, preferredGpu.PnpDeviceId, StringComparison.OrdinalIgnoreCase))
                        return activeGpus[i];
                }
            }
            if (!string.IsNullOrWhiteSpace(preferredGpu.AmdxcffxPath))
            {
                string prefFull = Path.GetFullPath(preferredGpu.AmdxcffxPath);
                for (int i = 0; i < activeGpus.Count; i++)
                {
                    if (!string.IsNullOrWhiteSpace(activeGpus[i].AmdxcffxPath) &&
                        string.Equals(Path.GetFullPath(activeGpus[i].AmdxcffxPath), prefFull, StringComparison.OrdinalIgnoreCase))
                    {
                        return activeGpus[i];
                    }
                }
            }
            return null;
        }

        private static OperationResult TryRestoreSpecificPathFromDiscoveredBackup(string logName, string targetPath, int maxRetrySeconds, string reasonTag, List<AmdGpuInfo> activeGpus = null)
        {
            if (string.IsNullOrWhiteSpace(targetPath))
                return OperationResult.Fail("未定位到目标驱动文件路径，无法执行恢复。");

            string fullTarget = Path.GetFullPath(targetPath);
            string backupFull = FindMatchingSignedOriginalBackup(fullTarget);
            if (string.IsNullOrEmpty(backupFull) || !File.Exists(backupFull))
            {
                // IMPORTANT: Do NOT disarm boot task while driver is still patched or corrupted!
                AppendLog(logName, string.Format("Restore failed ({0}): no matching signed original backup found for {1}", reasonTag, fullTarget));
                return OperationResult.Fail(
                    "未找到适用于当前显卡的原版备份文件。\n\n" +
                    "常见原因：曾在压缩包内直接运行、删除了旧版文件夹，或原版备份目录被清理。\n\n" +
                    "解决方法：\n" +
                    "1. 若电脑中仍保留旧版原备份文件（amdxcffx64.*.orig.dll），可手动选择它恢复；\n" +
                    "2. 若已彻底删除备份，请重新运行一次 AMD 官方驱动安装包覆盖安装即可恢复原版。");
            }

            AppendLog(logName, string.Format("Auto-discovered signed original backup ({0}): {1} -> {2}", reasonTag, backupFull, fullTarget));
            string label = backupFull.StartsWith(@"C:\AMD", StringComparison.OrdinalIgnoreCase)
                ? "本机 C:\\AMD 官方安装缓存"
                : "本地 WHQL 签名原版备份";
            int unusedCleaned;
            return ExecuteFallbackRestoreWithBackup(logName, fullTarget, backupFull, maxRetrySeconds, label, out unusedCleaned, activeGpus);
        }

        private static OperationResult TryRestoreFromDiscoveredBackup(string logName, List<AmdGpuInfo> activeGpus, int maxRetrySeconds, AmdGpuInfo preferredGpu = null)
        {
            AmdGpuInfo brokenOrPatchedGpu = null;
            AmdGpuInfo freshPreferred = FindMatchingActiveGpu(activeGpus, preferredGpu);
            if (IsGpuPatchedOrCorrupted(freshPreferred))
            {
                brokenOrPatchedGpu = freshPreferred;
            }
            else if (activeGpus != null)
            {
                foreach (var g in activeGpus)
                {
                    if (IsGpuPatchedOrCorrupted(g))
                    {
                        brokenOrPatchedGpu = g;
                        break;
                    }
                }
            }

            if (brokenOrPatchedGpu == null)
            {
                DisarmBootRecoveryTask();
                return OperationResult.Ok("当前驱动文件已是官方原版，无需恢复（已清理残留保护状态）。");
            }

            return TryRestoreSpecificPathFromDiscoveredBackup(logName, brokenOrPatchedGpu.AmdxcffxPath, maxRetrySeconds, "discovered-backup", activeGpus);
        }

        private static void SweepRemainingPatchedGpus(string logName, List<AmdGpuInfo> allGpus, string alreadyRestoredPath, int maxRetrySeconds)
        {
            if (allGpus == null) return;
            var handled = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (!string.IsNullOrWhiteSpace(alreadyRestoredPath))
            {
                try { handled.Add(Path.GetFullPath(alreadyRestoredPath)); } catch { }
            }
            for (int i = 0; i < allGpus.Count; i++)
            {
                var g = allGpus[i];
                if (!IsGpuPatchedOrCorrupted(g)) continue;
                string full;
                try { full = Path.GetFullPath(g.AmdxcffxPath); } catch { continue; }
                if (!handled.Add(full)) continue;
                AppendLog(logName, "Sweeping additional patched/corrupted AMD driver path (e.g. legacy iGPU): " + full);
                TryRestoreSpecificPathFromDiscoveredBackup(logName, full, maxRetrySeconds, "sweep-remaining-gpu", allGpus);
            }
        }

        public static OperationResult RestoreOriginal(bool isBootRecover, int maxRetrySeconds = 0, AmdGpuInfo preferredGpu = null)
        {
            string logName = isBootRecover ? "boot_recover.log" : "guard.log";
            var state = LoadState();
            // Include filtered integrated GPUs during restore so any legacy v1.5.1 iGPU patch can also be cleaned automatically
            var activeGpus = DiscoverAmdGpus(includeIntegrated: true);

            if (state == null || string.IsNullOrWhiteSpace(state.TargetPath))
            {
                var discRes = TryRestoreFromDiscoveredBackup(logName, activeGpus, maxRetrySeconds, preferredGpu);
                if (discRes.Success)
                    SweepRemainingPatchedGpus(logName, activeGpus, null, maxRetrySeconds);
                return discRes;
            }

            // Fix A: When the user explicitly selected a Patched/Corrupted GPU whose DLL differs from guard_state.json
            // (e.g. dual AMD iGPU + dGPU systems), restore the selected GPU directly instead of checking the wrong card.
            AmdGpuInfo freshPreferred = FindMatchingActiveGpu(activeGpus, preferredGpu);
            if (IsGpuPatchedOrCorrupted(freshPreferred) &&
                !string.Equals(Path.GetFullPath(freshPreferred.AmdxcffxPath), Path.GetFullPath(state.TargetPath), StringComparison.OrdinalIgnoreCase))
            {
                AppendLog(logName, "Selected GPU path differs from guard_state.json; restoring selected GPU directly: " + freshPreferred.AmdxcffxPath + " (state=" + state.TargetPath + ")");
                var selRes = TryRestoreSpecificPathFromDiscoveredBackup(logName, freshPreferred.AmdxcffxPath, maxRetrySeconds, "selected-gpu-mismatch", activeGpus);
                if (selRes.Success)
                    SweepRemainingPatchedGpus(logName, activeGpus, freshPreferred.AmdxcffxPath, maxRetrySeconds);
                return selRes;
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
                if (HasAnyPatchedOrCorruptedGpu(activeGpus))
                {
                    AppendLog(logName, "Driver update detected on state GPU, but an active AMD GPU is still Patched/Corrupted; routing to discovered backup restore.");
                    return TryRestoreFromDiscoveredBackup(logName, activeGpus, maxRetrySeconds, preferredGpu);
                }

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
                state.LastAutoRecoveredUtc = "";
                SaveState(state);
                DisarmBootRecoveryTask();
                return OperationResult.Ok("检测到显卡驱动已更新至新版本（" + matchedActive.ShownDriverVersion + "），当前新版驱动为官方原版且数字签名有效，已安全保留新驱动并清理旧状态。");
            }

            if (driverUpdated && matchedActive.Scan != null && matchedActive.Scan.State == PatchScanState.Patched)
            {
                return TryRestoreFromDiscoveredBackup(logName, activeGpus, maxRetrySeconds, preferredGpu);
            }

            string targetPath = state.TargetPath;
            if (!File.Exists(targetPath))
            {
                // Fix C: Do not clear state if another active AMD GPU is still patched/corrupted
                if (HasAnyPatchedOrCorruptedGpu(activeGpus))
                {
                    AppendLog(logName, "state.TargetPath missing, but an active AMD GPU is still Patched/Corrupted; routing to discovered backup restore.");
                    return TryRestoreFromDiscoveredBackup(logName, activeGpus, maxRetrySeconds, preferredGpu);
                }
                state.PendingRecovery = false;
                state.BootTaskArmed = false;
                state.LastAutoRecoveredUtc = "";
                SaveState(state);
                DisarmBootRecoveryTask();
                return OperationResult.Ok("旧驱动路径已不存在（可能已被驱动更新清理），已清理恢复状态。");
            }

            string currentIntegrityErr;
            bool currentIntact = ValidatePe64FileIntegrity(targetPath, out currentIntegrityErr);
            if (!currentIntact)
            {
                AppendLog(logName, "Target DLL is corrupted: " + targetPath + " (" + currentIntegrityErr + "). Searching signed original backup...");
                return TryRestoreSpecificPathFromDiscoveredBackup(logName, targetPath, maxRetrySeconds, "corrupted-target", activeGpus);
            }

            string currentSha = ComputeSha256(targetPath);
            if (string.Equals(currentSha, state.OriginalSha256, StringComparison.OrdinalIgnoreCase))
            {
                // Fix B: Verify no patch residuals remain (and check WHQL signature) to prevent polluted OriginalSha256 restore loops
                var sigCheck = NativeWin32.VerifyFileSignature(targetPath);
                var scanCheck = ScanAmdxcffx(targetPath);
                bool hasResidual = scanCheck == null || HasAnyPatchResidual(scanCheck);

                if (hasResidual)
                {
                    AppendLog(logName, string.Format(
                        "GuardState OriginalSha256 matches target, BUT target still has patch residuals/corruption (Sig={0}, Scan={1}). Falling back to signed backup discovery.",
                        sigCheck != null && sigCheck.IsValid,
                        scanCheck != null ? scanCheck.State.ToString() : "null"));
                    var resPolluted = TryRestoreSpecificPathFromDiscoveredBackup(logName, targetPath, maxRetrySeconds, "polluted-original-sha", activeGpus);
                    if (resPolluted.Success)
                        SweepRemainingPatchedGpus(logName, activeGpus, targetPath, maxRetrySeconds);
                    return resPolluted;
                }

                // If clean of residuals yet unsigned, upgrade to matching signed WHQL original backup if one exists
                if (sigCheck == null || !sigCheck.IsValid)
                {
                    string whqlBackup = FindMatchingSignedOriginalBackup(targetPath);
                    if (!string.IsNullOrEmpty(whqlBackup))
                    {
                        AppendLog(logName, "Target matches OriginalSha256 without residuals, upgrading unsigned file to discovered WHQL backup: " + whqlBackup);
                        var resWhql = TryRestoreSpecificPathFromDiscoveredBackup(logName, targetPath, maxRetrySeconds, "unsigned-original-upgrade", activeGpus);
                        if (resWhql.Success)
                            SweepRemainingPatchedGpus(logName, activeGpus, targetPath, maxRetrySeconds);
                        return resWhql;
                    }
                }

                // Even if state.TargetPath is clean, check if another AMD GPU on this machine still has a patched/corrupted DLL
                bool otherCardNeedsRestore = false;
                string targetFull = Path.GetFullPath(targetPath);
                foreach (var g in activeGpus)
                {
                    if (IsGpuPatchedOrCorrupted(g) &&
                        !string.Equals(Path.GetFullPath(g.AmdxcffxPath), targetFull, StringComparison.OrdinalIgnoreCase))
                    {
                        otherCardNeedsRestore = true;
                        break;
                    }
                }
                if (otherCardNeedsRestore)
                {
                    AppendLog(logName, "state.TargetPath is clean, but another AMD GPU is still Patched/Corrupted. Switching to discovered backup restore.");
                    var resOther = TryRestoreFromDiscoveredBackup(logName, activeGpus, maxRetrySeconds, preferredGpu);
                    if (resOther.Success)
                        SweepRemainingPatchedGpus(logName, activeGpus, null, maxRetrySeconds);
                    return resOther;
                }

                // Already original bytes; ensure SDDL & boot task are clean
                if (!string.IsNullOrWhiteSpace(state.OriginalSddl))
                {
                    try { NativeWin32.ApplyFileSddl(targetPath, state.OriginalSddl); } catch { }
                }
                state.PendingRecovery = false;
                state.BootTaskArmed = false;
                if (!isBootRecover) state.LastAutoRecoveredUtc = "";
                SaveState(state);
                DisarmBootRecoveryTask();
                AppendLog(logName, "Target verified as clean original. Disarmed boot task.");
                return OperationResult.Ok("当前驱动文件已是官方原版（SHA256 与完整性核验通过），已清理保护状态。");
            }

            if (!string.IsNullOrWhiteSpace(state.PatchedSha256) &&
                !string.Equals(currentSha, state.PatchedSha256, StringComparison.OrdinalIgnoreCase))
            {
                // File changed externally or across patch modes: if already valid signed WHQL original, clean state;
                // otherwise try matching WHQL signed backup instead of locking the user out!
                var sigNow = NativeWin32.VerifyFileSignature(targetPath);
                if (sigNow.IsValid && !HasAnyPatchResidual(ScanAmdxcffx(targetPath)))
                {
                    SweepRemainingPatchedGpus(logName, activeGpus, targetPath, maxRetrySeconds);
                    state.PendingRecovery = false;
                    state.BootTaskArmed = false;
                    state.LastAutoRecoveredUtc = "";
                    SaveState(state);
                    DisarmBootRecoveryTask();
                    return OperationResult.Ok("当前驱动文件已更新为官方有效签名版本，已拒绝使用旧备份覆盖并清理状态。");
                }
                AppendLog(logName, "PatchedSha256 mismatch on unsigned/patched target; attempting WHQL signed original backup discovery.");
                var resMis = TryRestoreSpecificPathFromDiscoveredBackup(logName, targetPath, maxRetrySeconds, "patched-sha-mismatch", activeGpus);
                if (resMis.Success)
                    SweepRemainingPatchedGpus(logName, activeGpus, targetPath, maxRetrySeconds);
                return resMis;
            }

            string backupFull = ResolveBackupPath(state.BackupRelPath);
            string backupIntegrityErr = "";
            bool backupIntact = !string.IsNullOrEmpty(backupFull) && File.Exists(backupFull) &&
                ValidatePe64FileIntegrity(backupFull, out backupIntegrityErr);
            if (!backupIntact)
            {
                AppendLog(logName, "Recorded backup missing/corrupted: " + (backupFull ?? "") + " (" + backupIntegrityErr + "). Searching signed original backup...");
                var resMissingBk = TryRestoreSpecificPathFromDiscoveredBackup(logName, targetPath, maxRetrySeconds, "recorded-backup-missing", activeGpus);
                if (resMissingBk.Success)
                    SweepRemainingPatchedGpus(logName, activeGpus, targetPath, maxRetrySeconds);
                return resMissingBk;
            }

            string backupSha = ComputeSha256(backupFull);
            if (!string.Equals(backupSha, state.OriginalSha256, StringComparison.OrdinalIgnoreCase))
            {
                AppendLog(logName, "Recorded backup SHA256 differs from state.OriginalSha256; falling back to WHQL signed backup discovery.");
                var resBkSha = TryRestoreSpecificPathFromDiscoveredBackup(logName, targetPath, maxRetrySeconds, "backup-sha-mismatch", activeGpus);
                if (resBkSha.Success)
                    SweepRemainingPatchedGpus(logName, activeGpus, targetPath, maxRetrySeconds);
                return resBkSha;
            }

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
                RestoreFileBytesAndSddl(targetPath, backupFull, state.OriginalSddl, state.OriginalSha256);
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
            SweepRemainingPatchedGpus(logName, activeGpus, targetPath, maxRetrySeconds);
            state.PendingRecovery = false;
            state.BootTaskArmed = false;
            state.LastAutoRecoveredUtc = isBootRecover ? DateTime.UtcNow.ToString("o") : "";
            SaveState(state);
            DisarmBootRecoveryTask();

            string msg = restoredSig.IsValid
                ? "已恢复官方原版驱动与原始系统权限（SHA256 与 WHQL 数字签名双重校验通过）。"
                : "已恢复原版文件字节与权限（SHA256 校验通过；签名状态：" + restoredSig.StatusText + "）。";

            AppendLog(logName, "Restore SUCCESS: " + msg);
            return OperationResult.Ok(msg);
        }

        private static void RestoreFileBytesAndSddl(string targetPath, string backupFull, string originalSddl, string expectedSha256 = null)
        {
            CopyFileAtomicallyToDriverFile(targetPath, backupFull, expectedSha256, originalSddl);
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
                    bool nonRsa4096Risk = false;
                    if (vendorCandidate)
                    {
                        if (sig.PublicKeyEncodedBytes > 0 && sig.PublicKeyEncodedBytes != 0x21B)
                            nonRsa4096Risk = true;
                        else if (sig.PublicKeyEncodedBytes == 0 && sig.PublicKeySizeBits > 0 && sig.PublicKeySizeBits != 4096)
                            nonRsa4096Risk = true;
                    }

                    string verdict;
                    if (!sig.IsValid)
                        verdict = "无有效签名 / 已被修改（可能被驱动拦截）";
                    else if (isAmd)
                        verdict = "AMD 官方签名（驱动原生识别，通常无需本工具）";
                    else if (nonRsa4096Risk)
                        verdict = string.Format("厂商自签名 FSR 3.1（注意：签名公钥非 RSA-4096 / {0}B，可能被驱动 P2 前置长度校验拦截）", sig.PublicKeyEncodedBytes > 0 ? sig.PublicKeyEncodedBytes.ToString() : (sig.PublicKeySizeBits + "bit"));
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
                        IsVendorSignedCandidate = vendorCandidate,
                        PublicKeyBits = sig.PublicKeySizeBits,
                        IsNonRsa4096Risk = nonRsa4096Risk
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
                    ? "已开启 FSR 4 超分水印（MLSR-WATERMARK=1）。完全不修改游戏文件；请重启游戏启动器与游戏，开启 FSR 后即可看到当前模型标识（如 FSR4 / FS4C / FSR4-i8-2 / FSR4-C8-2 / FSR4-C8 / FSR4L-i8）。"
                    : "已关闭 FSR 4 超分水印（已彻底移除 MLSR-WATERMARK）。重启游戏后水印消失。");
            }
            catch (Exception ex)
            {
                return OperationResult.Fail("修改超分水印环境变量失败：" + ex.Message);
            }
        }

        // ==================== Windows 11 Smart App Control (Read-Only Detection) ====================
        public static SmartAppControlState GetSmartAppControlState()
        {
            try
            {
                using (var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\CI\Policy"))
                {
                    if (key == null) return SmartAppControlState.NotApplicable;
                    object val = key.GetValue("VerifiedAndReputablePolicyState");
                    if (val == null) return SmartAppControlState.NotApplicable;
                    int iv = Convert.ToInt32(val);
                    if (iv == 1) return SmartAppControlState.On;
                    if (iv == 2) return SmartAppControlState.Evaluation;
                    if (iv == 0) return SmartAppControlState.Off;
                }
            }
            catch { }
            return SmartAppControlState.NotApplicable;
        }

        public static string DescribeSmartAppControlState(SmartAppControlState st)
        {
            switch (st)
            {
                case SmartAppControlState.On: return "已开启（会拦截未签名 amdxcffx64.dll）";
                case SmartAppControlState.Evaluation: return "评估模式";
                case SmartAppControlState.Off: return "已关闭";
                default: return "未启用 / 不适用";
            }
        }

        // ==================== AMD Driver-Level FSR 4 Override (UMD\FsrOverride) ====================
        private static string ResolveGpuClassSubKey(string pnpDeviceId)
        {
            if (string.IsNullOrWhiteSpace(pnpDeviceId)) return "";
            try
            {
                using (var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\" + pnpDeviceId))
                {
                    if (key == null) return "";
                    return (Convert.ToString(key.GetValue("Driver")) ?? "").Trim();
                }
            }
            catch
            {
                return "";
            }
        }

        public static FsrOverrideState GetGpuFsrOverrideState(AmdGpuInfo gpu, out string umdKeyPath)
        {
            umdKeyPath = "";
            if (gpu == null || string.IsNullOrWhiteSpace(gpu.PnpDeviceId))
                return FsrOverrideState.Unknown;

            string sub = ResolveGpuClassSubKey(gpu.PnpDeviceId);
            if (string.IsNullOrWhiteSpace(sub))
                return FsrOverrideState.Unknown;

            umdKeyPath = @"SYSTEM\CurrentControlSet\Control\Class\" + sub + @"\UMD";
            try
            {
                using (var key = Registry.LocalMachine.OpenSubKey(umdKeyPath))
                {
                    if (key == null) return FsrOverrideState.Missing;
                    object val = key.GetValue("FsrOverride");
                    if (val == null) return FsrOverrideState.Missing;

                    byte[] bytes = val as byte[];
                    if (bytes != null)
                    {
                        if (bytes.Length == 0) return FsrOverrideState.Unknown;
                        if (bytes[0] == (byte)'1' || bytes[0] == 1) return FsrOverrideState.Enabled;
                        if (bytes[0] == (byte)'0' || bytes[0] == 0) return FsrOverrideState.Disabled;
                        return FsrOverrideState.Unknown;
                    }

                    string strVal = val as string;
                    if (strVal != null)
                    {
                        string trimmed = strVal.Trim('\0', ' ', '\t', '\r', '\n');
                        if (trimmed == "1") return FsrOverrideState.Enabled;
                        if (trimmed == "0") return FsrOverrideState.Disabled;
                        return FsrOverrideState.Unknown;
                    }

                    if (val is int)
                    {
                        int iv = (int)val;
                        if (iv == 1) return FsrOverrideState.Enabled;
                        if (iv == 0) return FsrOverrideState.Disabled;
                    }
                }
            }
            catch
            {
                return FsrOverrideState.Unknown;
            }
            return FsrOverrideState.Unknown;
        }

        public static OperationResult SetGpuFsrOverrideEnabled(AmdGpuInfo gpu, bool enable)
        {
            if (!NativeWin32.IsAdministrator())
                return OperationResult.Fail("需要管理员权限才能修改驱动级 FSR 4 开关（UMD\\FsrOverride）。");
            if (gpu == null || string.IsNullOrWhiteSpace(gpu.PnpDeviceId) ||
                !gpu.PnpDeviceId.StartsWith("PCI\\VEN_1002", StringComparison.OrdinalIgnoreCase))
            {
                return OperationResult.Fail("未选中有效的 AMD 显卡。");
            }

            string sub = ResolveGpuClassSubKey(gpu.PnpDeviceId);
            if (string.IsNullOrWhiteSpace(sub))
                return OperationResult.Fail("未定位到该显卡的注册表驱动键。");

            string umdKeyPath = @"SYSTEM\CurrentControlSet\Control\Class\" + sub + @"\UMD";
            try
            {
                using (var key = Registry.LocalMachine.CreateSubKey(umdKeyPath))
                {
                    if (key == null)
                        return OperationResult.Fail("无法打开注册表写权限：" + umdKeyPath);
                    byte[] payload = enable ? new byte[] { 0x31, 0x00 } : new byte[] { 0x30, 0x00 };
                    key.SetValue("FsrOverride", payload, RegistryValueKind.Binary);
                }
                AppendLog("guard.log", string.Format("SetGpuFsrOverrideEnabled({0}, {1}) -> {2}", gpu.DisplayName, enable, sub));
                return OperationResult.Ok(enable
                    ? "已开启驱动级 FSR 4 开关（UMD\\FsrOverride=1）。重启游戏后生效，最小化或仅驱动安装下也可正常触发 FSR 4 升级。"
                    : "已关闭驱动级 FSR 4 开关（UMD\\FsrOverride=0）。重启游戏后生效。");
            }
            catch (Exception ex)
            {
                return OperationResult.Fail("写入 UMD\\FsrOverride 失败：" + ex.Message);
            }
        }

        public static string DescribeFsrOverrideState(FsrOverrideState st)
        {
            switch (st)
            {
                case FsrOverrideState.Enabled: return "已开启";
                case FsrOverrideState.Disabled: return "已关闭";
                case FsrOverrideState.Missing: return "未设置（默认关闭）";
                default: return "未知";
            }
        }

        // ==================== AMD Adrenalin Per-Game Profile User.blb Inspection ====================
        public static string DefaultAdrenalinUserBlbPath
        {
            get
            {
                string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                return Path.Combine(localApp, @"ATI\ACE\APL\User.blb");
            }
        }

        public static UserBlbInspectionResult InspectAdrenalinUserBlb(string customPath = null)
        {
            string path = string.IsNullOrWhiteSpace(customPath) ? DefaultAdrenalinUserBlbPath : customPath;
            var res = new UserBlbInspectionResult { FilePath = path };
            try
            {
                if (!File.Exists(path))
                {
                    res.Exists = false;
                    res.Summary = "未存在 User.blb（无单游戏覆盖冲突）";
                    return res;
                }
                res.Exists = true;

                byte[] data;
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    if (fs.Length > 16 * 1024 * 1024)
                    {
                        res.Summary = string.Format("User.blb 体积异常 ({0:0.0} MB)，跳过解析", fs.Length / (1024.0 * 1024.0));
                        return res;
                    }
                    data = new byte[fs.Length];
                    int readTotal = 0;
                    while (readTotal < data.Length)
                    {
                        int n = fs.Read(data, readTotal, data.Length - readTotal);
                        if (n <= 0) break;
                        readTotal += n;
                    }
                }

                if (data.Length < 0x60 || data[0] != (byte)'B' || data[1] != (byte)'W' || data[2] != (byte)'J' || data[3] != (byte)'E')
                {
                    res.Summary = "User.blb 非 BWJE 格式或已损坏";
                    return res;
                }

                const int baseOff = 0x60;
                uint s4qOff = BitConverter.ToUInt32(data, 0x28 + 4 * 8);
                uint s4qCnt = BitConverter.ToUInt32(data, 0x28 + 4 * 8 + 4);
                long s4Start = baseOff + (long)s4qOff * 8L;
                long s4End = s4Start + (long)s4qCnt * 8L;

                if (s4Start >= baseOff && s4End <= data.Length && s4End > s4Start)
                {
                    res.ParsedOk = true;
                    long off = s4Start;
                    while (off + 32 <= s4End)
                    {
                        uint nameQOff = BitConverter.ToUInt32(data, (int)off + 4);
                        uint nameByteLen = BitConverter.ToUInt32(data, (int)off + 8);
                        uint kvBytes = BitConverter.ToUInt32(data, (int)off + 24);
                        uint kvCnt = BitConverter.ToUInt32(data, (int)off + 28);

                        if (kvCnt > 20000 || off + 32 + kvBytes > s4End)
                            break;

                        string profileName = "未知配置";
                        long nameByteOff = baseOff + (long)nameQOff * 8L;
                        if (nameByteLen > 0 && nameByteLen <= 1024 && nameByteOff >= baseOff && nameByteOff + nameByteLen <= data.Length)
                        {
                            try
                            {
                                string decoded = Encoding.Unicode.GetString(data, (int)nameByteOff, (int)nameByteLen).Trim('\0', ' ');
                                if (!string.IsNullOrWhiteSpace(decoded)) profileName = decoded;
                            }
                            catch { }
                        }

                        long koff = off + 32;
                        long kend = Math.Min(s4End, koff + kvBytes);
                        for (uint i = 0; i < kvCnt; i++)
                        {
                            if (koff + 20 > kend) break;
                            int kLen = 0;
                            while (kLen < 16 && data[koff + kLen] != 0) kLen++;
                            string key = Encoding.ASCII.GetString(data, (int)koff, kLen);
                            uint vlen = BitConverter.ToUInt32(data, (int)koff + 16);
                            long step = ((long)vlen + 0x1BL) & ~7L;
                            if (step < 24 || koff + step > kend) break;

                            if (string.Equals(key, "FsrOverride", StringComparison.OrdinalIgnoreCase))
                            {
                                string val = "";
                                if (vlen > 0 && koff + 20 + vlen <= kend)
                                {
                                    val = Encoding.Unicode.GetString(data, (int)koff + 20, (int)vlen).Trim('\0', ' ');
                                }
                                bool disabled = IsFsrOverrideValueDisabled(val);
                                res.TotalEntries++;
                                if (disabled)
                                {
                                    res.DisabledProfiles.Add(new UserBlbFsrOverrideEntry
                                    {
                                        ProfileName = profileName,
                                        RawValue = val,
                                        IsDisabled = true
                                    });
                                }
                            }
                            koff += step;
                        }

                        long nextOff = kvBytes > 0 ? (off + 32 + kvBytes) : koff;
                        if (nextOff <= off) break;
                        off = nextOff;
                    }
                }

                // Fallback 8-byte aligned scan if structured walk found no FsrOverride entries
                if (res.TotalEntries == 0)
                {
                    byte[] needle = Encoding.ASCII.GetBytes("FsrOverride\0\0\0\0\0");
                    for (int off = baseOff; off + 24 <= data.Length; off += 8)
                    {
                        bool match = true;
                        for (int j = 0; j < needle.Length; j++)
                        {
                            if (data[off + j] != needle[j]) { match = false; break; }
                        }
                        if (!match) continue;
                        uint vlen = BitConverter.ToUInt32(data, off + 16);
                        if (vlen == 0 || vlen > 512 || (vlen % 2) != 0 || off + 20 + vlen > data.Length)
                            continue;
                        string val = Encoding.Unicode.GetString(data, off + 20, (int)vlen).Trim('\0', ' ');
                        if (val.IndexOf("::", StringComparison.Ordinal) < 0)
                            continue;
                        res.ParsedOk = true;
                        res.TotalEntries++;
                        if (IsFsrOverrideValueDisabled(val))
                        {
                            res.DisabledProfiles.Add(new UserBlbFsrOverrideEntry
                            {
                                ProfileName = "配置偏移 0x" + off.ToString("X"),
                                RawValue = val,
                                IsDisabled = true
                            });
                        }
                    }
                }

                if (res.DisabledProfiles.Count > 0)
                {
                    res.Summary = string.Format("检测到 {0} 条单游戏 FsrOverride=0 覆盖（可能静默屏蔽全局开关）", res.DisabledProfiles.Count);
                }
                else if (res.TotalEntries > 0)
                {
                    res.Summary = string.Format("已检查 {0} 条 FsrOverride 配置，无禁用覆盖", res.TotalEntries);
                }
                else
                {
                    res.Summary = res.ParsedOk ? "未发现单游戏 FsrOverride 覆盖项" : "未解析到 FsrOverride 项";
                }
            }
            catch (Exception ex)
            {
                res.Summary = "解析 User.blb 失败：" + ex.Message;
            }
            return res;
        }

        private static bool IsFsrOverrideValueDisabled(string rawVal)
        {
            if (string.IsNullOrWhiteSpace(rawVal)) return false;
            int idx = rawVal.IndexOf("::", StringComparison.Ordinal);
            if (idx < 0) return false;
            string after = rawVal.Substring(idx + 2).Trim();
            var m = Regex.Match(after, @"^(-?\d+)");
            if (!m.Success) return false;
            int parsed;
            return int.TryParse(m.Groups[1].Value, out parsed) && parsed == 0;
        }

        public static OperationResult BackupAndResetAdrenalinUserBlb()
        {
            string path = DefaultAdrenalinUserBlbPath;
            try
            {
                if (!File.Exists(path))
                    return OperationResult.Ok("未检测到 User.blb，无需重置。");

                Directory.CreateDirectory(BackupDir);
                string bakName = "User.blb." + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".bak";
                string bakPath = Path.Combine(BackupDir, bakName);
                File.Copy(path, bakPath, true);
                try
                {
                    File.Delete(path);
                }
                catch (IOException ioEx)
                {
                    return OperationResult.Fail("User.blb 正在被 AMD Adrenalin 占用，已备份至：\n" + bakPath + "\n\n请先完全退出 RadeonSoftware.exe 后重试，或在 Adrenalin →「游戏」中重置对应游戏配置文件。\n(" + ioEx.Message + ")");
                }
                catch (UnauthorizedAccessException uaEx)
                {
                    return OperationResult.Fail("无法删除 User.blb（权限不足或被占用），已备份至：\n" + bakPath + "\n(" + uaEx.Message + ")");
                }

                AppendLog("guard.log", "Reset Adrenalin User.blb -> backup=" + bakPath);
                return OperationResult.Ok("已备份并重置 Adrenalin 单游戏配置（User.blb）。\n备份位置：" + bakPath + "\n\n请重启 AMD Adrenalin 与游戏后测试 FSR 4。");
            }
            catch (Exception ex)
            {
                return OperationResult.Fail("备份或重置 User.blb 失败：" + ex.Message);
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
            sb.AppendLine("CybomanPakLocal: " + LocalCybomanExactPakPath + " (Exists=" + File.Exists(LocalCybomanExactPakPath) + ")");
            sb.AppendLine("CybomanPakCache: " + PersistentCybomanExactPakPath + " (Exists=" + File.Exists(PersistentCybomanExactPakPath) + ")");
            sb.AppendLine("ResolvedPak: " + CybomanExactPakPath + " (Exists=" + File.Exists(CybomanExactPakPath) + ")");
            var sacSt = GetSmartAppControlState();
            sb.AppendLine("BootTaskArmed: " + IsBootRecoveryTaskArmed() + " | TdrDelay: " + GetTdrDelaySeconds() + "s | WuBlocked: " + CheckDriverAutoUpdateStatus().WuDriverUpdatesBlocked + " | Watermark: " + IsFsr4WatermarkEnabled() + " | SmartAppControl: " + sacSt + " (" + DescribeSmartAppControlState(sacSt) + ")");
            var blbRes = InspectAdrenalinUserBlb();
            sb.AppendLine("AdrenalinUserBlb: Exists=" + blbRes.Exists + " | Parsed=" + blbRes.ParsedOk + " | Entries=" + blbRes.TotalEntries + " | Disabled=" + blbRes.DisabledProfiles.Count + " | " + blbRes.Summary);
            for (int bi = 0; bi < blbRes.DisabledProfiles.Count; bi++)
            {
                var ent = blbRes.DisabledProfiles[bi];
                sb.AppendLine("  - UserBlbDisabled: " + ent.ProfileName + " => " + ent.RawValue);
            }

            var state = LoadState();
            sb.AppendLine("GuardState: " + (state == null ? "NONE" : string.Format("Pending={0}, Target={1}, Backup={2}, PatchedAt={3}",
                state.PendingRecovery, state.TargetPath, state.BackupRelPath, state.PatchedAtUtc)));

            var spoofRec = GpuSpoofEngine.LoadSpoofRecord();
            sb.AppendLine("GpuSpoofRecord: " + (spoofRec == null ? "NONE" : string.Format("{0} -> {1} ({2})",
                spoofRec.OriginalInfName, spoofRec.SpoofedName, spoofRec.PnpDeviceId)));

            var gpus = cachedGpus ?? DiscoverAmdGpus(includeIntegrated: false);
            sb.AppendLine("AMD Discrete GPUs (" + gpus.Count + "):");
            foreach (var g in gpus)
            {
                var sp = GpuSpoofEngine.InspectGpu(g);
                sb.AppendLine("  - Display: " + g.DisplayName + " | OrigHW: " + (sp.OriginalHardwareName ?? "?") + " | SpoofState: " + sp.State);
                if (sp.State != GpuSpoofState.Original)
                {
                    sb.AppendLine(string.Format("    SpoofDiag: InfPath={0} | MatchingId={1} | DevDesc={2} | DrvDesc={3} | AdapterStr={4}",
                        sp.InfPath ?? "",
                        sp.MatchingDeviceId ?? "",
                        sp.RawDeviceDesc ?? "",
                        sp.RawDriverDesc ?? "",
                        sp.RawAdapterString ?? ""));
                }
                sb.AppendLine("    PNP: " + g.PnpDeviceId + " | iGPU=" + g.IsLikelyIntegrated + " | Status=" + g.Status + " | Driver=" + g.ShownDriverVersion + " (" + g.DriverVersion + ")");
                string umdPath;
                var fsrOvr = GetGpuFsrOverrideState(g, out umdPath);
                sb.AppendLine("    FsrOverride: " + fsrOvr + " | " + DescribeFsrOverrideState(fsrOvr) + (string.IsNullOrEmpty(umdPath) ? "" : (" [" + umdPath + "]")));
                sb.AppendLine(string.Format("    DLL: {0} | v{1} | Size={2:0.00} MB ({3} bytes) | SHA256={4}",
                    g.AmdxcffxPath,
                    g.FileVersion,
                    g.FileSize / (1024.0 * 1024.0),
                    g.FileSize,
                    string.IsNullOrEmpty(g.Sha256) ? "NONE" : g.Sha256.Substring(0, Math.Min(16, g.Sha256.Length))));
                sb.AppendLine("    Sig: Valid=" + (g.Signature != null && g.Signature.IsValid) + " (" + (g.Signature != null ? g.Signature.StatusText : "") + ")");
                sb.AppendLine("    Scan: " + (g.Scan != null ? (g.Scan.State + " | " + g.Scan.Message) : "null"));
                if (g.Scan != null && g.Scan.CrashFix != null)
                    sb.AppendLine("    CrashFix: Avail=" + g.Scan.CrashFix.Available + " | Patched=" + g.Scan.CrashFix.AlreadyPatched);
                if (g.Scan != null && g.Scan.LiteModel != null)
                    sb.AppendLine("    Fsr4Lite: Avail=" + g.Scan.LiteModel.Available + " | Patched=" + g.Scan.LiteModel.AlreadyPatched + " | " + g.Scan.LiteModel.StatusSummary);
                if (g.Scan != null && g.Scan.CybomanExact != null)
                    sb.AppendLine("    CybomanExact: Pak=" + g.Scan.CybomanExact.PakPresent + " | Arch=" + g.Scan.CybomanExact.TargetArch + " | Avail=" + g.Scan.CybomanExact.Available + " | Patched=" + g.Scan.CybomanExact.AlreadyPatched + " | " + g.Scan.CybomanExact.StatusSummary);
                if (g.Scan != null && g.Scan.QualityNativeAa != null)
                    sb.AppendLine(string.Format("    QualityNativeAa: Avail={0} | Patched={1} | Custom={2} | AllModes={3} | Pct={4}% | Ratio={5:0.00}x | {6}",
                        g.Scan.QualityNativeAa.Available,
                        g.Scan.QualityNativeAa.AlreadyPatched,
                        g.Scan.QualityNativeAa.SupportsCustomRatios,
                        g.Scan.QualityNativeAa.AllModesPatched,
                        g.Scan.QualityNativeAa.ActivePercent > 0 ? g.Scan.QualityNativeAa.ActivePercent : ScaleRatioToPercent(g.Scan.QualityNativeAa.ActiveRatio > 0f ? g.Scan.QualityNativeAa.ActiveRatio : 1.5f),
                        g.Scan.QualityNativeAa.ActiveRatio > 0f ? g.Scan.QualityNativeAa.ActiveRatio : 1.5f,
                        g.Scan.QualityNativeAa.StatusSummary));
            }

            try
            {
                var allWithIgpus = DiscoverAmdGpus(includeIntegrated: true);
                var igpus = new List<AmdGpuInfo>();
                for (int i = 0; i < allWithIgpus.Count; i++)
                {
                    if (allWithIgpus[i].IsLikelyIntegrated)
                        igpus.Add(allWithIgpus[i]);
                }
                if (igpus.Count > 0)
                {
                    sb.AppendLine("Filtered AMD Integrated GPUs (" + igpus.Count + ", auto-hidden in UI):");
                    for (int i = 0; i < igpus.Count; i++)
                    {
                        var ig = igpus[i];
                        sb.AppendLine(string.Format("  - {0} ({1}) | Driver={2} | DLL={3} | Scan={4}",
                            ig.DisplayName,
                            ig.HardwareDevId,
                            ig.ShownDriverVersion,
                            ig.AmdxcffxPath,
                            ig.Scan != null ? ig.Scan.State.ToString() : "null"));
                    }
                }
            }
            catch { }

            var dxgiList = NativeWin32.QueryDxgiAdapterSummaries();
            if (dxgiList.Count > 0)
            {
                sb.AppendLine("DXGI Adapters (" + dxgiList.Count + "):");
                foreach (string line in dxgiList)
                    sb.AppendLine("  - " + line);
            }

            try
            {
                if (Directory.Exists(BackupDir))
                {
                    string[] bfiles = Directory.GetFiles(BackupDir, "amdxcffx64.*.orig.dll");
                    sb.AppendLine("Backups (" + bfiles.Length + "):");
                    for (int i = 0; i < bfiles.Length; i++)
                    {
                        try
                        {
                            var fi = new FileInfo(bfiles[i]);
                            sb.AppendLine(string.Format("  - {0} ({1} bytes / {2:0.00} MB)", fi.Name, fi.Length, fi.Length / (1024.0 * 1024.0)));
                        }
                        catch { }
                    }
                }
            }
            catch { }

            AppendRecentLogTail(sb, "boot_recover.log", 15);
            AppendRecentLogTail(sb, "guard.log", 25);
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
