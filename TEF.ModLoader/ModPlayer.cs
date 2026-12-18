// SPDX-License-Identifier: MIT

namespace Terraria.ModLoader;

/// <summary>每个活跃玩家的模组状态。Player 是游戏玩家的临时句柄。</summary>
public abstract class ModPlayer
{
    public Mod Mod { get; internal set; } = null!;
    public nint Player { get; internal set; }
    public PlayerView PlayerEntity => new(Player);

    public virtual void OnEnterWorld() { }
    public virtual void ResetEffects() { }
    public virtual void PreUpdate() { }
    public virtual void PostUpdate() { }
    public virtual void UpdateDead() { }
}
