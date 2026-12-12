# Android hyphenation data

This directory contains the unmodified TeX pattern, alphabet and exception sources and the applicable upstream license and notice files. The compiled HYB files come from AOSP's Minikin compiler. The data and compiler are pinned to Android 16's `android-16.0.0_r1` tag.

- [Pattern sources](https://android.googlesource.com/platform/external/hyphenation-patterns/+/06f67736e3d278a05d704e993b20c1467d1433eb/)
- [Compiler and format](https://android.googlesource.com/platform/frameworks/minikin/+/1e1d5d137d487df875d7db69b5ff24e7d0291612/doc/hyb_file_format.md)
- [Locale registrations](https://android.googlesource.com/platform/frameworks/base/+/android-16.0.0_r1/core/jni/android_text_Hyphenator.cpp)

The registration has 53 pattern entries. The Amharic alias replaces the standalone `am` registration and uses the `und-Ethi` pattern, leaving 52 distinct registered files. The manifest records the 26 aliases, minimum prefix and suffix lengths, upstream paths, and SHA-256 digests for the original and compiled data.

NuGet includes the original source and notices under `third-party/hyphenation/`. It keeps the compiled files and manifest at `buildTransitive/assets/` and copies them into the app's `Duxel.Material3.Hyphenation` directory for build and publish. The data files can be replaced independently of Duxel's assembly.

To regenerate the data, run `scripts/Import-AndroidHyphenation.py` with clean checkouts of the pinned pattern and Minikin sources, the pinned JNI source file and a fresh output directory. The original compiler verifies each binary against its pattern, alphabet and exception inputs.
