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

# Generate crisp modern minimalist 256x256 vector icon (Steam dark slate squircle + luminous geometric prism)
Add-Type -AssemblyName System.Drawing
$sz = 256
$bmp = New-Object System.Drawing.Bitmap($sz, $sz)
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
$g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
$g.Clear([System.Drawing.Color]::Transparent)

# Squircle backdrop path
$pad = 16
$w = $sz - $pad * 2
$rad = 56
$bgPath = New-Object System.Drawing.Drawing2D.GraphicsPath
$bgPath.AddArc($pad, $pad, $rad, $rad, 180, 90)
$bgPath.AddArc($pad + $w - $rad, $pad, $rad, $rad, 270, 90)
$bgPath.AddArc($pad + $w - $rad, $pad + $w - $rad, $rad, $rad, 0, 90)
$bgPath.AddArc($pad, $pad + $w - $rad, $rad, $rad, 90, 90)
$bgPath.CloseFigure()

$bgGrad = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
    (New-Object System.Drawing.Point(0, 0)),
    (New-Object System.Drawing.Point($sz, $sz)),
    [System.Drawing.Color]::FromArgb(255, 29, 49, 71),
    [System.Drawing.Color]::FromArgb(255, 17, 22, 30)
)
$g.FillPath($bgGrad, $bgPath)

# Subtle crisp top-left inner rim glow
$rimPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(110, 102, 192, 244), 3.0)
$g.DrawPath($rimPen, $bgPath)

# Soft radial ambient glow behind prism
$glowPath = New-Object System.Drawing.Drawing2D.GraphicsPath
$glowPath.AddEllipse(44, 44, 168, 168)
$glowBrush = New-Object System.Drawing.Drawing2D.PathGradientBrush($glowPath)
$glowBrush.CenterColor = [System.Drawing.Color]::FromArgb(65, 26, 159, 255)
$glowBrush.SurroundColors = @([System.Drawing.Color]::FromArgb(0, 26, 159, 255))
$g.FillPath($glowBrush, $glowPath)

# Minimalist upward speed prism chevron (Steam electric blue gradient)
$chevPts = @(
    (New-Object System.Drawing.PointF(128, 52)),
    (New-Object System.Drawing.PointF(198, 134)),
    (New-Object System.Drawing.PointF(166, 134)),
    (New-Object System.Drawing.PointF(128, 90)),
    (New-Object System.Drawing.PointF(90, 134)),
    (New-Object System.Drawing.PointF(58, 134))
)
$chevGrad = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
    (New-Object System.Drawing.Point(60, 50)),
    (New-Object System.Drawing.Point(198, 140)),
    [System.Drawing.Color]::FromArgb(255, 102, 192, 244),
    [System.Drawing.Color]::FromArgb(255, 26, 159, 255)
)
$g.FillPolygon($chevGrad, $chevPts)

# Crisp geometric diamond core spark (Steam emerald accent)
$sparkPts = @(
    (New-Object System.Drawing.PointF(128, 122)),
    (New-Object System.Drawing.PointF(160, 160)),
    (New-Object System.Drawing.PointF(128, 198)),
    (New-Object System.Drawing.PointF(96, 160))
)
$sparkGrad = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
    (New-Object System.Drawing.Point(96, 122)),
    (New-Object System.Drawing.Point(160, 198)),
    [System.Drawing.Color]::FromArgb(255, 162, 224, 58),
    [System.Drawing.Color]::FromArgb(255, 117, 176, 34)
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
foreach ($r in $refs) { $cscArgs += "/reference:$r" }
$cscArgs += $sources

Write-Host "[1/2] Compiling NovaFSR.exe (Steam Dark UI + Anti-Crash Engine)..." -ForegroundColor Cyan
& $Csc @cscArgs
if ($LASTEXITCODE -ne 0) {
    throw "编译失败，退出码: $LASTEXITCODE"
}

# Verify companion assets (rules.json & optional cyboman_exact.pak)
$PakPath = Join-Path $OutDir "cyboman_exact.pak"
Write-Host "[2/2] Build succeeded!" -ForegroundColor Green
$items = @((Get-Item -LiteralPath $OutExe))
if (Test-Path -LiteralPath $RulesOut) { $items += (Get-Item -LiteralPath $RulesOut) }
if (Test-Path -LiteralPath $PakPath)  { $items += (Get-Item -LiteralPath $PakPath) }
else { Write-Warning "cyboman_exact.pak 未找到（P5 Cyboman Exact 加速包需随 NovaFSR.exe 一同分发，可运行 tools\build_cyboman_exact_pak.py 生成）。" }
$items | Select-Object FullName, Length, LastWriteTime | Format-Table -AutoSize

