// SPDX-License-Identifier: AGPL-3.0-or-later

#define TEF_API_IMPL 1
#include "modloader/modloader_core.h"
#include "patchlib/field.h"
#include "patchlib/method.h"
#include "patchlib/struct/array.h"
#include "patchlib/struct/string.h"
#include "terraria/asset.h"
#include "terraria/content/buff_manager.h"
#include "terraria/content/audio_manager.h"
#include "terraria/content/item_manager.h"
#include "terraria/content/npc_manager.h"
#include "terraria/content/prefix_manager.h"
#include "terraria/content/projectile_manager.h"
#include "terraria/content/tile_manager.h"
#include "terraria/language_manager.h"
#include "terraria/recipe_manager.h"
#include "terraria/texture2d.h"
#include "texture.h"

#include <android/log.h>
#include <algorithm>
#include <atomic>
#include <cerrno>
#include <cmath>
#include <condition_variable>
#include <cstdint>
#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <dlfcn.h>
#include <fcntl.h>
#include <filesystem>
#include <fstream>
#include <list>
#include <map>
#include <mutex>
#include <thread>
#include <unistd.h>
#include <variant>
#include <vector>

namespace {
constexpr char loader_id[] = "lzup333.csharploader";

using load_fn = int (*)(const char *, const char *, const char *, const char *);
using unload_fn = int (*)(const char *);
using stop_fn = void (*)();
load_fn managed_load;
unload_fn managed_unload;
stop_fn managed_stop;
std::thread worker;
std::mutex mutex;
std::condition_variable changed;
bool exited;
std::mutex custom_sound_mutex;
struct custom_sound_binding {
    terraria_audio_t *audio;
    patch_handle_t root;
};
std::map<patch_handle_t, custom_sound_binding> custom_sound_styles;
patch_hook_id_t custom_sound_hook = PATCH_HOOK_INVALID_ID;

bool play_custom_sound(patch_handle_t, void **args, const patch_method_signature_t *, void *result) {
    if (!args || !args[0] || !result)
        return false;
    const auto style = *static_cast<patch_handle_t *>(args[0]);
    terraria_audio_t *audio;
    {
        std::lock_guard lock(custom_sound_mutex);
        const auto it = custom_sound_styles.find(style);
        if (it == custom_sound_styles.end())
            return false;
        audio = it->second.audio;
    }
    const int x = *static_cast<int *>(args[1]);
    const int y = *static_cast<int *>(args[2]);
    const float pitch = *static_cast<float *>(args[3]);
    const float volume = *static_cast<float *>(args[4]);
    if (x == -1 && y == -1)
        terraria_audio_manager_play(audio, volume, std::exp2(pitch));
    else
        terraria_audio_manager_play_at(audio, volume, std::exp2(pitch), x, y);
    // 自带音效由内核播放，没有对应的 XNA SoundEffectInstance。
    *static_cast<void **>(result) = nullptr;
    return true;
}
std::mutex multiplayer_mutex;
std::map<std::string, multiplayer_mod_info_t, std::less<>> multiplayer_infos;

// 读取进程已映射的应用私有路径，兼容 Android 多用户和进程名后缀。
std::filesystem::path app_files_directory() {
    namespace fs = std::filesystem;
    std::ifstream maps("/proc/self/maps");
    std::string line;
    while (std::getline(maps, line)) {
        for (const std::string_view prefix : {"/data/data/", "/data/user/"}) {
            const auto start = line.find(prefix);
            if (start == std::string::npos)
                continue;
            auto package = start + prefix.size();
            if (prefix == "/data/user/") {
                const auto separator = line.find('/', package);
                if (separator == std::string::npos)
                    continue;
                package = separator + 1;
            }
            const auto end = line.find('/', package);
            if (end == std::string::npos || end == package)
                continue;
            const auto files = fs::path(line.substr(start, end - start)) / "files";
            if (access(files.c_str(), W_OK | X_OK) == 0)
                return files;
        }
    }
    return {};
}

bool copy_runtime_file(const std::filesystem::path &source, const std::filesystem::path &target,
                       std::error_code &error) {
    // 源文件可能由 Android 文件代理打开，使用普通读写，不依赖内核快速复制。
    const int input = openat(AT_FDCWD, source.c_str(), O_RDONLY | O_CLOEXEC, 0);
    if (input < 0) {
        error.assign(errno, std::generic_category());
        __android_log_print(ANDROID_LOG_ERROR, "CSharpLoader", "Cannot open resource %s: %s",
                            source.c_str(), error.message().c_str());
        return false;
    }
    const int output = open(target.c_str(), O_WRONLY | O_CREAT | O_EXCL | O_CLOEXEC, 0600);
    if (output < 0) {
        error.assign(errno, std::generic_category());
        close(input);
        return false;
    }

    char buffer[64 * 1024];
    while (!error) {
        const auto size = read(input, buffer, sizeof(buffer));
        if (size < 0 && errno == EINTR)
            continue;
        if (size <= 0) {
            if (size < 0)
                error.assign(errno, std::generic_category());
            break;
        }
        for (ssize_t offset = 0; offset < size;) {
            const auto written = write(output, buffer + offset, size - offset);
            if (written < 0 && errno == EINTR)
                continue;
            if (written <= 0) {
                error.assign(written < 0 ? errno : EIO, std::generic_category());
                break;
            }
            offset += written;
        }
    }
    if (close(output) != 0 && !error)
        error.assign(errno, std::generic_category());
    close(input);
    return !error;
}

bool stage_runtime(const std::filesystem::path &source, const std::filesystem::path &target) {
    namespace fs = std::filesystem;
    std::error_code error;
    // 先完整复制，再替换旧目录，避免启动时混用不同版本的文件。
    auto staging_name = target.string() + ".XXXXXX";
    if (!mkdtemp(staging_name.data()))
        return false;
    const fs::path staging(staging_name);
    // 对外部资源只按完整路径打开文件，由文件代理发回 fd。
    const auto manifest = staging / "runtime-files.txt";
    if (copy_runtime_file(source / manifest.filename(), manifest, error)) {
        std::ifstream files(manifest);
        std::string name;
        while (!error && std::getline(files, name)) {
            const fs::path relative(name);
            if ((!name.starts_with("dotnet/") && !name.starts_with("managed/")) ||
                relative.filename().empty() ||
                std::any_of(relative.begin(), relative.end(),
                            [](const auto &part) { return part == "." || part == ".."; })) {
                error = std::make_error_code(std::errc::invalid_argument);
                break;
            }
            const auto destination = staging / relative;
            fs::create_directories(destination.parent_path(), error);
            if (!error)
                copy_runtime_file(source / relative, destination, error);
        }
        if (!error && (!files.eof() || files.bad()))
            error = std::make_error_code(std::errc::io_error);
    }
    for (const auto *required : {"dotnet/host/fxr/11.0.1/libhostfxr.so",
                                 "managed/TEF.CSharpLoader.dll",
                                 "managed/TEF.CSharpLoader.runtimeconfig.json"}) {
        if (!error && !fs::is_regular_file(staging / required, error))
            error = std::make_error_code(std::errc::no_such_file_or_directory);
    }
    if (!error)
        fs::remove_all(target, error);
    if (!error)
        fs::rename(staging, target, error);
    if (!error)
        return true;

    __android_log_print(ANDROID_LOG_ERROR, "CSharpLoader",
                        "Cannot stage installed resources: %s", error.message().c_str());
    std::error_code cleanup_error;
    fs::remove_all(staging, cleanup_error);
    return false;
}

using content_handle =
    std::variant<terraria_item_handle_t, terraria_projectile_handle_t, terraria_npc_handle_t,
                 terraria_buff_handle_t, terraria_tile_handle_t, terraria_prefix_handle_t>;

struct content_entry {
    std::string owner, name;
    content_handle handle{};
    std::string display_name, description;
    std::string group, drop_item_name;
    std::vector<int> merge_with, adj_tiles, coordinate_heights;
    std::vector<unsigned char> png;
    int vanilla_texture_id = -1;
    struct recipe {
        int stack, station;
        std::vector<int> materials;
    };
    std::vector<recipe> recipes;
};
// 内核借用句柄和名称，节点地址必须稳定，注销成功后才释放。
std::list<content_entry> contents;
std::recursive_mutex content_mutex;
enum class content_event_kind : int {
    use_item,
    can_use_item,
    ai,
    kill,
    hit_npc,
    hit_player,
    tile_collide,
    buff_update,
    buff_apply,
    right_click,
    can_spawn,
    set_defaults,
    prefix_can_roll,
    prefix_roll_chance,
    prefix_stats,
    prefix_value,
    tile_light,
    tile_drop
};

// 与 C# ContentEvent 布局一致，实例和事件只在回调期间借用。
struct content_event {
    content_event_kind kind;
    int first = 0, second = 0, flags = 0;
    float x = 0, y = 0;
    void *output = nullptr;
};
using content_callback = int (*)(content_entry *, void *, void *, const content_event *);
content_callback managed_event;
bool language_registered, recipes_registered;

template <typename Handle> content_entry *find_content(Handle *handle) {
    for (auto &entry : contents)
        if (std::get_if<Handle>(&entry.handle) == handle)
            return &entry;
    return nullptr;
}

patch_handle_t vanilla_projectile_texture(int id) {
    const auto assets_type = patchlib_type_get_type("Terraria.GameContent", "TextureAssets");
    const auto field = assets_type ? patchlib_type_get_field(assets_type, "Projectile") : nullptr;
    patch_handle_t assets = nullptr, asset = nullptr;
    if (field)
        patchlib_field_get_value(field, nullptr, &assets);
    if (!assets || static_cast<size_t>(id) >= patchlib_array_length(assets) ||
        !patchlib_array_at(assets, id, &asset) || !asset)
        return nullptr;

    // 原版贴图可能尚未加载。让游戏按自身的加载方式完成请求。
    const auto main_type = patchlib_type_get_type("Terraria", "Main");
    const auto instance_field =
        main_type ? patchlib_type_get_field(main_type, "instance") : nullptr;
    const auto load = main_type
                          ? patchlib_type_get_method_by_param_count(main_type, "LoadProjectile", 1)
                          : nullptr;
    patch_handle_t main = nullptr;
    if (instance_field)
        patchlib_field_get_value(instance_field, nullptr, &main);
    void *arguments[] = {&id};
    if (!main || !load || !patchlib_method_invoke_args(load, main, nullptr, arguments))
        return nullptr;
    return asset;
}

template <typename Handle> patch_handle_t content_texture(Handle *handle) {
    std::lock_guard lock(content_mutex);
    const auto *entry = find_content(handle);
    if (!entry)
        return nullptr;
    if constexpr (std::is_same_v<Handle, terraria_projectile_handle_t>) {
        if (entry->vanilla_texture_id >= 0) {
            const auto asset = vanilla_projectile_texture(entry->vanilla_texture_id);
            if (!asset)
                __android_log_print(ANDROID_LOG_WARN, "CSharpLoader",
                                    "Vanilla projectile texture %d unavailable for %s",
                                    entry->vanilla_texture_id, entry->name.c_str());
            return asset;
        }
    }
    if (entry->png.empty())
        return nullptr;
    return create_content_texture(entry->png.data(), static_cast<int>(entry->png.size()),
                                  std::is_same_v<Handle, terraria_buff_handle_t>);
}

template <typename Handle>
int dispatch_content(Handle *handle, void *instance, void *other, const content_event &event,
                     int fallback = 0) {
    std::lock_guard lock(content_mutex);
    if (auto *entry = find_content(handle); entry && managed_event)
        return managed_event(entry, instance, other, &event);
    return fallback;
}

void append_json(std::string &output, const std::string &value) {
    output += '"';
    for (const unsigned char byte : value) {
        if (byte == '"' || byte == '\\')
            output += '\\';
        if (byte < 32) {
            char escaped[7];
            std::snprintf(escaped, sizeof escaped, "\\u%04x", static_cast<unsigned>(byte));
            output += escaped;
        } else {
            output += static_cast<char>(byte);
        }
    }
    output += '"';
}

const char *content_language(language_culture_t) {
    // 游戏立即读取返回值，按线程保留 JSON 缓冲，避免切换语言时交叉覆盖。
    thread_local std::string json;
    try {
        std::lock_guard lock(content_mutex);
        std::map<std::string, std::map<std::string, std::string>> categories;
        for (const auto &entry : contents) {
            constexpr const char *names[] = {"item_name", nullptr,     "npc_name",
                                             "buff_name", "tile_name", "prefix_name"};
            const auto kind = entry.handle.index();
            const auto suffix = "_" + std::string(loader_id) + "_" + entry.owner;
            if (names[kind])
                categories[names[kind] + suffix][entry.name] = entry.display_name;
            if (!entry.description.empty() && (kind == 0 || kind == 3))
                categories[(kind == 0 ? "item_tooltip" : "buff_tooltip") + suffix][entry.name] =
                    entry.description;
        }
        json = "{";
        for (const auto &[category, entries] : categories) {
            if (json.size() > 1)
                json += ',';
            append_json(json, category);
            json += ":{";
            bool first = true;
            for (const auto &[name, value] : entries) {
                if (!first)
                    json += ',';
                first = false;
                append_json(json, name);
                json += ':';
                append_json(json, value);
            }
            json += '}';
        }
        json += '}';
        return json.c_str();
    } catch (...) {
        return "{}";
    }
}

void content_recipes() {
    std::lock_guard lock(content_mutex);
    for (const auto &entry : contents) {
        const auto *item = std::get_if<terraria_item_handle_t>(&entry.handle);
        if (!item || item->runtime_id < 0)
            continue;
        for (const auto &recipe : entry.recipes) {
            terraria_recipe_set_result(item->runtime_id, recipe.stack);
            terraria_recipe_set_material(recipe.materials.data(),
                                         static_cast<int>(recipe.materials.size() / 2));
            terraria_recipe_set_station(recipe.station);
            terraria_recipe_add();
        }
    }
}

int register_recipe(content_entry *entry, int stack, int station, const int *materials, int count) {
    if (!entry || !materials || count <= 0 || count > 15 || !terraria_recipe_set_result ||
        !terraria_recipe_set_material || !terraria_recipe_set_station || !terraria_recipe_add ||
        !terraria_recipe_manager_register_callback || !terraria_recipe_manager_unregister_callback)
        return 0;
    try {
        std::lock_guard lock(content_mutex);
        entry->recipes.push_back(
            {stack, station, std::vector<int>(materials, materials + count * 2)});
        if (!recipes_registered) {
            terraria_recipe_manager_register_callback(content_recipes);
            recipes_registered = true;
        }
        return 1;
    } catch (...) {
        return 0;
    }
}

template <typename Handle>
bool publish(content_entry &item, Handle &handle, bool (*add)(Handle *), bool (*remove)(Handle *)) {
    handle.parent_modloader_id = loader_id;
    handle.parent_id = item.owner.c_str();
    handle.internal_name = item.name.c_str();
    handle.runtime_id = -1;
    return add && remove && add(&handle);
}

// 与 C# TileOptions 和 ContentOptions 布局一致。
struct tile_options {
    int flags, shine, dust, sound_type, sound_style;
    int style, width, height, origin_x, origin_y, coordinate_width, coordinate_padding;
    int wrap_limit, multiplier, line_skip, draw_y_offset, container_slots;
    float mine_resist;
    const char *drop_item_name;
    const int *merge_with, *adj_tiles, *coordinate_heights;
    int merge_count, adj_count, height_count;
};

struct content_options {
    const char *display_name;
    const char *description;
    const unsigned char *png;
    int png_size, kind, flags, extra, map_color;
    int drop_item, drop_stack;
    float light_r, light_g, light_b, spawn_weight;
    int first, second, third;
    const char *group;
    const tile_options *tile;
    int vanilla_texture_id;
};

#include "content_options.inc"

content_entry *register_content(const char *owner, const char *name,
                                const content_options *options) {
    const auto &[display_name, description, png, png_size, kind, flags, extra, map_color, drop_item,
                 drop_stack, light_r, light_g, light_b, spawn_weight, first, second, third, group,
                 tile, vanilla_texture_id] = *options;
    if (vanilla_texture_id >= 0 &&
        (kind != 1 || !terraria_projectile_id_get_count ||
         vanilla_texture_id >= terraria_projectile_id_get_count() || !patchlib_type_get_type ||
         !patchlib_type_get_field || !patchlib_field_get_value || !patchlib_array_length ||
         !patchlib_array_at || !patchlib_type_get_method_by_param_count ||
         !patchlib_method_invoke_args)) {
        __android_log_print(ANDROID_LOG_ERROR, "CSharpLoader",
                            "Invalid vanilla projectile texture %d for %s", vanilla_texture_id,
                            name);
        return nullptr;
    }
    try {
        content_entry entry{owner, name};
        entry.vanilla_texture_id = vanilla_texture_id;
        entry.display_name = display_name && *display_name ? display_name : name;
        entry.description = description ? description : "";
        entry.group = group ? group : "";
        if (tile) {
            entry.drop_item_name = tile->drop_item_name;
            if (tile->merge_count > 0)
                entry.merge_with.assign(tile->merge_with, tile->merge_with + tile->merge_count);
            if (tile->adj_count > 0)
                entry.adj_tiles.assign(tile->adj_tiles, tile->adj_tiles + tile->adj_count);
            if (tile->height_count > 0)
                entry.coordinate_heights.assign(tile->coordinate_heights,
                                                tile->coordinate_heights + tile->height_count);
        }
        if (png && png_size > 0)
            entry.png.assign(png, png + png_size);
        std::lock_guard lock(content_mutex);
        auto &item = contents.emplace_back(std::move(entry));
        bool registered = false;
        switch (kind) {
        case 0: {
            auto &h = std::get<0>(item.handle);
            h.has_tooltip = !item.description.empty();
            h.sacrifice_count = extra;
            h.anim_frames = second;
            h.anim_ticks = third;
            h.item_ops.get_texture = &content_texture;
            if (flags & 16)
                h.item_ops.use = [](auto *current, auto player, auto instance) {
                    dispatch_content(current, player, instance, {content_event_kind::use_item});
                };
            if (flags & 32)
                h.item_ops.can_use = [](auto *current, auto player, auto instance, bool ignore) {
                    return dispatch_content(current, player, instance,
                                            {content_event_kind::can_use_item, ignore}, 1) != 0;
                };
            h.item_ops.set_defaults = [](auto *current, auto instance) {
                dispatch_content(current, instance, nullptr, {content_event_kind::set_defaults});
            };
            registered = publish(item, h, terraria_item_manager_register_item,
                                 terraria_item_manager_unregister_item);
            if (registered && first >= TERRARIA_PREFIX_CAT_MELEE &&
                first <= TERRARIA_PREFIX_CAT_ACCESSORY && terraria_item_manager_set_prefix_class)
                terraria_item_manager_set_prefix_class(&h, first);
            break;
        }
        case 1: {
            auto &h = item.handle.emplace<1>();
            h.frames = extra;
            h.no_ai_hook = (flags & 16) == 0;
            h.ai_after_vanilla = (flags & 32) != 0;
            h.projectile_ops.get_texture = &content_texture;
            if (!h.no_ai_hook)
                h.projectile_ops.ai = [](auto *current, auto instance) {
                    dispatch_content(current, instance, nullptr, {content_event_kind::ai});
                };
            if (flags & 64)
                h.projectile_ops.on_kill = [](auto *current, auto instance) {
                    dispatch_content(current, instance, nullptr, {content_event_kind::kill});
                };
            if (flags & 128)
                h.projectile_ops.on_hit_npc = [](auto *current, auto instance, auto npc, int damage,
                                                 int direction, bool critical) {
                    dispatch_content(current, instance, npc,
                                     {content_event_kind::hit_npc, damage, direction, critical});
                };
            if (flags & 256)
                h.projectile_ops.on_hit_player = [](auto *current, auto instance, auto player,
                                                    int damage, int direction, bool pvp,
                                                    bool critical) {
                    dispatch_content(current, instance, player,
                                     {content_event_kind::hit_player, damage, direction,
                                      (pvp ? 2 : 0) | (critical ? 1 : 0)});
                };
            if (flags & 512)
                h.projectile_ops.on_tile_collide = [](auto *current, auto instance, float x,
                                                      float y) {
                    dispatch_content(current, instance, nullptr,
                                     {content_event_kind::tile_collide, 0, 0, 0, x, y});
                };
            h.projectile_ops.set_defaults = [](auto *current, auto instance) {
                dispatch_content(current, instance, nullptr, {content_event_kind::set_defaults});
            };
            registered = publish(item, h, terraria_projectile_manager_register_projectile,
                                 terraria_projectile_manager_unregister_projectile);
            break;
        }
        case 2: {
            auto &h = item.handle.emplace<2>();
            h.frames = extra;
            h.ai_after_vanilla = (flags & 32) != 0;
            h.spawn_weight = spawn_weight;
            h.spawn_time = static_cast<uint32_t>(first);
            h.spawn_depth = static_cast<uint32_t>(second);
            h.spawn_biomes = static_cast<uint32_t>(third);
            h.auto_facing = (flags & 256) != 0;
            h.npc_ops.set_defaults = [](auto *current, auto instance) {
                dispatch_content(current, instance, nullptr, {content_event_kind::set_defaults});
            };
            h.npc_ops.get_texture = &content_texture;
            if (flags & 16)
                h.npc_ops.ai = [](auto *current, auto instance) {
                    dispatch_content(current, instance, nullptr, {content_event_kind::ai});
                };
            if (flags & 64)
                h.npc_ops.on_death = [](auto *current, auto instance) {
                    dispatch_content(current, instance, nullptr, {content_event_kind::kill});
                };
            if (flags & 128)
                h.npc_ops.can_spawn = [](auto *current, auto player) {
                    return dispatch_content(current, player, nullptr,
                                            {content_event_kind::can_spawn}) != 0;
                };
            registered = publish(item, h, terraria_npc_manager_register_npc,
                                 terraria_npc_manager_unregister_npc);
            break;
        }
        case 3: {
            auto &h = item.handle.emplace<3>();
            h.debuff = (flags & 1) != 0;
            h.no_time_display = (flags & 2) != 0;
            h.persist_on_death = (flags & 4) != 0;
            h.pvp = (flags & 8) != 0;
            h.light_pet = (flags & 64) != 0;
            h.vanity_pet = (flags & 128) != 0;
            h.priority = extra;
            h.group = item.group.empty() ? nullptr : item.group.c_str();
            h.has_desc = !item.description.empty();
            h.buff_ops.get_texture = &content_texture;
            if (flags & 16)
                h.buff_ops.update = [](auto *current, auto player, int index) {
                    dispatch_content(current, player, nullptr,
                                     {content_event_kind::buff_update, index});
                };
            if (flags & 32)
                h.buff_ops.apply = [](auto *current, auto player, int time, auto source) {
                    dispatch_content(current, player, source,
                                     {content_event_kind::buff_apply, time});
                };
            registered = publish(item, h, terraria_buff_manager_register_buff,
                                 terraria_buff_manager_unregister_buff);
            break;
        }
        case 4: {
            auto &h = item.handle.emplace<4>();
            configure_tile(item, h, *tile, flags);
            h.solid = (flags & 1) != 0;
            h.solid_top = (flags & 2) != 0;
            h.merge_dirt = (flags & 4) != 0;
            h.block_light = (flags & 8) != 0;
            h.min_pick = extra;
            h.drop_item_id = drop_item;
            h.drop_stack = drop_stack;
            h.lighted = (flags & 32) != 0;
            h.light_r = light_r;
            h.light_g = light_g;
            h.light_b = light_b;
            h.interactable = (flags & 16) != 0;
            if (h.interactable)
                h.tile_ops.on_interact = [](auto *current, int x, int y, int player_index) {
                    return dispatch_content(
                               current, nullptr, nullptr,
                               {content_event_kind::right_click, x, y, player_index}) != 0;
                };
            h.tile_ops.get_texture = &content_texture;
            h.has_map_name = map_color >= 0;
            h.has_map_color = map_color >= 0;
            if (h.has_map_color) {
                h.map_r = static_cast<unsigned char>(map_color >> 16);
                h.map_g = static_cast<unsigned char>(map_color >> 8);
                h.map_b = static_cast<unsigned char>(map_color);
            }
            registered = publish(item, h, terraria_tile_manager_register_tile,
                                 terraria_tile_manager_unregister_tile);
            break;
        }
        case 5: {
            auto &h = item.handle.emplace<5>();
            h.category = static_cast<terraria_prefix_category_t>(extra);
            configure_prefix(h);
            if (!terraria_prefix_manager_unregister_prefix) {
                __android_log_print(
                    ANDROID_LOG_ERROR, "CSharpLoader",
                    "ModPrefix requires a TEFKernel build with prefix handle removal");
                break;
            }
            if (!terraria_prefix_manager_get_prefix || !terraria_prefix_id_get_count)
                break;
            const int base = terraria_prefix_id_get_count();
            const auto pending =
                std::count_if(contents.begin(), contents.end(), [](const auto &entry) {
                    return std::holds_alternative<terraria_prefix_handle_t>(entry.handle);
                });
            if (base < 0 || base >= 256 || pending > 256 - base ||
                terraria_prefix_manager_get_prefix(255))
                break;
            if (pending > 1 && terraria_prefix_manager_remaining_slots &&
                terraria_prefix_manager_remaining_slots() <= 0)
                break;
            registered = publish(item, h, terraria_prefix_manager_register_prefix,
                                 terraria_prefix_manager_unregister_prefix);
            break;
        }
        }
        if (registered) {
            if (!language_registered && terraria_language_manager_register_callback &&
                terraria_language_manager_unregister_callback) {
                terraria_language_manager_register_callback(content_language);
                language_registered = true;
            }
            return &item;
        }
        contents.pop_back();
    } catch (...) {
        return nullptr;
    }
    return nullptr;
}

void remove_content(const char *owner) {
    std::lock_guard lock(content_mutex);
    for (auto it = contents.begin(); it != contents.end();) {
        if (owner && it->owner != owner) {
            ++it;
            continue;
        }
        bool removed = false;
        switch (it->handle.index()) {
        case 0:
            removed = terraria_item_manager_unregister_item(&std::get<0>(it->handle));
            break;
        case 1:
            removed = terraria_projectile_manager_unregister_projectile(&std::get<1>(it->handle));
            break;
        case 2:
            removed = terraria_npc_manager_unregister_npc(&std::get<2>(it->handle));
            break;
        case 3:
            removed = terraria_buff_manager_unregister_buff(&std::get<3>(it->handle));
            if (removed && patchlib_object_unroot) {
                // 内核为图标建立 GC 根，单项注销后由句柄所有者释放。
                auto &buff = std::get<3>(it->handle);
                if (buff.texture_pin)
                    patchlib_object_unroot(buff.texture_pin);
            }
            break;
        case 4:
            removed = terraria_tile_manager_unregister_tile(&std::get<4>(it->handle));
            break;
        case 5:
            removed = terraria_prefix_manager_unregister_prefix(&std::get<5>(it->handle));
            break;
        }
        if (removed) {
            it = contents.erase(it);
        } else {
            __android_log_print(ANDROID_LOG_WARN, "CSharpLoader", "Unregister failed: %s/%s",
                                it->owner.c_str(), it->name.c_str());
            ++it;
        }
    }
}

using patch_callback = int (*)(void *, void *, int, void **, const patch_method_signature_t *, void *);
std::atomic<patch_callback> managed_hook;
std::map<void *, patch_hook_id_t> hooks;

bool dispatch_prefix(void *instance, void **args, const patch_method_signature_t *signature,
                     void *result) {
    const auto callback = managed_hook.load();
    if (!signature || !callback)
        return false;
    const int decision = callback(signature->method, instance, 1, args, signature, result);
    if (decision == 4 && signature->return_type == PATCH_INT32 && result) {
        *static_cast<int *>(result) = 1000;
        return true;
    }
    if (decision == 1)
        return signature->return_type == PATCH_VOID;
    if ((decision == 2 || decision == 3) && signature->return_type == PATCH_BOOL && result) {
        *static_cast<bool *>(result) = decision == 3;
        return true;
    }
    return false;
}

void dispatch_postfix(void *instance, void **args, void *result, const patch_method_signature_t *signature) {
    // 内核提供目标方法；C# 侧负责按 Mod 路由并隔离异常。
    if (const auto callback = managed_hook.load(); signature && callback)
        callback(signature->method, instance, 0, args, signature, result);
}

// 只接受大小明确的标量。对象、结构体和引用参数不走这条桥。
size_t scalar_size(int type) {
    switch (type) {
    case PATCH_INT8:
    case PATCH_UINT8:
    case PATCH_BOOL:
        return 1;
    case PATCH_INT16:
    case PATCH_UINT16:
    case PATCH_CHAR:
        return 2;
    case PATCH_INT32:
    case PATCH_UINT32:
    case PATCH_FLOAT:
        return 4;
    case PATCH_INT64:
    case PATCH_UINT64:
    case PATCH_DOUBLE:
        return 8;
    default:
        return 0;
    }
}

// 桥接只传原生句柄和定宽参数。字段操作先检查类型，避免覆盖相邻内存。
intptr_t patch(int operation, void *handle, void *data, int value) {
    switch (operation) {
    case 0:
        if (!patchlib_type_get_type)
            return 0;
        return reinterpret_cast<intptr_t>(patchlib_type_get_type(static_cast<const char *>(handle),
                                                                 static_cast<const char *>(data)));
    case 1:
        return handle && patchlib_type_get_field
                   ? reinterpret_cast<intptr_t>(
                         patchlib_type_get_field(handle, static_cast<const char *>(data)))
                   : 0;
    case 2:
        return handle && patchlib_type_get_method_by_param_count
                   ? reinterpret_cast<intptr_t>(patchlib_type_get_method_by_param_count(
                         handle, static_cast<const char *>(data), value))
                   : 0;
    case 3:
    case 4: {
        struct field_access {
            void *instance;
            void *value;
        };
        const auto &access = *static_cast<field_access *>(data);
        const size_t size = scalar_size(value);
        if (!handle || !patchlib_field_get_type || !patchlib_field_get_pointer ||
            !patchlib_field_is_const || !patchlib_field_is_thread_static ||
            !patchlib_field_is_instance || !size || patchlib_field_get_type(handle) != value ||
            patchlib_field_is_const(handle) || patchlib_field_is_thread_static(handle) ||
            (!access.instance && patchlib_field_is_instance(handle)))
            return 0;
        void *field = patchlib_field_get_pointer(handle, access.instance);
        if (!field)
            return 0;
        if (operation == 3)
            std::memcpy(access.value, field, size);
        else
            std::memcpy(field, access.value, size);
        return 1;
    }
    case 5: {
        std::lock_guard lock(content_mutex);
        for (auto &entry : contents)
            if (&entry == handle)
                return std::visit([](const auto &h) { return h.runtime_id; }, entry.handle);
        return -1;
    }
    case 6:
        // 无参 void 调用无需跨运行时编组返回值和参数。
        if (!handle || !patchlib_method_get_param_count || !patchlib_method_get_signature ||
            !patchlib_method_signature_free || !patchlib_method_invoke_args ||
            !patchlib_method_is_instance || patchlib_method_get_param_count(handle) != 0 ||
            (!data && patchlib_method_is_instance(handle)))
            return 0;
        {
            patch_method_signature_t signature{};
            if (!patchlib_method_get_signature(handle, &signature))
                return 0;
            const bool is_void = signature.return_type == PATCH_VOID;
            patchlib_method_signature_free(&signature);
            void *empty_args[] = {nullptr};
            return is_void && patchlib_method_invoke_args(handle, data, nullptr, empty_args);
        }
    case 7: {
        if (!handle || !data || !patchlib_install_prepost_hook || !patchlib_uninstall_hook)
            return 0;
        try {
            auto [it, inserted] = hooks.emplace(handle, PATCH_HOOK_INVALID_ID);
            if (!inserted)
                return 1;
            managed_hook = reinterpret_cast<patch_callback>(data);
            const auto id =
                patchlib_install_prepost_hook(handle, dispatch_prefix, dispatch_postfix);
            if (id == PATCH_HOOK_INVALID_ID) {
                hooks.erase(it);
                return 0;
            }
            it->second = id;
            return 1;
        } catch (...) {
            return 0;
        }
    }
    case 31: {
        if (!handle || !patchlib_method_get_signature || !patchlib_method_signature_free)
            return 0;
        patch_method_signature_t signature{};
        if (!patchlib_method_get_signature(handle, &signature))
            return 0;
        const bool is_void = signature.return_type == PATCH_VOID;
        patchlib_method_signature_free(&signature);
        return is_void;
    }
    case 8: {
        const auto it = hooks.find(handle);
        if (it == hooks.end() || !patchlib_uninstall_hook(it->second))
            return 0;
        hooks.erase(it);
        return 1;
    }
    case 9: {
        struct scalar {
            uint64_t bits;
            int32_t type;
        };
        struct invocation {
            void *instance;
            scalar *arguments;
            alignas(8) uint64_t result[2];
            int count;
            int return_type;
        };
        auto &call = *static_cast<invocation *>(data);
        if (!handle || !patchlib_method_get_signature || !patchlib_method_signature_free ||
            !patchlib_method_invoke_args || !tefstd_vector_at || !tefstd_vector_size ||
            call.count < 0 || call.count > 16)
            return 0;
        patch_method_signature_t signature{};
        if (!patchlib_method_get_signature(handle, &signature))
            return 0;

        // 拒绝不匹配的参数类型。结构体、对象和 ref 参数不走标量桥。
        bool matches = (call.return_type == PATCH_VOID || call.return_type == PATCH_OBJECT ||
                        scalar_size(call.return_type)) &&
                       (!signature.is_instance || call.instance) &&
                       signature.return_type == call.return_type &&
                       tefstd_vector_size(&signature.arg_types) == static_cast<size_t>(call.count);
        void *arguments[16]{};
        for (int i = 0; matches && i < call.count; ++i) {
            const auto *type =
                static_cast<const patch_type_t *>(tefstd_vector_at(&signature.arg_types, i));
            const int supplied = call.arguments[i].type;
            matches =
                (scalar_size(supplied) || supplied == PATCH_OBJECT) && type && *type == supplied;
            arguments[i] = &call.arguments[i].bits;
        }
        patchlib_method_signature_free(&signature);
        return matches &&
               patchlib_method_invoke_args(handle, call.instance, call.result, arguments);
    }
    case 10:
    case 11:
    case 12:
    case 13:
    case 34:
    case 35:
    case 36: {
        std::lock_guard lock(content_mutex);
        for (auto &entry : contents) {
            if (&entry != handle)
                continue;
            if (operation >= 34) {
                auto *tile = std::get_if<terraria_tile_handle_t>(&entry.handle);
                if (!tile || tile->runtime_id < 0 || !tile->container)
                    return 0;
                auto *args = static_cast<int *>(data);
                if (operation == 34)
                    return terraria_tile_container_get_slot &&
                           terraria_tile_container_get_slot(tile, args[0], args[1], args[2],
                                                            &args[3], &args[4], &args[5]);
                if (operation == 35)
                    return terraria_tile_container_set_slot &&
                           terraria_tile_container_set_slot(tile, args[0], args[1], args[2],
                                                            args[3], args[4], args[5]);
                return terraria_tile_container_clear &&
                       terraria_tile_container_clear(tile, args[0], args[1]);
            }
            if (operation == 13) {
                auto *npc = std::get_if<terraria_npc_handle_t>(&entry.handle);
                const auto *position = static_cast<const float *>(data);
                return npc && npc->runtime_id >= 0 && terraria_npc_manager_spawn
                           ? terraria_npc_manager_spawn(npc->runtime_id, position[0], position[1])
                           : -1;
            }
            auto *buff = std::get_if<terraria_buff_handle_t>(&entry.handle);
            auto *arguments = static_cast<void **>(data);
            if (!buff || buff->runtime_id < 0 || !arguments[0])
                break;
            if (operation == 10 && terraria_buff_manager_add_ex && value > 0)
                return terraria_buff_manager_add_ex(buff, arguments[0], value, arguments[1]);
            if (operation == 11 && terraria_buff_manager_time)
                return terraria_buff_manager_time(buff, arguments[0]);
            if (operation == 12 && terraria_buff_manager_remove)
                terraria_buff_manager_remove(buff, arguments[0]);
            break;
        }
        return operation == 10 || operation == 13 ? -1 : 0;
    }
    case 14: {
        struct method_lookup {
            const char *name;
            const patch_handle_t *parameters;
        };
        if (!handle || !data || !patchlib_type_get_method_by_param_types)
            return 0;
        const auto &lookup = *static_cast<const method_lookup *>(data);
        for (int i = 0; i < value; ++i)
            if (!lookup.parameters[i])
                return 0;
        return reinterpret_cast<intptr_t>(
            patchlib_type_get_method_by_param_types(handle, lookup.name, value, lookup.parameters));
    }
    case 15:
        return handle && patchlib_type_get_inner_type
                   ? reinterpret_cast<intptr_t>(
                         patchlib_type_get_inner_type(handle, static_cast<const char *>(data)))
                   : 0;
    case 16:
        return handle && patchlib_type_get_parent
                   ? reinterpret_cast<intptr_t>(patchlib_type_get_parent(handle))
                   : 0;
    case 17:
        return handle && patchlib_field_get_type_handle
                   ? reinterpret_cast<intptr_t>(patchlib_field_get_type_handle(handle))
                   : 0;
    case 18:
        return handle && patchlib_type_new_instance
                   ? reinterpret_cast<intptr_t>(patchlib_type_new_instance(handle))
                   : 0;
    case 19:
        return handle && patchlib_object_root && patchlib_object_unroot
                   ? reinterpret_cast<intptr_t>(patchlib_object_root(handle))
                   : 0;
    case 20:
        if (handle && patchlib_object_unroot)
            patchlib_object_unroot(handle);
        return 0;
    case 21:
        if (handle && data && patchlib_field_get_type && patchlib_field_get_pointer &&
            patchlib_field_is_instance && patchlib_field_get_type(handle) == PATCH_OBJECT &&
            (!patchlib_field_is_instance(handle) || static_cast<void **>(data)[0])) {
            auto **access = static_cast<void **>(data);
            if (const void *field = patchlib_field_get_pointer(handle, access[0])) {
                std::memcpy(&access[1], field, sizeof(void *));
                return 1;
            }
        }
        return 0;
    case 22:
        return data && patchlib_string_create ? reinterpret_cast<intptr_t>(patchlib_string_create(
                                                    static_cast<const char *>(data)))
                                              : 0;
    case 23:
        if (handle && patchlib_string_cstr)
            return reinterpret_cast<intptr_t>(patchlib_string_cstr(handle));
        return 0;
    case 24:
        std::free(data);
        return 0;
    case 25:
        return handle && patchlib_array_length
                   ? static_cast<intptr_t>(patchlib_array_length(handle))
                   : -1;
    case 26:
    case 27: {
        struct array_access {
            void *value;
            int type;
        };
        if (!handle || !data || value < 0 || !patchlib_array_element_size)
            return 0;
        const auto &access = *static_cast<const array_access *>(data);
        const size_t size = patchlib_array_element_size(handle);
        if (!size || scalar_size(access.type) != size)
            return 0;
        if (operation == 26)
            return patchlib_array_at && patchlib_array_at(handle, value, access.value);
        return patchlib_array_set && patchlib_array_set(handle, value, access.value);
    }
    case 28:
        return patchlib_get_basic_type ? reinterpret_cast<intptr_t>(patchlib_get_basic_type(
                                             static_cast<patch_type_t>(value)))
                                       : 0;
    case 29:
        return handle && patchlib_array_create && value >= 0
                   ? reinterpret_cast<intptr_t>(patchlib_array_create(value, handle))
                   : 0;
    case 49:
        return handle && patchlib_method_get_pointer
            ? reinterpret_cast<intptr_t>(patchlib_method_get_pointer(handle)) : 0;
    case 43: {
        // PE 的三个联网 AI 槽内联存放在 Projectile.ai。
        if (!handle || !data || !patchlib_field_get_pointer || !patchlib_field_get_size)
            return 0;
        static const auto projectile = patchlib_type_get_type("Terraria", "Projectile");
        static const auto ai = projectile ? patchlib_type_get_field(projectile, "ai") : nullptr;
        if (!ai || patchlib_field_get_size(ai) != 3 * sizeof(float))
            return 0;
        void *field = patchlib_field_get_pointer(ai, handle);
        if (!field)
            return 0;
        if (value)
            std::memcpy(field, data, 3 * sizeof(float));
        else
            std::memcpy(data, field, 3 * sizeof(float));
        return 1;
    }
    case 47:
    case 42: {
        struct vector2 { float x, y; };
        struct rectangle { int x, y, width, height; };
        struct color { uint8_t r, g, b, a; };
        struct draw_request {
            vector2 center;
            float rotation, scale, intensity;
            int frame, frames;
            float visible;
            int from_bottom;
            int columns, column, flip;
        };
        if (!data || !patchlib_method_get_pointer || !terraria_asset_get_value ||
            !terraria_texture2d_get_width || !terraria_texture2d_get_height)
            return 0;
        static const auto main = patchlib_type_get_type("Terraria", "Main");
        static const auto draw = main ? patchlib_type_get_method_by_param_count(main, "EntitySpriteDraw", 9) : nullptr;
        static const auto screen = main ? patchlib_type_get_method_by_param_count(main, "get_screenPosition", 0) : nullptr;
        if (!draw || !screen || value < 0 || !patchlib_array_at || !patchlib_array_length)
            return 0;
        using draw_t = void (*)(void *, vector2, rectangle, color, float, vector2, float, int, float, void *);
        using screen_t = vector2 (*)(void *);
        const auto draw_sprite = reinterpret_cast<draw_t>(patchlib_method_get_pointer(draw));
        const auto screen_position = reinterpret_cast<screen_t>(patchlib_method_get_pointer(screen));
        const auto &request = *static_cast<const draw_request *>(data);
        if (!draw_sprite || !screen_position || request.frames <= 0 ||
            request.frame < 0 || request.frame >= request.frames)
            return 0;
        // 使用已加载的弹幕贴图，避免绘制中重新发起资源加载。
        static const auto assets_type = patchlib_type_get_type("Terraria.GameContent", "TextureAssets");
        static const auto projectile_field =
            assets_type ? patchlib_type_get_field(assets_type, "Projectile") : nullptr;
        patch_handle_t assets = nullptr, asset = nullptr;
        if (projectile_field)
            patchlib_field_get_value(projectile_field, nullptr, &assets);
        if (!assets || static_cast<size_t>(value) >= patchlib_array_length(assets) ||
            !patchlib_array_at(assets, value, &asset) || !asset)
            return 0;
        const auto texture = terraria_asset_get_value(asset);
        if (!texture)
            return 0;
        const int width = terraria_texture2d_get_width(texture);
        const int height = terraria_texture2d_get_height(texture) / request.frames;
        if (width <= 0 || height <= 0)
            return 0;
        const auto camera = screen_position(screen);
        const auto tint = static_cast<uint8_t>(255 * request.intensity);
        if (operation == 47) {
            const int visible = static_cast<int>(height * request.visible);
            if (visible <= 0)
                return 1;
            const int top = request.from_bottom ? height - visible : 0;
            const int slice_width = width / request.columns;
            draw_sprite(texture, {request.center.x - camera.x, request.center.y - camera.y},
                        {slice_width * request.column, height * request.frame + top, slice_width, visible},
                        {tint, tint, tint, tint}, request.rotation,
                        {slice_width * .5f, static_cast<float>(visible)},
                        request.scale, request.flip, 0, draw);
            return 1;
        }
        // 预乘 Alpha 混合下，零 Alpha 保留背景，RGB 仍可叠加发光。
        draw_sprite(texture, {request.center.x - camera.x, request.center.y - camera.y},
                    {0, height * request.frame, width, height}, {tint, tint, tint, 0},
                    request.rotation, {width * .5f, height * .5f}, request.scale, 0, 0, draw);
        return 1;
    }
    case 41: {
        // Android arm64 的 Vector2 按两个浮点数传递，Color 是四字节值。
        struct vector2 { float x, y; };
        struct color { uint8_t r, g, b, a; };
        struct dust_request {
            vector2 position;
            int width, height, type;
            vector2 velocity;
            int alpha;
            float scale;
        };
        if (!data || !patchlib_method_get_pointer)
            return 0;
        static const auto dust = patchlib_type_get_type("Terraria", "Dust");
        static const auto method =
            dust ? patchlib_type_get_method_by_param_count(dust, "NewDustDirect", 9) : nullptr;
        if (!method)
            return 0;
        using spawn_t = void *(*)(vector2, int, int, int, float, float, int, color, float, void *);
        const auto spawn = reinterpret_cast<spawn_t>(patchlib_method_get_pointer(method));
        if (!spawn)
            return 0;
        const auto &request = *static_cast<const dust_request *>(data);
        return reinterpret_cast<intptr_t>(spawn(
            request.position, request.width, request.height, request.type,
            request.velocity.x, request.velocity.y, request.alpha, {}, request.scale, method));
    }
    case 39:
    case 40: {
        // Vector2 是两个连续的 Single，只接受游戏声明的该类型。
        struct vector_access {
            void *instance;
            void *value;
        };
        if (!handle || !data || !patchlib_field_get_type_handle || !patchlib_type_get_name ||
            !patchlib_type_get_namespace || !patchlib_field_get_size || !patchlib_field_get_pointer)
            return 0;
        const auto type = patchlib_field_get_type_handle(handle);
        if (!type || patchlib_field_get_size(handle) != 2 * sizeof(float))
            return 0;
        const char *name = patchlib_type_get_name(type);
        const char *space = patchlib_type_get_namespace(type);
        if (!name || !space || std::strcmp(name, "Vector2") ||
            std::strcmp(space, "Microsoft.Xna.Framework"))
            return 0;
        const auto &access = *static_cast<const vector_access *>(data);
        void *field = patchlib_field_get_pointer(handle, access.instance);
        if (!field)
            return 0;
        if (operation == 39)
            std::memcpy(access.value, field, 2 * sizeof(float));
        else
            std::memcpy(field, access.value, 2 * sizeof(float));
        return 1;
    }
    case 51: {
        if (!handle || !data || !patchlib_field_get_type || !patchlib_field_get_pointer ||
            !patchlib_field_get_size || patchlib_field_get_type(handle) != PATCH_OBJECT ||
            patchlib_field_get_size(handle) != sizeof(void *))
            return 0;
        auto **access = static_cast<void **>(data);
        if (!access[0])
            return 0;
        void *field = patchlib_field_get_pointer(handle, access[0]);
        if (!field)
            return 0;
        // 这里只写入由原版静态 SoundID 字段持有的引用。
        std::memcpy(field, &access[1], sizeof(void *));
        return 1;
    }
    case 52: {
        struct audio_request { const void *pcm; int bytes, rate, channels; };
        struct sound_source {
            std::vector<unsigned char> pcm;
            terraria_audio_t audio{};
        };
        // 内核停止播放是异步的，音频缓冲区保留到进程退出。
        static auto &sources = *new std::list<sound_source>();
        static std::mutex audio_mutex;
        if (!data || !terraria_audio_manager_register)
            return 0;
        const auto &request = *static_cast<const audio_request *>(data);
        if (!request.pcm || request.rate <= 0 || request.channels < 1 || request.channels > 2 ||
            request.bytes <= 0 || request.bytes % (2 * request.channels))
            return 0;
        const auto *pcm = static_cast<const unsigned char *>(request.pcm);
        std::lock_guard lock(audio_mutex);
        for (auto &source : sources)
            if (source.audio.sample_rate == request.rate && source.audio.channels == request.channels &&
                source.pcm.size() == static_cast<size_t>(request.bytes) &&
                std::memcmp(source.pcm.data(), pcm, source.pcm.size()) == 0)
                return reinterpret_cast<intptr_t>(&source.audio);
        auto &source = sources.emplace_back();
        source.pcm.assign(pcm, pcm + request.bytes);
        source.audio = {nullptr, request.rate, request.channels, 2, source.pcm.data(),
                        static_cast<unsigned long long>(request.bytes / (2 * request.channels)), false, 1.f};
        if (terraria_audio_manager_register(&source.audio))
            return reinterpret_cast<intptr_t>(&source.audio);
        sources.pop_back();
        return 0;
    }
    case 54: {
        if (!handle || !data || !patchlib_install_prepost_hook || !patchlib_object_root ||
            !terraria_audio_manager_play || !terraria_audio_manager_play_at)
            return 0;
        std::lock_guard lock(custom_sound_mutex);
        auto *audio = static_cast<terraria_audio_t *>(data);
        if (custom_sound_styles.contains(handle))
            return 1;
        if (custom_sound_hook == PATCH_HOOK_INVALID_ID) {
            const auto engine = patchlib_type_get_type("Terraria.Audio", "SoundEngine");
            const auto play = engine ? patchlib_type_get_method_by_param_count(engine, "PlaySound", 5) : nullptr;
            if (!play)
                return 0;
            custom_sound_hook = patchlib_install_prepost_hook(play, play_custom_sound, nullptr);
            if (custom_sound_hook == PATCH_HOOK_INVALID_ID)
                return 0;
        }
        const auto root = patchlib_object_root(handle);
        if (!root)
            return 0;
        custom_sound_styles.emplace(handle, custom_sound_binding{audio, root});
        return 1;
    }
    case 53: {
        struct play_request { float volume, pitch, x, y; };
        if (!handle || !data)
            return -1;
        auto *audio = static_cast<terraria_audio_t *>(handle);
        const auto &request = *static_cast<const play_request *>(data);
        if (value)
            return terraria_audio_manager_play_at
                ? terraria_audio_manager_play_at(audio, request.volume, request.pitch, request.x, request.y) : -1;
        return terraria_audio_manager_play
            ? terraria_audio_manager_play(audio, request.volume, request.pitch) : -1;
    }
    case 55: {
        if (!handle || !data)
            return 0;
        const auto &signature = *static_cast<const patch_method_signature_t *>(handle);
        auto **request = static_cast<void **>(data);
        if (signature.return_type != PATCH_INT32 ||
            tefstd_vector_size(&signature.arg_types) != 13 || !request[0] || !request[1])
            return 0;
        auto **arguments = static_cast<void **>(request[0]);
        constexpr patch_type_t types[] = {PATCH_FLOAT, PATCH_FLOAT, PATCH_FLOAT, PATCH_FLOAT,
                                          PATCH_INT32, PATCH_INT32, PATCH_FLOAT};
        for (int i = 0; i < 7; ++i) {
            const auto *type = static_cast<const patch_type_t *>(tefstd_vector_at(&signature.arg_types, i + 1));
            if (!type || *type != types[i] || !arguments[i + 1])
                return 0;
        }
        auto *values = static_cast<unsigned char *>(request[1]);
        for (int i = 0; i < 7; ++i)
            std::memcpy(arguments[i + 1], values + i * 4, 4);
        return 1;
    }
    case 50: {
        if (!handle || !data)
            return 0;
        const auto &signature = *static_cast<const patch_method_signature_t *>(handle);
        auto **request = static_cast<void **>(data);
        const size_t size = value == PATCH_OBJECT ? sizeof(void *) : scalar_size(value);
        if (!size || signature.return_type != value || !request[0] || !request[1])
            return 0;
        std::memcpy(request[1], request[0], size);
        return 1;
    }
    case 38: {
        struct hook_argument {
            void **arguments;
            void *output;
            intptr_t type;
        };
        if (!handle || !data || value < 0 || !tefstd_vector_at || !tefstd_vector_size)
            return 0;
        const auto &signature = *static_cast<const patch_method_signature_t *>(handle);
        const auto &request = *static_cast<const hook_argument *>(data);
        if (!request.arguments ||
            static_cast<size_t>(value) >= tefstd_vector_size(&signature.arg_types))
            return 0;
        const auto *actual =
            static_cast<const patch_type_t *>(tefstd_vector_at(&signature.arg_types, value));
        const void *argument = request.arguments[value];
        if (!actual || *actual != request.type || !argument)
            return 0;
        const size_t size = *actual == PATCH_OBJECT ? sizeof(void *) : scalar_size(*actual);
        if (!size)
            return 0;
        std::memcpy(request.output, argument, size);
        return 1;
    }
    case 37: {
        const auto *position = static_cast<const float *>(data);
        return handle && position && value > 0 && terraria_npc_manager_drop_item
                   ? terraria_npc_manager_drop_item(
                         static_cast<int>(reinterpret_cast<intptr_t>(handle)), position[0],
                         position[1], value)
                   : -1;
    }
    case 32: {
        if (!handle || !data || value <= 0 || !patchlib_type_get_mono_type ||
            !patchlib_type_make_generic_type || !tefstd_vector_init || !tefstd_vector_push_back ||
            !tefstd_vector_destroy)
            return 0;
        tefstd_vector_t arguments{};
        if (!tefstd_vector_init(&arguments, sizeof(patch_handle_t)))
            return 0;
        const auto *classes = static_cast<const patch_handle_t *>(data);
        bool valid = true;
        for (int i = 0; i < value && valid; ++i) {
            const auto type = patchlib_type_get_mono_type(classes[i]);
            valid = type && tefstd_vector_push_back(&arguments, &type);
        }
        const auto result = valid ? patchlib_type_make_generic_type(handle, &arguments) : nullptr;
        tefstd_vector_destroy(&arguments);
        return reinterpret_cast<intptr_t>(result);
    }
    }
    return 0;
}

extern "C" void ready(load_fn load, unload_fn unload, stop_fn stop, content_callback event) {
    // 托管入口从 CLR 线程发布回调，内核线程等待发布完成后再加载 Mod。
    std::lock_guard lock(mutex);
    managed_load = load;
    managed_unload = unload;
    managed_stop = stop;
    managed_event = event;
    changed.notify_one();
}

ml_result_t init(ml_entry_t *entry) {
    if (!entry || !entry->private_dir) {
        __android_log_print(ANDROID_LOG_ERROR, "CSharpLoader", "Invalid loader state");
        return ML_ERROR;
    }
    {
        // 内核在装载和启动阶段各调用一次，第二次沿用已就绪的宿主。
        std::lock_guard lock(mutex);
        if (worker.joinable())
            return managed_load && !exited ? ML_SUCCESS : ML_ERROR;
    }
    __android_log_print(ANDROID_LOG_INFO, "CSharpLoader", "Initializing native host");
    namespace fs = std::filesystem;
    __android_log_print(ANDROID_LOG_INFO, "CSharpLoader", "Loader private directory: %s",
                        entry->private_dir);
    // 外部存储可能禁止加载动态库，先复制到游戏的内部目录。
    const auto files = app_files_directory();
    if (files.empty()) {
        __android_log_print(ANDROID_LOG_ERROR, "CSharpLoader",
                            "Cannot find writable app files directory");
        return ML_ERROR;
    }
    const auto root = files / "tef-csharploader";
    __android_log_print(ANDROID_LOG_INFO, "CSharpLoader", "Runtime staging directory: %s",
                        root.c_str());
    if (!stage_runtime(fs::path(entry->private_dir), root)) {
        __android_log_print(ANDROID_LOG_ERROR, "CSharpLoader", "Runtime staging failed: %s",
                            root.c_str());
        return ML_ERROR;
    }
    const auto app = (root / "managed/TEF.CSharpLoader.dll").string();
    const auto runtime = (root / "dotnet").string();
    // 游戏进程没有常规 .NET CLI 环境，显式设置宿主目录和诊断开关。
    setenv("DOTNET_ROOT", runtime.c_str(), 1);
    setenv("DOTNET_EnableDiagnostics", "0", 1);
    setenv("DOTNET_EnableWriteXorExecute", "0", 1);
    const auto native = runtime + "/shared/Microsoft.NETCore.App/11.0.1/";
    if (!dlopen((native + "libSystem.Native.so").c_str(), RTLD_NOW | RTLD_GLOBAL)) {
        __android_log_print(ANDROID_LOG_ERROR, "CSharpLoader", "%s", dlerror());
        return ML_ERROR;
    }
    // Android 链接器可能无法按库名从运行时目录找到这些依赖。
    for (const char *dependency :
         {"libSystem.Globalization.Native.so", "libSystem.IO.Compression.Native.so",
          "libSystem.Security.Cryptography.Native.Android.so"}) {
        const auto path = native + dependency;
        if (access(path.c_str(), F_OK) == 0 && !dlopen(path.c_str(), RTLD_NOW | RTLD_GLOBAL))
            __android_log_print(ANDROID_LOG_WARN, "CSharpLoader", "Preload %s: %s", dependency,
                                dlerror());
    }
    void *library =
        dlopen((runtime + "/host/fxr/11.0.1/libhostfxr.so").c_str(), RTLD_NOW | RTLD_LOCAL);
    if (!library) {
        __android_log_print(ANDROID_LOG_ERROR, "CSharpLoader", "%s", dlerror());
        return ML_ERROR;
    }
    struct parameters {
        size_t size;
        const char *host_path;
        const char *dotnet_root;
    };
    auto initialize = reinterpret_cast<int (*)(int, const char **, const parameters *, void **)>(
        dlsym(library, "hostfxr_initialize_for_dotnet_command_line"));
    auto run = reinterpret_cast<int (*)(void *)>(dlsym(library, "hostfxr_run_app"));
    auto close = reinterpret_cast<int (*)(void *)>(dlsym(library, "hostfxr_close"));
    if (!initialize || !run || !close) {
        __android_log_print(ANDROID_LOG_ERROR, "CSharpLoader", "Missing hostfxr exports");
        dlclose(library);
        return ML_ERROR;
    }
    const std::string address = std::to_string(reinterpret_cast<uintptr_t>(&ready));
    const std::string content_api = std::to_string(reinterpret_cast<uintptr_t>(&register_content));
    const std::string patch_api = std::to_string(reinterpret_cast<uintptr_t>(&patch));
    const auto recipe_api = std::to_string(reinterpret_cast<uintptr_t>(&register_recipe));
    const char *args[] = {app.c_str(), address.c_str(), content_api.c_str(), patch_api.c_str(),
                          recipe_api.c_str()};
    const parameters params{sizeof(parameters), nullptr, runtime.c_str()};
    void *context = nullptr;
    const int result = initialize(5, args, &params, &context);
    if (result < 0 || !context) {
        __android_log_print(ANDROID_LOG_ERROR, "CSharpLoader", "hostfxr init 0x%x", result);
        dlclose(library);
        return ML_ERROR;
    }
    exited = false;
    // run_app 会阻塞到托管 Main 退出，因此放到独立线程。
    worker = std::thread([=] {
        const int code = run(context);
        close(context);
        __android_log_print(ANDROID_LOG_ERROR, "CSharpLoader", "hostfxr exit 0x%x", code);
        std::lock_guard lock(mutex);
        exited = true;
        changed.notify_one();
    });
    std::unique_lock lock(mutex);
    changed.wait(lock, [] { return managed_load || exited; });
    if (managed_load && !exited)
        return ML_SUCCESS;
    lock.unlock();
    worker.join();
    return ML_ERROR;
}

ml_result_t cleanup(ml_entry_t *) {
    if (custom_sound_hook != PATCH_HOOK_INVALID_ID && patchlib_uninstall_hook) {
        if (patchlib_uninstall_hook(custom_sound_hook)) {
            std::lock_guard lock(custom_sound_mutex);
            custom_sound_hook = PATCH_HOOK_INVALID_ID;
            for (const auto &[style, binding] : custom_sound_styles) {
                if (terraria_audio_manager_stop_all)
                    terraria_audio_manager_stop_all(binding.audio);
                if (patchlib_object_unroot)
                    patchlib_object_unroot(binding.root);
            }
            custom_sound_styles.clear();
        }
    }
    managed_hook = nullptr;
    if (language_registered) {
        terraria_language_manager_unregister_callback(content_language);
        language_registered = false;
    }
    if (recipes_registered) {
        terraria_recipe_manager_unregister_callback(content_recipes);
        recipes_registered = false;
    }
    {
        std::lock_guard lock(content_mutex);
        managed_event = nullptr;
    }
    remove_content(nullptr);
    if (managed_stop)
        managed_stop();
    if (worker.joinable())
        worker.join();
    managed_load = nullptr;
    managed_unload = nullptr;
    managed_stop = nullptr;
    return ML_SUCCESS;
}

ml_result_t load(mod_manifest_t *mod) {
    if (!mod || !mod->mod_id || !mod->private_dir)
        return ML_ERROR_INVALID_PARAM;
    if (!managed_load)
        return ML_ERROR;
    std::string manifest = "{}";
    if (mod->path) {
        // 入口清单位于 Manager 的工作目录，通过文件代理打开。
        const int fd = openat(AT_FDCWD, mod->path, O_RDONLY | O_CLOEXEC, 0);
        if (fd < 0) {
            __android_log_print(ANDROID_LOG_ERROR, "CSharpLoader", "Cannot open mod manifest %s: %s",
                                mod->mod_id, strerror(errno));
            return ML_ERROR;
        }
        manifest.clear();
        char buffer[4096];
        for (;;) {
            const auto count = read(fd, buffer, sizeof(buffer));
            if (count < 0 && errno == EINTR)
                continue;
            if (count == 0)
                break;
            if (count < 0 || manifest.size() + static_cast<size_t>(count) > 65536) {
                close(fd);
                __android_log_print(ANDROID_LOG_ERROR, "CSharpLoader", "Cannot read mod manifest %s",
                                    mod->mod_id);
                return ML_ERROR;
            }
            manifest.append(buffer, static_cast<size_t>(count));
        }
        close(fd);
    }
    const auto path =
        (std::filesystem::path(mod->private_dir) / "lib" / (std::string(mod->mod_id) + ".dll"))
            .string();
    const int version_code = managed_load(mod->mod_id, path.c_str(), mod->private_dir, manifest.c_str());
    if (version_code >= 0) {
        std::lock_guard lock(multiplayer_mutex);
        auto it = multiplayer_infos.try_emplace(mod->mod_id).first;
        it->second = {it->first.c_str(), 1, version_code, nullptr};
        return ML_SUCCESS;
    }
    remove_content(mod->mod_id);
    return ML_ERROR;
}

const multiplayer_mod_info_t *get_multiplayer_info(mod_manifest_t *mod) {
    if (!mod || !mod->mod_id)
        return nullptr;
    std::lock_guard lock(multiplayer_mutex);
    const auto it = multiplayer_infos.find(mod->mod_id);
    return it == multiplayer_infos.end() ? nullptr : &it->second;
}

ml_result_t unload(mod_manifest_t *mod) {
    if (!mod || !mod->mod_id)
        return ML_ERROR_INVALID_PARAM;
    const bool unloaded = managed_unload && managed_unload(mod->mod_id) == 0;
    remove_content(mod->mod_id);
    return unloaded ? ML_SUCCESS : ML_ERROR;
}

const ml_info_t *info() {
    static const ml_info_t value{loader_id, 3, "0.2.1", 1, 0, nullptr};
    return &value;
}
} // namespace

API_EXPORT const ml_ops_t *API_CALL ml_create() {
    static const ml_ops_t ops{load, unload, nullptr, nullptr, get_multiplayer_info, init, cleanup, info};
    return &ops;
}
