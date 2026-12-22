$ErrorActionPreference = "Stop"

$RootDir = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$ExePath = Join-Path $RootDir "NovaFSR.exe"
$OrigDll = "C:\ProgramData\VeloursOS\NovaFSR\backups\amdxcffx64.2.4.0.4541.3F5B6386D0A3AB80.orig.dll"
$OrigSha = "3F5B6386D0A3AB8076B25DECE387A022728A81349466C66A6E945A1A8479B56B"

if (-not (Test-Path -LiteralPath $ExePath)) { throw "NovaFSR.exe not found: $ExePath" }
if (-not (Test-Path -LiteralPath $OrigDll)) { throw "Original backup DLL not found: $OrigDll" }

Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName PresentationFramework
[void][System.Reflection.Assembly]::LoadFrom($ExePath)

# Win32 LoadLibraryExW helper
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public static class LoaderCheck {
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern IntPtr LoadLibraryExW(string lpLibFileName, IntPtr hFile, uint dwFlags);
    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool FreeLibrary(IntPtr hModule);
    public static void VerifyLoad(string path) {
        IntPtr h = LoadLibraryExW(path, IntPtr.Zero, 1); // DONT_RESOLVE_DLL_REFERENCES
        if (h == IntPtr.Zero) throw new Exception("LoadLibraryExW failed: err=" + Marshal.GetLastWin32Error());
        FreeLibrary(h);
    }
}
"@

Write-Host "=== 1. Verifying C# DriverEngine on temporary copies ===" -ForegroundColor Cyan
$tmpDir = Join-Path $env:TEMP ("novafsr_e2e_" + [Guid]::NewGuid().ToString("N").Substring(0, 8))
New-Item -ItemType Directory -Force -Path $tmpDir | Out-Null

try {
    $cases = @(
        @{ Name = "P2+P3 (Default)";          Arch = "rx6000"; Mode = [NovaFSR.Fsr4ModelMode]::Default;      ExpectLite = $false; ExpectCybo = $false },
        @{ Name = "P2+P3+P5 (Cyboman rx6000)"; Arch = "rx6000"; Mode = [NovaFSR.Fsr4ModelMode]::CybomanExact; ExpectLite = $false; ExpectCybo = $true  },
        @{ Name = "P2+P3+P5 (Cyboman rx7000)"; Arch = "rx7000"; Mode = [NovaFSR.Fsr4ModelMode]::CybomanExact; ExpectLite = $false; ExpectCybo = $true  },
        @{ Name = "P2+P3+P5 (Cyboman rx9000)"; Arch = "rx9000"; Mode = [NovaFSR.Fsr4ModelMode]::CybomanExact; ExpectLite = $false; ExpectCybo = $true  },
        @{ Name = "P2+P3+P4 (FSR 4.1.2 Lite)"; Arch = "rx6000"; Mode = [NovaFSR.Fsr4ModelMode]::Lite;         ExpectLite = $true;  ExpectCybo = $false }
    )

    foreach ($c in $cases) {
        $testDll = Join-Path $tmpDir ($c.Name.Replace(" ", "_").Replace("(", "").Replace(")", "").Replace("+", "_") + ".dll")
        Copy-Item -LiteralPath $OrigDll -Destination $testDll -Force

        # Pre-scan
        $pre = [NovaFSR.DriverEngine]::ScanAmdxcffx($testDll, $c.Arch, $null)
        if ($pre.State -ne [NovaFSR.PatchScanState]::OriginalPatchable) {
            throw "[$($c.Name)] Pre-scan unexpected state: $($pre.State) ($($pre.Message))"
        }

        # Apply via C# DriverEngine
        $res = [NovaFSR.DriverEngine]::ApplyPatchToStandaloneCopy($testDll, $c.Arch, $true, $c.Mode)
        if (-not $res.Success) {
            throw "[$($c.Name)] Apply failed: $($res.Message)"
        }

        # Post-scan (both with explicit arch and without arch hint!)
        $post = [NovaFSR.DriverEngine]::ScanAmdxcffx($testDll, $c.Arch, $null)
        $postNoHint = [NovaFSR.DriverEngine]::ScanAmdxcffx($testDll, $null, $null)
        if ($post.State -ne [NovaFSR.PatchScanState]::Patched) { throw "[$($c.Name)] Post-scan state != Patched" }
        if (-not $post.CrashFix.AlreadyPatched) { throw "[$($c.Name)] P3 CrashFix not detected" }
        if ($post.LiteModel.AlreadyPatched -ne $c.ExpectLite) { throw "[$($c.Name)] P4 Lite mismatch" }
        if ($post.CybomanExact.AlreadyPatched -ne $c.ExpectCybo) { throw "[$($c.Name)] P5 CybomanExact mismatch (with arch)" }
        if ($postNoHint.CybomanExact.AlreadyPatched -ne $c.ExpectCybo) { throw "[$($c.Name)] P5 CybomanExact mismatch (no arch hint)" }

        # Verify PE CheckSum & Windows Loader
        $fs = [System.IO.File]::OpenRead($testDll)
        try {
            $csOff = 0; $calcCs = [uint32]0
            $okCs = [NovaFSR.NativeWin32]::TryComputePeCheckSum($fs, [ref]$csOff, [ref]$calcCs)
            if (-not $okCs) { throw "[$($c.Name)] TryComputePeCheckSum failed" }
            $fs.Seek($csOff, [System.IO.SeekOrigin]::Begin) | Out-Null
            $hdrBytes = New-Object byte[] 4
            [void]$fs.Read($hdrBytes, 0, 4)
            $hdrCs = [BitConverter]::ToUInt32($hdrBytes, 0)
            if ($hdrCs -ne $calcCs) { throw "[$($c.Name)] CheckSum mismatch: hdr=$hdrCs calc=$calcCs" }
        } finally { $fs.Dispose() }

        [LoaderCheck]::VerifyLoad($testDll)

        # Verify Cyboman Exact watermark strings (exact equal-length in-place replacement in .rdata)
        $dllBytes = [System.IO.File]::ReadAllBytes($testDll)
        $dllAscii = [System.Text.Encoding]::GetEncoding(28591).GetString($dllBytes)
        $hasOrigR2 = $dllAscii.Contains("`0FSR4-i8-2`0")
        $hasOrigR3 = $dllAscii.Contains("`0FSR4-i8`0")
        $hasOrigR4 = $dllAscii.Contains("`0FSR4`0")
        $hasCyboR2 = $dllAscii.Contains("`0FSR4-C8-2`0")
        $hasCyboR3 = $dllAscii.Contains("`0FSR4-C8`0")
        $hasCyboR4 = $dllAscii.Contains("`0FS4C`0")
        if ($c.Name -like "*rx6000*") {
            if (-not $hasCyboR2 -or $hasOrigR2 -or -not $hasOrigR3 -or $hasCyboR3 -or -not $hasOrigR4 -or $hasCyboR4) {
                throw "[$($c.Name)] Watermark check failed: origR2=$hasOrigR2 cyboR2=$hasCyboR2 origR3=$hasOrigR3 cyboR3=$hasCyboR3 origR4=$hasOrigR4 cyboR4=$hasCyboR4"
            }
        } elseif ($c.Name -like "*rx7000*") {
            if (-not $hasCyboR3 -or $hasOrigR3 -or -not $hasOrigR2 -or $hasCyboR2 -or -not $hasOrigR4 -or $hasCyboR4) {
                throw "[$($c.Name)] Watermark check failed: origR2=$hasOrigR2 cyboR2=$hasCyboR2 origR3=$hasOrigR3 cyboR3=$hasCyboR3 origR4=$hasOrigR4 cyboR4=$hasCyboR4"
            }
        } elseif ($c.Name -like "*rx9000*") {
            if (-not $hasCyboR4 -or $hasOrigR4 -or -not $hasOrigR2 -or $hasCyboR2 -or -not $hasOrigR3 -or $hasCyboR3) {
                throw "[$($c.Name)] Watermark check failed: origR2=$hasOrigR2 cyboR2=$hasCyboR2 origR3=$hasOrigR3 cyboR3=$hasCyboR3 origR4=$hasOrigR4 cyboR4=$hasCyboR4"
            }
        } else {
            if (-not $hasOrigR2 -or -not $hasOrigR3 -or -not $hasOrigR4 -or $hasCyboR2 -or $hasCyboR3 -or $hasCyboR4) {
                throw "[$($c.Name)] Watermark check failed: origR2=$hasOrigR2 cyboR2=$hasCyboR2 origR3=$hasOrigR3 cyboR3=$hasCyboR3 origR4=$hasOrigR4 cyboR4=$hasCyboR4"
            }
        }

        # Restore from original backup & verify SHA256
        Copy-Item -LiteralPath $OrigDll -Destination $testDll -Force
        $restoredSha = [NovaFSR.DriverEngine]::ComputeSha256($testDll)
        if ($restoredSha -ne $OrigSha) { throw "[$($c.Name)] Restored SHA256 mismatch: $restoredSha" }

        Write-Host ("  [PASS] {0,-28} | {1} | Watermark=OK | Loader=OK | RestoreSHA=OK" -f $c.Name, $res.Message) -ForegroundColor Green
    }

    Write-Host "`n=== 2. Live Read-Only GPU Discovery on Current Machine ===" -ForegroundColor Cyan
    $gpus = [NovaFSR.DriverEngine]::DiscoverAmdGpus()
    Write-Host "AMD GPUs Found: $($gpus.Count)"
    foreach ($g in $gpus) {
        Write-Host "  GPU: $($g.DisplayName) | $($g.HardwareDevId) | iGPU=$($g.IsLikelyIntegrated) | Driver=$($g.ShownDriverVersion)"
        Write-Host "  DLL: $($g.AmdxcffxPath) (v$($g.FileVersion))"
        Write-Host "  Scan: $($g.Scan.State) | $($g.Scan.Message)"
        if ($g.Scan.CrashFix)     { Write-Host "  P3 CrashFix:     Avail=$($g.Scan.CrashFix.Available) | Patched=$($g.Scan.CrashFix.AlreadyPatched) | $($g.Scan.CrashFix.StatusSummary)" }
        if ($g.Scan.LiteModel)    { Write-Host "  P4 LiteModel:    Avail=$($g.Scan.LiteModel.Available) | Patched=$($g.Scan.LiteModel.AlreadyPatched) | $($g.Scan.LiteModel.StatusSummary)" }
        if ($g.Scan.CybomanExact) { Write-Host "  P5 CybomanExact: Pak=$($g.Scan.CybomanExact.PakPresent) | Arch=$($g.Scan.CybomanExact.TargetArch) | Avail=$($g.Scan.CybomanExact.Available) | Patched=$($g.Scan.CybomanExact.AlreadyPatched) | $($g.Scan.CybomanExact.StatusSummary)" }
    }

    Write-Host "`n=== 3. Read-Only Stale GPU Spoof Record Check ===" -ForegroundColor Cyan
    $fakeRec = New-Object NovaFSR.GpuSpoofRecord
    $fakeRec.PnpDeviceId = "PCI\VEN_1002&DEV_FFFF&SUBSYS_00000000&REV_00\NONEXISTENT_TEST_SLOT"
    $fakeRec.ClassSubKey = "{4d36e968-e325-11ce-bfc1-08002be10318}\9999"
    $fakeRec.SpoofedName = "AMD Radeon RX 560"
    $inactiveReason = ""
    $isActive = [NovaFSR.GpuSpoofEngine]::IsSpoofRecordStillActiveInRegistry($fakeRec, [ref]$inactiveReason)
    if ($isActive -or [string]::IsNullOrWhiteSpace($inactiveReason)) {
        throw "Stale spoof record check failed: isActive=$isActive reason='$inactiveReason'"
    }
    Write-Host "  [PASS] Stale GpuSpoofRecord detected inactive: $inactiveReason" -ForegroundColor Green
}
finally {
    if (Test-Path -LiteralPath $tmpDir) { Remove-Item -Recurse -Force $tmpDir }
}
