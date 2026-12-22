using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Web.Script.Serialization;

namespace NovaFSR
{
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
                res.ErrorMessage = "无法连接 GitHub 检查更新：" + wex.Message;
                return res;
            }
            catch (Exception ex)
            {
                res.ErrorMessage = "检查更新失败：" + ex.Message;
                return res;
            }
        }

        public static OperationResult DownloadAndLaunchUpgrade(UpdateCheckResult info, Action<int> onProgress)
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
                int pid = Process.GetCurrentProcess().Id;

                string ps1Path = Path.Combine(stageDir, "apply_update.ps1");
                string ps1 = BuildUpgradeScript(pid, targetExe, newExePath, targetRules, newRulesPath, targetPak, newPakPath, stageDir);
                File.WriteAllText(ps1Path, ps1, new UTF8Encoding(true));

                DriverEngine.AppendLog("guard.log", string.Format("Launching in-place upgrade to v{0} (PID={1}, Target={2})",
                    info.LatestVersion, pid, targetExe));

                var psi = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"" + ps1Path + "\"",
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                Process.Start(psi);

                return OperationResult.Ok("新版本下载并校验完成，正在原地替换为 v" + info.LatestVersion + " 并自动重启软件...");
            }
            catch (Exception ex)
            {
                try { if (Directory.Exists(stageDir)) Directory.Delete(stageDir, true); } catch { }
                DriverEngine.AppendLog("guard.log", "SelfUpdater failed: " + ex.Message);
                return OperationResult.Fail("下载或准备升级失败：" + ex.Message);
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

                string dstPak = DriverEngine.CybomanExactPakPath;
                string dstDir = Path.GetDirectoryName(dstPak);
                if (!string.IsNullOrEmpty(dstDir) && !Directory.Exists(dstDir))
                    Directory.CreateDirectory(dstDir);

                File.Copy(foundPak, dstPak, true);
                DriverEngine.AppendLog("guard.log", "Downloaded missing cyboman_exact.pak to " + dstPak);
                return OperationResult.Ok("已成功下载并补全 cyboman_exact.pak 加速差量包。");
            }
            catch (Exception ex)
            {
                DriverEngine.AppendLog("guard.log", "DownloadMissingPak failed: " + ex.Message);
                return OperationResult.Fail("补全 cyboman_exact.pak 失败：" + ex.Message);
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

        private static string BuildUpgradeScript(int oldPid, string targetExe, string newExe, string targetRules, string newRules, string targetPak, string newPak, string stageDir)
        {
            Func<string, string> esc = s => (s ?? "").Replace("'", "''");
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
            sb.AppendLine("$stageDir = '" + esc(stageDir) + "'");
            sb.AppendLine("$targetDir = Split-Path -Parent $targetExe");
            sb.AppendLine("for ($i = 0; $i -lt 50; $i++) {");
            sb.AppendLine("  if (-not (Get-Process -Id $oldPid -ErrorAction SilentlyContinue)) { break }");
            sb.AppendLine("  Start-Sleep -Milliseconds 300");
            sb.AppendLine("}");
            sb.AppendLine("Start-Sleep -Milliseconds 400");
            sb.AppendLine("try {");
            sb.AppendLine("  if (Test-Path -LiteralPath $backupExe) { Remove-Item -LiteralPath $backupExe -Force -ErrorAction SilentlyContinue }");
            sb.AppendLine("  $moved = $false");
            sb.AppendLine("  for ($r = 0; $r -lt 5; $r++) {");
            sb.AppendLine("    try {");
            sb.AppendLine("      if (Test-Path -LiteralPath $targetExe) { Move-Item -LiteralPath $targetExe -Destination $backupExe -Force }");
            sb.AppendLine("      $moved = $true; break");
            sb.AppendLine("    } catch { Start-Sleep -Milliseconds 400 }");
            sb.AppendLine("  }");
            sb.AppendLine("  if (-not $moved) { throw 'Old executable remained locked' }");
            sb.AppendLine("  Copy-Item -LiteralPath $newExe -Destination $targetExe -Force");
            sb.AppendLine("  if ($newRules -and (Test-Path -LiteralPath $newRules)) { Copy-Item -LiteralPath $newRules -Destination $targetRules -Force }");
            sb.AppendLine("  if ($newPak -and (Test-Path -LiteralPath $newPak)) { Copy-Item -LiteralPath $newPak -Destination $targetPak -Force }");
            sb.AppendLine("  Start-Process -FilePath $targetExe -WorkingDirectory $targetDir");
            sb.AppendLine("} catch {");
            sb.AppendLine("  if ((Test-Path -LiteralPath $backupExe) -and -not (Test-Path -LiteralPath $targetExe)) {");
            sb.AppendLine("    Move-Item -LiteralPath $backupExe -Destination $targetExe -Force -ErrorAction SilentlyContinue");
            sb.AppendLine("  }");
            sb.AppendLine("} finally {");
            sb.AppendLine("  Start-Sleep -Seconds 2");
            sb.AppendLine("  Remove-Item -LiteralPath $stageDir -Recurse -Force -ErrorAction SilentlyContinue");
            sb.AppendLine("}");
            return sb.ToString();
        }

        private static bool IsRemoteNewer(string localVer, string remoteVer)
        {
            Version lv, rv;
            if (TryParseVersion(localVer, out lv) && TryParseVersion(remoteVer, out rv))
                return rv > lv;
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
