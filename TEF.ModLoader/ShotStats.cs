// SPDX-License-Identifier: MIT

using System.Numerics;
using System.Runtime.InteropServices;

namespace Terraria.ModLoader;

[StructLayout(LayoutKind.Sequential)]
internal struct ShotStats(Vector2 position, Vector2 velocity, int type, int damage, float knockback)
{
    public Vector2 Position = position;
    public Vector2 Velocity = velocity;
    public int Type = type;
    public int Damage = damage;
    public float Knockback = knockback;
}

/// <summary>当前发射使用的游戏来源，仅在 Shoot 回调内有效。</summary>
public readonly struct ShotSource
{
    internal ShotSource(nint handle) => Handle = handle;
    internal nint Handle { get; }

    public int Spawn(PlayerView player, Vector2 position, Vector2 velocity, int type, int damage,
        float knockback)
    {
        nint method = Patch.FindMethod(Patch.FindType("Terraria", "Projectile"), "NewProjectile", 13);
        return Patch.Invoke<int>(method, 0, Patch.Scalar.FromObject(Handle),
            Patch.Scalar.From(position.X), Patch.Scalar.From(position.Y),
            Patch.Scalar.From(velocity.X), Patch.Scalar.From(velocity.Y), Patch.Scalar.From(type),
            Patch.Scalar.From(damage), Patch.Scalar.From(knockback), Patch.Scalar.From(player.Index),
            Patch.Scalar.From(0f), Patch.Scalar.From(0f), Patch.Scalar.From(0f), Patch.Scalar.FromObject(0));
    }
}
