$ErrorActionPreference = 'Stop'

$root = Resolve-Path (Join-Path $PSScriptRoot '..\..')
$target = Join-Path $root 'third_party\adb\windows'
$zip = Join-Path $env:TEMP 'vision-platform-tools-windows.zip'
$extract = Join-Path $env:TEMP 'vision-platform-tools'

Invoke-WebRequest 'https://dl.google.com/android/repository/platform-tools-latest-windows.zip' -OutFile $zip
Remove-Item $extract -Recurse -Force -ErrorAction SilentlyContinue
Expand-Archive $zip $extract

New-Item -ItemType Directory -Force $target | Out-Null
foreach ($file in 'adb.exe', 'AdbWinApi.dll', 'AdbWinUsbApi.dll', 'NOTICE.txt') {
    Copy-Item (Join-Path $extract "platform-tools\$file") $target -Force
}

Remove-Item $zip, $extract -Recurse -Force
Write-Host "adb copied to $target"
