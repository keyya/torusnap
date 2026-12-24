# Tesseract OCR

The bundled Leptonica DLL reports the following image libraries via `getImagelibVersions()`: GIFLIB 6.1.3, libjpeg-turbo 3.2.1 (libjpeg 6b), libpng 1.6.59, LibTIFF 4.7.2, zlib 1.4, libwebp 1.6.0 and OpenJPEG 2.5.4. The license files and upstream links are listed in [New-Notices.ps1](../New-Notices.ps1). GIFLIB's COPYING file is from the 6.1.3 source archive, SHA-256 `b65b66b99f0424b93525f987386f22fc5efb9da2bfc92ad4a532249aaffbab0e`. WebP uses the existing notices under `third-party/libwebp`.

This software is based in part on the work of the Independent JPEG Group.
This product includes software developed by the University of California, Berkeley.

ToruSnap embeds the Windows x64 `tesseract55.dll` (Tesseract 5.5.5) and `leptonica-1.87.0.dll` from [TesseractOCR 5.5.11](https://www.nuget.org/packages/TesseractOCR/5.5.11), under `runtimes/win-x64/native`. The original native licenses are under `native-licenses` in the package. The managed wrapper and executable from that package are unused.

The English and Japanese models (`eng.traineddata`, `jpn.traineddata`) come from [tessdata_fast 4.1.0](https://github.com/tesseract-ocr/tessdata_fast/tree/4.1.0) and are licensed under Apache 2.0. `build.ps1` verifies the checksums of the binaries and models and includes the license notices in the distribution.

The native binaries require the [Microsoft Visual C++ Redistributable for x64](https://learn.microsoft.com/en-us/cpp/windows/latest-supported-vc-redist). OCR runs on the PC. The application loads the models from memory and removes the temporary copies of the native libraries after each operation.
