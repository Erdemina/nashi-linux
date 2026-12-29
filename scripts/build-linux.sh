#!/bin/sh
# Builds the self-contained Linux x64 app and its release archive:
#   build/linux/Nashi/                 the app folder (run ./nashi, or ./install.sh)
#   build/linux/Nashi-Linux-x64.tar.gz the archive, with a .sha256 beside it
#   build/linux/Nashi-Linux-x64.AppImage the same app as one file, with a .sha256 beside it
# Needs the .NET 10 SDK, and curl for the pinned AppImage tools. Users need neither.
set -eu
root=$(CDPATH= cd -- "$(dirname -- "$0")/.." && pwd)
out=$root/build/linux
rm -rf "$out/Nashi"
dotnet restore "$root/linux/Nashi.Linux" --locked-mode
dotnet publish "$root/linux/Nashi.Linux" -c Release --no-restore -o "$out/Nashi"
chmod +x "$out/Nashi/nashi" "$out/Nashi/install.sh" "$out/Nashi/uninstall.sh"
"$out/Nashi/nashi" --version
archive=$out/Nashi-Linux-x64.tar.gz
tar -C "$out" --owner=0 --group=0 --sort=name -czf "$archive" Nashi
(cd "$out" && sha256sum "$(basename "$archive")" > "$(basename "$archive").sha256")
echo "Built $archive"
cat "$archive.sha256"

# The AppImage: the same folder in a compressed image that starts itself.
# Both tools are pinned and checked; the runtime becomes part of the file users run.
tools=$out/appimage-tools
mkdir -p "$tools"
fetch() { # name, sha256, url
  if ! echo "$2  $tools/$1" | sha256sum -c --status 2>/dev/null; then
    curl -fsSL --retry 3 -o "$tools/$1" "$3"
    echo "$2  $tools/$1" | sha256sum -c --quiet
  fi
}
fetch appimagetool ed4ce84f0d9caff66f50bcca6ff6f35aae54ce8135408b3fa33abfc3cb384eb0 \
  https://github.com/AppImage/appimagetool/releases/download/1.9.1/appimagetool-x86_64.AppImage
fetch runtime 2fca8b443c92510f1483a883f60061ad09b46b978b2631c807cd873a47ec260d \
  https://github.com/AppImage/type2-runtime/releases/download/20251108/runtime-x86_64
chmod +x "$tools/appimagetool"
appdir=$out/Nashi.AppDir
rm -rf "$appdir"
mkdir -p "$appdir/usr/lib" "$appdir/usr/share/applications"
cp -a "$out/Nashi" "$appdir/usr/lib/nashi"
rm "$appdir/usr/lib/nashi/install.sh" "$appdir/usr/lib/nashi/uninstall.sh"
ln -s usr/lib/nashi/nashi "$appdir/AppRun"
sed -e "s|@EXEC@|nashi|" -e "s|@ICON@|nashi|" "$out/Nashi/packaging/nashi.desktop" > "$appdir/nashi.desktop"
cp "$appdir/nashi.desktop" "$appdir/usr/share/applications/"
cp "$out/Nashi/packaging/nashi.png" "$appdir/nashi.png"
ln -s nashi.png "$appdir/.DirIcon"
image=$out/Nashi-Linux-x64.AppImage
rm -f "$image"
# Extract-and-run: build machines often have no FUSE.
ARCH=x86_64 APPIMAGE_EXTRACT_AND_RUN=1 "$tools/appimagetool" --no-appstream --runtime-file "$tools/runtime" "$appdir" "$image"
rm -rf "$appdir"
APPIMAGE_EXTRACT_AND_RUN=1 "$image" --version
(cd "$out" && sha256sum "$(basename "$image")" > "$(basename "$image").sha256")
echo "Built $image"
cat "$image.sha256"
