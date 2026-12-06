param(
    [string]$OutExe = "WPSClickFlow.exe"
)

$ErrorActionPreference = "Stop"
$ProjectDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$Csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$WpfDir = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF"

if (-not (Test-Path $Csc)) {
    throw "未找到 .NET Framework 4.x C# 编译器: $Csc"
}

# Generate a clean embedded .ico file for the executable
$IconPath = Join-Path $ProjectDir "app.ico"
Add-Type -AssemblyName System.Drawing
$bmp = New-Object System.Drawing.Bitmap(64, 64)
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$g.Clear([System.Drawing.Color]::Transparent)
$rect = New-Object System.Drawing.Rectangle(4, 4, 56, 56)
$brush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
    $rect,
    [System.Drawing.Color]::FromArgb(37, 99, 235),
    [System.Drawing.Color]::FromArgb(13, 148, 136),
    45.0)
$g.FillEllipse($brush, $rect)
$pen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(220, 255, 255, 255), 3.0)
$g.DrawEllipse($pen, 6, 6, 52, 52)
$pts = @(
    (New-Object System.Drawing.PointF(22, 16)),
    (New-Object System.Drawing.PointF(22, 46)),
    (New-Object System.Drawing.PointF(30.5, 38.5)),
    (New-Object System.Drawing.PointF(37, 49)),
    (New-Object System.Drawing.PointF(42.5, 46)),
    (New-Object System.Drawing.PointF(35.5, 35.5)),
    (New-Object System.Drawing.PointF(46, 34.5))
)
$g.FillPolygon([System.Drawing.Brushes]::White, $pts)
$g.Dispose()
$brush.Dispose()
$pen.Dispose()

# Save valid PNG-in-ICO header (Vista+ crisp 64x64 icon)
$pngMs = New-Object System.IO.MemoryStream
$bmp.Save($pngMs, [System.Drawing.Imaging.ImageFormat]::Png)
$pngBytes = $pngMs.ToArray()
$pngMs.Dispose()
$bmp.Dispose()

$icoFs = [System.IO.File]::Create($IconPath)
$bw = New-Object System.IO.BinaryWriter($icoFs)
$bw.Write([UInt16]0)        # Reserved
$bw.Write([UInt16]1)        # Type: ICO
$bw.Write([UInt16]1)        # Count: 1
$bw.Write([Byte]64)         # Width
$bw.Write([Byte]64)         # Height
$bw.Write([Byte]0)          # ColorCount
$bw.Write([Byte]0)          # Reserved
$bw.Write([UInt16]1)        # Planes
$bw.Write([UInt16]32)       # BitCount
$bw.Write([UInt32]$pngBytes.Length)
$bw.Write([UInt32]22)       # Offset
$bw.Write($pngBytes)
$bw.Dispose()
$icoFs.Dispose()

$OutPath = Join-Path $ProjectDir $OutExe
$ManifestPath = Join-Path $ProjectDir "app.manifest"
$Sources = Get-ChildItem (Join-Path $ProjectDir "src") -Filter "*.cs" | ForEach-Object { $_.FullName }

$ArgsList = @(
    "/nologo",
    "/target:winexe",
    "/optimize+",
    "/platform:anycpu",
    "/out:$OutPath",
    "/win32manifest:$ManifestPath",
    "/win32icon:$IconPath",
    "/r:$WpfDir\PresentationCore.dll",
    "/r:$WpfDir\PresentationFramework.dll",
    "/r:$WpfDir\WindowsBase.dll",
    "/r:System.Xaml.dll",
    "/r:System.Windows.Forms.dll",
    "/r:System.Drawing.dll",
    "/r:System.Web.Extensions.dll"
) + $Sources

Write-Host "Compiling $OutPath ..."
& $Csc @ArgsList
if ($LASTEXITCODE -ne 0) {
    throw "编译失败，退出码: $LASTEXITCODE"
}

$fi = Get-Item $OutPath
Write-Host "Build succeeded: $($fi.FullName) ($([Math]::Round($fi.Length / 1KB, 1)) KB)"
