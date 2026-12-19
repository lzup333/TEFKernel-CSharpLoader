#!/usr/bin/env bash
# SPDX-License-Identifier: AGPL-3.0-or-later

set -euo pipefail

mode="${1:-}"
case "$mode" in
    ""|--runtime|--package)
        ;;
    *)
        printf '用法: bash build.sh [--runtime|--package]\n' >&2
        exit 2
        ;;
esac

if [[ "$mode" == --package ]]; then
    : "${TEFKERNEL_LIB:?请指定宿主平台的 TEFKernel 动态库}"
    TEFKERNEL_LIB="$(realpath -e "$TEFKERNEL_LIB")"
    export TEFKERNEL_LIB
fi

cd "$(dirname "$0")"
: "${ANDROID_NDK_HOME:?请设置 ANDROID_NDK_HOME}"

cmake -S . -B build/android-arm64 \
    -DCMAKE_TOOLCHAIN_FILE="$ANDROID_NDK_HOME/build/cmake/android.toolchain.cmake" \
    -DANDROID_ABI=arm64-v8a \
    -DANDROID_PLATFORM=24 \
    -DCMAKE_BUILD_TYPE=Release
cmake --build build/android-arm64 --parallel
dotnet publish TEF.CSharpLoader -c Release -o build/managed
# 模板自带一份 SDK，构建后同步过去，避免新项目引用的 API 过期
if [ -d templates/tefmod/sdk ]; then
    cp build/managed/TEF.ModLoader.dll templates/tefmod/sdk/TEF.ModLoader.dll
fi

if [[ "$mode" == --runtime || "$mode" == --package ]]; then
    host_archive="build/dotnet-runtime-11.0.1-linux-bionic-arm64.tar.gz"
    runtime_archive="build/dotnet-coreclr-11.0.1-android-arm64.nupkg"

    fetch() {
        local archive="$1" url="$2" hash="$3"
        if [[ ! -f "$archive" ]]; then
            curl -fL -o "$archive.part" "$url"
            printf '%s  %s\n' "$hash" "$archive.part" | sha512sum -c -
            mv "$archive.part" "$archive"
        fi
        printf '%s  %s\n' "$hash" "$archive" | sha512sum -c -
    }

    fetch "$host_archive" \
        https://builds.dotnet.microsoft.com/dotnet/Runtime/11.0.1/dotnet-runtime-11.0.1-linux-bionic-arm64.tar.gz \
        455bf91c55697688bbdd3b0cbe70dd705f80a279985999438d4472449fa08420c919b20343dc3b8b4a5d9de9ecd505cd37fc81332cbbfb43f52c5ac93f5e1fc0
    fetch "$runtime_archive" \
        https://api.nuget.org/v3-flatcontainer/microsoft.netcore.app.runtime.android-arm64/11.0.1/microsoft.netcore.app.runtime.android-arm64.11.0.1.nupkg \
        9175a1909d6676f446c98f2f2b2dbf4b6cf564752004e7f75ee1c1256ad44aee8b08d869aba8e2cffa38643e3c7ed2a94eda80567dfa16f8094e3520647b69ec
    python3 tools/stage_coreclr.py "$host_archive" "$runtime_archive" build/runtime-11.0.1/dotnet
fi

if [[ "$mode" != --package ]]; then
    exit 0
fi

stage="$(mktemp -d "$PWD/build/package.XXXXXX")"
mkdir -p ./dist "$stage/loader/Resources"

python3 tools/pack_loader.py \
    build/android-arm64/libloader.android.arm64.so \
    "$stage/loader/csharploader.tefpkg"
cp -R build/runtime-11.0.1/dotnet build/managed "$stage/loader/Resources/"
(
    cd "$stage/loader/Resources"
    find dotnet managed -type f -print | LC_ALL=C sort > runtime-files.txt
)
cp Info.json Manifest.json "$stage/loader/"
cp LICENSE THIRD_PARTY_NOTICES.md "$stage/loader/"
cp -R LICENSES "$stage/loader/"
cp TEF.ModLoader/LICENSE "$stage/loader/LICENSES/TEF.ModLoader-MIT.txt"

# 保留实际使用的运行时构建物和 NDK 提供的原始许可文件。
notices="$stage/loader/LICENSES"
mkdir -p "$notices/dotnet-android" "$notices/dotnet-bionic" "$notices/android-ndk"
unzip -p "$runtime_archive" LICENSE.TXT > "$notices/dotnet-android/LICENSE.txt"
unzip -p "$runtime_archive" THIRD-PARTY-NOTICES.TXT > "$notices/dotnet-android/ThirdPartyNotices.txt"
tar -xOf "$host_archive" ./LICENSE.txt > "$notices/dotnet-bionic/LICENSE.txt"
tar -xOf "$host_archive" ./ThirdPartyNotices.txt > "$notices/dotnet-bionic/ThirdPartyNotices.txt"
cp "$ANDROID_NDK_HOME/NOTICE.toolchain" "$notices/android-ndk/"

(
    cd "$stage/loader"
    zip -qrX "$stage/CSharpLoader-Android-arm64.zip" .
)
unzip -tq "$stage/CSharpLoader-Android-arm64.zip"
mv "$stage/CSharpLoader-Android-arm64.zip" ./dist/
