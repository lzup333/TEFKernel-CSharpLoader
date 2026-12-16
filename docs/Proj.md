# Proj · 弹幕

继承 `ModProjectile`。`Frames` 指定纵向贴图帧数。常用字段有 `aiStyle`、`friendly`、`hostile`、`timeLeft`、`penetrate`、`tileCollide`、`ignoreWater` 和 `extraUpdates`。

```csharp
using Terraria.ModLoader;

public sealed class Spark : ModProjectile
{
    public override void SetDefaults()
    {
        Projectile.width = 8;
        Projectile.height = 8;
        Projectile.damage = 10;
        Projectile.friendly = true;
        Projectile.timeLeft = 60;
        Projectile.penetrate = 1;
    }
}
```

覆写 `AI(nint projectile)` 可在原版 AI 之后追加逻辑。要接管 AI，在 `SetDefaults()` 中将 `AIAfterVanilla` 设为 `false`。

- `OnKill` 在弹幕消失时触发。
- `OnHitNPC`、`OnHitPlayer` 提供目标、伤害、方向和暴击状态。`OnHitPlayer` 还提供 `pvp`。
- `OnTileCollide` 提供碰撞前的横向和纵向速度。

回调中的句柄可交给 [PatchLib](PatchLib.md)。

其他标量字段可用 `Projectile.SetField("字段名", 值)` 设置。

[返回代码目录](Coding.md)
