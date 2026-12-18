<!-- SPDX-License-Identifier: MIT -->

# 世界事件

在 Mod 程序集里写一个公开的 `ModSystem` 子类，加载器会自动发现它。一个 Mod 可以有多个系统。

```csharp
using Terraria.ModLoader;

public sealed class WorldClock : ModSystem
{
    public int WorldTicks { get; private set; }

    public override void OnWorldLoad() => WorldTicks = 0;
    public override void PostUpdateWorld() => WorldTicks++;
    public override void OnWorldUnload() => WorldTicks = 0;
}
```

| 回调 | 调用时机 |
| --- | --- |
| `OnWorldLoad` | 本地世界文件成功加载，或联机客机进入游戏画面后 |
| `PreUpdateWorld` / `PostUpdateWorld` | 世界更新前 / 后 |
| `PreSaveAndQuit` | 游戏开始执行保存并退出前 |
| `OnWorldUnload` | 本地保存并退出完成，或联机客机退回菜单或离开联机模式后 |

这组接口参考 [tModLoader 的 ModSystem](https://docs.tmodloader.net/docs/stable/class_mod_system.html)。`PreUpdateWorld` 和 `PostUpdateWorld` 仅在单机或服务端触发。本地加载和退出回调可能在后台线程。自定义世界存档暂无接口。

## 玩家事件

继承 `ModPlayer` 后，加载器在活跃玩家首次更新时为该玩家创建实例。可以用实例字段记录这个玩家的状态。

```csharp
using Terraria.ModLoader;

public sealed class PlayTime : ModPlayer
{
    public int Ticks { get; private set; }

    public override void OnEnterWorld() => Ticks = 0;
    public override void PostUpdate() => Ticks++;
}
```

| 回调 | 调用时机 |
| --- | --- |
| `OnEnterWorld` | 本机玩家进入世界后的首次玩家更新 |
| `ResetEffects` | 原版重置玩家效果后 |
| `PreUpdate` / `PostUpdate` | 原版玩家更新前 / 后 |
| `UpdateDead` | 原版死亡状态更新后 |

`Player` 是当前游戏玩家的句柄，在回调内可交给 PatchLib 使用。玩家状态是各端独立的数据，实例字段不会自动存档或同步。更新回调频繁执行，避免在里面读文件或做其他耗时操作。
