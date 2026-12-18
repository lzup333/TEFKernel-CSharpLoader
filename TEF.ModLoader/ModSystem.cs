// SPDX-License-Identifier: MIT

namespace Terraria.ModLoader;

/// <summary>接收世界加载、退出和更新回调。一个模组可以包含多个系统。</summary>
public abstract class ModSystem
{
    public Mod Mod { get; internal set; } = null!;

    public virtual void OnWorldLoad() { }
    public virtual void PreSaveAndQuit() { }
    public virtual void OnWorldUnload() { }
    public virtual void PreUpdateWorld() { }
    public virtual void PostUpdateWorld() { }
}
