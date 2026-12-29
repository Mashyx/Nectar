#!/usr/bin/env bash
# Builds the Linux and macOS packages into ../dist. Runs on Windows (Git Bash), Linux and macOS.
set -euo pipefail
cd "$(dirname "$0")/.."

version=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' Directory.Build.props)
logo=Nectar.Public/Assets/nectar-logo.png   # 128x128

publish() { # runtime
    rm -rf "publish/$1"
    dotnet publish Nectar.Application/Nectar.Application.csproj -c Release -r "$1" \
        --self-contained true -p:PublishSingleFile=true -o "publish/$1"
    rm -f "publish/$1"/*.pdb
}

pack() { # archive-name top-folder path-of-executable [more-entries...]
    # Windows has no executable bit, so the permissions are set while archiving.
    local tar_file="dist/$1.tar"
    tar --owner=0 --group=0 --mode='u=rwX,go=rX' --exclude="$3" -cf "$tar_file" -C publish/stage "$2" "${@:4}"
    tar --owner=0 --group=0 --mode=755 -rf "$tar_file" -C publish/stage "$3"
    if [ -f "publish/stage/$2/install.sh" ]; then
        tar --delete -f "$tar_file" "$2/install.sh"
        tar --owner=0 --group=0 --mode=755 -rf "$tar_file" -C publish/stage "$2/install.sh"
    fi
    gzip -9f "$tar_file"
}

be32() { # number as 4 big-endian bytes
    printf "$(printf '\\x%02x\\x%02x\\x%02x\\x%02x' $(($1 >> 24 & 255)) $(($1 >> 16 & 255)) $(($1 >> 8 & 255)) $(($1 & 255)))"
}

mkdir -p dist

# Linux
publish linux-x64
rm -rf publish/stage && mkdir -p publish/stage/Nectar
cp -r publish/linux-x64/. publish/stage/Nectar/
cp "$logo" publish/stage/Nectar/nectar.png
cp installer/README-linux.txt publish/stage/Nectar/README.txt
cat > publish/stage/Nectar/install.sh <<'INSTALL'
#!/bin/sh
# Installs or updates Nectar for the current user. Settings and boards are kept.
set -e
source_dir=$(cd "$(dirname "$0")" && pwd)
data_dir="${XDG_DATA_HOME:-$HOME/.local/share}"
app_dir="$data_dir/nectar-app"   # separate from the folder where Nectar keeps its data

rm -rf "$app_dir"
mkdir -p "$app_dir" "$data_dir/applications"
cp -r "$source_dir/." "$app_dir/"
chmod +x "$app_dir/Nectar"
cat > "$data_dir/applications/nectar.desktop" <<DESKTOP
[Desktop Entry]
Type=Application
Name=Nectar
Exec="$app_dir/Nectar"
Icon=$app_dir/nectar.png
Categories=Game;Utility;
DESKTOP
echo "Nectar is installed. Start it from your application menu."
INSTALL
pack Nectar-linux-x64 Nectar Nectar/Nectar

# macOS
for runtime in osx-arm64 osx-x64; do
    publish "$runtime"
    rm -rf publish/stage
    app=publish/stage/Nectar.app/Contents
    mkdir -p "$app/MacOS" "$app/Resources"
    cp -r "publish/$runtime/." "$app/MacOS/"
    cp installer/README-macos.txt publish/stage/README.txt

    size=$(wc -c < "$logo")
    { printf 'icns'; be32 $((size + 16)); printf 'ic07'; be32 $((size + 8)); cat "$logo"; } > "$app/Resources/nectar.icns"

    cat > "$app/Info.plist" <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
    <key>CFBundleName</key><string>Nectar</string>
    <key>CFBundleDisplayName</key><string>Nectar</string>
    <key>CFBundleIdentifier</key><string>com.achievementhive.nectar</string>
    <key>CFBundleVersion</key><string>$version</string>
    <key>CFBundleShortVersionString</key><string>$version</string>
    <key>CFBundlePackageType</key><string>APPL</string>
    <key>CFBundleExecutable</key><string>Nectar</string>
    <key>CFBundleIconFile</key><string>nectar.icns</string>
    <key>NSHighResolutionCapable</key><true/>
</dict>
</plist>
PLIST
    pack "Nectar-macos-${runtime#osx-}" Nectar.app Nectar.app/Contents/MacOS/Nectar README.txt
done

rm -rf publish/stage
ls -l dist
