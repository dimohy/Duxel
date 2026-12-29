#!/usr/bin/env bash
# Bundle a self-contained publish directory. Keep the build output unchanged.
set -euo pipefail
if [[ $(uname -s) != Darwin || $# != 3 || $3 != *.app || ! $2 =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]]; then
    echo "Usage on macOS: bash $0 <publish directory> <x.y.z> <new app path>.app" >&2
    exit 1
fi
src=$1
version=$2
bundle=$3
exe=Duxel.Gallery.MacOS
for asset in "$exe" libDuxelMac.dylib libHarfBuzzSharp.dylib Assets/Brand/duxel-mark.svg; do
    if [[ ! -f "$src/$asset" ]]; then echo "Missing $src/$asset" >&2; exit 1; fi
done
if [[ -e "$src/$exe.dll" || -e "$src/libDuxelMacTests.dylib" || -e "$bundle" || -L "$bundle" ]]; then
    echo 'Use a fresh destination and a single-file publish without the input test library.' >&2
    exit 1
fi
mkdir "$bundle"
contents="$bundle/Contents"
bin="$contents/MacOS"
resources="$contents/Resources"
mkdir -p "$bin" "$contents/Frameworks" "$resources"
cp "$src/$exe" "$bin/"
chmod 755 "$bin/$exe"
bash "$(dirname "$0")/../src/Duxel.MacOS.App/Native/SetAppKitSdk.sh" "$bin/$exe" "$src/libDuxelMac.dylib"
for path in "$src"/*; do
    name=$(basename "$path")
    case "$name" in
        "$exe"|*.pdb|*.dSYM) continue ;;
        *.dylib)
            dest="$contents/Frameworks/$name"
            cp "$path" "$dest"
            if ! codesign --verify "$dest" 2>/dev/null; then codesign -s - "$dest"; fi
            ln -s "../Frameworks/$name" "$bin/$name"
            ;;
        createdump)
            cp "$path" "$bin/$name"
            chmod 755 "$bin/$name"
            if ! codesign --verify "$bin/$name" 2>/dev/null; then codesign -s - "$bin/$name"; fi
            ;;
        *)
            cp -R "$path" "$resources/"
            # AppContext.BaseDirectory and the native font loader use the executable directory.
            ln -s "../Resources/$name" "$bin/$name"
            ;;
    esac
done
icons="$resources/Gallery.iconset"
mkdir "$icons"
for size in 16 32 128 256 512; do
    for scale in 1 2; do
        suffix=""
        if [[ $scale == 2 ]]; then suffix="@2x"; fi
        pixels=$((size*scale))
        sips -s format png -z "$pixels" "$pixels" "$src/Assets/Brand/duxel-mark.svg" \
            --out "$icons/icon_${size}x${size}${suffix}.png" >/dev/null
    done
done
iconutil -c icns "$icons" -o "$resources/Gallery.icns"
rm "$icons"/icon_*.png
rmdir "$icons"
cat > "$contents/Info.plist" <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
<key>CFBundleIdentifier</key><string>dev.duxel.gallery</string>
<key>CFBundleExecutable</key><string>$exe</string>
<key>CFBundleIconFile</key><string>Gallery.icns</string>
<key>CFBundleName</key><string>Duxel Gallery</string>
<key>CFBundlePackageType</key><string>APPL</string>
<key>CFBundleShortVersionString</key><string>$version</string>
<key>CFBundleVersion</key><string>$version</string>
<key>NSHighResolutionCapable</key><true/>
</dict></plist>
PLIST
plutil -lint "$contents/Info.plist"
codesign --force -s - "$bundle"
codesign --verify --deep --strict "$bundle"
echo "Verified $bundle"
