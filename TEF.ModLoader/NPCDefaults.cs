// SPDX-License-Identifier: MIT

namespace Terraria.ModLoader;

public sealed class NPCDefaults : EntityDefaults
{
    public SoundStyle? HitSound { get; set; }
    public SoundStyle? DeathSound { get; set; }
    public int lifeMax { get => Get<int>(); set => Set(value); }
    public int defense { get => Get<int>(); set => Set(value); }
    public int aiStyle { get => Get<int>(); set => Set(value); }
    public int rarity { get => Get<int>(); set => Set(value); }
    public int alpha { get => Get<int>(); set => Set(value); }
    public int friendlyRegen { get => Get<int>(); set => Set(value); }
    public float knockBackResist { get => Get<float>(); set => Set(value); }
    public float value { get => Get<float>(); set => Set(value); }
    public float scale { get => Get<float>(); set => Set(value); }
    public float npcSlots { get => Get<float>(); set => Set(value); }
    public float takenDamageMultiplier { get => Get<float>(); set => Set(value); }
    public bool friendly { get => Get<bool>(); set => Set(value); }
    public bool boss { get => Get<bool>(); set => Set(value); }
    public bool townNPC { get => Get<bool>(); set => Set(value); }
    public bool noGravity { get => Get<bool>(); set => Set(value); }
    public bool noTileCollide { get => Get<bool>(); set => Set(value); }
    public bool lavaImmune { get => Get<bool>(); set => Set(value); }
    public bool dontTakeDamage { get => Get<bool>(); set => Set(value); }
    public bool behindTiles { get => Get<bool>(); set => Set(value); }
    public bool chaseable { get => Get<bool>(); set => Set(value); }
    public bool netAlways { get => Get<bool>(); set => Set(value); }
    public bool dontCountMe { get => Get<bool>(); set => Set(value); }
    public bool trapImmune { get => Get<bool>(); set => Set(value); }
    public bool immortal { get => Get<bool>(); set => Set(value); }
    public bool reflectsProjectiles { get => Get<bool>(); set => Set(value); }
    public short catchItem { get => Get<short>(); set => Set(value); }
}
