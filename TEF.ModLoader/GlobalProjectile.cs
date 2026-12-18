// SPDX-License-Identifier: MIT

namespace Terraria.ModLoader;

/// <summary>监听原版和模组弹幕。回调中的句柄仅在调用期间有效。</summary>
public abstract class GlobalProjectile
{
    public Mod Mod { get; internal set; } = null!;

    public virtual bool PreAI(ProjectileView projectile) => true;
    public virtual void PostAI(ProjectileView projectile) { }
    public virtual void OnHitNPC(ProjectileView projectile, NpcView target, int damage, int direction, bool critical, int damageDone) { }
    public virtual void OnHitPlayer(ProjectileView projectile, PlayerView target, int damage, int direction,
        bool pvp, bool critical, double damageDone) { }
    public virtual bool PreDraw(ProjectileView projectile) => true;
    public virtual void PostDraw(ProjectileView projectile) { }
}
