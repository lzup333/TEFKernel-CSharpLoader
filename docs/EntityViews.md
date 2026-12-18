<!-- SPDX-License-Identifier: MIT -->

# 读写游戏实例

回调拿到游戏句柄后，可以用 SDK 的类型化属性直接读写常用字段。属性访问的是当前游戏实例，字段查找由 SDK 缓存。

```csharp
using Terraria.ModLoader;

public sealed class SlowLeaf : GlobalProjectile
{
    public override void PostAI(ProjectileView projectile)
    {
        if (projectile.Type == 586)
            projectile.Velocity *= 0.98f;
    }
}
```

| 类型 | 常用属性 |
| --- | --- |
| `ItemView` | `Type`、`Stack`、`Damage`、`Mana`、`Shoot` |
| `PlayerView` | `Life`、`Mana`、`Dead`、`Channel`、`Position`、`Velocity` |
| `NpcView` | `Type`、`Life`、`Damage`、`Friendly`、`Position`、`Velocity` |
| `ProjectileView` | `Type`、`Owner`、`Damage`、`TimeLeft`、`Position`、`Velocity`、`NetUpdate` |

`ModPlayer` 内可以直接用 `PlayerEntity`。请在游戏回调内使用视图，句柄必须与视图类型匹配。视图不会延长游戏对象的生命周期。

`SetDefaults()` 仍使用原有的默认属性 API。实体视图只修改当前实例，也不会自动同步修改。未封装的字段可用 [PatchLib](PatchLib.md)。
