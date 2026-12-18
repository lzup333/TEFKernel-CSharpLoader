<!-- SPDX-License-Identifier: MIT -->

# 音效

## 使用原版音效

在 `SetDefaults()` 里指定音效即可，游戏会在使用物品、NPC 受击或死亡时播放。名称对应 Terraria 的 `SoundID` 字段。

```csharp
// ModItem.SetDefaults()
Item.UseSound = new SoundStyle("Item8");

// ModNPC.SetDefaults()
NPC.HitSound = new SoundStyle("NPCHit1");
NPC.DeathSound = new SoundStyle("NPCDeath1");
```

自定义时机也可以主动播放原版音效，例如在弹幕命中时调用 `SoundEngine.PlaySound(2, position, style: 8)`。这里的 `position` 是世界像素坐标。

修改现有物品的音效时，可以用 PatchLib 的 `Patch.ApplySoundReference` 写入 `UseSound`。传入从原版 `SoundID` 读取的音效引用，或传入 `0` 清空。临时替换时，用 `Patch.KeepAlive` 保留旧引用，恢复后再释放。

## 播放 Mod 自带音效

把音效放在包内的 `Resources/Sounds/Chime.wav`。支持单声道或立体声 16 位 PCM WAV，单个文件最多 16 MiB。

```csharp
using Terraria.ModLoader;

public sealed class ChimeMod : Mod
{
    internal ModSound Chime { get; private set; } = null!;

    public override void Load()
    {
        Chime = SoundEngine.LoadSound(this, "Sounds/Chime.wav");
    }
}
```

加载一次后，在需要的回调里调用 `Chime.Play(position)`。省略坐标会直接播放，不按距离衰减。`volume` 的范围是 0 到 1，`pitch` 默认为 1，表示原速。返回负数表示播放失败。

### 让游戏自动播放自带音效

在 `Mod.Load()` 中读入音效，再在对应内容的 `SetDefaults()` 中赋值：

```csharp
// ModItem.SetDefaults()
Item.UseSound = ((ChimeMod)Mod).Chime;

// ModNPC.SetDefaults()
NPC.HitSound = ((ChimeMod)Mod).Chime;
NPC.DeathSound = ((ChimeMod)Mod).Chime;
```

初始化游戏实例时，加载器会把音效设入原版字段。物品使用、NPC 受击或死亡时，由游戏的播放调用触发，无需在事件里再调用 `Play()`。同一个音效可以给多件物品或多个 NPC 使用。音频缓冲区保留到游戏进程退出。
