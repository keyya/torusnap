$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$testDirectory = Join-Path $root ('test-output\annotations-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $testDirectory | Out-Null
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$sources = @(Get-ChildItem -LiteralPath (Join-Path $root 'src') -Filter '*.cs' | ForEach-Object { $_.FullName })
$executable = Join-Path $testDirectory 'Annotations.exe'
& $compiler /nologo /debug+ /target:exe /main:ToruSnap.AnnotationsTest /codepage:65001 /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Runtime.Serialization.dll /reference:System.IO.Compression.dll "/out:$executable" $sources (Join-Path $PSScriptRoot 'Annotations.cs')
if ($LASTEXITCODE -ne 0) { throw '描画テストのビルドに失敗しました。' }
& $executable
if ($LASTEXITCODE -ne 0) { throw '描画テストに失敗しました。' }
Write-Host "検証出力: $testDirectory"
