$ErrorActionPreference = "Stop"
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$fw = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
$wpf = "$fw\WPF"
$winmd = "C:\Windows\System32\WinMetadata"
$outExe = Join-Path $PSScriptRoot "SwivoraWin.exe"
$testExe = Join-Path $PSScriptRoot "SwivoraTests.exe"
$icoPath = Join-Path $PSScriptRoot "SwivoraWin.ico"

Write-Output "=== 1. Generating SwivoraWin.ico ==="
Add-Type -AssemblyName System.Drawing
$bmp = New-Object System.Drawing.Bitmap(256, 256)
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$g.Clear([System.Drawing.Color]::Transparent)
$bgBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 14, 14, 18))
$path = New-Object System.Drawing.Drawing2D.GraphicsPath
$r = 56
$path.AddArc(12, 12, $r, $r, 180, 90)
$path.AddArc(244 - $r, 12, $r, $r, 270, 90)
$path.AddArc(244 - $r, 244 - $r, $r, $r, 0, 90)
$path.AddArc(12, 244 - $r, $r, $r, 90, 90)
$path.CloseFigure()
$g.FillPath($bgBrush, $path)
$borderPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(95, 255, 255, 255), 5)
$g.DrawPath($borderPen, $path)
$leftBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush((New-Object System.Drawing.Point(40, 54)), (New-Object System.Drawing.Point(96, 202)), [System.Drawing.Color]::FromArgb(255, 168, 85, 247), [System.Drawing.Color]::FromArgb(255, 244, 114, 182))
$rightBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush((New-Object System.Drawing.Point(160, 54)), (New-Object System.Drawing.Point(216, 202)), [System.Drawing.Color]::FromArgb(255, 56, 189, 248), [System.Drawing.Color]::FromArgb(255, 74, 222, 128))
$g.FillRectangle($leftBrush, 52, 58, 44, 140)
$g.FillRectangle($rightBrush, 160, 58, 44, 140)
$g.Dispose()

$sizes = @(16, 32, 48, 256)
$frames = New-Object System.Collections.ArrayList
foreach ($sz in $sizes) {
  $sq = New-Object System.Drawing.Bitmap($sz, $sz)
  $sg = [System.Drawing.Graphics]::FromImage($sq)
  $sg.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
  $sg.DrawImage($bmp, 0, 0, $sz, $sz)
  $sg.Dispose()
  $ms = New-Object System.IO.MemoryStream
  $sq.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
  [void]$frames.Add($ms.ToArray())
  $ms.Dispose()
  $sq.Dispose()
}
$bmp.Dispose()

$fs = [System.IO.File]::Open($icoPath, [System.IO.FileMode]::Create)
$bw = New-Object System.IO.BinaryWriter($fs)
$bw.Write([uint16]0); $bw.Write([uint16]1); $bw.Write([uint16]$sizes.Count)
$offset = 6 + (16 * $sizes.Count)
for ($i = 0; $i -lt $sizes.Count; $i++) {
  $sz = $sizes[$i]
  $bSz = if ($sz -ge 256) { [byte]0 } else { [byte]$sz }
  $bw.Write($bSz); $bw.Write($bSz); $bw.Write([byte]0); $bw.Write([byte]0)
  $bw.Write([uint16]1); $bw.Write([uint16]32)
  $bw.Write([uint32]$frames[$i].Length); $bw.Write([uint32]$offset)
  $offset += $frames[$i].Length
}
foreach ($f in $frames) { $bw.Write($f) }
$bw.Dispose(); $fs.Dispose()

Write-Output "=== 2. Compiling & Running Unit + E2E Tests ==="
& $csc /nologo /target:exe /platform:x64 /optimize+ `
  /out:"$testExe" `
  /r:"$wpf\PresentationCore.dll" `
  /r:"$wpf\WindowsBase.dll" `
  /r:"$fw\System.Xaml.dll" `
  /r:"$fw\System.Web.Extensions.dll" `
  /r:"$fw\System.Windows.Forms.dll" `
  /r:"$fw\System.Drawing.dll" `
  /r:"$fw\System.IO.Compression.dll" `
  /r:"$fw\System.IO.Compression.FileSystem.dll" `
  /r:"$fw\System.Runtime.dll" `
  /r:"$fw\System.Threading.Tasks.dll" `
  /r:"$winmd\Windows.Media.winmd" `
  /r:"$winmd\Windows.Graphics.winmd" `
  /r:"$winmd\Windows.Foundation.winmd" `
  /r:"$winmd\Windows.Storage.winmd" `
  /r:"$winmd\Windows.Globalization.winmd" `
  (Join-Path $PSScriptRoot "Models.cs") `
  (Join-Path $PSScriptRoot "FileConverter.cs") `
  (Join-Path $PSScriptRoot "Tests.cs")

if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
& $testExe
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Output "=== 3. Compiling SwivoraWin.exe ==="
& $csc /nologo /target:winexe /platform:x64 /optimize+ `
  /win32icon:"$icoPath" `
  /out:"$outExe" `
  /r:"$wpf\PresentationFramework.dll" `
  /r:"$wpf\PresentationCore.dll" `
  /r:"$wpf\WindowsBase.dll" `
  /r:"$fw\System.Xaml.dll" `
  /r:"$fw\System.Xaml.dll" `
  /r:"$fw\System.Web.Extensions.dll" `
  /r:"$fw\System.Windows.Forms.dll" `
  /r:"$fw\System.Drawing.dll" `
  /r:"$fw\System.IO.Compression.dll" `
  /r:"$fw\System.IO.Compression.FileSystem.dll" `
  /r:"$fw\System.Runtime.dll" `
  /r:"$fw\System.Threading.Tasks.dll" `
  /r:"$winmd\Windows.Media.winmd" `
  /r:"$winmd\Windows.Graphics.winmd" `
  /r:"$winmd\Windows.Foundation.winmd" `
  /r:"$winmd\Windows.Storage.winmd" `
  /r:"$winmd\Windows.Globalization.winmd" `
  (Join-Path $PSScriptRoot "Models.cs") `
  (Join-Path $PSScriptRoot "FileConverter.cs") `
  (Join-Path $PSScriptRoot "NotchWindow.cs") `
  (Join-Path $PSScriptRoot "MediaController.cs") `
  (Join-Path $PSScriptRoot "LeftNotchWindow.cs") `
  (Join-Path $PSScriptRoot "RightNotchWindow.cs") `
  (Join-Path $PSScriptRoot "App.cs")

if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
Write-Output "Built successfully: $outExe"
Get-Item $outExe | Select-Object Name, Length, LastWriteTime
