// SPDX-License-Identifier: AGPL-3.0-or-later

#pragma once

#include "patchlib/type.h"

// 在游戏的纹理初始化阶段创建纹理。Buff 直接使用 Texture2D。
patch_handle_t create_content_texture(const unsigned char *png, int size, bool raw);
