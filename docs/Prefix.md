# Prefix · 词缀

使用 `ModPrefix` 时，请安装配套的 TEFKernel。内核负责按物品类别筛选词缀。

继承 `ModPrefix`，用 `Category` 指定可用的词缀池。下面的词缀为近战武器增加 20% 伤害。

```csharp
using Terraria.ModLoader;

public sealed class Keen : ModPrefix
{
    public override string DisplayName => "锋利";
    public override PrefixCategory Category => PrefixCategory.Melee;

    public override void SetStats(ref float damageMult, ref float knockbackMult,
                                  ref float useTimeMult, ref float scaleMult,
                                  ref float shootSpeedMult, ref float manaMult,
                                  ref int critBonus)
    {
        damageMult *= 1.2f;
    }
}
```

自然掉落和重铸都会经由类别筛选。`Any` 适用于游戏允许获得词缀的物品，`CanRoll` 可在此基础上进一步缩小范围。给自定义物品设置 `ModItem.PrefixCategory` 后，物品才能进入对应的重铸池。`ModifyValue` 调整价格倍率。

[返回代码目录](Coding.md)
