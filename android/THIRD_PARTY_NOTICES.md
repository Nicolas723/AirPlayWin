# Android receiver notices

The Android receiver is adapted from [android-airplay-server](https://github.com/jqssun/android-airplay-server), licensed under GPL-3.0-or-later. Its upstream license is preserved in [`LICENSE`](LICENSE), and the upstream project guide is preserved in [`UPSTREAM_README.md`](UPSTREAM_README.md).

The receiver uses these upstream components through Git submodules:

- [UxPlay](https://github.com/FDH2/UxPlay) for AirPlay/RAOP and FairPlay protocol handling (GPL-3.0).
- [FFmpeg](https://github.com/FFmpeg/FFmpeg) for the software ALAC decoder (LGPL/GPL components, as configured by upstream).
- [libplist](https://github.com/libimobiledevice/libplist) for Apple binary property lists (LGPL-2.1-or-later).
- [openssl-cmake](https://github.com/viaduck/openssl-cmake) and OpenSSL for cryptographic functions (Apache-2.0).
- [ZXing Android Embedded](https://github.com/journeyapps/zxing-android-embedded) for scanning the Windows app's pairing QR code (Apache-2.0).

The project is not affiliated with Apple. DRM-protected streams are not supported.
