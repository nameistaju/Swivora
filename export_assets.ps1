$ErrorActionPreference = "Stop"
$assetsDir = Join-Path $PSScriptRoot "assets\icons"
New-Item -ItemType Directory -Path $assetsDir -Force | Out-Null

Add-Type -AssemblyName PresentationFramework
Add-Type -AssemblyName PresentationCore
Add-Type -AssemblyName WindowsBase
[void][System.Reflection.Assembly]::LoadFile((Join-Path $PSScriptRoot "SwivoraWin.exe"))

$palette = @(
  @("study", "#FFA585"), @("code", "#7DD3FC"), @("dumbbell", "#86EFAC"), @("book", "#C4B5FD"),
  @("flame", "#FDE047"), @("drop", "#7DD3FC"), @("heart", "#FDA4AF"), @("bolt", "#FDE047"),
  @("music", "#F9A8D4"), @("moon", "#C4B5FD"), @("star", "#FDE047"), @("upload", "#7DD3FC"),
  @("folder", "#FDE047"), @("file", "#93C5FD"), @("image", "#C4B5FD"), @("sun", "#FDE047"),
  @("mic", "#86EFAC"), @("micoff", "#FDA4AF"), @("snip", "#D8B4FE"), @("scan", "#7DD3FC"),
  @("cpu", "#7DD3FC"), @("ram", "#86EFAC"), @("battery", "#FDE047"), @("clip", "#FFA585"),
  @("note", "#5EEAD4")
)

foreach ($pair in $palette) {
  $key = $pair[0]; $hex = $pair[1]
  $el = [SwivoraWin.SwivoraIcons]::BuildSticker($key, $hex, 112.0, -7.0)
  $hostGrid = New-Object System.Windows.Controls.Grid
  $hostGrid.Width = 128; $hostGrid.Height = 128
  $hostGrid.Children.Add($el) | Out-Null
  $hostGrid.Measure((New-Object System.Windows.Size(128, 128)))
  $hostGrid.Arrange((New-Object System.Windows.Rect(0, 0, 128, 128)))
  $hostGrid.UpdateLayout()

  $rtb = New-Object System.Windows.Media.Imaging.RenderTargetBitmap(128, 128, 96, 96, [System.Windows.Media.PixelFormats]::Pbgra32)
  $rtb.Render($hostGrid)
  $enc = New-Object System.Windows.Media.Imaging.PngBitmapEncoder
  $enc.Frames.Add([System.Windows.Media.Imaging.BitmapFrame]::Create($rtb))
  $outPng = Join-Path $assetsDir "$key.png"
  $fs = [System.IO.File]::Open($outPng, [System.IO.FileMode]::Create)
  $enc.Save($fs)
  $fs.Dispose()
}

Get-ChildItem $assetsDir -Filter "*.png" | Select-Object Name, Length | Format-Table -AutoSize
