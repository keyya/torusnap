$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$testDirectory = Join-Path $root ('test-output\cursor-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $testDirectory | Out-Null
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$sources = @(Get-ChildItem -LiteralPath (Join-Path $root 'src') -Filter '*.cs' | ForEach-Object { $_.FullName })
$executable = Join-Path $testDirectory 'CursorCapture.exe'
& $compiler /nologo /debug+ /target:exe /main:ToruSnap.CursorCaptureTest /codepage:65001 "/win32manifest:$root\app.manifest" /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Runtime.Serialization.dll /reference:System.IO.Compression.dll "/out:$executable" $sources (Join-Path $PSScriptRoot 'CursorCapture.cs')
if ($LASTEXITCODE -ne 0) { throw 'カーソル撮影テストのビルドに失敗しました。' }
& $executable
if ($LASTEXITCODE -ne 0) { throw "カーソル撮影テストに失敗しました。出力先: $testDirectory" }
Write-Host "検証出力: $testDirectory"
