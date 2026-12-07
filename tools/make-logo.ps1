# Converts the Long Arm Monkey logo (any format Windows can decode, e.g. webp/png/jpg)
# into assets\longarmmonkey.png: white background, 16-level grayscale PNG (small, ~10 KB).
# The logo is black ink on a transparent background, so it is composited onto white.
#   .\tools\make-logo.ps1 -Source C:\path\logo.webp
param(
    [Parameter(Mandatory = $true)][string]$Source,
    [string]$OutFile = (Join-Path $PSScriptRoot '..\assets\longarmmonkey.png'),
    [int]$Width = 400
)
$ErrorActionPreference = 'Stop'
$OutFile = [System.IO.Path]::GetFullPath($OutFile)
Add-Type -AssemblyName PresentationCore
Add-Type -AssemblyName WindowsBase

$bi = New-Object System.Windows.Media.Imaging.BitmapImage
$bi.BeginInit()
$bi.UriSource = New-Object Uri ((Resolve-Path $Source).Path)
$bi.DecodePixelWidth = $Width
$bi.CacheOption = [System.Windows.Media.Imaging.BitmapCacheOption]::OnLoad
$bi.EndInit()
$bgra = New-Object System.Windows.Media.Imaging.FormatConvertedBitmap $bi, ([System.Windows.Media.PixelFormats]::Bgra32), $null, 0

$w = $bgra.PixelWidth; $h = $bgra.PixelHeight
$px = New-Object byte[] ($w * 4 * $h)
$bgra.CopyPixels($px, $w * 4, 0)

# Composite onto white, then pack two 4-bit gray pixels per byte (high nibble first).
$stride = [int][Math]::Ceiling($w / 2.0)
$packed = New-Object byte[] ($stride * $h)
for ($y = 0; $y -lt $h; $y++) {
    for ($x = 0; $x -lt $w; $x++) {
        $o = ($y * $w + $x) * 4
        $a = $px[$o + 3]
        $lum = 0.114 * $px[$o] + 0.587 * $px[$o + 1] + 0.299 * $px[$o + 2]
        $gray = 255 - $a * (255 - $lum) / 255
        $q = [int][Math]::Round($gray / 17)
        $i = $y * $stride + [int][Math]::Floor($x / 2)
        if ($x % 2 -eq 0) { $packed[$i] = $packed[$i] -bor ($q -shl 4) } else { $packed[$i] = $packed[$i] -bor $q }
    }
}

$out = [System.Windows.Media.Imaging.BitmapSource]::Create($w, $h, 96, 96,
    [System.Windows.Media.PixelFormats]::Gray4, $null, $packed, $stride)
$enc = New-Object System.Windows.Media.Imaging.PngBitmapEncoder
$enc.Frames.Add([System.Windows.Media.Imaging.BitmapFrame]::Create($out))
New-Item -ItemType Directory -Force (Split-Path $OutFile) | Out-Null
$fs = [System.IO.File]::Create($OutFile)
try { $enc.Save($fs) } finally { $fs.Dispose() }
Write-Host ("Logo written: {0} ({1}x{2}, {3:N0} bytes)" -f $OutFile, $w, $h, (Get-Item $OutFile).Length)
