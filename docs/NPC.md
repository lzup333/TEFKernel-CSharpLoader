<!-- SPDX-License-Identifier: MIT -->

# NPC · 生物

继承 `ModNPC`。常用字段有 `lifeMax`、`damage`、`defense`、`knockBackResist`、`aiStyle`、`friendly`、`boss` 和 `noGravity`。`Frames` 指定纵向贴图帧数。

```csharp
using Terraria.ModLoader;

public sealed class StoneCritter : ModNPC
{
    public override string DisplayName => "石灵";

    public override void SetDefaults()
    {
        NPC.width = 24;
        NPC.height = 20;
        NPC.damage = 8;
        NPC.lifeMax = 30;
        NPC.defense = 4;
        NPC.aiStyle = 1;
    }
}
```

覆写 `AI(NpcView npc)` 可在原版 AI 之后追加逻辑。要接管 AI，在 `SetDefaults()` 中将 `AIAfterVanilla` 设为 `false`。覆写 `OnKill(NpcView npc)` 可响应死亡。

`Spawn(x, y)` 按世界像素坐标生成 NPC，返回 NPC 槽位，失败时返回 `-1`。回调中的句柄可交给 [PatchLib](PatchLib.md)。

可在 `OnKill` 中调用 `DropItem(item, x, y, stack)`，位置同样用世界像素坐标。

将 `SpawnWeight` 设为正数，让 NPC 加入自然生成池。用 `SpawnTime`、`SpawnDepth`、`SpawnBiomes` 限定生成地点和时间，或覆写 `CanSpawn(PlayerView player)` 加条件。`AutoFacing` 让贴图跟随移动方向。其他标量字段可用 `NPC.SetField("字段名", 值)` 设置。

[返回代码目录](Coding.md)
