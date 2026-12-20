# libwebp 1.6.0

Official Windows x64 binaries from:
https://storage.googleapis.com/downloads.webmproject.org/releases/webp/libwebp-1.6.0-windows-x64.zip

Package SHA-256: `48886F506B21F62E4661F0F4CBFCA19800897C385128E8902542D29A950C93F1`

`cwebp.exe` SHA-256: `6A2F5CB5DCE71366353AB1D9CAF9C636E039F25703ACFCE1C148EED346F2F72A`

`cwebp.exe` is embedded in Screenlet.exe by build.ps1. At image quality 100 it uses lossless/exact encoding; qualities 1–99 use lossy encoding with the selected `-q` value and lossless alpha. No installation or network connection is required at runtime. The encoder and intermediate images are extracted into a unique temporary directory per conversion and removed afterwards.

`dwebp.exe` is used only for independent decoding in tests, and is not shipped in the app. COPYING, PATENTS, AUTHORS are copied from the official libwebp 1.6.0 source archive. build.ps1 copies those notices into dist/THIRD-PARTY-NOTICES.txt for distribution.

Upstream download documentation: https://developers.google.com/speed/webp/docs/precompiled
