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

配方使用原版物品和图格 ID。每条支持最多 15 种材料和一个合成站。需要响应实际使用时，覆写 `UseItem(PlayerView player, ItemView item)`。

覆写 `CanUseItem(PlayerView player, ItemView item, bool ignoreCursed)` 会接管游戏的内部使用检查。返回 `true` 允许，返回 `false` 阻止。沿用原版检查时，保留默认实现。

可放置物品可以调用 `Item.DefaultToPlaceableTile<BlueStone>()`。要允许重铸，在物品上设置 `PrefixCategory`。用 `AnimationFrames` 和 `AnimationTicks` 指定纵向贴图帧数和每帧时长。其他标量字段可用 `Item.SetField("字段名", 值)` 设置，值的类型须与 Android 游戏字段一致。

Terraria 1.4.6 的物品尺寸使用游戏默认值，旧 Mod 对 `Item.width` 和 `Item.height` 的赋值会被跳过。

## 持握与发射

- `HoldItem(PlayerView player)` 在游戏处理手持物品后调用，适合维持持握效果。
- `ModifyShootStats` 在武器创建弹幕前调用，可通过 `ref` 修改位置、速度、类型、伤害和击退。
- `Shoot` 收到修改后的值。返回 `false` 会取消这次开火经标准入口生成的所有默认弹幕。用 `source.Spawn(...)` 自行发射的弹幕不受这次取消影响。弹药和使用间隔仍由原版处理。

```csharp
public override bool Shoot(PlayerView player, ShotSource source,
    System.Numerics.Vector2 position, System.Numerics.Vector2 velocity,
    int type, int damage, float knockback)
{
    source.Spawn(player, position, velocity * 1.2f, type, damage, knockback);
    return false;
}
```

`GlobalItem` 提供同名回调，第一个参数是 `ItemView`。`ModifyShootStats` 和 `Shoot` 在一次开火首次到达标准弹幕生成入口时各调用一次。后续弹幕沿用修改量并保留原版散布。武器的特殊发射分支在回调前已经选定，绕过标准入口的发射不触发这两个回调。

[返回代码目录](Coding.md)
