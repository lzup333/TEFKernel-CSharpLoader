#!/usr/bin/env python3
# SPDX-License-Identifier: AGPL-3.0-or-later
"""一步生成 TEFKernel CSharpLoader Mod 项目（包装 dotnet new 模板）。

用法示例：
    python3 tools/new_mod.py --name "木护符" --pkg-id lzup.woodcharm
    python3 tools/new_mod.py --name "Example Mod" --pkg-id lzup.examplemod --author lzup

模板本体在 templates/tefmod/；这里只负责安装模板、填写 Info.json 并把
TEF.ModLoader.dll 复制到项目的 sdk/。也可以用 Rider（需先
`dotnet new install templates/tefmod`）或直接 `dotnet new tefmod`。
"""

from __future__ import annotations

import argparse
import json
import os
import re
import shutil
import subprocess
import sys
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parent.parent
TEMPLATE_DIR = REPO_ROOT / "templates" / "tefmod"


def die(message: str) -> None:
    print(f"错误: {message}", file=sys.stderr)
    raise SystemExit(2)


def run(cmd: list[str], **kwargs) -> None:
    print("+", " ".join(cmd))
    subprocess.run(cmd, check=True, **kwargs)


def csharp_identifier(name: str) -> str:
    ident = "".join(ch if (ch.isalnum() or ch == "_") else "" for ch in name)
    if not ident:
        ident = "ExampleMod"
    if ident[0].isdigit():
        ident = "_" + ident
    return ident


def find_sdk(explicit: str | None) -> Path | None:
    if explicit:
        p = Path(explicit).expanduser().resolve()
        if not p.is_file():
            die(f"指定的 --sdk 不存在: {p}")
        return p
    env_dll = os.environ.get("TEF_MODLOADER_DLL")
    if env_dll:
        p = Path(env_dll).expanduser()
        if p.is_file():
            return p.resolve()
    candidates = [
        REPO_ROOT / "build" / "managed" / "TEF.ModLoader.dll",
        REPO_ROOT / "TEF.ModLoader" / "bin" / "Release" / "net11.0" / "TEF.ModLoader.dll",
        *sorted((REPO_ROOT / "TEF.ModLoader" / "bin").rglob("TEF.ModLoader.dll")),
    ]
    for p in candidates:
        if p.is_file():
            return p.resolve()
    return None


def main() -> int:
    parser = argparse.ArgumentParser(
        description="生成一个 TEFKernel CSharpLoader Mod 项目",
        formatter_class=argparse.RawDescriptionHelpFormatter,
        epilog='示例：python3 tools/new_mod.py --name "木护符" --pkg-id lzup.woodcharm',
    )
    parser.add_argument("--name", required=True, help="Mod 显示名（写入 Info.json）")
    parser.add_argument("--pkg-id", required=True, help="Mod 唯一标识，例如 lzup.woodcharm；同时作为入口 DLL 名")
    parser.add_argument("-o", "--output", help="输出目录（默认取 pkgId 最后一段）")
    parser.add_argument("--author", default=os.environ.get("USER") or "Mod Author", help="作者名")
    parser.add_argument("--description", help="管理器里显示的简介（默认自动生成）")
    parser.add_argument("--version", default="1.0.0", help="初始版本号（默认 1.0.0）")
    parser.add_argument("--sdk", help="TEF.ModLoader.dll 的路径（默认自动从本仓库构建产物查找）")
    parser.add_argument("--force", action="store_true", help="输出目录非空时仍然写入")
    args = parser.parse_args()

    pkg_id = args.pkg_id.strip()
    if not re.fullmatch(r"[A-Za-z0-9_]+(\.[A-Za-z0-9_]+)+", pkg_id):
        die("--pkg-id 只能包含字母/数字/下划线，并且至少带一个点，例如 lzup.woodcharm")
    name = args.name.strip()
    if not name:
        die("--name 不能为空")
    version = args.version.strip()
    if not version:
        die("--version 不能为空")

    if shutil.which("dotnet") is None:
        die("未找到 dotnet，请先安装 .NET 11 SDK")
    if not (TEMPLATE_DIR / ".template.config" / "template.json").is_file():
        die(f"找不到模板目录: {TEMPLATE_DIR}")

    out_dir = Path(args.output).expanduser() if args.output else Path(pkg_id.split(".")[-1])
    out_dir = out_dir.resolve()
    if out_dir.exists() and any(out_dir.iterdir()) and not args.force:
        die(f"输出目录非空: {out_dir}（换 -o，或加 --force）")

    # 类名/项目名取 pkgId 最后一段（ASCII，避免中文/符号带来的构建问题）
    project_name = csharp_identifier(pkg_id.split(".")[-1])
    project_name = project_name[0].upper() + project_name[1:]

    run(["dotnet", "new", "install", str(TEMPLATE_DIR), "--force"], stdout=subprocess.DEVNULL)
    cmd = [
        "dotnet", "new", "tefmod",
        "-n", project_name,
        "-o", str(out_dir),
        "--pkgId", pkg_id,
    ]
    if args.force:
        cmd.append("--force")
    run(cmd)

    # Info.json 里补显示名/作者/简介/版本
    info_path = out_dir / "Info.json"
    info = json.loads(info_path.read_text(encoding="utf-8"))
    info["name"] = name
    info["author"] = args.author
    info["description"] = args.description or f"{name}：由 TEFKernel C# Mod 模板生成的模组。"
    info["version"] = version
    info["versionCode"] = 1
    info_path.write_text(json.dumps(info, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")

    # 模板自带 SDK；如果本仓库有更新的构建产物，顺手覆盖成最新版
    sdk_path = find_sdk(args.sdk)
    if sdk_path:
        sdk_dir = out_dir / "sdk"
        sdk_dir.mkdir(exist_ok=True)
        shutil.copy2(sdk_path, sdk_dir / "TEF.ModLoader.dll")
        print(f"已用本地构建产物更新 SDK: {sdk_path}")

    print()
    print(f"已生成 Mod 项目: {out_dir}")
    print(f"  pkgId    : {pkg_id}")
    print(f"  入口 DLL : Resources/lib/{pkg_id}.dll")
    print("下一步:")
    print(f"  cd {out_dir}")
    print("  dotnet build -c Release    # 编译并自动打包到 dist/（Rider 里直接 Build 也可以）")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
