# SPDX-License-Identifier: AGPL-3.0-or-later

"""用宿主平台的 TEFKernel 库生成 Android 加载器包。"""

import ctypes
import os
import struct
import sys
from pathlib import Path


FINGERPRINT = 0x114514
PLATFORM_SLOTS = 12


def build(native_loader, output):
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

    package = pointer()
    check(create(PLATFORM_SLOTS, ctypes.byref(package)), "创建包")
    try:
        # Android arm64 入口在槽位 1，其余平台槽位保留占位。
        empty_index = struct.pack("<I", 0)
        check(add_memory(package, 0, 0, empty_index, len(empty_index)), "写入文件索引")
        check(add_file(package, os.fsencode(native_loader), 2, 9), "写入加载器")
        for _ in range(2, PLATFORM_SLOTS):
            check(add_memory(package, 0, 0, b"\xff", 1), "写入保留槽位")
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

    print(f"打包完成：{output}（{PLATFORM_SLOTS} 个标准槽位）")


if __name__ == "__main__":
    if len(sys.argv) != 3:
        sys.exit("用法：pack_loader.py <loader.so> <输出.tefpkg>")
    try:
        build(*(Path(argument) for argument in sys.argv[1:]))
    except (OSError, RuntimeError, KeyError) as error:
        sys.exit(str(error))
