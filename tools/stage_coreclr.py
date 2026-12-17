# SPDX-License-Identifier: AGPL-3.0-or-later

"""组装 .NET 11.0.1 Android CoreCLR 和官方 bionic 宿主。"""

import shutil
import sys
import tarfile
import zipfile
from pathlib import Path


def stage(host_archive, runtime_archive, root):
    framework = root / "shared/Microsoft.NETCore.App/11.0.1"
    host = root / "host/fxr/11.0.1"
    framework.mkdir(parents=True, exist_ok=True)
    host.mkdir(parents=True, exist_ok=True)

    # bionic 发行包仅提供宿主，托管程序集和运行时使用 Android CoreCLR 包。
    with tarfile.open(host_archive) as archive:
        for name, destination in (
            ("dotnet", root / "dotnet"),
            ("libhostfxr.so", host / "libhostfxr.so"),
            ("libhostpolicy.so", framework / "libhostpolicy.so"),
        ):
            member, = (entry for entry in archive.getmembers()
                       if entry.isfile() and Path(entry.name).name == name)
            with archive.extractfile(member) as source, destination.open("wb") as output:
                shutil.copyfileobj(source, output)
            destination.chmod(member.mode & 0o777)

    with zipfile.ZipFile(runtime_archive) as archive:
        for name in archive.namelist():
            destination = framework / Path(name).name
            if name.startswith("runtimes/android-arm64/lib/net11.0/"):
                if not name.endswith((".dll", ".json")):
                    continue
            elif not (name.startswith("runtimes/android-arm64/native/") and name.endswith(".so")):
                continue
            with archive.open(name) as source, destination.open("wb") as output:
                shutil.copyfileobj(source, output)

    for name in ("libcoreclr.so", "libclrjit.so", "System.Private.CoreLib.dll"):
        if not (framework / name).is_file():
            sys.exit(f"缺少 CoreCLR 组件：{name}")


if __name__ == "__main__":
    stage(*(Path(argument) for argument in sys.argv[1:]))
