<!-- SPDX-License-Identifier: MIT -->

# 编写代码

每个程序集需要一个公开的 `Mod` 子类。加载器会自动发现同一程序集里的内容类。

```csharp
using Terraria.ModLoader;

public sealed class ExampleMod : Mod { }
```

- [Item · 物品](Item.md)
- [Buff · 状态效果](Buff.md)
- [Proj · 弹幕](Proj.md)
- [NPC · 生物](NPC.md)
- [PatchLib · 游戏接口](PatchLib.md)
- [Tile · 图格](Tile.md)
- [Prefix · 词缀](Prefix.md)
- [ModSystem · 世界事件](Systems.md)
- [GlobalItem / GlobalProjectile · 全局事件](Globals.md)
- [实体视图 · 读写游戏实例](EntityViews.md)
- [音效 · 原版与自带 WAV](Audio.md)

用 `SetStaticDefaults()` 配置图格、Buff、帧数等注册属性，用 `SetDefaults()` 写 `Item`、`Projectile` 或 `NPC` 的默认字段。贴图默认读取 `Resources/<类名>.png`，可覆写 `Texture`。不同游戏语言共用显示文本。

用 `ModContent.GetInstance<T>()` 取得内容。ID 在游戏初始化时分配，此前 `Type` 返回 `-1`。在默认字段里引用自定义 ID 时，用延迟取值的写法，例如 `Item.SetField(nameof(Item.shoot), ModContent.ProjectileType<Spark>)`。

下一步：[打包与安装](Packaging.md)。
