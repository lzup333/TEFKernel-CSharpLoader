<!-- SPDX-License-Identifier: MIT -->

# Tile · 图格

继承 `ModTile`。用 `Solid`、`SolidTop`、`MergeDirt` 和 `BlockLight` 定义图格行为，用 `MinPick` 设置最低镐力。

```csharp
using Terraria.ModLoader;

public sealed class BlueStone : ModTile
{
    public override string DisplayName => "蓝石";

    public override void SetStaticDefaults()
    {
        Solid = true;
        BlockLight = true;
        MinPick = 45;
        MapColor = (70, 110, 180);
        LightColor = (0.1f, 0.2f, 0.5f);
    }
}
```

设置 `MapColor` 后，`DisplayName` 用于地图图例。颜色以 RGB 三个字节表示。

`LightColor` 的三个分量使用 `0` 到 `1`。用正数 `DropItem` 指定破坏后的掉落物品 ID，用 `DropStack` 指定数量。`DropItem` 默认 `0`，由内核尝试关联对应的放置物品。

覆写 `RightClick(int x, int y, int playerIndex)` 可响应右键交互。`x`、`y` 是图格坐标，已处理时返回 `true`。

- `MineResist`、`DustType`、`HitSound` 控制挖掘阻力、粒子和声音。
- `MergeWith` 和 `AdjTiles` 分别填图格合并目标与可替代的合成站 ID。
- 家具可选 `ObjectStyle` 预设。自定义尺寸时设置 `Width`、`Height`、`Origin`，每行像素高可填入 `CoordinateHeights`。用 `Container` 和 `ContainerSlots` 配置容器，放置后可用 `GetContainerSlot`、`SetContainerSlot`、`ClearContainer` 操作槽位。
- 箱子请使用 2×2。原版保存时只检查左上角起的 2×2 区域，缺少 Mod 时内核也会换成 2×2 的原版占位箱。
- 覆写 `ModifyLight` 按坐标修改亮度。覆写 `GetItemDrop` 自定义掉落，返回 `null` 沿用默认掉落，返回 `(0, 0)` 取消掉落。

[返回代码目录](Coding.md)
