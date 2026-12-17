// SPDX-License-Identifier: MIT

namespace Terraria.ModLoader;

public enum PrefixCategory
{
    None, Melee, Spear, Ranged, Magic, Summon, Boomerang, Accessory, Any
}

public abstract class ModPrefix : ModType
{
    public virtual PrefixCategory Category => PrefixCategory.Any;
    public override string Texture => "";
    public virtual bool CanRoll(nint item) => true;
    public virtual float RollChance(nint item) => 1f;

    public virtual void SetStats(ref float damageMult, ref float knockbackMult,
                                 ref float useTimeMult, ref float scaleMult,
                                 ref float shootSpeedMult, ref float manaMult,
                                 ref int critBonus) { }

    public virtual void SetExtraStats(ref int tagDamage, ref int armorPenetration) { }
    public virtual void ModifyValue(ref float valueMult) { }
}
