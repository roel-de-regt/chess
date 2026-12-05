#!/bin/sh
set -eu

packaging_dir=$(CDPATH= cd -- "$(dirname -- "$0")" && pwd)
project_dir=$(CDPATH= cd -- "$packaging_dir/../.." && pwd)

if [ "$#" -eq 0 ]; then
    case "$(uname -m)" in
        arm64) runtime=osx-arm64 ;;
        x86_64) runtime=osx-x64 ;;
        *) printf 'Specify osx-arm64 or osx-x64.\n' >&2; exit 2 ;;
    esac
else
    runtime=$1
fi

case "$runtime" in
    osx-arm64|osx-x64) ;;
    *) printf 'Specify osx-arm64 or osx-x64.\n' >&2; exit 2 ;;
esac

bundle="$project_dir/bin/macos/$runtime/My Chess.app"
dotnet publish "$project_dir/ChessApp.csproj" -c Release -r "$runtime" --self-contained \
    -o "$bundle/Contents/MacOS"

mkdir -p "$bundle/Contents/Resources"
cp "$packaging_dir/Info.plist" "$bundle/Contents/Info.plist"
cp "$packaging_dir/MyChess.icns" "$bundle/Contents/Resources/MyChess.icns"
if [ "$(uname -s)" = Darwin ]; then
    codesign --force --deep --sign - "$bundle"
fi
printf 'Created %s\n' "$bundle"
