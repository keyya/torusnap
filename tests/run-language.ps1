$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$testDirectory = Join-Path $root ('test-output\language-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $testDirectory | Out-Null
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$sources = @(Get-ChildItem -LiteralPath (Join-Path $root 'src') -Filter '*.cs' | ForEach-Object { $_.FullName })
$executable = Join-Path $testDirectory 'Language.exe'
$notices = Join-Path $testDirectory 'THIRD-PARTY-NOTICES.txt'
& (Join-Path $root 'third-party\New-Notices.ps1') -Destination $notices
Copy-Item -LiteralPath (Join-Path $root 'LICENSE.txt') -Destination $testDirectory
& $compiler /nologo /debug+ /target:exe /main:ToruSnap.LanguageTest /codepage:65001 /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Runtime.Serialization.dll /reference:System.IO.Compression.dll "/resource:$notices,ToruSnap.ThirdPartyNotices" "/resource:$root\LICENSE.txt,ToruSnap.Terms" "/out:$executable" $sources (Join-Path $PSScriptRoot 'Language.cs')
if ($LASTEXITCODE -ne 0) { throw '言語切替テストのビルドに失敗しました。' }
& $executable
if ($LASTEXITCODE -ne 0) { throw '言語切替テストに失敗しました。' }
Write-Host "検証出力: $testDirectory"
