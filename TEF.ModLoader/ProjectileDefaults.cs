// SPDX-License-Identifier: MIT

namespace Terraria.ModLoader;

public sealed class ProjectileDefaults : EntityDefaults
{
    public int aiStyle { get => Get<int>(); set => Set(value); }
    public int timeLeft { get => Get<int>(); set => Set(value); }
    public int penetrate { get => Get<int>(); set => Set(value); }
    public int maxPenetrate { get => Get<int>(); set => Set(value); }
    public int extraUpdates { get => Get<int>(); set => Set(value); }
    public int alpha { get => Get<int>(); set => Set(value); }
    public int localNPCHitCooldown { get => Get<int>(); set => Set(value); }
    public int idStaticNPCHitCooldown { get => Get<int>(); set => Set(value); }
    public int armorPenetration { get => Get<int>(); set => Set(value); }
    public int bonusCritChance { get => Get<int>(); set => Set(value); }
    public int bonusTagDamage { get => Get<int>(); set => Set(value); }
    public int originalDamage { get => Get<int>(); set => Set(value); }
    public int drawLayer { get => Get<int>(); set => Set(value); }
    public float knockBack { get => Get<float>(); set => Set(value); }
    public float scale { get => Get<float>(); set => Set(value); }
    public float light { get => Get<float>(); set => Set(value); }
    public float ownerHitCheckDistance { get => Get<float>(); set => Set(value); }
    public bool friendly { get => Get<bool>(); set => Set(value); }
    public bool hostile { get => Get<bool>(); set => Set(value); }
    public bool tileCollide { get => Get<bool>(); set => Set(value); }
    public bool ignoreWater { get => Get<bool>(); set => Set(value); }
    public bool melee { get => Get<bool>(); set => Set(value); }
    public bool ranged { get => Get<bool>(); set => Set(value); }
    public bool magic { get => Get<bool>(); set => Set(value); }
    public bool minion { get => Get<bool>(); set => Set(value); }
    public bool sentry { get => Get<bool>(); set => Set(value); }
    public bool arrow { get => Get<bool>(); set => Set(value); }
    public bool bobber { get => Get<bool>(); set => Set(value); }
    public bool netImportant { get => Get<bool>(); set => Set(value); }
    public bool noDropItem { get => Get<bool>(); set => Set(value); }
    public bool usesLocalNPCImmunity { get => Get<bool>(); set => Set(value); }
    public bool usesIDStaticNPCImmunity { get => Get<bool>(); set => Set(value); }
    public bool appliesImmunityTimeOnSingleHits { get => Get<bool>(); set => Set(value); }
    public bool hide { get => Get<bool>(); set => Set(value); }
    public bool ownerHitCheck { get => Get<bool>(); set => Set(value); }
    public bool noEnchantments { get => Get<bool>(); set => Set(value); }
    public bool noEnchantmentVisuals { get => Get<bool>(); set => Set(value); }
    public bool trap { get => Get<bool>(); set => Set(value); }
    public bool npcProj { get => Get<bool>(); set => Set(value); }
    public short glowMask { get => Get<short>(); set => Set(value); }
}
