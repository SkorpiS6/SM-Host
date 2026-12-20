# Builds the portable "dist\SM Host.exe" from all *.cs files in this folder with the C# compiler built into Windows
# (.NET Framework 4). This one file can be copied to any Windows 10/11 computer.
# With -ServerDir it also puts a copy into an existing server folder.
# The icon and theme logos (icon.ico, icon-256.png, logo-*.png) are made from icon-src\*.png by make-icon.ps1.
param([string]$ServerDir = '')
$ErrorActionPreference = 'Stop'
$name = 'SM Host.exe'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$dist = Join-Path $PSScriptRoot 'dist'
$ico = Join-Path $PSScriptRoot 'icon.ico'
$logo = Join-Path $PSScriptRoot 'icon-256.png'
$out = Join-Path $dist $name
New-Item -ItemType Directory -Force $dist | Out-Null
$themeLogoNames = 'logo-nether.png', 'logo-overworld.png', 'logo-deep.png'
$madeIcons = @($ico, $logo) + @($themeLogoNames | ForEach-Object { Join-Path $PSScriptRoot $_ })
if (@($madeIcons | Where-Object { -not (Test-Path $_) }).Count -gt 0) { & (Join-Path $PSScriptRoot 'make-icon.ps1') }

$themeLogos = foreach ($n in $themeLogoNames) { "/resource:$(Join-Path $PSScriptRoot $n),$n" }
& $csc /nologo /target:winexe /optimize+ /codepage:65001 "/out:$out" "/win32icon:$ico" "/resource:$logo,icon.png" $themeLogos `
  /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll `
  /r:System.Web.Extensions.dll /r:Microsoft.VisualBasic.dll `
  (Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'heads') -Filter *.png -ErrorAction SilentlyContinue | ForEach-Object { "/resource:$($_.FullName),head-$($_.Name)" }) `
  (Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'lang') -Filter *.txt -ErrorAction SilentlyContinue | ForEach-Object { "/resource:$($_.FullName),lang-$($_.Name)" }) `
  "/lib:$(Join-Path (Split-Path $csc) 'WPF')" /r:PresentationCore.dll /r:WindowsBase.dll /r:System.Xaml.dll `
  (Get-ChildItem -LiteralPath $PSScriptRoot -Filter *.cs | ForEach-Object FullName)
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
"OK: $out"

# Release archive: the exe + the player guide (Russian and English)
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = Join-Path $dist 'SM Host.zip'
$guide = Join-Path $PSScriptRoot 'docs\ИНСТРУКЦИЯ.txt'
if (Test-Path -LiteralPath $zip) { Remove-Item -LiteralPath $zip }
$z = [IO.Compression.ZipFile]::Open($zip, 'Create')
try {
  [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($z, $out, $name) | Out-Null
  if (Test-Path -LiteralPath $guide) { [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($z, $guide, 'ИНСТРУКЦИЯ.txt') | Out-Null }
  $guideEn = Join-Path $PSScriptRoot 'docs\GUIDE.txt'
  if (Test-Path -LiteralPath $guideEn) { [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($z, $guideEn, 'GUIDE.txt') | Out-Null }
} finally { $z.Dispose() }
"OK: $zip"

if ($ServerDir) {
  $panel = Join-Path $ServerDir $name
  Copy-Item -LiteralPath $out -Destination $panel -Force
  "OK: $panel"
}
