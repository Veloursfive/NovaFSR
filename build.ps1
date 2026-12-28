$ErrorActionPreference = "Stop"

$RootDir   = Split-Path -Parent $MyInvocation.MyCommand.Path
$OutDir    = $RootDir
$SrcDir    = Join-Path $RootDir "src"
$Manifest  = Join-Path $RootDir "app.manifest"
$RulesSrc  = Join-Path $RootDir "rules.json"
$OutExe    = Join-Path $OutDir "NovaFSR.exe"
$RulesOut  = Join-Path $OutDir "rules.json"
$IconPath  = Join-Path $RootDir "app.ico"

$FxDir = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
$Csc   = Join-Path $FxDir "csc.exe"
if (-not (Test-Path $Csc)) {
    throw "未找到 Windows 内置 C# 编译器: $Csc"
}

# Generate crisp minimalist 256x256 vector icon (Titanium silver squircle + charcoal chevron + industrial orange diamond core)
Add-Type -AssemblyName System.Drawing
$sz = 256
$bmp = New-Object System.Drawing.Bitmap($sz, $sz)
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
$g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
$g.Clear([System.Drawing.Color]::Transparent)

# Helper: build rounded-rect squircle path
function New-RoundedRectPath([float]$x, [float]$y, [float]$w, [float]$h, [float]$r) {
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $p.AddArc($x, $y, $r, $r, 180, 90)
    $p.AddArc($x + $w - $r, $y, $r, $r, 270, 90)
    $p.AddArc($x + $w - $r, $y + $h - $r, $r, $r, 0, 90)
    $p.AddArc($x, $y + $h - $r, $r, $r, 90, 90)
    $p.CloseFigure()
    return $p
}

# Warm titanium silver squircle backdrop (#F2F2EE -> #C4C5C0)
$pad = 16
$w = $sz - $pad * 2
$rad = 56
$bgPath = New-RoundedRectPath $pad $pad $w $w $rad
$bgGrad = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
    (New-Object System.Drawing.Point(0, 0)),
    (New-Object System.Drawing.Point($sz, $sz)),
    [System.Drawing.Color]::FromArgb(255, 0xF2, 0xF2, 0xEE),
    [System.Drawing.Color]::FromArgb(255, 0xC4, 0xC5, 0xC0)
)
$g.FillPath($bgGrad, $bgPath)

# Subtle inner metallic bevel highlight along top/inner edge
$innerPath = New-RoundedRectPath ($pad + 3) ($pad + 3) ($w - 6) ($w - 6) ($rad - 4)
$innerHiPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(208, 255, 255, 255), 3.0)
$g.DrawPath($innerHiPen, $innerPath)

# Crisp outer metallic border (#868884)
$rimPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 0x86, 0x88, 0x84), 3.0)
$g.DrawPath($rimPen, $bgPath)

# Restrained warm orange ambient glow behind the diamond core
$glowPath = New-Object System.Drawing.Drawing2D.GraphicsPath
$glowPath.AddEllipse(52, 86, 152, 152)
$glowBrush = New-Object System.Drawing.Drawing2D.PathGradientBrush($glowPath)
$glowBrush.CenterColor = [System.Drawing.Color]::FromArgb(48, 0xF5, 0x5B, 0x19)
$glowBrush.SurroundColors = @([System.Drawing.Color]::FromArgb(0, 0xF5, 0x5B, 0x19))
$g.FillPath($glowBrush, $glowPath)

# Classic upward chevron prism (original coordinates preserved)
$chevPts = @(
    (New-Object System.Drawing.PointF(128, 52)),
    (New-Object System.Drawing.PointF(198, 134)),
    (New-Object System.Drawing.PointF(166, 134)),
    (New-Object System.Drawing.PointF(128, 90)),
    (New-Object System.Drawing.PointF(90, 134)),
    (New-Object System.Drawing.PointF(58, 134))
)
$chevShadowPts = @(
    (New-Object System.Drawing.PointF(128, 54)),
    (New-Object System.Drawing.PointF(198, 136)),
    (New-Object System.Drawing.PointF(166, 136)),
    (New-Object System.Drawing.PointF(128, 92)),
    (New-Object System.Drawing.PointF(90, 136)),
    (New-Object System.Drawing.PointF(58, 136))
)
$chevShadowBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(168, 255, 255, 255))
$g.FillPolygon($chevShadowBrush, $chevShadowPts)

$chevGrad = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
    (New-Object System.Drawing.Point(60, 50)),
    (New-Object System.Drawing.Point(198, 140)),
    [System.Drawing.Color]::FromArgb(255, 0x34, 0x36, 0x33),
    [System.Drawing.Color]::FromArgb(255, 0x1A, 0x1B, 0x19)
)
$g.FillPolygon($chevGrad, $chevPts)

# Classic geometric diamond core spark (original coordinates preserved, industrial orange)
$sparkPts = @(
    (New-Object System.Drawing.PointF(128, 122)),
    (New-Object System.Drawing.PointF(160, 160)),
    (New-Object System.Drawing.PointF(128, 198)),
    (New-Object System.Drawing.PointF(96, 160))
)
$sparkShadowPts = @(
    (New-Object System.Drawing.PointF(128, 124)),
    (New-Object System.Drawing.PointF(160, 162)),
    (New-Object System.Drawing.PointF(128, 200)),
    (New-Object System.Drawing.PointF(96, 162))
)
$sparkShadowBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(152, 255, 255, 255))
$g.FillPolygon($sparkShadowBrush, $sparkShadowPts)

$sparkGrad = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
    (New-Object System.Drawing.Point(96, 122)),
    (New-Object System.Drawing.Point(160, 198)),
    [System.Drawing.Color]::FromArgb(255, 0xFF, 0x85, 0x44),
    [System.Drawing.Color]::FromArgb(255, 0xEE, 0x4F, 0x10)
)
$g.FillPolygon($sparkGrad, $sparkPts)

$g.Dispose()

# Save 256x256 PNG-in-ICO (width/height byte = 0 means 256 in ICO format)
$msPng = New-Object System.IO.MemoryStream
$bmp.Save($msPng, [System.Drawing.Imaging.ImageFormat]::Png)
$pngBytes = $msPng.ToArray()
$bmp.Dispose()
$msPng.Dispose()

$fsIco = [System.IO.File]::Create($IconPath)
$bw = New-Object System.IO.BinaryWriter($fsIco)
$bw.Write([uint16]0)
$bw.Write([uint16]1)
$bw.Write([uint16]1)
$bw.Write([byte]0) # 256px
$bw.Write([byte]0) # 256px
$bw.Write([byte]0)
$bw.Write([byte]0)
$bw.Write([uint16]1)
$bw.Write([uint16]32)
$bw.Write([uint32]$pngBytes.Length)
$bw.Write([uint32]22)
$bw.Write($pngBytes)
$bw.Dispose()
$fsIco.Dispose()

$sources = @(
    (Join-Path $SrcDir "NativeWin32.cs"),
    (Join-Path $SrcDir "DriverEngine.cs"),
    (Join-Path $SrcDir "GpuSpoofEngine.cs"),
    (Join-Path $SrcDir "SelfUpdater.cs"),
    (Join-Path $SrcDir "KnobAcousticEngine.cs"),
    (Join-Path $SrcDir "TitaniumControls.cs"),
    (Join-Path $SrcDir "MainWindow.cs"),
    (Join-Path $SrcDir "Program.cs")
)

$refs = @(
    "$FxDir\WPF\PresentationFramework.dll",
    "$FxDir\WPF\PresentationCore.dll",
    "$FxDir\WPF\WindowsBase.dll",
    "$FxDir\System.Xaml.dll",
    "$FxDir\System.Management.dll",
    "$FxDir\System.Windows.Forms.dll",
    "$FxDir\System.Drawing.dll",
    "$FxDir\System.Web.Extensions.dll",
    "$FxDir\System.IO.Compression.dll",
    "$FxDir\System.IO.Compression.FileSystem.dll"
)

$cscArgs = @(
    "/nologo",
    "/target:winexe",
    "/platform:x64",
    "/optimize+",
    "/utf8output",
    "/out:$OutExe",
    "/win32manifest:$Manifest",
    "/win32icon:$IconPath"
)

# Pack embedded Anthropic font family & theme artwork resources (WPF Pack URI: pack://application:,,,/NovaFSR;component/...)
$FontsDir = Join-Path $RootDir "assets\fonts"
$ThemesDir = Join-Path $RootDir "assets\themes"
$TempResources = Join-Path ([System.IO.Path]::GetTempPath()) ("NovaFSR_" + [Guid]::NewGuid().ToString("N") + ".g.resources")
$hasPackedResources = $false
$resEntries = @()
if (Test-Path -LiteralPath $FontsDir) {
    Get-ChildItem -LiteralPath $FontsDir -Filter "*.ttf" | Sort-Object Name | ForEach-Object {
        $resEntries += @{ Key = ("fonts/" + $_.Name.ToLowerInvariant()); Path = $_.FullName }
    }
}
if (Test-Path -LiteralPath $ThemesDir) {
    Get-ChildItem -LiteralPath $ThemesDir -File | Sort-Object Name | ForEach-Object {
        $resEntries += @{ Key = ("themes/" + $_.Name.ToLowerInvariant()); Path = $_.FullName }
    }
}
$SponsorDir = Join-Path $RootDir "assets\sponsor"
if (Test-Path -LiteralPath $SponsorDir) {
    Get-ChildItem -LiteralPath $SponsorDir -File | Sort-Object Name | ForEach-Object {
        $resEntries += @{ Key = ("sponsor/" + $_.Name.ToLowerInvariant()); Path = $_.FullName }
    }
}
if ($resEntries.Count -gt 0) {
    $rw = New-Object System.Resources.ResourceWriter($TempResources)
    try {
        foreach ($ent in $resEntries) {
            $msAsset = New-Object System.IO.MemoryStream(,[System.IO.File]::ReadAllBytes($ent.Path))
            $rw.AddResource($ent.Key, $msAsset)
        }
        $rw.Generate()
        $hasPackedResources = $true
    } finally {
        $rw.Dispose()
    }
    $cscArgs += "/resource:$TempResources,NovaFSR.g.resources"
}

foreach ($r in $refs) { $cscArgs += "/reference:$r" }
$cscArgs += $sources

Write-Host "[1/2] Compiling NovaFSR.exe (Titanium Knob UI + Anthropic Typography + Anti-Crash Engine)..." -ForegroundColor Cyan
try {
    & $Csc @cscArgs
    if ($LASTEXITCODE -ne 0) {
        throw "编译失败，退出码: $LASTEXITCODE"
    }
} finally {
    if ($hasPackedResources -and (Test-Path -LiteralPath $TempResources)) {
        Remove-Item -LiteralPath $TempResources -Force -ErrorAction SilentlyContinue
    }
}

# Verify companion assets (rules.json & optional cyboman_exact.pak)
$PakPath = Join-Path $OutDir "cyboman_exact.pak"
Write-Host "[2/2] Build succeeded!" -ForegroundColor Green
$items = @((Get-Item -LiteralPath $OutExe))
if (Test-Path -LiteralPath $RulesOut) { $items += (Get-Item -LiteralPath $RulesOut) }
if (Test-Path -LiteralPath $PakPath)  { $items += (Get-Item -LiteralPath $PakPath) }
else { Write-Warning "cyboman_exact.pak 未找到（P5 Cyboman Exact 加速包需随 NovaFSR.exe 一同分发，可运行 tools\build_cyboman_exact_pak.py 生成）。" }
$items | Select-Object FullName, Length, LastWriteTime | Format-Table -AutoSize

