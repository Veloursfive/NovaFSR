using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace NovaFSR
{
    public class InstallRecord
    {
        public string InstalledExePath { get; set; }
        public string InstalledVersion { get; set; }
        public string UpdatedAtUtc { get; set; }
    }

    public class ExistingInstallInfo
    {
        public string ExePath { get; set; }
        public string Version { get; set; }
        public string Source { get; set; }
    }

    public class UpdateCheckResult
    {
        public bool Success { get; set; }
        public bool HasUpdate { get; set; }
        public string LatestVersion { get; set; }
        public string ReleaseNotes { get; set; }
        public string ReleasePageUrl { get; set; }
        public string DownloadUrl { get; set; }
        public string AssetName { get; set; }
        public string ErrorMessage { get; set; }
    }

    public static class SelfUpdater
    {
        public const string GitHubRepo = "Veloursfive/NovaFSR";
        private const string LatestReleaseApiUrl = "https://api.github.com/repos/" + GitHubRepo + "/releases/latest";
        public const string ReleasesPageUrl = "https://github.com/" + GitHubRepo + "/releases/latest";

        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 4 * 1024 * 1024 };

        static SelfUpdater()
        {
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            }
            catch { }
        }

        public static string InstallRecordFile
        {
            get { return Path.Combine(DriverEngine.StateDir, "install_info.json"); }
        }

        public static string DefaultDesktopShortcutPath
        {
            get
            {
                string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                return Path.Combine(desktop, "NovaFSR.lnk");
            }
        }

        public static InstallRecord LoadInstallRecord()
        {
            try
            {
                string raw = DriverEngine.ReadTextSharedWithRetry(InstallRecordFile);
                if (string.IsNullOrWhiteSpace(raw)) return null;
                var rec = Json.Deserialize<InstallRecord>(raw);
                if (rec != null && !string.IsNullOrWhiteSpace(rec.InstalledExePath))
                    return rec;
            }
            catch (Exception ex)
            {
                DriverEngine.AppendLog("guard.log", "LoadInstallRecord failed: " + ex.Message);
            }
            return null;
        }

        public static void SaveInstallRecord(string exePath, string version)
        {
            if (string.IsNullOrWhiteSpace(exePath)) return;
            try
            {
                string full = Path.GetFullPath(exePath);
                var rec = new InstallRecord
                {
                    InstalledExePath = full,
                    InstalledVersion = string.IsNullOrWhiteSpace(version) ? DriverEngine.AppVersion : version.Trim(),
                    UpdatedAtUtc = DateTime.UtcNow.ToString("o")
                };
                DriverEngine.WriteTextAtomicDurable(InstallRecordFile, Json.Serialize(rec));
            }
            catch (Exception ex)
            {
                DriverEngine.AppendLog("guard.log", "SaveInstallRecord failed: " + ex.Message);
            }
        }

        public static bool IsDevWorkspaceDir(string dir)
        {
            if (string.IsNullOrWhiteSpace(dir)) return false;
            try
            {
                return File.Exists(Path.Combine(dir, "build.ps1")) &&
                       File.Exists(Path.Combine(dir, "src", "MainWindow.cs"));
            }
            catch
            {
                return false;
            }
        }

        private static bool IsPathInsideDir(string path, string dir)
        {
            if (string.IsNullOrWhiteSpace(path) || string.IsNullOrWhiteSpace(dir)) return false;
            try
            {
                string fullPath = Path.GetFullPath(path).TrimEnd('\\').ToLowerInvariant();
                string fullDir = Path.GetFullPath(dir).TrimEnd('\\').ToLowerInvariant();
                return fullPath == fullDir || fullPath.StartsWith(fullDir + "\\");
            }
            catch
            {
                return false;
            }
        }

        public static bool CreateOrUpdateDesktopShortcut(string targetExePath, out string shortcutPath, out string error, string customShortcutPath = null)
        {
            shortcutPath = string.IsNullOrWhiteSpace(customShortcutPath) ? DefaultDesktopShortcutPath : customShortcutPath;
            error = "";
            if (string.IsNullOrWhiteSpace(targetExePath) || !File.Exists(targetExePath))
            {
                error = "目标程序不存在：" + (targetExePath ?? "");
                return false;
            }

            object shell = null;
            object shortcut = null;
            try
            {
                string fullTarget = Path.GetFullPath(targetExePath);
                string workDir = Path.GetDirectoryName(fullTarget) ?? "";
                string lnkDir = Path.GetDirectoryName(shortcutPath);
                if (!string.IsNullOrEmpty(lnkDir))
                    Directory.CreateDirectory(lnkDir);

                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null)
                {
                    error = "系统缺少 WScript.Shell 组件，无法创建快捷方式。";
                    return false;
                }

                shell = Activator.CreateInstance(shellType);
                shortcut = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { shortcutPath });
                Type scType = shortcut.GetType();
                scType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { fullTarget });
                scType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut, new object[] { workDir });
                scType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, shortcut, new object[] { fullTarget + ",0" });
                scType.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut, new object[] { "NovaFSR - AMD FSR 4 驱动兼容与防闪退守护工具" });
                scType.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);

                DriverEngine.AppendLog("guard.log", string.Format("Desktop shortcut updated: {0} -> {1}", shortcutPath, fullTarget));
                return true;
            }
            catch (Exception ex)
            {
                error = "创建桌面快捷方式失败：" + ex.Message;
                DriverEngine.AppendLog("guard.log", error);
                return false;
            }
            finally
            {
                try { if (shortcut != null && Marshal.IsComObject(shortcut)) Marshal.ReleaseComObject(shortcut); } catch { }
                try { if (shell != null && Marshal.IsComObject(shell)) Marshal.ReleaseComObject(shell); } catch { }
            }
        }

        public static string TryReadShortcutTarget(string shortcutPath)
        {
            if (string.IsNullOrWhiteSpace(shortcutPath) || !File.Exists(shortcutPath)) return "";
            object shell = null;
            object shortcut = null;
            try
            {
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null) return "";
                shell = Activator.CreateInstance(shellType);
                shortcut = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { shortcutPath });
                Type scType = shortcut.GetType();
                object target = scType.InvokeMember("TargetPath", BindingFlags.GetProperty, null, shortcut, null);
                return Convert.ToString(target) ?? "";
            }
            catch
            {
                return "";
            }
            finally
            {
                try { if (shortcut != null && Marshal.IsComObject(shortcut)) Marshal.ReleaseComObject(shortcut); } catch { }
                try { if (shell != null && Marshal.IsComObject(shell)) Marshal.ReleaseComObject(shell); } catch { }
            }
        }

        private static string TryReadBootTaskExePath()
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "schtasks.exe",
                    Arguments = "/Query /TN \"" + DriverEngine.BootTaskName + "\" /XML",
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
                    p.OutputDataReceived += (s, e) => { if (e.Data != null) { lock (ioLock) { outSb.AppendLine(e.Data); } } };
                    p.ErrorDataReceived += (s, e) => { if (e.Data != null) { lock (ioLock) { errSb.AppendLine(e.Data); } } };
                    p.Start();
                    p.BeginOutputReadLine();
                    p.BeginErrorReadLine();
                    bool exited = p.WaitForExit(5000);
                    if (!exited)
                    {
                        try { p.CancelOutputRead(); } catch { }
                        try { p.CancelErrorRead(); } catch { }
                        try { if (!p.HasExited) p.Kill(); } catch { }
                        return "";
                    }
                    p.WaitForExit();
                    if (p.ExitCode != 0) return "";
                    string xml;
                    lock (ioLock) { xml = outSb.ToString(); }
                    var m = Regex.Match(xml, @"<Command>(.*?)</Command>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
                    if (!m.Success) return "";
                    string cmd = System.Net.WebUtility.HtmlDecode(m.Groups[1].Value).Trim().Trim('"');
                    return cmd;
                }
            }
            catch
            {
                return "";
            }
        }

        private static string ReadExeVersionString(string exePath, string fallbackHint)
        {
            try
            {
                var fvi = FileVersionInfo.GetVersionInfo(exePath);
                string fv = (fvi.FileVersion ?? "").Trim();
                Version v;
                if (TryParseVersion(fv, out v)) return fv;
                string pv = (fvi.ProductVersion ?? "").Trim();
                if (TryParseVersion(pv, out v)) return pv;
            }
            catch { }
            return fallbackHint ?? "";
        }

        public static ExistingInstallInfo FindExistingOlderInstallation(string currentExePath = null, string currentVersion = null)
        {
            string curExe = string.IsNullOrWhiteSpace(currentExePath) ? DriverEngine.ExePath : currentExePath;
            string curVer = string.IsNullOrWhiteSpace(currentVersion) ? DriverEngine.AppVersion : currentVersion;
            try { curExe = Path.GetFullPath(curExe); } catch { }

            string tempRoot = "";
            string desktopRoot = "";
            try { tempRoot = Path.GetFullPath(Path.GetTempPath()).TrimEnd('\\'); } catch { }
            try { desktopRoot = Path.GetFullPath(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)).TrimEnd('\\'); } catch { }

            var candidates = new List<Tuple<string, string, string>>();
            var rec = LoadInstallRecord();
            if (rec != null && !string.IsNullOrWhiteSpace(rec.InstalledExePath))
                candidates.Add(Tuple.Create(rec.InstalledExePath, rec.InstalledVersion ?? "", "历史安装记录"));

            string userLnkTarget = TryReadShortcutTarget(DefaultDesktopShortcutPath);
            if (!string.IsNullOrWhiteSpace(userLnkTarget))
                candidates.Add(Tuple.Create(userLnkTarget, "", "桌面快捷方式"));

            try
            {
                string pubDesktop = Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory);
                if (!string.IsNullOrWhiteSpace(pubDesktop))
                {
                    string pubLnkTarget = TryReadShortcutTarget(Path.Combine(pubDesktop, "NovaFSR.lnk"));
                    if (!string.IsNullOrWhiteSpace(pubLnkTarget))
                        candidates.Add(Tuple.Create(pubLnkTarget, "", "公共桌面快捷方式"));
                }
            }
            catch { }

            string taskTarget = TryReadBootTaskExePath();
            if (!string.IsNullOrWhiteSpace(taskTarget))
                candidates.Add(Tuple.Create(taskTarget, "", "开机自愈任务"));

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in candidates)
            {
                string rawPath = item.Item1;
                if (string.IsNullOrWhiteSpace(rawPath)) continue;
                string full;
                try { full = Path.GetFullPath(rawPath); } catch { continue; }
                if (!seen.Add(full)) continue;
                if (string.Equals(full, curExe, StringComparison.OrdinalIgnoreCase)) continue;
                if (!File.Exists(full)) continue;
                if (!full.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) continue;

                string candDir = (Path.GetDirectoryName(full) ?? "").TrimEnd('\\');
                if (string.IsNullOrEmpty(candDir)) continue;
                if (!string.IsNullOrEmpty(tempRoot) && IsPathInsideDir(full, tempRoot)) continue;
                if (IsDevWorkspaceDir(candDir)) continue;
                if (!string.IsNullOrEmpty(desktopRoot) && string.Equals(candDir, desktopRoot, StringComparison.OrdinalIgnoreCase)) continue;

                string candVer = ReadExeVersionString(full, item.Item2);
                if (string.IsNullOrWhiteSpace(candVer)) continue;
                if (IsRemoteNewer(candVer, curVer))
                {
                    return new ExistingInstallInfo
                    {
                        ExePath = full,
                        Version = candVer,
                        Source = item.Item3
                    };
                }
            }
            return null;
        }

        public static void CleanupOldExecutable()
        {
            try
            {
                string oldExe = DriverEngine.ExePath + ".old";
                if (File.Exists(oldExe))
                    File.Delete(oldExe);
            }
            catch { }
        }

        public static UpdateCheckResult CheckForUpdates()
        {
            var res = new UpdateCheckResult { ReleasePageUrl = ReleasesPageUrl };
            try
            {
                var req = (HttpWebRequest)WebRequest.Create(LatestReleaseApiUrl);
                req.Method = "GET";
                req.UserAgent = "NovaFSR/" + DriverEngine.AppVersion;
                req.Accept = "application/vnd.github+json";
                req.Timeout = 10000;
                req.ReadWriteTimeout = 10000;

                string body;
                using (var resp = (HttpWebResponse)req.GetResponse())
                using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                {
                    body = sr.ReadToEnd();
                }

                var doc = Json.Deserialize<Dictionary<string, object>>(body);
                if (doc == null)
                {
                    res.ErrorMessage = "返回数据格式无效。";
                    return res;
                }

                string tag = GetStr(doc, "tag_name").Trim();
                string cleanVer = tag.TrimStart('v', 'V');
                string htmlUrl = GetStr(doc, "html_url");
                string notes = GetStr(doc, "body");

                string zipUrl = "", zipName = "";
                string exeUrl = "", exeName = "";

                object assetsObj;
                if (doc.TryGetValue("assets", out assetsObj) && assetsObj is IEnumerable)
                {
                    foreach (var item in (IEnumerable)assetsObj)
                    {
                        var a = item as Dictionary<string, object>;
                        if (a == null) continue;
                        string name = GetStr(a, "name");
                        string url = GetStr(a, "browser_download_url");
                        if (string.IsNullOrWhiteSpace(url)) continue;

                        if (name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) && string.IsNullOrEmpty(zipUrl))
                        {
                            zipUrl = url;
                            zipName = name;
                        }
                        else if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && string.IsNullOrEmpty(exeUrl))
                        {
                            exeUrl = url;
                            exeName = name;
                        }
                    }
                }

                res.Success = true;
                res.LatestVersion = cleanVer;
                res.ReleaseNotes = string.IsNullOrWhiteSpace(notes) ? "无更新说明。" : notes.Trim();
                res.ReleasePageUrl = string.IsNullOrWhiteSpace(htmlUrl) ? ReleasesPageUrl : htmlUrl;
                res.DownloadUrl = !string.IsNullOrEmpty(zipUrl) ? zipUrl : exeUrl;
                res.AssetName = !string.IsNullOrEmpty(zipName) ? zipName : exeName;
                res.HasUpdate = IsRemoteNewer(DriverEngine.AppVersion, cleanVer);
                return res;
            }
            catch (WebException wex)
            {
                res.ErrorMessage = "无法连接 GitHub 检查更新（" + wex.Message + "）。\n在线检查与升级需要网络能连通 GitHub，否则请直接获取最新版压缩包覆盖安装。";
                return res;
            }
            catch (Exception ex)
            {
                res.ErrorMessage = "检查更新失败（" + ex.Message + "）。\n在线检查与升级需要网络能连通 GitHub，否则请直接获取最新版压缩包覆盖安装。";
                return res;
            }
        }

        public static OperationResult DownloadAndLaunchUpgrade(UpdateCheckResult info, Action<int> onProgress, bool ensureDesktopShortcut = true)
        {
            if (info == null || string.IsNullOrWhiteSpace(info.DownloadUrl))
                return OperationResult.Fail("该版本未提供可直接下载的安装包，请前往 Releases 页面手动下载。");

            string stageDir = Path.Combine(Path.GetTempPath(), "NovaFSR_Upgrade_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(stageDir);

            try
            {
                string assetFileName = string.IsNullOrWhiteSpace(info.AssetName) ? "update_package.bin" : Path.GetFileName(info.AssetName);
                string downloadPath = Path.Combine(stageDir, assetFileName);

                DownloadFileWithProgress(info.DownloadUrl, downloadPath, onProgress);

                string newExePath = "";
                string newRulesPath = "";
                string newPakPath = "";

                if (assetFileName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                {
                    string extractDir = Path.Combine(stageDir, "extracted");
                    ZipFile.ExtractToDirectory(downloadPath, extractDir);

                    var exes = Directory.GetFiles(extractDir, "NovaFSR*.exe", SearchOption.AllDirectories);
                    if (exes.Length == 0)
                        exes = Directory.GetFiles(extractDir, "*.exe", SearchOption.AllDirectories);
                    if (exes.Length > 0)
                        newExePath = exes[0];

                    var rules = Directory.GetFiles(extractDir, "rules.json", SearchOption.AllDirectories);
                    if (rules.Length > 0)
                        newRulesPath = rules[0];

                    var paks = Directory.GetFiles(extractDir, "cyboman_exact.pak", SearchOption.AllDirectories);
                    if (paks.Length > 0)
                        newPakPath = paks[0];
                }
                else if (assetFileName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                {
                    newExePath = downloadPath;
                }

                if (string.IsNullOrEmpty(newExePath) || !File.Exists(newExePath) || !IsValidPeExecutable(newExePath))
                {
                    return OperationResult.Fail("下载的新版本安装包校验失败（未找到有效的 NovaFSR.exe），已中止升级。");
                }

                string targetExe = DriverEngine.ExePath;
                string targetDir = Path.GetDirectoryName(targetExe);
                string targetRules = Path.Combine(targetDir, "rules.json");
                string targetPak = Path.Combine(targetDir, "cyboman_exact.pak");
                string persistentPak = DriverEngine.PersistentCybomanExactPakPath;
                int pid = Process.GetCurrentProcess().Id;

                string ps1Path = Path.Combine(stageDir, "apply_update.ps1");
                string ps1 = BuildUpgradeScript(pid, targetExe, newExePath, targetRules, newRulesPath, targetPak, newPakPath, persistentPak, ensureDesktopShortcut, stageDir, true, "");
                File.WriteAllText(ps1Path, ps1, new UTF8Encoding(true));

                var psi = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"" + ps1Path + "\"",
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                Process.Start(psi);
                SaveInstallRecord(targetExe, info.LatestVersion);
                DriverEngine.AppendLog("guard.log", string.Format("Launching in-place upgrade to v{0} (PID={1}, Target={2}, Shortcut={3})",
                    info.LatestVersion, pid, targetExe, ensureDesktopShortcut));

                return OperationResult.Ok("新版本下载并校验完成，正在原地替换为 v" + info.LatestVersion + " 并自动重启软件...");
            }
            catch (Exception ex)
            {
                try { if (Directory.Exists(stageDir)) Directory.Delete(stageDir, true); } catch { }
                DriverEngine.AppendLog("guard.log", "SelfUpdater failed: " + ex.Message);
                return OperationResult.Fail("下载或准备升级失败：" + ex.Message + "\n\n在线下载需要网络能连通 GitHub；如当前无法访问，请直接下载最新完整压缩包解压覆盖安装。");
            }
        }

        public static OperationResult LaunchOverwriteExistingInstall(string targetOldExePath, bool ensureDesktopShortcut = true)
        {
            if (string.IsNullOrWhiteSpace(targetOldExePath))
                return OperationResult.Fail("旧版本目标路径无效。");

            string targetExe;
            try { targetExe = Path.GetFullPath(targetOldExePath); }
            catch { return OperationResult.Fail("无法解析旧版本目标路径：" + targetOldExePath); }

            string currentExe;
            try { currentExe = Path.GetFullPath(DriverEngine.ExePath); }
            catch { currentExe = DriverEngine.ExePath; }

            if (!File.Exists(targetExe))
                return OperationResult.Fail("未找到旧版本程序：" + targetExe);
            if (string.Equals(targetExe, currentExe, StringComparison.OrdinalIgnoreCase))
                return OperationResult.Fail("当前已在目标目录运行，无需覆盖。");

            string targetDir = Path.GetDirectoryName(targetExe) ?? "";
            if (IsDevWorkspaceDir(targetDir))
                return OperationResult.Fail("为保护开发环境，已跳过覆盖源码目录：" + targetDir);

            try
            {
                string targetRules = Path.Combine(targetDir, "rules.json");
                string localRules = DriverEngine.RulesFile;
                string newRulesPath = File.Exists(localRules) ? localRules : "";

                string targetPak = Path.Combine(targetDir, "cyboman_exact.pak");
                string srcPak = DriverEngine.CybomanExactPakPath;
                string newPakPath = DriverEngine.IsValidCybomanPakFile(srcPak) ? srcPak : "";
                string persistentPak = DriverEngine.PersistentCybomanExactPakPath;

                int pid = Process.GetCurrentProcess().Id;
                string ps1Path = Path.Combine(Path.GetTempPath(), "NovaFSR_Migrate_" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".ps1");
                string ps1 = BuildUpgradeScript(pid, targetExe, currentExe, targetRules, newRulesPath, targetPak, newPakPath, persistentPak, ensureDesktopShortcut, "", false, ps1Path);
                File.WriteAllText(ps1Path, ps1, new UTF8Encoding(true));

                var psi = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"" + ps1Path + "\"",
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                Process.Start(psi);
                SaveInstallRecord(targetExe, DriverEngine.AppVersion);
                DriverEngine.AppendLog("guard.log", string.Format("Launching overwrite migration v{0}: {1} -> {2} (Shortcut={3})",
                    DriverEngine.AppVersion, currentExe, targetExe, ensureDesktopShortcut));

                return OperationResult.Ok("正在覆盖旧版本并自动重启：" + targetExe);
            }
            catch (Exception ex)
            {
                DriverEngine.AppendLog("guard.log", "LaunchOverwriteExistingInstall failed: " + ex.Message);
                return OperationResult.Fail("启动覆盖升级失败：" + ex.Message);
            }
        }

        public static OperationResult DownloadMissingPak(UpdateCheckResult info, Action<int> onProgress)
        {
            string downloadUrl = (info != null && !string.IsNullOrWhiteSpace(info.DownloadUrl)) ? info.DownloadUrl : "";
            string assetName = (info != null && !string.IsNullOrWhiteSpace(info.AssetName)) ? info.AssetName : "";

            bool isZip = downloadUrl.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)
                || assetName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase);

            if (string.IsNullOrWhiteSpace(downloadUrl) || !isZip)
            {
                var latest = CheckForUpdates();
                if (!latest.Success)
                    return OperationResult.Fail("获取最新 Release 失败：" + latest.ErrorMessage);
                downloadUrl = latest.DownloadUrl ?? "";
                assetName = latest.AssetName ?? "";
                isZip = downloadUrl.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)
                    || assetName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase);
            }

            if (string.IsNullOrWhiteSpace(downloadUrl) || !isZip)
                return OperationResult.Fail("最新 Release 未提供 .zip 安装包，无法自动补全 cyboman_exact.pak，请前往 Releases 页面手动下载。");

            string stageDir = Path.Combine(Path.GetTempPath(), "NovaFSR_Pak_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(stageDir);

            try
            {
                string zipFileName = string.IsNullOrWhiteSpace(assetName) ? "release.zip" : Path.GetFileName(assetName);
                string downloadPath = Path.Combine(stageDir, zipFileName);
                DownloadFileWithProgress(downloadUrl, downloadPath, onProgress);

                string extractDir = Path.Combine(stageDir, "extracted");
                ZipFile.ExtractToDirectory(downloadPath, extractDir);

                var paks = Directory.GetFiles(extractDir, "cyboman_exact.pak", SearchOption.AllDirectories);
                if (paks.Length == 0)
                    return OperationResult.Fail("Release 压缩包中未找到 cyboman_exact.pak。");

                string foundPak = paks[0];
                bool validManifest = false;
                try
                {
                    using (var z = ZipFile.OpenRead(foundPak))
                    {
                        validManifest = z.GetEntry("manifest.json") != null;
                    }
                }
                catch
                {
                    validManifest = false;
                }

                if (!validManifest)
                    return OperationResult.Fail("下载的 cyboman_exact.pak 校验失败（非有效 ZIP 或缺少 manifest.json）。");

                string dstPak = DriverEngine.LocalCybomanExactPakPath;
                string persPak = DriverEngine.PersistentCybomanExactPakPath;
                DateTime pakMtime = File.GetLastWriteTimeUtc(foundPak);
                bool copiedAny = false;
                string copyErr = "";

                try
                {
                    string dstDir = Path.GetDirectoryName(dstPak);
                    if (!string.IsNullOrEmpty(dstDir) && !Directory.Exists(dstDir))
                        Directory.CreateDirectory(dstDir);
                    File.Copy(foundPak, dstPak, true);
                    try { File.SetLastWriteTimeUtc(dstPak, pakMtime); } catch { }
                    copiedAny = true;
                }
                catch (Exception exLocal)
                {
                    copyErr = exLocal.Message;
                    DriverEngine.AppendLog("guard.log", "DownloadMissingPak local copy warning: " + exLocal.Message);
                }

                try
                {
                    if (!string.Equals(Path.GetFullPath(dstPak), Path.GetFullPath(persPak), StringComparison.OrdinalIgnoreCase))
                    {
                        string persDir = Path.GetDirectoryName(persPak);
                        if (!string.IsNullOrEmpty(persDir) && !Directory.Exists(persDir))
                            Directory.CreateDirectory(persDir);
                        File.Copy(foundPak, persPak, true);
                        try { File.SetLastWriteTimeUtc(persPak, pakMtime); } catch { }
                        copiedAny = true;
                    }
                }
                catch (Exception exPers)
                {
                    if (string.IsNullOrEmpty(copyErr)) copyErr = exPers.Message;
                    DriverEngine.AppendLog("guard.log", "DownloadMissingPak persistent copy warning: " + exPers.Message);
                }

                if (!copiedAny)
                    return OperationResult.Fail("写入 cyboman_exact.pak 失败：" + copyErr);

                DriverEngine.AppendLog("guard.log", string.Format("Downloaded missing cyboman_exact.pak (local={0}, cache={1})", dstPak, persPak));
                return OperationResult.Ok("已成功下载并补全 cyboman_exact.pak 加速差量包（并已同步持久化缓存）。");
            }
            catch (Exception ex)
            {
                DriverEngine.AppendLog("guard.log", "DownloadMissingPak failed: " + ex.Message);
                return OperationResult.Fail("补全 cyboman_exact.pak 失败：" + ex.Message + "\n\n在线下载需要网络能连通 GitHub；如当前无法访问，请直接下载最新完整压缩包解压覆盖安装。");
            }
            finally
            {
                try { if (Directory.Exists(stageDir)) Directory.Delete(stageDir, true); } catch { }
            }
        }

        private static void DownloadFileWithProgress(string url, string dstPath, Action<int> onProgress)
        {
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "GET";
            req.UserAgent = "NovaFSR/" + DriverEngine.AppVersion;
            req.AllowAutoRedirect = true;
            req.Timeout = 20000;
            req.ReadWriteTimeout = 30000;

            using (var resp = (HttpWebResponse)req.GetResponse())
            using (var stream = resp.GetResponseStream())
            using (var fs = new FileStream(dstPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                long total = resp.ContentLength;
                byte[] buf = new byte[64 * 1024];
                long downloaded = 0;
                int lastPct = -1;
                int read;
                while ((read = stream.Read(buf, 0, buf.Length)) > 0)
                {
                    fs.Write(buf, 0, read);
                    downloaded += read;
                    if (total > 0 && onProgress != null)
                    {
                        int pct = (int)Math.Min(100, (downloaded * 100L) / total);
                        if (pct != lastPct)
                        {
                            lastPct = pct;
                            onProgress(pct);
                        }
                    }
                }
                fs.Flush(true);
            }
            if (onProgress != null) onProgress(100);
        }

        private static bool IsValidPeExecutable(string path)
        {
            try
            {
                var fi = new FileInfo(path);
                if (fi.Length < 20 * 1024) return false;
                byte[] head = new byte[2];
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    if (fs.Read(head, 0, 2) != 2) return false;
                }
                return head[0] == 'M' && head[1] == 'Z';
            }
            catch
            {
                return false;
            }
        }

        private static string BuildUpgradeScript(
            int oldPid,
            string targetExe,
            string newExe,
            string targetRules,
            string newRules,
            string targetPak,
            string newPak,
            string persistentPak,
            bool ensureDesktopShortcut,
            string stageDir,
            bool cleanupStageDir,
            string selfDeleteScriptPath)
        {
            Func<string, string> esc = s => (s ?? "").Replace("'", "''");
            string desktopLnk = DefaultDesktopShortcutPath;
            var sb = new StringBuilder();
            sb.AppendLine("$ErrorActionPreference = 'Stop'");
            sb.AppendLine("$oldPid = " + oldPid);
            sb.AppendLine("$targetExe = '" + esc(targetExe) + "'");
            sb.AppendLine("$backupExe = $targetExe + '.old'");
            sb.AppendLine("$newExe = '" + esc(newExe) + "'");
            sb.AppendLine("$targetRules = '" + esc(targetRules) + "'");
            sb.AppendLine("$newRules = '" + esc(newRules) + "'");
            sb.AppendLine("$targetPak = '" + esc(targetPak) + "'");
            sb.AppendLine("$newPak = '" + esc(newPak) + "'");
            sb.AppendLine("$persistentPak = '" + esc(persistentPak) + "'");
            sb.AppendLine("$ensureShortcut = " + (ensureDesktopShortcut ? "$true" : "$false"));
            sb.AppendLine("$desktopLnk = '" + esc(desktopLnk) + "'");
            sb.AppendLine("$stageDir = '" + esc(stageDir) + "'");
            sb.AppendLine("$cleanupStageDir = " + (cleanupStageDir ? "$true" : "$false"));
            sb.AppendLine("$selfScript = '" + esc(selfDeleteScriptPath) + "'");
            sb.AppendLine("$targetDir = Split-Path -Parent $targetExe");
            sb.AppendLine("for ($i = 0; $i -lt 50; $i++) {");
            sb.AppendLine("  if (-not (Get-Process -Id $oldPid -ErrorAction SilentlyContinue)) { break }");
            sb.AppendLine("  Start-Sleep -Milliseconds 300");
            sb.AppendLine("}");
            sb.AppendLine("try {");
            sb.AppendLine("  Get-Process -ErrorAction SilentlyContinue | Where-Object {");
            sb.AppendLine("    try { $_.Id -ne $oldPid -and $_.Path -and ([string]::Equals($_.Path, $targetExe, [StringComparison]::OrdinalIgnoreCase)) } catch { $false }");
            sb.AppendLine("  } | ForEach-Object {");
            sb.AppendLine("    try { $_.CloseMainWindow() | Out-Null } catch {}");
            sb.AppendLine("    try { if (-not $_.WaitForExit(3000)) { $_.Kill() } } catch {}");
            sb.AppendLine("  }");
            sb.AppendLine("} catch {}");
            sb.AppendLine("Start-Sleep -Milliseconds 400");
            sb.AppendLine("try {");
            sb.AppendLine("  if ($targetDir -and -not (Test-Path -LiteralPath $targetDir)) { New-Item -ItemType Directory -Force -Path $targetDir | Out-Null }");
            sb.AppendLine("  if (Test-Path -LiteralPath $backupExe) { Remove-Item -LiteralPath $backupExe -Force -ErrorAction SilentlyContinue }");
            sb.AppendLine("  $moved = $false");
            sb.AppendLine("  for ($r = 0; $r -lt 6; $r++) {");
            sb.AppendLine("    try {");
            sb.AppendLine("      if (Test-Path -LiteralPath $targetExe) { Move-Item -LiteralPath $targetExe -Destination $backupExe -Force }");
            sb.AppendLine("      $moved = $true; break");
            sb.AppendLine("    } catch { Start-Sleep -Milliseconds 400 }");
            sb.AppendLine("  }");
            sb.AppendLine("  if (-not $moved) { throw 'Old executable remained locked' }");
            sb.AppendLine("  Copy-Item -LiteralPath $newExe -Destination $targetExe -Force");
            sb.AppendLine("  if ($newRules -and (Test-Path -LiteralPath $newRules) -and -not ([string]::Equals($newRules, $targetRules, [StringComparison]::OrdinalIgnoreCase))) { Copy-Item -LiteralPath $newRules -Destination $targetRules -Force }");
            sb.AppendLine("  if ($newPak -and (Test-Path -LiteralPath $newPak)) {");
            sb.AppendLine("    if (-not ([string]::Equals($newPak, $targetPak, [StringComparison]::OrdinalIgnoreCase))) { Copy-Item -LiteralPath $newPak -Destination $targetPak -Force }");
            sb.AppendLine("    if ($persistentPak -and -not ([string]::Equals($newPak, $persistentPak, [StringComparison]::OrdinalIgnoreCase))) {");
            sb.AppendLine("      $pDir = Split-Path -Parent $persistentPak");
            sb.AppendLine("      if ($pDir -and -not (Test-Path -LiteralPath $pDir)) { New-Item -ItemType Directory -Force -Path $pDir | Out-Null }");
            sb.AppendLine("      Copy-Item -LiteralPath $newPak -Destination $persistentPak -Force -ErrorAction SilentlyContinue");
            sb.AppendLine("    }");
            sb.AppendLine("  }");
            sb.AppendLine("  if ($ensureShortcut -or (Test-Path -LiteralPath $desktopLnk)) {");
            sb.AppendLine("    try {");
            sb.AppendLine("      $ws = New-Object -ComObject WScript.Shell");
            sb.AppendLine("      $sc = $ws.CreateShortcut($desktopLnk)");
            sb.AppendLine("      $sc.TargetPath = $targetExe");
            sb.AppendLine("      $sc.WorkingDirectory = $targetDir");
            sb.AppendLine("      $sc.IconLocation = $targetExe + ',0'");
            sb.AppendLine("      $sc.Description = 'NovaFSR - AMD FSR 4 驱动兼容与防闪退守护工具'");
            sb.AppendLine("      $sc.Save()");
            sb.AppendLine("    } catch {}");
            sb.AppendLine("  }");
            sb.AppendLine("  Start-Process -FilePath $targetExe -WorkingDirectory $targetDir");
            sb.AppendLine("} catch {");
            sb.AppendLine("  if ((Test-Path -LiteralPath $backupExe) -and -not (Test-Path -LiteralPath $targetExe)) {");
            sb.AppendLine("    Move-Item -LiteralPath $backupExe -Destination $targetExe -Force -ErrorAction SilentlyContinue");
            sb.AppendLine("  }");
            sb.AppendLine("} finally {");
            sb.AppendLine("  Start-Sleep -Seconds 2");
            sb.AppendLine("  if ($cleanupStageDir -and $stageDir) { Remove-Item -LiteralPath $stageDir -Recurse -Force -ErrorAction SilentlyContinue }");
            sb.AppendLine("  if ($selfScript) { Remove-Item -LiteralPath $selfScript -Force -ErrorAction SilentlyContinue }");
            sb.AppendLine("}");
            return sb.ToString();
        }

        private static Version NormalizeVersion(Version v)
        {
            if (v == null) return null;
            return new Version(
                Math.Max(0, v.Major),
                Math.Max(0, v.Minor),
                Math.Max(0, v.Build),
                Math.Max(0, v.Revision));
        }

        private static bool IsRemoteNewer(string localVer, string remoteVer)
        {
            Version lv, rv;
            if (TryParseVersion(localVer, out lv) && TryParseVersion(remoteVer, out rv))
                return NormalizeVersion(rv) > NormalizeVersion(lv);
            return false;
        }

        private static bool TryParseVersion(string text, out Version v)
        {
            v = null;
            if (string.IsNullOrWhiteSpace(text)) return false;
            string cleaned = text.Trim().TrimStart('v', 'V');
            int dash = cleaned.IndexOf('-');
            if (dash > 0) cleaned = cleaned.Substring(0, dash);
            return Version.TryParse(cleaned, out v);
        }

        private static string GetStr(Dictionary<string, object> d, string key)
        {
            object v;
            return d != null && d.TryGetValue(key, out v) && v != null ? Convert.ToString(v) : "";
        }
    }
}
