// SPDX-License-Identifier: AGPL-3.0-or-later

#include "texture.h"
#include "terraria/asset.h"
#include "terraria/texture2d.h"

#include <algorithm>
#include <memory>

#define STBI_ONLY_PNG
#define STBI_MAX_DIMENSIONS 4096
#define STB_IMAGE_IMPLEMENTATION
#include "vendor/stb_image.h"

patch_handle_t create_content_texture(const unsigned char *png, int size, bool raw) {
    if (!png || size <= 0 || !terraria_texture2d_create ||
        (!raw && (!terraria_asset_create || !terraria_texture2d_get_class)))
        return nullptr;

    int width = 0, height = 0, channels = 0;
    std::unique_ptr<unsigned char, decltype(&stbi_image_free)> pixels(
        stbi_load_from_memory(png, size, &width, &height, &channels, 4), stbi_image_free);
    if (!pixels)
        return nullptr;

    // Android 纹理原点在左下，游戏渲染使用预乘 alpha。
    auto *rgba = pixels.get();
    const size_t stride = static_cast<size_t>(width) * 4;
    for (int row = 0; row < height / 2; ++row)
        std::swap_ranges(rgba + row * stride, rgba + (row + 1) * stride,
                         rgba + (height - 1 - row) * stride);
    const size_t length = stride * height;
    for (size_t i = 0; i < length; i += 4) {
        for (size_t channel = 0; channel < 3; ++channel)
            rgba[i + channel] = rgba[i + channel] * rgba[i + 3] / 255;
    }
    const auto texture =
        terraria_texture2d_create(width, height, TEXTURE_FORMAT_RGBA32, rgba, length);
    if (!texture || raw)
        return texture;

    const auto type = terraria_texture2d_get_class();
    return type ? terraria_asset_create(type, texture) : nullptr;
}
