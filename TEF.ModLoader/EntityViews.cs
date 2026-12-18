// SPDX-License-Identifier: MIT

using System.Collections.Concurrent;
using System.Numerics;

namespace Terraria.ModLoader;

// 缓存字段描述，游戏实例仍由调用方在回调内提供。
internal static class InstanceFields<T> where T : struct
{
    private static readonly ConcurrentDictionary<string, nint> Fields = new(StringComparer.Ordinal);
    private static readonly string GameType = typeof(T).Name switch
    {
        nameof(ItemView) => "Item",
        nameof(PlayerView) => "Player",
        nameof(NpcView) => "NPC",
        nameof(ProjectileView) => "Projectile",
        _ => throw new NotSupportedException(typeof(T).Name)
    };

    public static nint Find(string name) => Fields.GetOrAdd(name, static fieldName =>
    {
        for (nint type = Patch.FindType("Terraria", GameType); type != 0; type = Patch.FindBaseType(type))
        {
            nint field = Patch.FindField(type, fieldName);
            if (field != 0)
                return field;
        }
        throw new MissingFieldException($"Terraria.{GameType}", fieldName);
    });
}

/// <summary>读取或修改当前物品的字段。请在游戏回调内使用。</summary>
public readonly struct ItemView
{
    public ItemView(nint handle)
    {
        if (handle == 0)
            throw new ArgumentException("游戏实例句柄为空", nameof(handle));
        Handle = handle;
    }

    public nint Handle { get; }

    public int Type => Patch.GetField<int>(InstanceFields<ItemView>.Find("type"), Handle);

    public int Stack
    {
        get => Patch.GetField<int>(InstanceFields<ItemView>.Find("stack"), Handle);
        set => Patch.SetField(InstanceFields<ItemView>.Find("stack"), Handle, value);
    }

    public int Damage
    {
        get => Patch.GetField<int>(InstanceFields<ItemView>.Find("damage"), Handle);
        set => Patch.SetField(InstanceFields<ItemView>.Find("damage"), Handle, value);
    }

    public int Mana
    {
        get => Patch.GetField<int>(InstanceFields<ItemView>.Find("mana"), Handle);
        set => Patch.SetField(InstanceFields<ItemView>.Find("mana"), Handle, value);
    }

    public float Knockback
    {
        get => Patch.GetField<float>(InstanceFields<ItemView>.Find("knockBack"), Handle);
        set => Patch.SetField(InstanceFields<ItemView>.Find("knockBack"), Handle, value);
    }

    public int Shoot
    {
        get => Patch.GetField<int>(InstanceFields<ItemView>.Find("shoot"), Handle);
        set => Patch.SetField(InstanceFields<ItemView>.Find("shoot"), Handle, value);
    }

    public int UseTime
    {
        get => Patch.GetField<int>(InstanceFields<ItemView>.Find("useTime"), Handle);
        set => Patch.SetField(InstanceFields<ItemView>.Find("useTime"), Handle, value);
    }

    public int UseAnimation
    {
        get => Patch.GetField<int>(InstanceFields<ItemView>.Find("useAnimation"), Handle);
        set => Patch.SetField(InstanceFields<ItemView>.Find("useAnimation"), Handle, value);
    }
}

/// <summary>读取或修改当前玩家的字段。请在游戏回调内使用。</summary>
public readonly struct PlayerView
{
    public int Index => Patch.GetField<int>(InstanceFields<PlayerView>.Find("whoAmI"), Handle);
    public PlayerView(nint handle)
    {
        if (handle == 0)
            throw new ArgumentException("游戏实例句柄为空", nameof(handle));
        Handle = handle;
    }

    public nint Handle { get; }

    public bool Active => Patch.GetField<bool>(InstanceFields<PlayerView>.Find("active"), Handle);

    public bool Dead => Patch.GetField<bool>(InstanceFields<PlayerView>.Find("dead"), Handle);

    public int Life
    {
        get => Patch.GetField<int>(InstanceFields<PlayerView>.Find("statLife"), Handle);
        set => Patch.SetField(InstanceFields<PlayerView>.Find("statLife"), Handle, value);
    }

    public int Mana
    {
        get => Patch.GetField<int>(InstanceFields<PlayerView>.Find("statMana"), Handle);
        set => Patch.SetField(InstanceFields<PlayerView>.Find("statMana"), Handle, value);
    }

    public bool Channel
    {
        get => Patch.GetField<bool>(InstanceFields<PlayerView>.Find("channel"), Handle);
        set => Patch.SetField(InstanceFields<PlayerView>.Find("channel"), Handle, value);
    }

    public Vector2 Position
    {
        get => Patch.GetVector2(InstanceFields<PlayerView>.Find("position"), Handle);
        set => Patch.SetVector2(InstanceFields<PlayerView>.Find("position"), Handle, value);
    }

    public Vector2 Velocity
    {
        get => Patch.GetVector2(InstanceFields<PlayerView>.Find("velocity"), Handle);
        set => Patch.SetVector2(InstanceFields<PlayerView>.Find("velocity"), Handle, value);
    }

    public int Direction
    {
        get => Patch.GetField<int>(InstanceFields<PlayerView>.Find("direction"), Handle);
        set => Patch.SetField(InstanceFields<PlayerView>.Find("direction"), Handle, value);
    }
}

/// <summary>读取或修改当前NPC的字段。请在游戏回调内使用。</summary>
public readonly struct NpcView
{
    public NpcView(nint handle)
    {
        if (handle == 0)
            throw new ArgumentException("游戏实例句柄为空", nameof(handle));
        Handle = handle;
    }

    public nint Handle { get; }

    public int Type => Patch.GetField<int>(InstanceFields<NpcView>.Find("type"), Handle);

    public bool Active => Patch.GetField<bool>(InstanceFields<NpcView>.Find("active"), Handle);

    public int Life
    {
        get => Patch.GetField<int>(InstanceFields<NpcView>.Find("life"), Handle);
        set => Patch.SetField(InstanceFields<NpcView>.Find("life"), Handle, value);
    }

    public int Damage
    {
        get => Patch.GetField<int>(InstanceFields<NpcView>.Find("damage"), Handle);
        set => Patch.SetField(InstanceFields<NpcView>.Find("damage"), Handle, value);
    }

    public bool Friendly
    {
        get => Patch.GetField<bool>(InstanceFields<NpcView>.Find("friendly"), Handle);
        set => Patch.SetField(InstanceFields<NpcView>.Find("friendly"), Handle, value);
    }

    public Vector2 Position
    {
        get => Patch.GetVector2(InstanceFields<NpcView>.Find("position"), Handle);
        set => Patch.SetVector2(InstanceFields<NpcView>.Find("position"), Handle, value);
    }

    public Vector2 Velocity
    {
        get => Patch.GetVector2(InstanceFields<NpcView>.Find("velocity"), Handle);
        set => Patch.SetVector2(InstanceFields<NpcView>.Find("velocity"), Handle, value);
    }
}

/// <summary>读取或修改当前弹幕的字段。请在游戏回调内使用。</summary>
public readonly struct ProjectileView
{
    public ProjectileView(nint handle)
    {
        if (handle == 0)
            throw new ArgumentException("游戏实例句柄为空", nameof(handle));
        Handle = handle;
    }

    public nint Handle { get; }

    public int Type => Patch.GetField<int>(InstanceFields<ProjectileView>.Find("type"), Handle);

    public bool Active => Patch.GetField<bool>(InstanceFields<ProjectileView>.Find("active"), Handle);

    public int Owner => Patch.GetField<int>(InstanceFields<ProjectileView>.Find("owner"), Handle);

    public int Damage
    {
        get => Patch.GetField<int>(InstanceFields<ProjectileView>.Find("damage"), Handle);
        set => Patch.SetField(InstanceFields<ProjectileView>.Find("damage"), Handle, value);
    }

    public float Knockback
    {
        get => Patch.GetField<float>(InstanceFields<ProjectileView>.Find("knockBack"), Handle);
        set => Patch.SetField(InstanceFields<ProjectileView>.Find("knockBack"), Handle, value);
    }

    public int TimeLeft
    {
        get => Patch.GetField<int>(InstanceFields<ProjectileView>.Find("timeLeft"), Handle);
        set => Patch.SetField(InstanceFields<ProjectileView>.Find("timeLeft"), Handle, value);
    }

    public float Rotation
    {
        get => Patch.GetField<float>(InstanceFields<ProjectileView>.Find("rotation"), Handle);
        set => Patch.SetField(InstanceFields<ProjectileView>.Find("rotation"), Handle, value);
    }

    public bool Friendly
    {
        get => Patch.GetField<bool>(InstanceFields<ProjectileView>.Find("friendly"), Handle);
        set => Patch.SetField(InstanceFields<ProjectileView>.Find("friendly"), Handle, value);
    }

    public bool Hostile
    {
        get => Patch.GetField<bool>(InstanceFields<ProjectileView>.Find("hostile"), Handle);
        set => Patch.SetField(InstanceFields<ProjectileView>.Find("hostile"), Handle, value);
    }

    public bool TileCollide
    {
        get => Patch.GetField<bool>(InstanceFields<ProjectileView>.Find("tileCollide"), Handle);
        set => Patch.SetField(InstanceFields<ProjectileView>.Find("tileCollide"), Handle, value);
    }

    public int Frame
    {
        get => Patch.GetField<int>(InstanceFields<ProjectileView>.Find("frame"), Handle);
        set => Patch.SetField(InstanceFields<ProjectileView>.Find("frame"), Handle, value);
    }

    public Vector2 Position
    {
        get => Patch.GetVector2(InstanceFields<ProjectileView>.Find("position"), Handle);
        set => Patch.SetVector2(InstanceFields<ProjectileView>.Find("position"), Handle, value);
    }

    public Vector2 Velocity
    {
        get => Patch.GetVector2(InstanceFields<ProjectileView>.Find("velocity"), Handle);
        set => Patch.SetVector2(InstanceFields<ProjectileView>.Find("velocity"), Handle, value);
    }

    public bool NetUpdate
    {
        get => Patch.GetField<bool>(InstanceFields<ProjectileView>.Find("netUpdate"), Handle);
        set => Patch.SetField(InstanceFields<ProjectileView>.Find("netUpdate"), Handle, value);
    }
}
