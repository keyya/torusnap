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
$ocrPath = Join-Path $root 'third-party\tesseract'
$ocrFiles = @{
    'tesseract55.dll' = '3B9321C4E95A8D4D5747C525F18C499CF73B8B19E7C285B8A6E97FC132F1CCBD'
    'leptonica-1.87.0.dll' = '0016D1F720962F703F036B5C216F02675E5163D2C055278AD6ADBCFB0CA653EB'
    'eng.traineddata' = '7D4322BD2A7749724879683FC3912CB542F19906C83BCC1A52132556427170B2'
    'jpn.traineddata' = '1F5DE9236D2E85F5FDF4B3C500F2D4926F8D9449F28F5394472D9E8D83B91B4D'
}
$ocrResources = foreach ($name in ($ocrFiles.Keys | Sort-Object)) {
    $path = Join-Path $ocrPath $name
    if ((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ne $ocrFiles[$name]) { throw "OCRファイルのチェックサムが一致しません。$name" }
    "/resource:$path,ToruSnap.Ocr.$name"
}
$staging = Join-Path $output ('.build-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $staging | Out-Null
$stagedExe = Join-Path $staging 'ToruSnap.exe'
$noticeFile = Join-Path $staging 'THIRD-PARTY-NOTICES.txt'
& (Join-Path $root 'third-party\New-Notices.ps1') -Destination $noticeFile
& $compiler /nologo /target:winexe /platform:anycpu /optimize+ /codepage:65001 "/out:$stagedExe" "/win32manifest:$root\app.manifest" "/resource:$encoder,ToruSnap.cwebp.exe" "/resource:$noticeFile,ToruSnap.ThirdPartyNotices" "/resource:$root\LICENSE.txt,ToruSnap.Terms" $ocrResources /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Runtime.Serialization.dll /reference:System.IO.Compression.dll $sources
if ($LASTEXITCODE -ne 0) { throw 'ビルドに失敗しました。' }
$destination = Join-Path $output 'ToruSnap.exe'
$backup = Join-Path $staging 'ToruSnap.previous.exe'
if ([System.IO.Path]::GetDirectoryName($destination) -ne $output -or !([System.IO.Path]::GetFullPath($staging).StartsWith($output + [System.IO.Path]::DirectorySeparatorChar))) { throw 'ビルド出力先が想定したフォルダー外です。' }
# Renaming a loaded executable keeps the running app intact while publishing its replacement.
if (Test-Path -LiteralPath $destination) { Move-Item -LiteralPath $destination -Destination $backup }
try { Move-Item -LiteralPath $stagedExe -Destination $destination }
catch { if ((Test-Path -LiteralPath $backup) -and !(Test-Path -LiteralPath $destination)) { Move-Item -LiteralPath $backup -Destination $destination }; throw }
Copy-Item -LiteralPath $noticeFile -Destination $output -Force
Write-Host "作成完了: $output\ToruSnap.exe"
