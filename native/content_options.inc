// SPDX-License-Identifier: AGPL-3.0-or-later

void configure_tile(content_entry &entry, terraria_tile_handle_t &h, const tile_options &options,
                    int callbacks) {
    h.frame_important = (options.flags & 1) != 0;
    h.cut = (options.flags & 2) != 0;
    h.no_fail = (options.flags & 4) != 0;
    h.no_attach = (options.flags & 8) != 0;
    h.table = (options.flags & 16) != 0;
    h.lava_death = (options.flags & 32) != 0;
    h.water_death = (options.flags & 64) != 0;
    h.spelunker = (options.flags & 128) != 0;
    h.bouncy = (options.flags & 256) != 0;
    h.blend_all = (options.flags & 512) != 0;
    h.lava_immune_object = (options.flags & 1024) != 0;
    h.style_horizontal = (options.flags & 2048) != 0;
    h.anchor_wall = (options.flags & 4096) != 0;
    h.container = (options.flags & 8192) != 0;
    h.has_dust_type = (options.flags & 16384) != 0;
    h.has_hit_sound = (options.flags & 32768) != 0;
    h.shine = options.shine;
    h.dust_type = options.dust;
    h.hit_sound_type = options.sound_type;
    h.hit_sound_style = options.sound_style;
    h.mine_resist = options.mine_resist;
    h.tile_width = options.width;
    h.tile_height = options.height;
    h.origin_x = options.origin_x;
    h.origin_y = options.origin_y;
    h.coordinate_width = options.coordinate_width;
    h.coordinate_padding = options.coordinate_padding;
    h.style_wrap_limit = options.wrap_limit;
    h.style_multiplier = options.multiplier;
    h.style_line_skip = options.line_skip;
    h.draw_y_offset = options.draw_y_offset;
    h.container_slots = options.container_slots;
    h.object_style = static_cast<terraria_tile_object_style_t>(options.style);
    h.drop_item_name = entry.drop_item_name.empty() ? nullptr : entry.drop_item_name.c_str();
    h.merge_with_ids = entry.merge_with.data();
    h.merge_with_count = options.merge_count;
    h.adj_tile_ids = entry.adj_tiles.data();
    h.adj_tile_count = options.adj_count;
    h.coordinate_heights = entry.coordinate_heights.data();
    h.coordinate_height_count = options.height_count;

    if (callbacks & 64)
        h.tile_ops.get_light = [](auto *current, int x, int y, float *r, float *g, float *b) {
            float light[] = {*r, *g, *b};
            if (!dispatch_content(current, nullptr, nullptr,
                                  {.kind = content_event_kind::tile_light,
                                   .first = x,
                                   .second = y,
                                   .output = light}))
                return false;
            *r = light[0];
            *g = light[1];
            *b = light[2];
            return true;
        };
    if (callbacks & 128)
        h.tile_ops.get_drop = [](auto *current, int x, int y, int *id, int *stack) {
            int drop[] = {0, 0};
            if (!dispatch_content(current, nullptr, nullptr,
                                  {.kind = content_event_kind::tile_drop,
                                   .first = x,
                                   .second = y,
                                   .output = drop}))
                return false;
            *id = drop[0];
            *stack = drop[1];
            return true;
        };
}

void configure_prefix(terraria_prefix_handle_t &prefix) {
    prefix.prefix_ops.can_roll = [](auto *current, auto item) {
        return dispatch_content(current, item, nullptr, {content_event_kind::prefix_can_roll}) != 0;
    };
    prefix.prefix_ops.roll_chance = [](auto *current, auto item) {
        float weight = 0;
        if (dispatch_content(current, item, nullptr,
                             {.kind = content_event_kind::prefix_roll_chance, .output = &weight}))
            return weight;
        return 0.0f;
    };
    prefix.prefix_ops.apply_stats =
        [](auto *current, auto item, float *damage, float *knockback, float *use_time, float *scale,
           float *shoot_speed, float *mana, int *crit, int *tag_damage, int *armor_penetration) {
            struct {
                float damage, knockback, use_time, scale, shoot_speed, mana;
                int crit, tag_damage, armor_penetration;
            } stats{*damage, *knockback,  *use_time,         *scale, *shoot_speed, *mana,
                    *crit,   *tag_damage, *armor_penetration};
            if (dispatch_content(current, item, nullptr,
                                 {.kind = content_event_kind::prefix_stats, .output = &stats})) {
                *damage = stats.damage;
                *knockback = stats.knockback;
                *use_time = stats.use_time;
                *scale = stats.scale;
                *shoot_speed = stats.shoot_speed;
                *mana = stats.mana;
                *crit = stats.crit;
                *tag_damage = stats.tag_damage;
                *armor_penetration = stats.armor_penetration;
            }
            return true;
        };
    prefix.prefix_ops.modify_value = [](auto *current, auto item, float *value) {
        float adjusted = *value;
        if (dispatch_content(current, item, nullptr,
                             {.kind = content_event_kind::prefix_value, .output = &adjusted}))
            *value = adjusted;
    };
}
