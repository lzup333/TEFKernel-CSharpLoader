<!-- SPDX-License-Identifier: MIT -->

# 全局物品和弹幕事件

加载器会自动发现公开的 `GlobalItem` 和 `GlobalProjectile` 子类。原版和自定义内容都能触发。每个类共用一个实例，字段也会由所有物品或弹幕共用。

```csharp
using Terraria.ModLoader;

public sealed class ItemUseLog : GlobalItem
{
    public override void UseItem(ItemView item, PlayerView player)
    {
        if (item.Type == 9 && player.Mana > 0)
            player.Mana--;
    }
}
```

| 类 | 回调 | 时机 |
| --- | --- | --- |
| `GlobalItem` | `CanUseItem(item, player)` | 原版检查可用性前。返回 false 禁用，返回 true 继续原版检查。 |
| `GlobalItem` | `UseItem(item, player)` | 原版设置物品使用时间后。一次动画内可能触发多次。 |
| `GlobalProjectile` | `PreAI` / `PostAI` | 弹幕 AI 前后。`PreAI` 返回 false 跳过原版 AI。 |
| `GlobalProjectile` | `OnHitNPC` / `OnHitPlayer` | 弹幕伤害流程调用目标受击方法后。`damage` 是传入伤害，新增重载末尾的 `damageDone` 是原版受击方法返回的实际伤害，分别为 `int` 和 `double`。 |
| `GlobalProjectile` | `PreDraw` / `PostDraw` | 游戏直接绘制弹幕的前后。`PreDraw` 返回 false 跳过原版绘制。 |

任一全局前置回调返回 false 就跳过对应原版调用，后置回调仍会执行。原先的 `void PreAI` 和 `void PreDraw` 覆写需要改为 `bool`，希望保留原版行为时返回 true。命中回调使用类型化弹幕与目标。

实体视图在回调内使用。需要调用 PatchLib 时可取视图的 `Handle`。联机时只处理当前端实际运行的游戏逻辑，加载器不会额外转发事件。
