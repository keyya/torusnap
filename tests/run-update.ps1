param([switch]$Live,[string]$Archive)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (!$Archive) { $Archive = Join-Path $root ('releases\public-review\ToruSnap-v{0}-win-x64.zip' -f [Diagnostics.FileVersionInfo]::GetVersionInfo((Join-Path $root 'dist\ToruSnap.exe')).ProductVersion) }
$testDirectory = Join-Path $root ('test-output\app-update-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $testDirectory | Out-Null
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$sources = @(Get-ChildItem -LiteralPath (Join-Path $root 'src') -Filter '*.cs' | ForEach-Object FullName)
$executable = Join-Path $testDirectory 'AppUpdateTest.exe'
& $compiler /nologo /target:exe /main:ToruSnap.AppUpdateTest /codepage:65001 /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Runtime.Serialization.dll /reference:System.IO.Compression.dll "/out:$executable" $sources (Join-Path $PSScriptRoot 'AppUpdate.cs')
if ($LASTEXITCODE) { throw '更新テストをビルドできませんでした。' }
if ($Live) { & $executable $archive --live }
else { & $executable $archive }
if ($LASTEXITCODE) { throw '更新テストに失敗しました。' }
