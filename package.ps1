param([string]$OutputDirectory = (Join-Path $PSScriptRoot 'releases'))
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
& (Join-Path $root 'build.ps1')
$exe = Join-Path $root 'dist\ToruSnap.exe'
$version = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($exe).ProductVersion
if ($version -notmatch '^\d+\.\d+\.\d+$') { throw 'アプリの版情報が正しくありません。' }
$output = $OutputDirectory
New-Item -ItemType Directory -Path $output -Force | Out-Null
$staging = Join-Path $output ('.package-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $staging | Out-Null
Copy-Item -LiteralPath $exe -Destination (Join-Path $staging 'ToruSnap.exe')
Copy-Item -LiteralPath (Join-Path $root 'dist\THIRD-PARTY-NOTICES.txt') -Destination $staging
Copy-Item -LiteralPath (Join-Path $root 'LICENSE.txt') -Destination $staging
Copy-Item -LiteralPath (Join-Path $root 'CHANGELOG.md') -Destination $staging
Copy-Item -LiteralPath (Join-Path $root 'docs\PORTABLE.md') -Destination (Join-Path $staging 'README.md')
Set-Content -LiteralPath (Join-Path $staging 'portable.txt') -Value 'Portable mode: settings.json and Screenshots are stored beside ToruSnap.exe.' -Encoding ASCII
$archive = Join-Path $output "ToruSnap-v$version-win-x64.zip"
$files = @('ToruSnap.exe','LICENSE.txt','THIRD-PARTY-NOTICES.txt','CHANGELOG.md','README.md','portable.txt') | ForEach-Object { Join-Path $staging $_ }
Compress-Archive -LiteralPath $files -DestinationPath $archive -Force
$hash = (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash.ToLowerInvariant()
Set-Content -LiteralPath (Join-Path $output 'SHA256SUMS.txt') -Value "$hash  $([System.IO.Path]::GetFileName($archive))" -Encoding ASCII
Write-Host "配布用ZIP: $archive"
Write-Host "SHA-256: $hash"
