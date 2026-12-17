<!-- SPDX-License-Identifier: MIT -->

# Item · 物品

继承 `ModItem`，在 `SetDefaults()` 里配置 `Item`。常用字段包括 `damage`、`useStyle`、`useTime`、`useAnimation`、`knockBack`、`maxStack`、`value`、`shoot` 和 `buffType`。`DisplayName` 和 `Tooltip` 用于显示名称和说明。

```csharp
using Terraria.ModLoader;

public sealed class WoodCharm : ModItem
{
    public override string DisplayName => "木制护符";
    public override string Tooltip => "由木材制成";

    public override void SetDefaults()
    {
        Item.accessory = true;
        Item.value = 100;
        ResearchUnlockCount = 1;
    }

    public override void AddRecipes()
    {
        CreateRecipe().AddIngredient(9, 2).AddTile(18).Register();
    }
}
```

配方使用原版物品和图格 ID。每条支持最多 15 种材料和一个合成站。需要响应实际使用时，覆写 `UseItem(nint player, nint item)`。

覆写 `CanUseItem(nint player, nint item, bool ignoreCursed)` 会接管游戏的内部使用检查。返回 `true` 允许，返回 `false` 阻止。沿用原版检查时，保留默认实现。

可放置物品可以调用 `Item.DefaultToPlaceableTile<BlueStone>()`。要允许重铸，在物品上设置 `PrefixCategory`。用 `AnimationFrames` 和 `AnimationTicks` 指定纵向贴图帧数和每帧时长。其他标量字段可用 `Item.SetField("字段名", 值)` 设置，值的类型须与 Android 游戏字段一致。

Terraria 1.4.6 的物品尺寸使用游戏默认值，旧 Mod 对 `Item.width` 和 `Item.height` 的赋值会被跳过。

[返回代码目录](Coding.md)
