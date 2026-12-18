<!-- SPDX-License-Identifier: MIT -->

# Buff · 状态效果

继承 `ModBuff`。用 `DisplayName` 和 `Description` 定义名称和说明，覆写 `Update(PlayerView player, int buffIndex)` 实现持续效果。

```csharp
using Terraria.ModLoader;

public sealed class FocusBuff : ModBuff
{
    public override string DisplayName => "专注";
    public override string Description => "死亡后仍会保留";

    public override void SetStaticDefaults()
    {
        PersistOnDeath = true;
    }
}
```

`Debuff` 标记减益，`NoTimeDisplay` 隐藏剩余时间。`buffIndex` 是玩家 Buff 列表中的槽位。

`PvP` 用于 PvP Buff。`LightPet` 和 `VanityPet` 分别用于照明宠物和观赏宠物。同名 `Group` 中的 Buff 互斥，`Priority` 较高的优先保留。

- `Apply(player, 300)` 给玩家施加 300 游戏刻的 Buff，失败时返回 `-1`。
- `GetTime(player)` 查询剩余游戏刻，没有该 Buff 时返回 `0`。
- `Remove(player)` 移除 Buff。覆写 `OnApply(PlayerView player, int time, nint source)` 可以响应施加事件，`source` 可能为 `0`。

[返回代码目录](Coding.md)
