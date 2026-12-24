param([Parameter(Mandatory = $true)][string]$Destination)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$ocrPath = Join-Path $PSScriptRoot 'tesseract'
$notices = @('WebP support: libwebp 1.6.0 (cwebp), The WebM Project authors.','https://developers.google.com/speed/webp/docs/precompiled','')
foreach ($name in @('COPYING','PATENTS','AUTHORS')) { $notices += Get-Content -Encoding UTF8 -LiteralPath (Join-Path $root "third-party\libwebp\$name"); $notices += '' }
$notices += @('OCR: Tesseract 5.5.5 and tessdata_fast 4.1.0 (English and Japanese), Apache License 2.0.','https://github.com/tesseract-ocr/tesseract','https://github.com/tesseract-ocr/tessdata_fast','Native x64 binaries and notices from TesseractOCR 5.5.11 (Sicos1977).','https://www.nuget.org/packages/TesseractOCR/5.5.11','')
foreach ($name in @('LICENSE-tesseract','LICENSE-leptonica')) { $notices += Get-Content -Encoding UTF8 -LiteralPath (Join-Path $ocrPath $name); $notices += '' }

$notices += @(
    'Leptonica image codecs (Windows x64, leptonica-1.87.0.dll)',
    'This software is based in part on the work of the Independent JPEG Group.',
    'This product includes software developed by the University of California, Berkeley.',
    'The DLL also includes libwebp 1.6.0. See the WebP notices above.',
    ''
)
$codecs = [ordered]@{
    'LICENSE-libjpeg-turbo.md' = 'libjpeg-turbo 3.2.1 | https://github.com/libjpeg-turbo/libjpeg-turbo/blob/3.2.1/LICENSE.md'
    'README.ijg' = 'Independent JPEG Group | https://github.com/libjpeg-turbo/libjpeg-turbo/blob/3.2.1/README.ijg'
    'LICENSE-libtiff.md' = 'LibTIFF 4.7.2 | https://gitlab.com/libtiff/libtiff/-/blob/v4.7.2/LICENSE.md'
    'LICENSE-giflib' = 'GIFLIB 6.1.3 | https://sourceforge.net/projects/giflib/files/giflib-6.x/giflib-6.1.3.tar.gz/'
    'LICENSE-libpng' = 'libpng 1.6.59 | https://github.com/pnggroup/libpng/blob/v1.6.59/LICENSE'
    'LICENSE-zlib' = 'zlib 1.4 | https://github.com/madler/zlib/blob/v1.4/LICENSE'
    'LICENSE-openjpeg' = 'OpenJPEG 2.5.4 | https://github.com/uclouvain/openjpeg/blob/v2.5.4/LICENSE'
}
foreach ($name in $codecs.Keys) {
    $notices += $codecs[$name]
    if ($name -eq 'LICENSE-giflib') {
        $notices += 'Copyright (C) Eric S. Raymond'
        $notices += '(C) Copyright 1989 Gershon Elber'
    }
    $notices += Get-Content -Encoding UTF8 -LiteralPath (Join-Path $ocrPath $name)
    $notices += ''
}
[IO.File]::WriteAllLines($Destination, $notices, [Text.UTF8Encoding]::new($false))
