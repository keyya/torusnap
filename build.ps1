$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path -LiteralPath $compiler)) { throw '.NET Framework 4.x の C# コンパイラーが見つかりません。' }
$output = [System.IO.Path]::GetFullPath((Join-Path $root 'dist'))
New-Item -ItemType Directory -Path $output -Force | Out-Null
$sources = @(Get-ChildItem -LiteralPath (Join-Path $root 'src') -Filter '*.cs' | ForEach-Object { $_.FullName })
$encoder = Join-Path $root 'third-party\libwebp\cwebp.exe'
if (!(Test-Path -LiteralPath $encoder)) { throw '同梱用のWebPエンコーダーが見つかりません。third-party/libwebp/README.md を参照してください。' }
if ((Get-FileHash -LiteralPath $encoder -Algorithm SHA256).Hash -ne '6A2F5CB5DCE71366353AB1D9CAF9C636E039F25703ACFCE1C148EED346F2F72A') { throw 'WebPエンコーダーのチェックサムが一致しません。' }
$staging = Join-Path $output ('.build-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $staging | Out-Null
$stagedExe = Join-Path $staging 'ToruSnap.exe'
& $compiler /nologo /target:winexe /platform:anycpu /optimize+ /codepage:65001 "/out:$stagedExe" "/win32manifest:$root\app.manifest" "/resource:$encoder,ToruSnap.cwebp.exe" /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Runtime.Serialization.dll /reference:System.IO.Compression.dll $sources
if ($LASTEXITCODE -ne 0) { throw 'ビルドに失敗しました。' }
$destination = Join-Path $output 'ToruSnap.exe'
$backup = Join-Path $staging 'ToruSnap.previous.exe'
if ([System.IO.Path]::GetDirectoryName($destination) -ne $output -or !([System.IO.Path]::GetFullPath($staging).StartsWith($output + [System.IO.Path]::DirectorySeparatorChar))) { throw 'ビルド出力先が想定したフォルダー外です。' }
# Renaming a loaded executable keeps the running app intact while publishing its replacement.
if (Test-Path -LiteralPath $destination) { Move-Item -LiteralPath $destination -Destination $backup }
try { Move-Item -LiteralPath $stagedExe -Destination $destination }
catch { if ((Test-Path -LiteralPath $backup) -and !(Test-Path -LiteralPath $destination)) { Move-Item -LiteralPath $backup -Destination $destination }; throw }
$notices = @('WebP support: libwebp 1.6.0 (cwebp), The WebM Project authors.','https://developers.google.com/speed/webp/docs/precompiled','')
foreach ($name in @('COPYING','PATENTS','AUTHORS')) { $notices += Get-Content -LiteralPath (Join-Path $root "third-party\libwebp\$name"); $notices += '' }
Set-Content -LiteralPath (Join-Path $output 'THIRD-PARTY-NOTICES.txt') -Value $notices -Encoding UTF8
Write-Host "作成完了: $output\ToruSnap.exe"
