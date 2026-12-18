// SPDX-License-Identifier: MIT

using System.Runtime.CompilerServices;

namespace Terraria.ModLoader;

/// <summary>仅写入 Mod 指定的默认值，其余沿用游戏初始化结果。</summary>
public abstract class EntityDefaults
{
    private readonly Dictionary<string, (object? Value, Action<nint, nint> Write)> fields = [];

    public int damage;
    public int width = 16;
    public int height = 16;

    /// <summary>设置其他标量字段。类型应与 Android 游戏字段一致。</summary>
    public void SetField<T>(string name, T value) where T : unmanaged
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Patch.Scalar.TypeOf<T>();
        fields[name] = (value, (field, entity) => Patch.SetField(field, entity, value));
    }

    /// <summary>在创建游戏实例时取值，可引用已经分配 ID 的 Mod 内容。</summary>
    public void SetField<T>(string name, Func<T> value) where T : unmanaged
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(value);
        Patch.Scalar.TypeOf<T>();
        fields[name] = (null, (field, entity) => Patch.SetField(field, entity, value()));
    }

    protected T Get<T>(T fallback = default, [CallerMemberName] string name = "")
        where T : unmanaged =>
        fields.TryGetValue(name, out var entry) && entry.Value is T typed ? typed : fallback;

    protected void Set<T>(T value, [CallerMemberName] string name = "")
        where T : unmanaged => SetField(name, value);

    internal Action<nint> Bind(string className)
    {
        fields.TryAdd(nameof(damage), (damage, (field, entity) => Patch.SetField(field, entity, damage)));
        fields.TryAdd(nameof(width), (width, (field, entity) => Patch.SetField(field, entity, width)));
        fields.TryAdd(nameof(height), (height, (field, entity) => Patch.SetField(field, entity, height)));
        nint type = Patch.FindType("Terraria", className);
        if (type == 0)
            throw new InvalidOperationException($"游戏类型不存在：Terraria.{className}");
        var bindings = new List<(nint Field, Action<nint, nint> Write)>();
        foreach (var entry in fields)
        {
            nint field = FindGameField(type, entry.Key);
            if (field == 0)
            {
                // Terraria 1.4.6 移除了 Item 的尺寸字段，保留旧 Mod 的赋值兼容性。
                if (this is ItemDefaults && entry.Key is nameof(width) or nameof(height))
                    continue;
                throw new InvalidOperationException($"游戏字段不存在：{className}.{entry.Key}");
            }
            bindings.Add((field, entry.Value.Write));
        }

        Action<nint>? useSound = this is ItemDefaults { UseSound: { } use }
            ? SoundEngine.Bind(type, "UseSound", use) : null;
        Action<nint>? hitSound = this is NPCDefaults { HitSound: { } hit }
            ? SoundEngine.Bind(type, "HitSound", hit) : null;
        Action<nint>? deathSound = this is NPCDefaults { DeathSound: { } death }
            ? SoundEngine.Bind(type, "DeathSound", death) : null;
        return entity =>
        {
            foreach (var binding in bindings)
                binding.Write(binding.Field, entity);
            useSound?.Invoke(entity);
            hitSound?.Invoke(entity);
            deathSound?.Invoke(entity);
        };
    }

    private static nint FindGameField(nint type, string name)
    {
        for (nint current = type; current != 0; current = Patch.FindBaseType(current))
        {
            nint field = Patch.FindField(current, name);
            if (field != 0)
                return field;
        }
        return 0;
    }
}
