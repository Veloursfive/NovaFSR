using System;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;

[assembly: AssemblyTitle("NovaFSR")]
[assembly: AssemblyDescription("AMD FSR 4 驱动兼容与防闪退守护工具")]
[assembly: AssemblyCompany("时一Five")]
[assembly: AssemblyProduct("NovaFSR")]
[assembly: AssemblyCopyright("Copyright © 2026 时一Five")]
[assembly: AssemblyVersion("1.5.3.0")]
[assembly: AssemblyFileVersion("1.5.3.0")]

namespace NovaFSR
{
    public static class Program
    {
        private const string SingleInstanceMutexName = @"Global\NovaFSR_SingleInstance_ShiyiFive_V1";
        internal const string ActivateEventName = @"Global\NovaFSR_ActivateEvent_ShiyiFive_V1";

        [STAThread]
        public static int Main(string[] args)
        {
            if (args != null && args.Length > 0)
            {
                string cmd = args[0].Trim().ToLowerInvariant();
                if (cmd == "--recover")
                    return RunHeadlessBootRecover();
                if (cmd == "--status")
                    return RunHeadlessStatusDump();
            }

            bool createdNew;
            using (var mutex = new Mutex(true, SingleInstanceMutexName, out createdNew))
            {
                if (!createdNew)
                {
                    try
                    {
                        using (var ev = EventWaitHandle.OpenExisting(ActivateEventName))
                        {
                            ev.Set();
                            return 0;
                        }
                    }
                    catch
                    {
                        MessageBox.Show(
                            "NovaFSR 已经在运行中。",
                            "NovaFSR (by 时一Five)",
                            MessageBoxButton.OK,
                            MessageBoxImage.Information);
                        return 0;
                    }
                }

                var app = new Application();
                app.ShutdownMode = ShutdownMode.OnMainWindowClose;
                var win = new MainWindow();
                app.Run(win);
                return 0;
            }
        }

        private static int RunHeadlessBootRecover()
        {
            DriverEngine.AppendLog("boot_recover.log", "=== Boot self-heal recovery triggered ===");
            var res = DriverEngine.RestoreOriginal(isBootRecover: true, maxRetrySeconds: 20);
            DriverEngine.AppendLog("boot_recover.log", string.Format("Driver restore: Success={0}, Msg={1}", res.Success, res.Message));
            return res.Success ? 0 : 1;
        }

        [DllImport("kernel32.dll")]
        private static extern bool AttachConsole(int dwProcessId);

        private static int RunHeadlessStatusDump()
        {
            AttachConsole(-1);
            try { Console.OutputEncoding = System.Text.Encoding.UTF8; } catch { }
            Console.WriteLine("NovaFSR v" + DriverEngine.AppVersion + " | Author: " + DriverEngine.AuthorName);
            Console.WriteLine("DataDir: " + DriverEngine.PersistentDataDir);
            Console.WriteLine("IsAdmin: " + NativeWin32.IsAdministrator());
            Console.WriteLine("BootTaskArmed: " + DriverEngine.IsBootRecoveryTaskArmed());
            Console.WriteLine("TdrDelaySeconds: " + DriverEngine.GetTdrDelaySeconds());
            Console.WriteLine("Fsr4Watermark: " + DriverEngine.IsFsr4WatermarkEnabled());
            var sacSt = DriverEngine.GetSmartAppControlState();
            Console.WriteLine("SmartAppControl: " + sacSt + " (" + DriverEngine.DescribeSmartAppControlState(sacSt) + ")");
            var blbSt = DriverEngine.InspectAdrenalinUserBlb();
            Console.WriteLine("AdrenalinUserBlb: Exists=" + blbSt.Exists + " | Entries=" + blbSt.TotalEntries + " | Disabled=" + blbSt.DisabledProfiles.Count + " | " + blbSt.Summary);

            var wu = DriverEngine.CheckDriverAutoUpdateStatus();
            Console.WriteLine("WuDriverUpdatesBlocked: " + wu.WuDriverUpdatesBlocked);

            var gpus = DriverEngine.DiscoverAmdGpus();
            Console.WriteLine("AMD Discrete GPUs Found: " + gpus.Count + " (iGPUs auto-filtered)");
            foreach (var g in gpus)
            {
                Console.WriteLine("  - DisplayName: " + g.DisplayName);
                Console.WriteLine("    PNPDeviceID: " + g.PnpDeviceId + " (" + g.HardwareDevId + ")");
                Console.WriteLine("    DriverVersion: " + g.ShownDriverVersion + " (" + g.DriverVersion + ") | Status: " + g.Status + " | iGPU=" + g.IsLikelyIntegrated);
                string umdPath;
                var fsrOvr = DriverEngine.GetGpuFsrOverrideState(g, out umdPath);
                Console.WriteLine("    FsrOverride: " + fsrOvr + " (" + DriverEngine.DescribeFsrOverrideState(fsrOvr) + ")" + (string.IsNullOrEmpty(umdPath) ? "" : (" [" + umdPath + "]")));
                Console.WriteLine("    ComboLabel: " + g.ToString());
                Console.WriteLine("    amdxcffx64: " + g.AmdxcffxPath + " (v" + g.FileVersion + ")");
                Console.WriteLine("    SHA256: " + g.Sha256);
                Console.WriteLine("    Signature: Valid=" + (g.Signature != null && g.Signature.IsValid) +
                    " | Signer=" + (g.Signature != null ? g.Signature.SignerCommonName : ""));
                Console.WriteLine("    Scan: State=" + (g.Scan != null ? g.Scan.State.ToString() : "null") +
                    " | " + (g.Scan != null ? g.Scan.Message : ""));
                if (g.Scan != null && g.Scan.CrashFix != null)
                    Console.WriteLine("    DeltaForceCrashFix: Avail=" + g.Scan.CrashFix.Available +
                        " | Patched=" + g.Scan.CrashFix.AlreadyPatched + " | " + g.Scan.CrashFix.StatusSummary);
                if (g.Scan != null && g.Scan.LiteModel != null)
                    Console.WriteLine("    Fsr4LiteModel: Avail=" + g.Scan.LiteModel.Available +
                        " | Patched=" + g.Scan.LiteModel.AlreadyPatched + " | " + g.Scan.LiteModel.StatusSummary);
                if (g.Scan != null && g.Scan.CybomanExact != null)
                    Console.WriteLine("    CybomanExact: Pak=" + g.Scan.CybomanExact.PakPresent +
                        " | Arch=" + g.Scan.CybomanExact.TargetArch +
                        " | Avail=" + g.Scan.CybomanExact.Available +
                        " | Patched=" + g.Scan.CybomanExact.AlreadyPatched + " | " + g.Scan.CybomanExact.StatusSummary);
                if (g.Scan != null && g.Scan.QualityNativeAa != null)
                    Console.WriteLine(string.Format("    QualityNativeAa: Avail={0} | Patched={1} | Custom={2} | AllModes={3} | Pct={4}% | Ratio={5:0.00}x | {6}",
                        g.Scan.QualityNativeAa.Available,
                        g.Scan.QualityNativeAa.AlreadyPatched,
                        g.Scan.QualityNativeAa.SupportsCustomRatios,
                        g.Scan.QualityNativeAa.AllModesPatched,
                        g.Scan.QualityNativeAa.ActivePercent > 0 ? g.Scan.QualityNativeAa.ActivePercent : DriverEngine.ScaleRatioToPercent(g.Scan.QualityNativeAa.ActiveRatio > 0f ? g.Scan.QualityNativeAa.ActiveRatio : 1.5f),
                        g.Scan.QualityNativeAa.ActiveRatio > 0f ? g.Scan.QualityNativeAa.ActiveRatio : 1.5f,
                        g.Scan.QualityNativeAa.StatusSummary));
                var sp = GpuSpoofEngine.InspectGpu(g);
                Console.WriteLine("    GpuSpoof: State=" + sp.State + " | Orig=" + sp.OriginalHardwareName + " | " + sp.Summary);
            }
            return 0;
        }
    }
}
