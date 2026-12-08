using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace NovaFSR
{
    public enum GpuSpoofState
    {
        Original,
        SpoofedByNovaFsr,
        ModifiedExternally,
        Unsupported
    }

    public class DirectXCacheBackup
    {
        public string RegPath { get; set; }
        public string OriginalDescription { get; set; }
    }

    public class GpuSpoofRecord
    {
        public string PnpDeviceId { get; set; }
        public string HardwareDevId { get; set; }
        public string ClassSubKey { get; set; }           // e.g. {4d36e968-e325-11ce-bfc1-08002be10318}\0000
        public string OriginalInfName { get; set; }
        public string OriginalDriverDesc { get; set; }
        public string OriginalDeviceDesc { get; set; }
        public bool HadFriendlyName { get; set; }
        public string OriginalFriendlyName { get; set; }
        public bool HadAdapterString { get; set; }
        public int OriginalAdapterStringKind { get; set; } // RegistryValueKind as int
        public string OriginalAdapterStringBase64 { get; set; }
        public string OriginalAdapterStringText { get; set; }
        public List<DirectXCacheBackup> DirectXCacheBackups { get; set; }
        public string SpoofedName { get; set; }
        public string ModifiedAtUtc { get; set; }
    }

    public class GpuSpoofStatus
    {
        public GpuSpoofState State { get; set; }
        public string PnpDeviceId { get; set; }
        public string ClassSubKey { get; set; }
        public string OriginalHardwareName { get; set; }
        public string CurrentDisplayName { get; set; }
        public string Summary { get; set; }
        public bool CanSpoof { get; set; }
        public bool CanRestore { get; set; }
        public GpuSpoofRecord Record { get; set; }
    }

    public static class GpuSpoofEngine
    {
        public const string DefaultSpoofTargetName = "AMD Radeon RX 560";
        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 2 * 1024 * 1024 };

        public static string SpoofStateFile
        {
            get { return Path.Combine(DriverEngine.StateDir, "gpu_spoof.json"); }
        }

        public static string SpoofStateBackupFile
        {
            get { return Path.Combine(DriverEngine.StateDir, "gpu_spoof.json.bak"); }
        }

        public static GpuSpoofRecord LoadSpoofRecord()
        {
            string[] candidates = new[] { SpoofStateFile, SpoofStateBackupFile };
            foreach (string path in candidates)
            {
                try
                {
                    if (!File.Exists(path)) continue;
                    string raw = DriverEngine.ReadTextSharedWithRetry(path);
                    if (string.IsNullOrWhiteSpace(raw)) continue;
                    var rec = Json.Deserialize<GpuSpoofRecord>(raw);
                    if (rec != null && !string.IsNullOrWhiteSpace(rec.PnpDeviceId) && !string.IsNullOrWhiteSpace(rec.ClassSubKey))
                        return rec;
                }
                catch (Exception ex)
                {
                    DriverEngine.AppendLog("guard.log", "LoadSpoofRecord failed (" + path + "): " + ex.Message);
                }
            }
            return null;
        }

        private static void SaveSpoofRecord(GpuSpoofRecord rec)
        {
            string json = Json.Serialize(rec);
            DriverEngine.WriteTextAtomicDurable(SpoofStateFile, json);
            try { DriverEngine.WriteTextAtomicDurable(SpoofStateBackupFile, json); } catch { }
        }

        private static void ClearSpoofRecord()
        {
            try { if (File.Exists(SpoofStateFile)) File.Delete(SpoofStateFile); } catch { }
            try { if (File.Exists(SpoofStateBackupFile)) File.Delete(SpoofStateBackupFile); } catch { }
        }

        // ==================== Inspection & External-Modification Detection ====================
        public static GpuSpoofStatus InspectGpu(AmdGpuInfo gpu)
        {
            if (gpu == null || string.IsNullOrWhiteSpace(gpu.PnpDeviceId))
            {
                return new GpuSpoofStatus
                {
                    State = GpuSpoofState.Unsupported,
                    Summary = "未检测到 AMD 独立显卡"
                };
            }

            if (!gpu.PnpDeviceId.StartsWith("PCI\\VEN_1002", StringComparison.OrdinalIgnoreCase))
            {
                return new GpuSpoofStatus
                {
                    State = GpuSpoofState.Unsupported,
                    PnpDeviceId = gpu.PnpDeviceId,
                    CurrentDisplayName = gpu.DisplayName,
                    Summary = "非 AMD PCI 独立显卡（已自动跳过虚拟显卡）"
                };
            }

            if (gpu.IsLikelyIntegrated)
            {
                return new GpuSpoofStatus
                {
                    State = GpuSpoofState.Unsupported,
                    PnpDeviceId = gpu.PnpDeviceId,
                    CurrentDisplayName = gpu.DisplayName,
                    Summary = "当前选中为核显，已自动禁止修改（请在上方选择 AMD 独显）"
                };
            }

            string driverSubKey, enumDeviceDesc, enumFriendlyName;
            if (!ReadEnumFields(gpu.PnpDeviceId, out driverSubKey, out enumDeviceDesc, out enumFriendlyName) ||
                string.IsNullOrWhiteSpace(driverSubKey))
            {
                return new GpuSpoofStatus
                {
                    State = GpuSpoofState.Unsupported,
                    PnpDeviceId = gpu.PnpDeviceId,
                    CurrentDisplayName = gpu.DisplayName,
                    Summary = "未定位到该独显的注册表驱动键"
                };
            }

            string driverDesc, infPath, matchingDevId, adapterStrText;
            RegistryValueKind adapterKind;
            byte[] adapterRawBytes;
            if (!ReadClassFields(driverSubKey, out driverDesc, out infPath, out matchingDevId,
                out adapterStrText, out adapterKind, out adapterRawBytes))
            {
                return new GpuSpoofStatus
                {
                    State = GpuSpoofState.Unsupported,
                    PnpDeviceId = gpu.PnpDeviceId,
                    ClassSubKey = driverSubKey,
                    CurrentDisplayName = gpu.DisplayName,
                    Summary = "无法读取显卡 Class 注册表项"
                };
            }

            string infOriginalName = ResolveOriginalNameFromInf(enumDeviceDesc, infPath, matchingDevId);
            string deviceDescNormalized = ExtractDisplayPart(enumDeviceDesc);
            string friendlyNormalized = ExtractDisplayPart(enumFriendlyName);
            string currentShown = !string.IsNullOrWhiteSpace(driverDesc) ? driverDesc.Trim() : (gpu.DisplayName ?? "").Trim();

            var rec = LoadSpoofRecord();
            bool hasOwnRecord = rec != null &&
                string.Equals(rec.PnpDeviceId, gpu.PnpDeviceId, StringComparison.OrdinalIgnoreCase);

            string groundTruth = !string.IsNullOrWhiteSpace(infOriginalName)
                ? infOriginalName
                : (hasOwnRecord && !string.IsNullOrWhiteSpace(rec.OriginalDriverDesc) ? rec.OriginalDriverDesc : currentShown);

            if (hasOwnRecord)
            {
                bool matchesSpoofed =
                    NameEquals(driverDesc, rec.SpoofedName) ||
                    NameEquals(deviceDescNormalized, rec.SpoofedName) ||
                    NameEquals(friendlyNormalized, rec.SpoofedName) ||
                    NameEquals(gpu.DisplayName, rec.SpoofedName);

                bool matchesOriginal =
                    !string.IsNullOrWhiteSpace(groundTruth) &&
                    NameEquals(driverDesc, groundTruth) &&
                    (string.IsNullOrWhiteSpace(deviceDescNormalized) || NameEquals(deviceDescNormalized, groundTruth)) &&
                    (string.IsNullOrWhiteSpace(friendlyNormalized) || NameEquals(friendlyNormalized, groundTruth));

                if (matchesOriginal)
                {
                    // Driver reinstall or manual restore reverted it back to original
                    ClearSpoofRecord();
                    return new GpuSpoofStatus
                    {
                        State = GpuSpoofState.Original,
                        PnpDeviceId = gpu.PnpDeviceId,
                        ClassSubKey = driverSubKey,
                        OriginalHardwareName = groundTruth,
                        CurrentDisplayName = currentShown,
                        CanSpoof = true,
                        CanRestore = false,
                        Summary = string.Format("硬件原型号：{0}（原版）", groundTruth)
                    };
                }

                if (matchesSpoofed)
                {
                    return new GpuSpoofStatus
                    {
                        State = GpuSpoofState.SpoofedByNovaFsr,
                        PnpDeviceId = gpu.PnpDeviceId,
                        ClassSubKey = driverSubKey,
                        OriginalHardwareName = groundTruth,
                        CurrentDisplayName = rec.SpoofedName,
                        CanSpoof = false,
                        CanRestore = true,
                        Record = rec,
                        Summary = string.Format("已改为 {0}（原型号：{1}）", rec.SpoofedName, groundTruth)
                    };
                }

                return new GpuSpoofStatus
                {
                    State = GpuSpoofState.ModifiedExternally,
                    PnpDeviceId = gpu.PnpDeviceId,
                    ClassSubKey = driverSubKey,
                    OriginalHardwareName = groundTruth,
                    CurrentDisplayName = currentShown,
                    CanSpoof = false,
                    CanRestore = false,
                    Summary = string.Format("检测到型号已被外部工具修改（当前：{0} / 原型号：{1}），请先自行还原", currentShown, groundTruth)
                };
            }

            // No NovaFSR spoof record: check against INF original name & obvious non-AMD spoofs
            bool externallyModified = false;
            if (!string.IsNullOrWhiteSpace(infOriginalName))
            {
                if (!string.IsNullOrWhiteSpace(driverDesc) && !NameEquals(driverDesc, infOriginalName))
                    externallyModified = true;
                if (!string.IsNullOrWhiteSpace(deviceDescNormalized) && !NameEquals(deviceDescNormalized, infOriginalName))
                    externallyModified = true;
                if (!string.IsNullOrWhiteSpace(friendlyNormalized) && !NameEquals(friendlyNormalized, infOriginalName))
                    externallyModified = true;
                if (!string.IsNullOrWhiteSpace(adapterStrText) && !NameEquals(adapterStrText, infOriginalName))
                    externallyModified = true;
                if (!string.IsNullOrWhiteSpace(gpu.DisplayName) && !NameEquals(gpu.DisplayName, infOriginalName))
                    externallyModified = true;
            }
            if (LooksLikeNonAmdBrand(driverDesc) || LooksLikeNonAmdBrand(deviceDescNormalized) ||
                LooksLikeNonAmdBrand(friendlyNormalized) || LooksLikeNonAmdBrand(gpu.DisplayName))
            {
                externallyModified = true;
            }

            if (externallyModified)
            {
                string origLabel = !string.IsNullOrWhiteSpace(infOriginalName) ? infOriginalName : "AMD 独显 (" + gpu.HardwareDevId + ")";
                return new GpuSpoofStatus
                {
                    State = GpuSpoofState.ModifiedExternally,
                    PnpDeviceId = gpu.PnpDeviceId,
                    ClassSubKey = driverSubKey,
                    OriginalHardwareName = origLabel,
                    CurrentDisplayName = currentShown,
                    CanSpoof = false,
                    CanRestore = false,
                    Summary = string.Format("检测到显卡型号已被修改（当前：{0} / 原型号：{1}），请先用原工具还原后再操作", currentShown, origLabel)
                };
            }

            return new GpuSpoofStatus
            {
                State = GpuSpoofState.Original,
                PnpDeviceId = gpu.PnpDeviceId,
                ClassSubKey = driverSubKey,
                OriginalHardwareName = groundTruth,
                CurrentDisplayName = currentShown,
                CanSpoof = true,
                CanRestore = false,
                Summary = string.Format("硬件原型号：{0}（原版未修改）", groundTruth)
            };
        }

        // ==================== Apply Spoof (RX 560) ====================
        public static OperationResult ApplySpoof(AmdGpuInfo gpu, string targetName = DefaultSpoofTargetName)
        {
            if (!NativeWin32.IsAdministrator())
                return OperationResult.Fail("需要管理员权限才能修改显卡型号。");

            if (string.IsNullOrWhiteSpace(targetName))
                targetName = DefaultSpoofTargetName;

            var status = InspectGpu(gpu);
            if (status.State == GpuSpoofState.Unsupported)
                return OperationResult.Fail(status.Summary);
            if (status.State == GpuSpoofState.SpoofedByNovaFsr)
                return OperationResult.Fail("该显卡已通过本工具修改为 " + status.CurrentDisplayName + "，请先还原后再修改。");
            if (status.State == GpuSpoofState.ModifiedExternally)
                return OperationResult.Fail("检测到您已修改过显卡型号（当前：" + status.CurrentDisplayName + "，硬件原型号：" + status.OriginalHardwareName + "）。\n为防止冲突，请先自行使用原工具还原后再使用本功能。");

            // Never overwrite an existing un-restored backup record
            var existingRec = LoadSpoofRecord();
            if (existingRec != null && !string.Equals(existingRec.PnpDeviceId, gpu.PnpDeviceId, StringComparison.OrdinalIgnoreCase))
            {
                return OperationResult.Fail("本地已存在另一张显卡的未还原型号记录，请先还原原显卡型号。");
            }

            string driverSubKey, enumDeviceDesc, enumFriendlyName;
            if (!ReadEnumFields(gpu.PnpDeviceId, out driverSubKey, out enumDeviceDesc, out enumFriendlyName))
                return OperationResult.Fail("无法读取目标显卡的 Enum 注册表信息。");

            string driverDesc, infPath, matchingDevId, adapterStrText;
            RegistryValueKind adapterKind;
            byte[] adapterRawBytes;
            if (!ReadClassFields(driverSubKey, out driverDesc, out infPath, out matchingDevId,
                out adapterStrText, out adapterKind, out adapterRawBytes))
                return OperationResult.Fail("无法读取目标显卡的 Class 注册表信息。");

            var dxBackups = FindMatchingDirectXCacheEntries(gpu.HardwareDevId);
            var rec = new GpuSpoofRecord
            {
                PnpDeviceId = gpu.PnpDeviceId,
                HardwareDevId = gpu.HardwareDevId,
                ClassSubKey = driverSubKey,
                OriginalInfName = status.OriginalHardwareName,
                OriginalDriverDesc = driverDesc ?? "",
                OriginalDeviceDesc = enumDeviceDesc ?? "",
                HadFriendlyName = enumFriendlyName != null,
                OriginalFriendlyName = enumFriendlyName ?? "",
                HadAdapterString = adapterKind != RegistryValueKind.Unknown,
                OriginalAdapterStringKind = (int)adapterKind,
                OriginalAdapterStringBase64 = adapterRawBytes != null ? Convert.ToBase64String(adapterRawBytes) : "",
                OriginalAdapterStringText = adapterStrText ?? "",
                DirectXCacheBackups = dxBackups,
                SpoofedName = targetName,
                ModifiedAtUtc = DateTime.UtcNow.ToString("o")
            };

            bool mutated = false;
            try
            {
                SaveSpoofRecord(rec);

                using (var clsKey = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\" + driverSubKey, writable: true))
                {
                    if (clsKey == null)
                        throw new InvalidOperationException("无法打开注册表写权限：" + driverSubKey);

                    clsKey.SetValue("DriverDesc", targetName, RegistryValueKind.String);
                    mutated = true;

                    if (rec.HadAdapterString)
                    {
                        if (adapterKind == RegistryValueKind.Binary)
                        {
                            byte[] newBytes = Encoding.Unicode.GetBytes(targetName + "\0");
                            clsKey.SetValue("HardwareInformation.AdapterString", newBytes, RegistryValueKind.Binary);
                        }
                        else
                        {
                            clsKey.SetValue("HardwareInformation.AdapterString", targetName, RegistryValueKind.String);
                        }
                    }
                }

                string fnErr;
                if (!NativeWin32.SetDeviceFriendlyName(gpu.PnpDeviceId, targetName, out fnErr))
                    DriverEngine.AppendLog("guard.log", "SetDeviceFriendlyName warning during spoof: " + fnErr);

                string ddErr;
                if (!NativeWin32.SetDeviceDescription(gpu.PnpDeviceId, targetName, out ddErr))
                    DriverEngine.AppendLog("guard.log", "SetDeviceDescription warning during spoof: " + ddErr);

                UpdateDirectXCacheDescriptions(dxBackups, targetName, "guard.log");

                DriverEngine.AppendLog("guard.log", string.Format("GPU Spoof APPLIED: {0} -> {1} ({2}, DXCache={3})",
                    rec.OriginalInfName, targetName, gpu.PnpDeviceId, dxBackups.Count));

                return OperationResult.Ok(string.Format("已将 {0} 修改为 {1}。",
                    rec.OriginalInfName, targetName));
            }
            catch (Exception ex)
            {
                if (!mutated)
                    ClearSpoofRecord();
                DriverEngine.AppendLog("guard.log", "ApplySpoof failed: " + ex.Message);
                return OperationResult.Fail("修改显卡型号失败：" + ex.Message);
            }
        }

        // ==================== Restore Original GPU Model ====================
        public static OperationResult RestoreSpoof(bool isBootRecover = false)
        {
            string logName = isBootRecover ? "boot_recover.log" : "guard.log";
            var rec = LoadSpoofRecord();
            if (rec == null)
            {
                return OperationResult.Fail("未找到本工具保存的显卡型号修改记录，无需或无法自动还原。");
            }

            if (!NativeWin32.IsAdministrator())
                return OperationResult.Fail("需要管理员权限才能还原显卡型号。");

            try
            {
                using (var clsKey = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\" + rec.ClassSubKey, writable: true))
                {
                    if (clsKey == null)
                        throw new InvalidOperationException("未找到注册表驱动项：" + rec.ClassSubKey);

                    if (!string.IsNullOrEmpty(rec.OriginalDriverDesc))
                        clsKey.SetValue("DriverDesc", rec.OriginalDriverDesc, RegistryValueKind.String);

                    if (rec.HadAdapterString)
                    {
                        var kind = (RegistryValueKind)rec.OriginalAdapterStringKind;
                        if (kind == RegistryValueKind.Binary && !string.IsNullOrEmpty(rec.OriginalAdapterStringBase64))
                        {
                            byte[] origBytes = Convert.FromBase64String(rec.OriginalAdapterStringBase64);
                            clsKey.SetValue("HardwareInformation.AdapterString", origBytes, RegistryValueKind.Binary);
                        }
                        else if (!string.IsNullOrEmpty(rec.OriginalAdapterStringText))
                        {
                            clsKey.SetValue("HardwareInformation.AdapterString", rec.OriginalAdapterStringText, RegistryValueKind.String);
                        }
                    }
                }

                string fnErr;
                // If original FriendlyName was an indirect @oemX.inf string, removing FriendlyName cleanly falls back to DeviceDesc
                // without risking raw "@oem..." text being shown in Device Manager.
                string restoreFriendly = (!rec.HadFriendlyName ||
                    string.IsNullOrWhiteSpace(rec.OriginalFriendlyName) ||
                    rec.OriginalFriendlyName.TrimStart().StartsWith("@"))
                    ? null
                    : rec.OriginalFriendlyName;
                if (!NativeWin32.SetDeviceFriendlyName(rec.PnpDeviceId, restoreFriendly, out fnErr))
                {
                    DriverEngine.AppendLog(logName, "SetDeviceFriendlyName warning during restore: " + fnErr);
                }

                // Restore DeviceDesc to clean original hardware name (never write raw @oem... via SetupAPI)
                string cleanOrigName = !string.IsNullOrWhiteSpace(rec.OriginalInfName)
                    ? rec.OriginalInfName
                    : (!string.IsNullOrWhiteSpace(rec.OriginalDriverDesc)
                        ? rec.OriginalDriverDesc
                        : ExtractDisplayPart(rec.OriginalDeviceDesc));
                if (!string.IsNullOrWhiteSpace(cleanOrigName))
                {
                    string ddErr;
                    if (!NativeWin32.SetDeviceDescription(rec.PnpDeviceId, cleanOrigName, out ddErr))
                        DriverEngine.AppendLog(logName, "SetDeviceDescription warning during restore: " + ddErr);
                }

                RestoreDirectXCacheDescriptions(rec.DirectXCacheBackups, rec.HardwareDevId, cleanOrigName, logName);

                ClearSpoofRecord();
                DriverEngine.AppendLog(logName, string.Format("GPU Spoof RESTORED: {0} ({1})",
                    cleanOrigName, rec.PnpDeviceId));

                return OperationResult.Ok(string.Format("已还原显卡型号为 {0}。",
                    cleanOrigName));
            }
            catch (Exception ex)
            {
                DriverEngine.AppendLog(logName, "RestoreSpoof failed: " + ex.Message);
                return OperationResult.Fail("还原显卡型号失败：" + ex.Message);
            }
        }

        // ==================== Restart GPU Driver / Optional Reboot ====================
        public static OperationResult RestartGpuDriver(string pnpDeviceId)
        {
            if (string.IsNullOrWhiteSpace(pnpDeviceId))
                return OperationResult.Fail("未选中有效的显卡设备。");
            if (!NativeWin32.IsAdministrator())
                return OperationResult.Fail("需要管理员权限才能重启显卡驱动。");

            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "pnputil.exe",
                    Arguments = "/restart-device \"" + pnpDeviceId + "\"",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                using (var p = Process.Start(psi))
                {
                    string stdout = p.StandardOutput.ReadToEnd();
                    string stderr = p.StandardError.ReadToEnd();
                    bool exited = p.WaitForExit(15000);
                    int code = exited ? p.ExitCode : -1;
                    DriverEngine.AppendLog("guard.log", string.Format("pnputil /restart-device exit={0} out={1}", code, (stdout + " " + stderr).Trim()));

                    // Exit code 0 = success; 3010 = ERROR_SUCCESS_REBOOT_REQUIRED
                    if (code == 0)
                        return OperationResult.Ok("显卡驱动已重载完成，型号修改已生效。");
                    if (code == 3010)
                        return OperationResult.Ok("显卡设备正被占用，系统提示需要重启电脑后生效。");
                    return OperationResult.Fail("重启显卡驱动未完成（退出码 " + code + "），建议重启电脑使修改生效。");
                }
            }
            catch (Exception ex)
            {
                return OperationResult.Fail("调用 pnputil 重启显卡驱动失败：" + ex.Message);
            }
        }

        public static OperationResult RebootComputer()
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "shutdown.exe",
                    Arguments = "/r /t 0",
                    UseShellExecute = false,
                    CreateNoWindow = true
                });
                return OperationResult.Ok("正在重启电脑...");
            }
            catch (Exception ex)
            {
                return OperationResult.Fail("触发重启失败：" + ex.Message);
            }
        }

        // ==================== Internal Registry & INF Ground-Truth Helpers ====================
        private static bool ReadEnumFields(string pnpDeviceId, out string driverSubKey, out string deviceDesc, out string friendlyName)
        {
            driverSubKey = "";
            deviceDesc = "";
            friendlyName = null;
            try
            {
                using (var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\" + pnpDeviceId))
                {
                    if (key == null) return false;
                    driverSubKey = Convert.ToString(key.GetValue("Driver")) ?? "";
                    deviceDesc = Convert.ToString(key.GetValue("DeviceDesc")) ?? "";
                    object fn = key.GetValue("FriendlyName");
                    friendlyName = fn != null ? Convert.ToString(fn) : null;
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }

        private static bool ReadClassFields(
            string driverSubKey,
            out string driverDesc,
            out string infPath,
            out string matchingDevId,
            out string adapterStrText,
            out RegistryValueKind adapterKind,
            out byte[] adapterRawBytes)
        {
            driverDesc = "";
            infPath = "";
            matchingDevId = "";
            adapterStrText = "";
            adapterKind = RegistryValueKind.Unknown;
            adapterRawBytes = null;

            try
            {
                using (var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\" + driverSubKey))
                {
                    if (key == null) return false;
                    driverDesc = Convert.ToString(key.GetValue("DriverDesc")) ?? "";
                    infPath = Convert.ToString(key.GetValue("InfPath")) ?? "";
                    matchingDevId = Convert.ToString(key.GetValue("MatchingDeviceId")) ?? "";

                    object adapterObj = key.GetValue("HardwareInformation.AdapterString");
                    if (adapterObj != null)
                    {
                        adapterKind = key.GetValueKind("HardwareInformation.AdapterString");
                        if (adapterObj is byte[])
                        {
                            adapterRawBytes = (byte[])adapterObj;
                            adapterStrText = DecodeUnicodeNullTerminated(adapterRawBytes);
                        }
                        else
                        {
                            adapterStrText = Convert.ToString(adapterObj) ?? "";
                        }
                    }
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }

        private static string DecodeUnicodeNullTerminated(byte[] bytes)
        {
            if (bytes == null || bytes.Length < 2) return "";
            // Stop at first UTF-16 null terminator (0x00 0x00) to avoid trailing garbage padding
            int validBytes = bytes.Length & ~1;
            for (int i = 0; i < validBytes; i += 2)
            {
                if (bytes[i] == 0 && bytes[i + 1] == 0)
                {
                    validBytes = i;
                    break;
                }
            }
            return validBytes > 0 ? Encoding.Unicode.GetString(bytes, 0, validBytes).Trim() : "";
        }

        private static string ResolveOriginalNameFromInf(string enumDeviceDesc, string infPath, string matchingDevId)
        {
            string infFileName = !string.IsNullOrWhiteSpace(infPath) ? Path.GetFileName(infPath.Trim()) : "";
            string tokenKey = "";
            string fallbackDesc = "";

            // 1. Parse "@oem4.inf,%amd73bf.3%;AMD Radeon RX 6800"
            if (!string.IsNullOrWhiteSpace(enumDeviceDesc))
            {
                var m = Regex.Match(enumDeviceDesc, @"^@([^,;]+),%([^%]+)%;(.*)$");
                if (m.Success)
                {
                    if (string.IsNullOrWhiteSpace(infFileName))
                        infFileName = Path.GetFileName(m.Groups[1].Value.Trim());
                    tokenKey = m.Groups[2].Value.Trim();
                    fallbackDesc = m.Groups[3].Value.Trim();
                }
            }

            if (!string.IsNullOrWhiteSpace(infFileName))
            {
                string fullInf = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "INF", infFileName);
                if (File.Exists(fullInf))
                {
                    try
                    {
                        string content;
                        using (var sr = new StreamReader(fullInf, Encoding.Default, true))
                            content = sr.ReadToEnd();

                        // If DeviceDesc was stripped of %key%, locate %key% by MatchingDeviceId inside INF
                        if (string.IsNullOrWhiteSpace(tokenKey) && !string.IsNullOrWhiteSpace(matchingDevId))
                        {
                            tokenKey = FindInfStringKeyByHardwareId(content, matchingDevId);
                        }

                        if (!string.IsNullOrWhiteSpace(tokenKey))
                        {
                            string resolved = LookupInfStringValue(content, tokenKey);
                            if (!string.IsNullOrWhiteSpace(resolved))
                                return resolved;
                        }
                    }
                    catch { }
                }
            }

            return fallbackDesc;
        }

        private static string FindInfStringKeyByHardwareId(string infContent, string matchingDevId)
        {
            if (string.IsNullOrWhiteSpace(infContent) || string.IsNullOrWhiteSpace(matchingDevId))
                return "";

            string target = matchingDevId.Trim();
            using (var sr = new StringReader(infContent))
            {
                string line;
                while ((line = sr.ReadLine()) != null)
                {
                    if (line.IndexOf(target, StringComparison.OrdinalIgnoreCase) < 0)
                        continue;
                    var m = Regex.Match(line.Trim(), @"^""?%([^%]+)%""?\s*=");
                    if (m.Success)
                        return m.Groups[1].Value.Trim();
                }
            }
            return "";
        }

        private static string LookupInfStringValue(string infContent, string key)
        {
            if (string.IsNullOrWhiteSpace(infContent) || string.IsNullOrWhiteSpace(key))
                return "";

            string pattern = @"^\s*" + Regex.Escape(key) + @"\s*=\s*""([^""]+)""";
            var m = Regex.Match(infContent, pattern, RegexOptions.IgnoreCase | RegexOptions.Multiline);
            return m.Success ? m.Groups[1].Value.Trim() : "";
        }

        private static string ExtractDisplayPart(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "";
            int idx = raw.LastIndexOf(';');
            if (raw.StartsWith("@") && idx >= 0 && idx + 1 < raw.Length)
                return raw.Substring(idx + 1).Trim();
            return raw.Trim();
        }

        private static bool NameEquals(string a, string b)
        {
            return string.Equals((a ?? "").Trim(), (b ?? "").Trim(), StringComparison.OrdinalIgnoreCase);
        }

        // ==================== DirectX Adapter Description Cache Helpers ====================
        private static int ParsePciDeviceIdInt(string hardwareDevId)
        {
            if (string.IsNullOrWhiteSpace(hardwareDevId)) return -1;
            var m = Regex.Match(hardwareDevId, @"DEV_([0-9A-Fa-f]{4})", RegexOptions.IgnoreCase);
            if (!m.Success) return -1;
            int val;
            return int.TryParse(m.Groups[1].Value, System.Globalization.NumberStyles.HexNumber, null, out val) ? val : -1;
        }

        private static List<DirectXCacheBackup> FindMatchingDirectXCacheEntries(string hardwareDevId)
        {
            var list = new List<DirectXCacheBackup>();
            int targetDevId = ParsePciDeviceIdInt(hardwareDevId);
            if (targetDevId <= 0) return list;

            string[] roots = new[]
            {
                @"SOFTWARE\Microsoft\DirectX",
                @"SOFTWARE\WOW6432Node\Microsoft\DirectX"
            };

            foreach (string rootPath in roots)
            {
                try
                {
                    using (var root = Registry.LocalMachine.OpenSubKey(rootPath))
                    {
                        if (root == null) continue;
                        foreach (string subName in root.GetSubKeyNames())
                        {
                            if (!subName.StartsWith("{")) continue;
                            using (var sk = root.OpenSubKey(subName))
                            {
                                if (sk == null) continue;
                                object vidObj = sk.GetValue("VendorId");
                                object didObj = sk.GetValue("DeviceId");
                                object descObj = sk.GetValue("Description");
                                if (vidObj == null || didObj == null || descObj == null) continue;

                                int vid = Convert.ToInt32(vidObj);
                                int did = Convert.ToInt32(didObj);
                                // 0x1002 = 4098 (AMD PCI Vendor ID)
                                if (vid == 0x1002 && did == targetDevId)
                                {
                                    list.Add(new DirectXCacheBackup
                                    {
                                        RegPath = rootPath + "\\" + subName,
                                        OriginalDescription = Convert.ToString(descObj) ?? ""
                                    });
                                }
                            }
                        }
                    }
                }
                catch { }
            }
            return list;
        }

        private static void UpdateDirectXCacheDescriptions(List<DirectXCacheBackup> entries, string newName, string logName)
        {
            if (entries == null) return;
            foreach (var item in entries)
            {
                if (item == null || string.IsNullOrWhiteSpace(item.RegPath)) continue;
                try
                {
                    using (var sk = Registry.LocalMachine.OpenSubKey(item.RegPath, writable: true))
                    {
                        if (sk != null)
                            sk.SetValue("Description", newName, RegistryValueKind.String);
                    }
                }
                catch (Exception ex)
                {
                    DriverEngine.AppendLog(logName, "UpdateDirectXCache warning (" + item.RegPath + "): " + ex.Message);
                }
            }
        }

        private static void RestoreDirectXCacheDescriptions(List<DirectXCacheBackup> backups, string hardwareDevId, string fallbackOrigName, string logName)
        {
            if (backups != null && backups.Count > 0)
            {
                foreach (var item in backups)
                {
                    if (item == null || string.IsNullOrWhiteSpace(item.RegPath)) continue;
                    string restoreVal = !string.IsNullOrWhiteSpace(item.OriginalDescription) ? item.OriginalDescription : fallbackOrigName;
                    if (string.IsNullOrWhiteSpace(restoreVal)) continue;
                    try
                    {
                        using (var sk = Registry.LocalMachine.OpenSubKey(item.RegPath, writable: true))
                        {
                            if (sk != null)
                                sk.SetValue("Description", restoreVal, RegistryValueKind.String);
                        }
                    }
                    catch (Exception ex)
                    {
                        DriverEngine.AppendLog(logName, "RestoreDirectXCache warning (" + item.RegPath + "): " + ex.Message);
                    }
                }
            }
            else if (!string.IsNullOrWhiteSpace(fallbackOrigName))
            {
                // Fallback for records created by v1.3.0 (before DirectXCacheBackups field existed)
                var currentEntries = FindMatchingDirectXCacheEntries(hardwareDevId);
                UpdateDirectXCacheDescriptions(currentEntries, fallbackOrigName, logName);
            }
        }

        private static bool LooksLikeNonAmdBrand(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return false;
            return name.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.IndexOf("GeForce", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.IndexOf("Intel", StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
