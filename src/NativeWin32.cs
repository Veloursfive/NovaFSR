using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32;

namespace NovaFSR
{
    public class LockingProcessInfo
    {
        public int Pid { get; set; }
        public string Name { get; set; }
        public string ServiceName { get; set; }
    }

    public class SignatureCheckResult
    {
        public bool IsValid { get; set; }
        public bool IsCatalogSigned { get; set; }
        public uint TrustErrorCode { get; set; }
        public string StatusText { get; set; }
        public string SignerSubject { get; set; }
        public string SignerCommonName { get; set; }
        public string PublicKeyAlgorithm { get; set; }
        public int PublicKeySizeBits { get; set; }
        public int PublicKeyEncodedBytes { get; set; }
    }

    public static class NativeWin32
    {
        // ==================== DWM Windows 11 APIs ====================
        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        private const int DWMWA_BORDER_COLOR = 34;
        private const int DWMWA_CAPTION_COLOR = 35;
        private const int DWMWA_TEXT_COLOR = 36;
        private const int DWMWA_SYSTEMBACKDROP_TYPE = 38;
        private const int DWMWCP_ROUND = 2;
        private const int DWMWA_COLOR_NONE = unchecked((int)0xFFFFFFFE);
        private const int DWMSBT_NONE = 1;
        private const int DWMSBT_TRANSIENTWINDOW = 3; // Acrylic

        private const int WCA_ACCENT_POLICY = 19;
        private const int ACCENT_DISABLED = 0;
        private const int ACCENT_ENABLE_BLURBEHIND = 3;

        [StructLayout(LayoutKind.Sequential)]
        private struct MARGINS
        {
            public int cxLeftWidth;
            public int cxRightWidth;
            public int cyTopHeight;
            public int cyBottomHeight;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct ACCENT_POLICY
        {
            public int AccentState;
            public int AccentFlags;
            public int GradientColor;
            public int AnimationId;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WINDOWCOMPOSITIONATTRIBDATA
        {
            public int Attribute;
            public IntPtr Data;
            public int SizeOfData;
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("dwmapi.dll")]
        private static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref MARGINS pMarInset);

        [DllImport("user32.dll")]
        private static extern int SetWindowCompositionAttribute(IntPtr hwnd, ref WINDOWCOMPOSITIONATTRIBDATA data);

        public static bool IsWindows11OrGreater()
        {
            try
            {
                if (Environment.OSVersion.Version.Major >= 10 && Environment.OSVersion.Version.Build >= 22000)
                    return true;
                using (var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                {
                    if (key != null)
                    {
                        string buildStr = Convert.ToString(key.GetValue("CurrentBuildNumber")) ?? "";
                        int build;
                        if (int.TryParse(buildStr.Trim(), out build) && build >= 22000)
                            return true;
                    }
                }
            }
            catch { }
            return false;
        }

        public static bool ApplyWindowBackdrop(IntPtr hwnd, bool enableAcrylic, bool darkMode)
        {
            if (hwnd == IntPtr.Zero) return false;
            try
            {
                int m = enableAcrylic ? -1 : 0;
                int bottom = enableAcrylic ? -1 : (IsWindows11OrGreater() ? 0 : 1);
                var margins = new MARGINS
                {
                    cxLeftWidth = m,
                    cxRightWidth = m,
                    cyTopHeight = m,
                    cyBottomHeight = bottom
                };
                DwmExtendFrameIntoClientArea(hwnd, ref margins);

                int corner = DWMWCP_ROUND;
                DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref corner, sizeof(int));

                int borderNone = DWMWA_COLOR_NONE;
                DwmSetWindowAttribute(hwnd, DWMWA_BORDER_COLOR, ref borderNone, sizeof(int));

                int dark = darkMode ? 1 : 0;
                DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));

                int backdropVal = enableAcrylic ? DWMSBT_TRANSIENTWINDOW : DWMSBT_NONE;
                int hr = DwmSetWindowAttribute(hwnd, DWMWA_SYSTEMBACKDROP_TYPE, ref backdropVal, sizeof(int));
                if (hr != 0)
                {
                    // Windows 10 fallback via SetWindowCompositionAttribute
                    var accent = new ACCENT_POLICY
                    {
                        AccentState = enableAcrylic ? ACCENT_ENABLE_BLURBEHIND : ACCENT_DISABLED,
                        AccentFlags = 2,
                        GradientColor = 0,
                        AnimationId = 0
                    };
                    int accentSize = Marshal.SizeOf(accent);
                    IntPtr ptr = Marshal.AllocHGlobal(accentSize);
                    try
                    {
                        Marshal.StructureToPtr(accent, ptr, false);
                        var data = new WINDOWCOMPOSITIONATTRIBDATA
                        {
                            Attribute = WCA_ACCENT_POLICY,
                            SizeOfData = accentSize,
                            Data = ptr
                        };
                        SetWindowCompositionAttribute(hwnd, ref data);
                    }
                    finally
                    {
                        Marshal.FreeHGlobal(ptr);
                    }
                }
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static void ApplySteamDarkWindowStyle(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return;
            try
            {
                int dark = 1;
                DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));

                int corner = DWMWCP_ROUND;
                DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref corner, sizeof(int));

                // COLORREF is 0x00BBGGRR: #0E1013 -> 0x0013100E
                int captionColor = 0x0013100E;
                DwmSetWindowAttribute(hwnd, DWMWA_CAPTION_COLOR, ref captionColor, sizeof(int));

                // Text color: #E8EDF5 -> 0x00F5EDE8
                int textColor = 0x00F5EDE8;
                DwmSetWindowAttribute(hwnd, DWMWA_TEXT_COLOR, ref textColor, sizeof(int));

                // Subtle Obsidian Graphite border: #242A33 -> 0x00332A24
                int borderColor = 0x00332A24;
                DwmSetWindowAttribute(hwnd, DWMWA_BORDER_COLOR, ref borderColor, sizeof(int));
            }
            catch { }
        }

        /// <summary>
        /// Computes standard Microsoft PE OptionalHeader.CheckSum (matches imagehlp MapFileAndCheckSumW bit-for-bit).
        /// </summary>
        public static bool TryComputePeCheckSum(Stream stream, out int checkSumFieldOffset, out uint newCheckSum)
        {
            checkSumFieldOffset = -1;
            newCheckSum = 0;

            long len = stream.Length;
            if (len < 0x100 || len > uint.MaxValue) return false;

            byte[] header = new byte[0x40];
            stream.Seek(0, SeekOrigin.Begin);
            if (stream.Read(header, 0, header.Length) != header.Length) return false;
            if (header[0] != 'M' || header[1] != 'Z') return false;

            int peOff = BitConverter.ToInt32(header, 0x3C);
            if (peOff <= 0 || peOff + 24 + 68 > len) return false;

            byte[] peSig = new byte[4];
            stream.Seek(peOff, SeekOrigin.Begin);
            if (stream.Read(peSig, 0, 4) != 4) return false;
            if (peSig[0] != 'P' || peSig[1] != 'E' || peSig[2] != 0 || peSig[3] != 0) return false;

            checkSumFieldOffset = peOff + 24 + 64;

            stream.Seek(0, SeekOrigin.Begin);
            byte[] buf = new byte[1024 * 1024];
            ulong sum = 0;
            long pos = 0;
            int read;
            while ((read = stream.Read(buf, 0, buf.Length)) > 0)
            {
                // Zero out the 4 checksum bytes if they fall inside this chunk
                for (int k = 0; k < 4; k++)
                {
                    long targetPos = checkSumFieldOffset + k;
                    if (targetPos >= pos && targetPos < pos + read)
                        buf[targetPos - pos] = 0;
                }

                int i = 0;
                int evenEnd = read & ~1;
                while (i < evenEnd)
                {
                    sum += (uint)(buf[i] | (buf[i + 1] << 8));
                    i += 2;
                }
                if (i < read)
                {
                    sum += buf[i];
                }
                // Fold carries per chunk
                sum = (sum & 0xFFFFUL) + (sum >> 16);
                sum = (sum & 0xFFFFUL) + (sum >> 16);
                pos += read;
            }

            sum = (sum & 0xFFFFUL) + (sum >> 16);
            sum = (sum & 0xFFFFUL) + (sum >> 16);
            newCheckSum = (uint)(sum + (ulong)len);
            return true;
        }

        public static bool IsAdministrator()
        {
            try
            {
                using (var identity = WindowsIdentity.GetCurrent())
                {
                    var principal = new WindowsPrincipal(identity);
                    return principal.IsInRole(WindowsBuiltInRole.Administrator);
                }
            }
            catch
            {
                return false;
            }
        }

        // ==================== Restart Manager (File Lock Detection) ====================
        private const int CCH_RM_MAX_APP_NAME = 255;
        private const int CCH_RM_MAX_SVC_NAME = 63;
        private const int ERROR_MORE_DATA = 234;

        [StructLayout(LayoutKind.Sequential)]
        private struct RM_UNIQUE_PROCESS
        {
            public int dwProcessId;
            public System.Runtime.InteropServices.ComTypes.FILETIME ProcessStartTime;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct RM_PROCESS_INFO
        {
            public RM_UNIQUE_PROCESS Process;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = CCH_RM_MAX_APP_NAME + 1)]
            public string strAppName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = CCH_RM_MAX_SVC_NAME + 1)]
            public string strServiceShortName;
            public int ApplicationType;
            public uint AppStatus;
            public uint TSSessionId;
            [MarshalAs(UnmanagedType.Bool)]
            public bool bRestartable;
        }

        [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)]
        private static extern int RmStartSession(out uint pSessionHandle, int dwSessionFlags, string strSessionKey);

        [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)]
        private static extern int RmRegisterResources(
            uint pSessionHandle,
            uint nFiles, string[] rgsFilenames,
            uint nApplications, IntPtr rgApplications,
            uint nServices, string[] rgsServiceNames);

        [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)]
        private static extern int RmGetList(
            uint dwSessionHandle,
            out uint pnProcInfoNeeded,
            ref uint pnProcInfo,
            [In, Out] RM_PROCESS_INFO[] rgAffectedApps,
            ref uint lpdwRebootReasons);

        [DllImport("rstrtmgr.dll")]
        private static extern int RmEndSession(uint pSessionHandle);

        public static List<LockingProcessInfo> GetLockingProcesses(string filePath)
        {
            var result = new List<LockingProcessInfo>();
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
                return result;

            uint handle;
            string key = Guid.NewGuid().ToString("N");
            int res = RmStartSession(out handle, 0, key);
            if (res != 0)
                return result;

            try
            {
                string[] resources = new[] { filePath };
                res = RmRegisterResources(handle, (uint)resources.Length, resources, 0, IntPtr.Zero, 0, null);
                if (res != 0)
                    return result;

                uint pnProcInfoNeeded = 0;
                uint pnProcInfo = 0;
                uint rebootReasons = 0;
                res = RmGetList(handle, out pnProcInfoNeeded, ref pnProcInfo, null, ref rebootReasons);
                if (res == ERROR_MORE_DATA && pnProcInfoNeeded > 0)
                {
                    var infos = new RM_PROCESS_INFO[pnProcInfoNeeded];
                    pnProcInfo = pnProcInfoNeeded;
                    res = RmGetList(handle, out pnProcInfoNeeded, ref pnProcInfo, infos, ref rebootReasons);
                    if (res == 0)
                    {
                        var seen = new HashSet<int>();
                        for (int i = 0; i < pnProcInfo; i++)
                        {
                            int pid = infos[i].Process.dwProcessId;
                            if (seen.Add(pid))
                            {
                                result.Add(new LockingProcessInfo
                                {
                                    Pid = pid,
                                    Name = string.IsNullOrWhiteSpace(infos[i].strAppName) ? ("PID " + pid) : infos[i].strAppName,
                                    ServiceName = infos[i].strServiceShortName ?? ""
                                });
                            }
                        }
                    }
                }
            }
            finally
            {
                RmEndSession(handle);
            }

            return result;
        }

        // ==================== Privileges & Exact SDDL Backup/Restore ====================
        private const uint TOKEN_ADJUST_PRIVILEGES = 0x0020;
        private const uint TOKEN_QUERY = 0x0008;
        private const uint SE_PRIVILEGE_ENABLED = 0x00000002;
        private const int SE_FILE_OBJECT = 1;
        private const uint OWNER_SECURITY_INFORMATION = 0x00000001;
        private const uint DACL_SECURITY_INFORMATION = 0x00000004;
        private const uint PROTECTED_DACL_SECURITY_INFORMATION = 0x80000000;
        private const uint UNPROTECTED_DACL_SECURITY_INFORMATION = 0x20000000;
        private const ushort SE_DACL_PROTECTED = 0x1000;
        private const uint SDDL_REVISION_1 = 1;

        [StructLayout(LayoutKind.Sequential)]
        private struct LUID
        {
            public uint LowPart;
            public int HighPart;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct TOKEN_PRIVILEGES
        {
            public uint PrivilegeCount;
            public LUID Luid;
            public uint Attributes;
        }

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr LocalFree(IntPtr hMem);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool OpenProcessToken(IntPtr ProcessHandle, uint DesiredAccess, out IntPtr TokenHandle);

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool LookupPrivilegeValueW(string lpSystemName, string lpName, out LUID lpLuid);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool AdjustTokenPrivileges(
            IntPtr TokenHandle, bool DisableAllPrivileges, ref TOKEN_PRIVILEGES NewState,
            uint BufferLength, IntPtr PreviousState, IntPtr ReturnLength);

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        private static extern uint GetNamedSecurityInfoW(
            string pObjectName, int ObjectType, uint SecurityInfo,
            out IntPtr ppsidOwner, out IntPtr ppsidGroup,
            out IntPtr ppDacl, out IntPtr ppSacl,
            out IntPtr ppSecurityDescriptor);

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        private static extern uint SetNamedSecurityInfoW(
            string pObjectName, int ObjectType, uint SecurityInfo,
            IntPtr psidOwner, IntPtr psidGroup, IntPtr pDacl, IntPtr pSacl);

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool ConvertSecurityDescriptorToStringSecurityDescriptorW(
            IntPtr SecurityDescriptor, uint RequestedStringSDRevision, uint SecurityInformation,
            out IntPtr StringSecurityDescriptor, IntPtr StringSecurityDescriptorLen);

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool ConvertStringSecurityDescriptorToSecurityDescriptorW(
            string StringSecurityDescriptor, uint StringSDRevision,
            out IntPtr SecurityDescriptor, IntPtr SecurityDescriptorSize);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool GetSecurityDescriptorOwner(
            IntPtr pSecurityDescriptor, out IntPtr pOwner, out bool lpbOwnerDefaulted);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool GetSecurityDescriptorDacl(
            IntPtr pSecurityDescriptor, out bool lpbDaclPresent, out IntPtr pDacl, out bool lpbDaclDefaulted);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool GetSecurityDescriptorControl(
            IntPtr pSecurityDescriptor, out ushort pControl, out uint lpdwRevision);

        public static void EnableFileOwnershipPrivileges()
        {
            string[] privs = new[]
            {
                "SeTakeOwnershipPrivilege",
                "SeRestorePrivilege",
                "SeBackupPrivilege",
                "SeSecurityPrivilege"
            };

            IntPtr token;
            if (!OpenProcessToken(GetCurrentProcess(), TOKEN_ADJUST_PRIVILEGES | TOKEN_QUERY, out token))
                return;

            try
            {
                foreach (var name in privs)
                {
                    LUID luid;
                    if (LookupPrivilegeValueW(null, name, out luid))
                    {
                        var tp = new TOKEN_PRIVILEGES
                        {
                            PrivilegeCount = 1,
                            Luid = luid,
                            Attributes = SE_PRIVILEGE_ENABLED
                        };
                        AdjustTokenPrivileges(token, false, ref tp, 0, IntPtr.Zero, IntPtr.Zero);
                    }
                }
            }
            finally
            {
                CloseHandle(token);
            }
        }

        public static string CaptureFileSddl(string filePath)
        {
            EnableFileOwnershipPrivileges();
            IntPtr pOwner, pGroup, pDacl, pSacl, pSd;
            uint err = GetNamedSecurityInfoW(
                filePath, SE_FILE_OBJECT,
                OWNER_SECURITY_INFORMATION | DACL_SECURITY_INFORMATION,
                out pOwner, out pGroup, out pDacl, out pSacl, out pSd);

            if (err != 0)
                throw new Win32Exception((int)err, "无法读取文件安全描述符: " + filePath);

            try
            {
                IntPtr strPtr;
                if (!ConvertSecurityDescriptorToStringSecurityDescriptorW(
                    pSd, SDDL_REVISION_1,
                    OWNER_SECURITY_INFORMATION | DACL_SECURITY_INFORMATION,
                    out strPtr, IntPtr.Zero))
                {
                    throw new Win32Exception(Marshal.GetLastWin32Error(), "无法将安全描述符转换为 SDDL");
                }
                try
                {
                    return Marshal.PtrToStringUni(strPtr);
                }
                finally
                {
                    LocalFree(strPtr);
                }
            }
            finally
            {
                LocalFree(pSd);
            }
        }

        public static void ApplyFileSddl(string filePath, string sddl)
        {
            if (string.IsNullOrWhiteSpace(sddl))
                throw new ArgumentException("SDDL 不能为空");

            EnableFileOwnershipPrivileges();

            // Fast no-op if current Owner + DACL already match target SDDL exactly
            try
            {
                string currentSddl = CaptureFileSddl(filePath);
                if (string.Equals(currentSddl, sddl, StringComparison.OrdinalIgnoreCase))
                    return;
            }
            catch { }

            IntPtr pSd;
            if (!ConvertStringSecurityDescriptorToSecurityDescriptorW(sddl, SDDL_REVISION_1, out pSd, IntPtr.Zero))
                throw new Win32Exception(Marshal.GetLastWin32Error(), "无法解析 SDDL 字符串");

            try
            {
                IntPtr pOwner;
                bool ownerDef;
                if (!GetSecurityDescriptorOwner(pSd, out pOwner, out ownerDef))
                    throw new Win32Exception(Marshal.GetLastWin32Error(), "无法解析 Owner SID");

                bool daclPresent, daclDef;
                IntPtr pDacl;
                if (!GetSecurityDescriptorDacl(pSd, out daclPresent, out pDacl, out daclDef))
                    throw new Win32Exception(Marshal.GetLastWin32Error(), "无法解析 DACL");

                ushort control;
                uint rev;
                bool isProtected = false;
                if (GetSecurityDescriptorControl(pSd, out control, out rev))
                {
                    isProtected = (control & SE_DACL_PROTECTED) != 0;
                }

                // Step 1: Set Owner first (requires SeTakeOwnership + SeRestore for arbitrary owners like TrustedInstaller)
                if (pOwner != IntPtr.Zero)
                {
                    uint errOwner = SetNamedSecurityInfoW(
                        filePath, SE_FILE_OBJECT, OWNER_SECURITY_INFORMATION,
                        pOwner, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
                    if (errOwner != 0)
                        throw new Win32Exception((int)errOwner, "无法恢复文件所有者 (Owner)");
                }

                // Step 2: Set DACL with exact protection flag
                if (daclPresent)
                {
                    uint secInfo = DACL_SECURITY_INFORMATION |
                        (isProtected ? PROTECTED_DACL_SECURITY_INFORMATION : UNPROTECTED_DACL_SECURITY_INFORMATION);
                    uint errDacl = SetNamedSecurityInfoW(
                        filePath, SE_FILE_OBJECT, secInfo,
                        IntPtr.Zero, IntPtr.Zero, pDacl, IntPtr.Zero);
                    if (errDacl != 0)
                        throw new Win32Exception((int)errDacl, "无法恢复文件访问权限 (DACL)");
                }
            }
            finally
            {
                LocalFree(pSd);
            }
        }

        public static void GrantTemporaryAdminFullControl(string filePath)
        {
            // Owner = Builtin Administrators (BA), DACL = Protected: Admin Full, System Full, Users Read+Exec
            const string tempSddl = "O:BAD:P(A;;FA;;;BA)(A;;FA;;;SY)(A;;0x1200a9;;;BU)";
            ApplyFileSddl(filePath, tempSddl);
        }

        public static void GrantTemporaryAdminDirWrite(string dirPath)
        {
            // Owner = Builtin Administrators (BA), DACL = Protected: Admin/System Full, Users/Everyone/AllAppPackages Read+Exec
            const string tempDirSddl = "O:BAD:P(A;;FA;;;BA)(A;;FA;;;SY)(A;;0x1200a9;;;BU)(A;;0x1200a9;;;WD)(A;;0x1200a9;;;AC)";
            ApplyFileSddl(dirPath, tempDirSddl);
        }

        private const uint MOVEFILE_REPLACE_EXISTING = 0x1;
        private const uint MOVEFILE_WRITE_THROUGH = 0x8;

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool MoveFileExW(string lpExistingFileName, string lpNewFileName, uint dwFlags);

        public static void AtomicReplaceFile(string sourceTempPath, string destPath)
        {
            if (string.IsNullOrWhiteSpace(sourceTempPath))
                throw new ArgumentException("临时源文件路径不能为空");
            if (string.IsNullOrWhiteSpace(destPath))
                throw new ArgumentException("目标文件路径不能为空");

            if (!MoveFileExW(sourceTempPath, destPath, MOVEFILE_REPLACE_EXISTING | MOVEFILE_WRITE_THROUGH))
            {
                int err = Marshal.GetLastWin32Error();
                throw new Win32Exception(err, string.Format("替换文件失败 ({0} -> {1}, Win32={2})", sourceTempPath, destPath, err));
            }
        }

        // ==================== Authenticode & Windows Catalog Signature Verification ====================
        private static readonly Guid WINTRUST_ACTION_GENERIC_VERIFY_V2 =
            new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
        private static readonly Guid DRIVER_ACTION_VERIFY =
            new Guid("F750E6C3-38EE-11d1-85E5-00C04FC295EE");

        private const uint WTD_UI_NONE = 2;
        private const uint WTD_REVOKE_NONE = 0;
        private const uint WTD_CHOICE_FILE = 1;
        private const uint WTD_CHOICE_CATALOG = 2;
        private const uint WTD_STATEACTION_VERIFY = 1;
        private const uint WTD_STATEACTION_CLOSE = 2;
        private const uint WTD_CACHE_ONLY_URL_RETRIEVAL = 0x00001000;
        private const uint TRUST_E_NOSIGNATURE = 0x800B0100;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WINTRUST_FILE_INFO
        {
            public uint cbStruct;
            [MarshalAs(UnmanagedType.LPWStr)]
            public string pcwszFilePath;
            public IntPtr hFile;
            public IntPtr pgKnownSubject;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WINTRUST_CATALOG_INFO
        {
            public uint cbStruct;
            public uint dwCatalogVersion;
            [MarshalAs(UnmanagedType.LPWStr)]
            public string pcwszCatalogFilePath;
            [MarshalAs(UnmanagedType.LPWStr)]
            public string pcwszMemberTag;
            [MarshalAs(UnmanagedType.LPWStr)]
            public string pcwszMemberFilePath;
            public IntPtr hMemberFile;
            public IntPtr pbCalculatedFileHash;
            public uint cbCalculatedFileHash;
            public IntPtr pcCatalogContext;
            public IntPtr hCatAdmin;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WINTRUST_DATA
        {
            public uint cbStruct;
            public IntPtr pPolicyCallbackData;
            public IntPtr pSIPClientData;
            public uint dwUIChoice;
            public uint fdwRevocationChecks;
            public uint dwUnionChoice;
            public IntPtr pUnionInfo; // Points to WINTRUST_FILE_INFO or WINTRUST_CATALOG_INFO
            public uint dwStateAction;
            public IntPtr hWVTStateData;
            public IntPtr pwszURLReference;
            public uint dwProvFlags;
            public uint dwUIContext;
            public IntPtr pSignatureSettings;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct CATALOG_INFO
        {
            public uint cbStruct;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string wszCatalogFile;
        }

        [DllImport("wintrust.dll", ExactSpelling = true, SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern uint WinVerifyTrust(IntPtr hwnd, [MarshalAs(UnmanagedType.LPStruct)] Guid pgActionID, ref WINTRUST_DATA pWVTData);

        [DllImport("wintrust.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool CryptCATAdminAcquireContext2(
            out IntPtr phCatAdmin, IntPtr pgSubsystem,
            [MarshalAs(UnmanagedType.LPWStr)] string pwszHashAlgorithm,
            IntPtr pStrongHashPolicy, uint dwFlags);

        [DllImport("wintrust.dll", SetLastError = true)]
        private static extern bool CryptCATAdminReleaseContext(IntPtr hCatAdmin, uint dwFlags);

        [DllImport("wintrust.dll", SetLastError = true)]
        private static extern bool CryptCATAdminCalcHashFromFileHandle2(
            IntPtr hCatAdmin, IntPtr hFile, ref uint pcbHash, byte[] pbHash, uint dwFlags);

        [DllImport("wintrust.dll", SetLastError = true)]
        private static extern IntPtr CryptCATAdminEnumCatalogFromHash(
            IntPtr hCatAdmin, byte[] pbHash, uint cbHash, uint dwFlags, ref IntPtr phPrevCatInfo);

        [DllImport("wintrust.dll", SetLastError = true)]
        private static extern bool CryptCATAdminReleaseCatalogContext(IntPtr hCatAdmin, IntPtr hCatInfo, uint dwFlags);

        [DllImport("wintrust.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool CryptCATCatalogInfoFromContext(IntPtr hCatInfo, ref CATALOG_INFO psCatInfo, uint dwFlags);

        public static SignatureCheckResult VerifyFileSignature(string filePath)
        {
            var res = new SignatureCheckResult
            {
                IsValid = false,
                IsCatalogSigned = false,
                StatusText = "文件不存在",
                SignerSubject = "",
                SignerCommonName = ""
            };

            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
                return res;

            // 1. Try embedded signature first
            uint embeddedStatus = VerifyEmbeddedTrust(filePath);
            if (embeddedStatus == 0)
            {
                res.IsValid = true;
                res.TrustErrorCode = 0;
                res.StatusText = "有效（内嵌数字签名）";
                ExtractCertSigner(filePath, res);
                return res;
            }

            // 2. If no embedded signature (common for Windows DriverStore WHQL DLLs), verify via Windows Catalog (.cat)
            if (embeddedStatus == TRUST_E_NOSIGNATURE)
            {
                string catFile;
                uint catStatus = VerifyCatalogTrust(filePath, out catFile);
                if (catStatus == 0)
                {
                    res.IsValid = true;
                    res.IsCatalogSigned = true;
                    res.TrustErrorCode = 0;
                    res.StatusText = "有效（Windows WHQL 目录签名）";
                    if (!string.IsNullOrEmpty(catFile))
                        ExtractCertSigner(catFile, res);
                    return res;
                }
                else
                {
                    res.TrustErrorCode = catStatus;
                    res.StatusText = FormatTrustError(catStatus);
                    return res;
                }
            }

            // 3. Embedded signature exists but failed verification (e.g., hash mismatch / tampered)
            res.TrustErrorCode = embeddedStatus;
            res.StatusText = FormatTrustError(embeddedStatus);
            ExtractCertSigner(filePath, res);
            return res;
        }

        private static uint VerifyEmbeddedTrust(string filePath)
        {
            var fileInfo = new WINTRUST_FILE_INFO
            {
                cbStruct = (uint)Marshal.SizeOf(typeof(WINTRUST_FILE_INFO)),
                pcwszFilePath = filePath,
                hFile = IntPtr.Zero,
                pgKnownSubject = IntPtr.Zero
            };

            IntPtr pFileInfo = Marshal.AllocHGlobal(Marshal.SizeOf(fileInfo));
            try
            {
                Marshal.StructureToPtr(fileInfo, pFileInfo, false);
                var data = new WINTRUST_DATA
                {
                    cbStruct = (uint)Marshal.SizeOf(typeof(WINTRUST_DATA)),
                    dwUIChoice = WTD_UI_NONE,
                    fdwRevocationChecks = WTD_REVOKE_NONE,
                    dwUnionChoice = WTD_CHOICE_FILE,
                    pUnionInfo = pFileInfo,
                    dwStateAction = WTD_STATEACTION_VERIFY,
                    dwProvFlags = WTD_CACHE_ONLY_URL_RETRIEVAL
                };

                uint status = WinVerifyTrust(IntPtr.Zero, WINTRUST_ACTION_GENERIC_VERIFY_V2, ref data);
                data.dwStateAction = WTD_STATEACTION_CLOSE;
                WinVerifyTrust(IntPtr.Zero, WINTRUST_ACTION_GENERIC_VERIFY_V2, ref data);
                return status;
            }
            finally
            {
                Marshal.FreeHGlobal(pFileInfo);
            }
        }

        private static uint VerifyCatalogTrust(string filePath, out string matchedCatalogPath)
        {
            matchedCatalogPath = null;
            string[] algos = new[] { "SHA256", "SHA1" };

            foreach (var algo in algos)
            {
                IntPtr hCatAdmin;
                if (!CryptCATAdminAcquireContext2(out hCatAdmin, IntPtr.Zero, algo, IntPtr.Zero, 0))
                    continue;

                try
                {
                    using (var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    {
                        IntPtr hFile = fs.SafeFileHandle.DangerousGetHandle();
                        uint hashLen = 0;
                        CryptCATAdminCalcHashFromFileHandle2(hCatAdmin, hFile, ref hashLen, null, 0);
                        if (hashLen == 0) continue;

                        byte[] hash = new byte[hashLen];
                        if (!CryptCATAdminCalcHashFromFileHandle2(hCatAdmin, hFile, ref hashLen, hash, 0))
                            continue;

                        string memberTag = BytesToHex(hash, (int)hashLen);
                        IntPtr prevCat = IntPtr.Zero;
                        IntPtr hCatInfo = CryptCATAdminEnumCatalogFromHash(hCatAdmin, hash, hashLen, 0, ref prevCat);
                        while (hCatInfo != IntPtr.Zero)
                        {
                            var catInfo = new CATALOG_INFO { cbStruct = (uint)Marshal.SizeOf(typeof(CATALOG_INFO)) };
                            if (CryptCATCatalogInfoFromContext(hCatInfo, ref catInfo, 0))
                            {
                                uint status = VerifySingleCatalogEntry(hCatAdmin, catInfo.wszCatalogFile, memberTag, filePath, hFile, hash);
                                if (status == 0)
                                {
                                    matchedCatalogPath = catInfo.wszCatalogFile;
                                    CryptCATAdminReleaseCatalogContext(hCatAdmin, hCatInfo, 0);
                                    return 0;
                                }
                            }
                            prevCat = hCatInfo;
                            hCatInfo = CryptCATAdminEnumCatalogFromHash(hCatAdmin, hash, hashLen, 0, ref prevCat);
                        }
                    }
                }
                catch { }
                finally
                {
                    CryptCATAdminReleaseContext(hCatAdmin, 0);
                }
            }

            return TRUST_E_NOSIGNATURE;
        }

        private static uint VerifySingleCatalogEntry(
            IntPtr hCatAdmin, string catalogPath, string memberTag,
            string memberPath, IntPtr hMemberFile, byte[] hash)
        {
            IntPtr pHash = Marshal.AllocHGlobal(hash.Length);
            IntPtr pCatStruct = IntPtr.Zero;
            try
            {
                Marshal.Copy(hash, 0, pHash, hash.Length);
                var wci = new WINTRUST_CATALOG_INFO
                {
                    cbStruct = (uint)Marshal.SizeOf(typeof(WINTRUST_CATALOG_INFO)),
                    dwCatalogVersion = 0,
                    pcwszCatalogFilePath = catalogPath,
                    pcwszMemberTag = memberTag,
                    pcwszMemberFilePath = memberPath,
                    hMemberFile = hMemberFile,
                    pbCalculatedFileHash = pHash,
                    cbCalculatedFileHash = (uint)hash.Length,
                    hCatAdmin = hCatAdmin
                };

                pCatStruct = Marshal.AllocHGlobal(Marshal.SizeOf(wci));
                Marshal.StructureToPtr(wci, pCatStruct, false);

                var data = new WINTRUST_DATA
                {
                    cbStruct = (uint)Marshal.SizeOf(typeof(WINTRUST_DATA)),
                    dwUIChoice = WTD_UI_NONE,
                    fdwRevocationChecks = WTD_REVOKE_NONE,
                    dwUnionChoice = WTD_CHOICE_CATALOG,
                    pUnionInfo = pCatStruct,
                    dwStateAction = WTD_STATEACTION_VERIFY,
                    dwProvFlags = WTD_CACHE_ONLY_URL_RETRIEVAL
                };

                uint status = WinVerifyTrust(IntPtr.Zero, WINTRUST_ACTION_GENERIC_VERIFY_V2, ref data);
                data.dwStateAction = WTD_STATEACTION_CLOSE;
                WinVerifyTrust(IntPtr.Zero, WINTRUST_ACTION_GENERIC_VERIFY_V2, ref data);
                return status;
            }
            finally
            {
                if (pCatStruct != IntPtr.Zero) Marshal.FreeHGlobal(pCatStruct);
                Marshal.FreeHGlobal(pHash);
            }
        }

        private static void ExtractCertSigner(string signedFilePath, SignatureCheckResult res)
        {
            X509Certificate cert = null;
            try
            {
                cert = X509Certificate.CreateFromSignedFile(signedFilePath);
                using (var cert2 = new X509Certificate2(cert))
                {
                    res.SignerSubject = cert2.Subject ?? "";
                    res.SignerCommonName = cert2.GetNameInfo(X509NameType.SimpleName, false) ?? "";
                    try
                    {
                        var pk = cert2.PublicKey;
                        if (pk != null)
                        {
                            if (pk.Oid != null && !string.IsNullOrWhiteSpace(pk.Oid.FriendlyName))
                                res.PublicKeyAlgorithm = pk.Oid.FriendlyName;
                            else if (pk.Oid != null)
                                res.PublicKeyAlgorithm = pk.Oid.Value ?? "";
                            if (pk.EncodedKeyValue != null && pk.EncodedKeyValue.RawData != null)
                                res.PublicKeyEncodedBytes = pk.EncodedKeyValue.RawData.Length;
                            if (pk.Key != null)
                                res.PublicKeySizeBits = pk.Key.KeySize;
                        }
                    }
                    catch { }
                }
            }
            catch { }
            finally
            {
                if (cert != null)
                {
                    try { cert.Dispose(); } catch { }
                }
            }
        }

        private static string FormatTrustError(uint code)
        {
            switch (code)
            {
                case 0: return "有效";
                case 0x800B0100: return "无有效数字签名 / 哈希不匹配目录";
                case 0x80096010: return "签名已损坏（文件内容已被修改）";
                case 0x800B0109: return "证书链不受信任";
                case 0x800B0101: return "证书已过期";
                default: return string.Format("签名校验失败 (0x{0:X8})", code);
            }
        }

        private static string BytesToHex(byte[] bytes, int len)
        {
            var sb = new StringBuilder(len * 2);
            for (int i = 0; i < len; i++)
                sb.AppendFormat("{0:X2}", bytes[i]);
            return sb.ToString();
        }

        // ==================== SetupAPI Device Properties (No Enum ACL Mutation) ====================
        private const uint SPDRP_DEVICEDESC = 0x00000000;
        private const uint SPDRP_FRIENDLYNAME = 0x0000000C;

        [StructLayout(LayoutKind.Sequential)]
        private struct SP_DEVINFO_DATA
        {
            public uint cbSize;
            public Guid ClassGuid;
            public uint DevInst;
            public IntPtr Reserved;
        }

        [DllImport("setupapi.dll", SetLastError = true)]
        private static extern IntPtr SetupDiCreateDeviceInfoList(IntPtr ClassGuid, IntPtr hwndParent);

        [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool SetupDiOpenDeviceInfoW(
            IntPtr DeviceInfoSet,
            string DeviceInstanceId,
            IntPtr hwndParent,
            uint OpenFlags,
            ref SP_DEVINFO_DATA DeviceInfoData);

        [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool SetupDiSetDeviceRegistryPropertyW(
            IntPtr DeviceInfoSet,
            ref SP_DEVINFO_DATA DeviceInfoData,
            uint Property,
            byte[] PropertyBuffer,
            uint PropertyBufferSize);

        [DllImport("setupapi.dll", SetLastError = true)]
        private static extern bool SetupDiDestroyDeviceInfoList(IntPtr DeviceInfoSet);

        public static bool SetDeviceFriendlyName(string pnpDeviceId, string friendlyName, out string error)
        {
            return SetDeviceRegistryStringProperty(pnpDeviceId, SPDRP_FRIENDLYNAME, "FriendlyName", friendlyName, out error);
        }

        public static bool SetDeviceDescription(string pnpDeviceId, string deviceDesc, out string error)
        {
            return SetDeviceRegistryStringProperty(pnpDeviceId, SPDRP_DEVICEDESC, "DeviceDesc", deviceDesc, out error);
        }

        private static bool SetDeviceRegistryStringProperty(string pnpDeviceId, uint propId, string propLabel, string value, out string error)
        {
            error = "";
            if (string.IsNullOrWhiteSpace(pnpDeviceId))
            {
                error = "无效的设备实例 ID";
                return false;
            }

            IntPtr devInfo = SetupDiCreateDeviceInfoList(IntPtr.Zero, IntPtr.Zero);
            if (devInfo == IntPtr.Zero || devInfo == new IntPtr(-1))
            {
                error = "SetupDiCreateDeviceInfoList 失败: " + Marshal.GetLastWin32Error();
                return false;
            }

            try
            {
                var data = new SP_DEVINFO_DATA
                {
                    cbSize = (uint)Marshal.SizeOf(typeof(SP_DEVINFO_DATA))
                };
                if (!SetupDiOpenDeviceInfoW(devInfo, pnpDeviceId, IntPtr.Zero, 0, ref data))
                {
                    error = "无法打开设备实例: " + Marshal.GetLastWin32Error();
                    return false;
                }

                byte[] buf = null;
                uint size = 0;
                if (!string.IsNullOrEmpty(value))
                {
                    buf = Encoding.Unicode.GetBytes(value + "\0");
                    size = (uint)buf.Length;
                }

                if (!SetupDiSetDeviceRegistryPropertyW(devInfo, ref data, propId, buf, size))
                {
                    int err = Marshal.GetLastWin32Error();
                    if (buf == null && (err == 2 || err == 13 || err == 1168))
                        return true;
                    error = "写入设备 " + propLabel + " 失败: " + err;
                    return false;
                }

                return true;
            }
            finally
            {
                SetupDiDestroyDeviceInfoList(devInfo);
            }
        }

        // ==================== DXGI Adapter Description Query (Exact Game-Visible Name) ====================
        private static readonly Guid IID_IDXGIFactory1 = new Guid("770aae78-f26f-4dba-a829-253c83d1b387");
        private const int DXGI_ERROR_NOT_FOUND = unchecked((int)0x887A0002);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DXGI_ADAPTER_DESC1
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string Description;
            public uint VendorId;
            public uint DeviceId;
            public uint SubSysId;
            public uint Revision;
            public UIntPtr DedicatedVideoMemory;
            public UIntPtr DedicatedSystemMemory;
            public UIntPtr SharedSystemMemory;
            public uint AdapterLuidLow;
            public int AdapterLuidHigh;
            public uint Flags;
        }

        [DllImport("dxgi.dll")]
        private static extern int CreateDXGIFactory1(ref Guid riid, out IntPtr ppFactory);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int EnumAdapters1Delegate(IntPtr factory, uint adapterIndex, out IntPtr ppAdapter);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int GetDesc1Delegate(IntPtr adapter, out DXGI_ADAPTER_DESC1 pDesc);

        public static List<string> QueryDxgiAdapterSummaries()
        {
            var list = new List<string>();
            IntPtr factory = IntPtr.Zero;
            try
            {
                Guid iid = IID_IDXGIFactory1;
                if (CreateDXGIFactory1(ref iid, out factory) != 0 || factory == IntPtr.Zero)
                    return list;

                IntPtr vtable = Marshal.ReadIntPtr(factory);
                IntPtr enumPtr = Marshal.ReadIntPtr(vtable, 12 * IntPtr.Size);
                var enumAdapters1 = (EnumAdapters1Delegate)Marshal.GetDelegateForFunctionPointer(enumPtr, typeof(EnumAdapters1Delegate));

                for (uint i = 0; i < 16; i++)
                {
                    IntPtr adapter;
                    int hr = enumAdapters1(factory, i, out adapter);
                    if (hr == DXGI_ERROR_NOT_FOUND || hr < 0 || adapter == IntPtr.Zero)
                        break;

                    try
                    {
                        IntPtr aVtable = Marshal.ReadIntPtr(adapter);
                        IntPtr descPtr = Marshal.ReadIntPtr(aVtable, 10 * IntPtr.Size);
                        var getDesc1 = (GetDesc1Delegate)Marshal.GetDelegateForFunctionPointer(descPtr, typeof(GetDesc1Delegate));
                        DXGI_ADAPTER_DESC1 desc;
                        if (getDesc1(adapter, out desc) == 0)
                        {
                            list.Add(string.Format("#{0}: {1} (VEN_{2:X4}&DEV_{3:X4})",
                                i, (desc.Description ?? "").Trim(), desc.VendorId, desc.DeviceId));
                        }
                    }
                    finally
                    {
                        Marshal.Release(adapter);
                    }
                }
            }
            catch { }
            finally
            {
                if (factory != IntPtr.Zero)
                    Marshal.Release(factory);
            }
            return list;
        }

        // ==================== Environment Variable Change Broadcast (Non-Blocking) ====================
        private static readonly IntPtr HWND_BROADCAST = new IntPtr(0xFFFF);
        private const uint WM_SETTINGCHANGE = 0x001A;
        private const uint SMTO_ABORTIFHUNG = 0x0002;

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr SendMessageTimeoutW(
            IntPtr hWnd,
            uint Msg,
            UIntPtr wParam,
            string lParam,
            uint fuFlags,
            uint uTimeout,
            out UIntPtr lpdwResult);

        public static void BroadcastEnvironmentChange()
        {
            try
            {
                UIntPtr result;
                SendMessageTimeoutW(HWND_BROADCAST, WM_SETTINGCHANGE, UIntPtr.Zero, "Environment", SMTO_ABORTIFHUNG, 500, out result);
            }
            catch { }
        }
    }
}
