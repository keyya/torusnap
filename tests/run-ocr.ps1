$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$testDirectory = Join-Path $root ('test-output\ocr-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $testDirectory | Out-Null
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$sources = @(Get-ChildItem -LiteralPath (Join-Path $root 'src') -Filter '*.cs' | ForEach-Object FullName)
$ocrResources = foreach ($name in @('tesseract55.dll','leptonica-1.87.0.dll','eng.traineddata','jpn.traineddata')) {
    "/resource:$(Join-Path $root ('third-party\tesseract\' + $name)),ToruSnap.Ocr.$name"
}
$executable = Join-Path $testDirectory 'OcrTest.exe'
& $compiler /nologo /target:exe /platform:x64 /main:ToruSnap.OcrTest /codepage:65001 /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Runtime.Serialization.dll /reference:System.IO.Compression.dll "/out:$executable" $ocrResources $sources (Join-Path $PSScriptRoot 'Ocr.cs')
if ($LASTEXITCODE -ne 0) { throw 'OCR test build failed' }
& $executable
if ($LASTEXITCODE -ne 0) { throw 'OCR test failed' }
