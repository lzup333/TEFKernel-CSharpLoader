# SPDX-License-Identifier: AGPL-3.0-or-later

"""用宿主平台的 TEFKernel 库生成 Android 加载器包。"""

import ctypes
import os
import struct
import sys
from pathlib import Path


FINGERPRINT = 0x114514
FIRST_RESOURCE = 12


def build(native_loader, build_dir, output):
    kernel = ctypes.CDLL(os.environ["TEFKERNEL_LIB"])
    pointer = ctypes.c_void_p

    def bind(name, *arguments, result=ctypes.c_int):
        function = getattr(kernel, f"tefpkg_{name}")
        function.argtypes = arguments
        function.restype = result
        return function

    create = bind("create_reserved_from_memory", ctypes.c_uint16, ctypes.POINTER(pointer))
    add_memory = bind("add_entry_from_memory", pointer, ctypes.c_uint8, ctypes.c_uint8,
                      ctypes.c_char_p, ctypes.c_uint32)
    add_file = bind("add_entry_from_file", pointer, ctypes.c_char_p, ctypes.c_uint8, ctypes.c_uint8)
    sign = bind("sign_package", pointer, ctypes.c_uint64)
    save = bind("save_memory_file", ctypes.c_char_p, pointer, ctypes.c_uint64)
    open_package = bind("open_readonly", ctypes.c_char_p, ctypes.POINTER(pointer))
    verify = bind("verify_pkg", pointer)
    verify_signature = bind("verify_signature", pointer, ctypes.c_uint64)
    close = bind("close", pointer, result=None)

    def check(result, action):
        if result != 0:
            raise RuntimeError(f"{action}失败，返回码 {result}")

    # 按安装路径排序，运行时使用独立的构建目录，避免混入旧版文件。
    resources = dict(sorted(
        (path.relative_to(root).as_posix(), path)
        for root, directory in ((build_dir / "runtime-11.0.1", "dotnet"), (build_dir, "managed"))
        for path in (root / directory).rglob("*")
        if path.is_file()
    ))
    required = {
        "dotnet/host/fxr/11.0.1/libhostfxr.so",
        "managed/TEF.CSharpLoader.dll",
        "managed/TEF.CSharpLoader.runtimeconfig.json",
    }
    if missing := required.difference(resources):
        raise RuntimeError(f"缺少启动文件：{', '.join(sorted(missing))}")

    table = ("\n".join(resources) + "\n").encode()
    package = pointer()
    check(create(FIRST_RESOURCE + 1 + len(resources), ctypes.byref(package)), "创建包")
    try:
        # 内核从槽位 1 加载 Android arm64 库。槽位 12 是运行时路径表。
        empty_index = struct.pack("<I", 0)
        check(add_memory(package, 0, 0, empty_index, len(empty_index)), "写入文件索引")
        check(add_file(package, os.fsencode(native_loader), 2, 9), "写入加载器")
        for _ in range(2, FIRST_RESOURCE):
            check(add_memory(package, 0, 0, b"\xff", 1), "写入保留槽位")
        check(add_memory(package, 0, 0, table, len(table)), "写入运行时路径表")
        for resource, path in resources.items():
            check(add_file(package, os.fsencode(path), 2, 9), resource)
        check(sign(package, FINGERPRINT), "签名")
        check(save(os.fsencode(output), package, FINGERPRINT), "保存")
    finally:
        close(package)

    package = pointer()
    check(open_package(os.fsencode(output), ctypes.byref(package)), "重新打开包")
    try:
        check(verify(package), "完整性校验")
        check(verify_signature(package, FINGERPRINT), "签名校验")
    finally:
        close(package)

    print(f"打包完成：{output}（{len(resources)} 个运行时文件）")


if __name__ == "__main__":
    if len(sys.argv) != 4:
        sys.exit("用法：pack_loader.py <loader.so> <构建目录> <输出.tefpkg>")
    try:
        build(*(Path(argument) for argument in sys.argv[1:]))
    except (OSError, RuntimeError, KeyError) as error:
        sys.exit(str(error))
