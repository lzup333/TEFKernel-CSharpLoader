// SPDX-License-Identifier: MIT

namespace Terraria.ModLoader;

/// <summary>监听原版和模组物品。每个类在所属模组内共用一个实例。</summary>
public abstract class GlobalItem
{
    public Mod Mod { get; internal set; } = null!;

    public virtual bool CanUseItem(ItemView item, PlayerView player) => true;
    public virtual void UseItem(ItemView item, PlayerView player) { }
    public virtual void HoldItem(ItemView item, PlayerView player) { }
    public virtual void ModifyShootStats(ItemView item, PlayerView player, ref System.Numerics.Vector2 position,
        ref System.Numerics.Vector2 velocity, ref int type, ref int damage, ref float knockback) { }
    public virtual bool Shoot(ItemView item, PlayerView player, ShotSource source,
        System.Numerics.Vector2 position, System.Numerics.Vector2 velocity, int type, int damage,
        float knockback) => true;
}
