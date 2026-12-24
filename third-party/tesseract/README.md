# Tesseract OCR

ToruSnap embeds the Windows x64 `tesseract55.dll` (Tesseract 5.5.5) and `leptonica-1.87.0.dll` from [TesseractOCR 5.5.11](https://www.nuget.org/packages/TesseractOCR/5.5.11), under `runtimes/win-x64/native`. The original native licenses are under `native-licenses` in the package. The managed wrapper and executable from that package are unused.

The English and Japanese models (`eng.traineddata`, `jpn.traineddata`) come from [tessdata_fast 4.1.0](https://github.com/tesseract-ocr/tessdata_fast/tree/4.1.0) and are licensed under Apache 2.0. `build.ps1` verifies the checksums of the binaries and models and includes the license notices in the distribution.

The native binaries require the [Microsoft Visual C++ Redistributable for x64](https://learn.microsoft.com/en-us/cpp/windows/latest-supported-vc-redist). OCR runs on the PC. The application loads the models from memory and removes the temporary copies of the native libraries after each operation.
