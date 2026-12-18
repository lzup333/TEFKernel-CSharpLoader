// SPDX-License-Identifier: MIT

namespace Terraria.ModLoader;

public sealed class ItemDefaults : EntityDefaults
{
    public SoundStyle? UseSound { get; set; }
    public int useTime { get => Get<int>(); set => Set(value); }
    public int useAnimation { get => Get<int>(); set => Set(value); }
    public int reuseDelay { get => Get<int>(); set => Set(value); }
    public int maxStack { get => Get<int>(); set => Set(value); }
    public int value { get => Get<int>(); set => Set(value); }
    public int rare { get => Get<int>(); set => Set(value); }
    public int crit { get => Get<int>(); set => Set(value); }
    public int mana { get => Get<int>(); set => Set(value); }
    public int defense { get => Get<int>(); set => Set(value); }
    public int armorPenetration { get => Get<int>(); set => Set(value); }
    public int healLife { get => Get<int>(); set => Set(value); }
    public int healMana { get => Get<int>(); set => Set(value); }
    public int pick { get => Get<int>(); set => Set(value); }
    public int axe { get => Get<int>(); set => Set(value); }
    public int hammer { get => Get<int>(); set => Set(value); }
    public int tileBoost { get => Get<int>(); set => Set(value); }
    public int createTile { get => Get<int>(); set => Set(value); }
    public int createWall { get => Get<int>(); set => Set(value); }
    public int placeStyle { get => Get<int>(); set => Set(value); }
    public int shoot { get => Get<int>(); set => Set(value); }
    public int ammo { get => Get<int>(); set => Set(value); }
    public int useAmmo { get => Get<int>(); set => Set(value); }
    public int buffType { get => Get<int>(); set => Set(value); }
    public int buffTime { get => Get<int>(); set => Set(value); }
    public int mountType { get => Get<int>(); set => Set(value); }
    public int tileWand { get => Get<int>(); set => Set(value); }
    public int fishingPole { get => Get<int>(); set => Set(value); }
    public int bait { get => Get<int>(); set => Set(value); }
    public int alpha { get => Get<int>(); set => Set(value); }
    public int headSlot { get => Get<int>(); set => Set(value); }
    public int bodySlot { get => Get<int>(); set => Set(value); }
    public int legSlot { get => Get<int>(); set => Set(value); }
    public int lifeRegen { get => Get<int>(); set => Set(value); }
    public int manaIncrease { get => Get<int>(); set => Set(value); }
    public int bonusTagDamage { get => Get<int>(); set => Set(value); }
    public float knockBack { get => Get<float>(); set => Set(value); }
    public float shootSpeed { get => Get<float>(); set => Set(value); }
    public float scale { get => Get<float>(); set => Set(value); }
    public float useSoundPitch { get => Get<float>(); set => Set(value); }
    public bool autoReuse { get => Get<bool>(); set => Set(value); }
    public bool consumable { get => Get<bool>(); set => Set(value); }
    public bool accessory { get => Get<bool>(); set => Set(value); }
    public bool channel { get => Get<bool>(); set => Set(value); }
    public bool noMelee { get => Get<bool>(); set => Set(value); }
    public bool noUseGraphic { get => Get<bool>(); set => Set(value); }
    public bool useTurn { get => Get<bool>(); set => Set(value); }
    public bool material { get => Get<bool>(); set => Set(value); }
    public bool potion { get => Get<bool>(); set => Set(value); }
    public bool vanity { get => Get<bool>(); set => Set(value); }
    public bool melee { get => Get<bool>(); set => Set(value); }
    public bool ranged { get => Get<bool>(); set => Set(value); }
    public bool magic { get => Get<bool>(); set => Set(value); }
    public bool summon { get => Get<bool>(); set => Set(value); }
    public bool sentry { get => Get<bool>(); set => Set(value); }
    public bool uniqueStack { get => Get<bool>(); set => Set(value); }
    public bool notAmmo { get => Get<bool>(); set => Set(value); }
    public bool noWet { get => Get<bool>(); set => Set(value); }
    public bool expert { get => Get<bool>(); set => Set(value); }
    public bool expertOnly { get => Get<bool>(); set => Set(value); }
    public bool questItem { get => Get<bool>(); set => Set(value); }
    public bool mech { get => Get<bool>(); set => Set(value); }
    public byte useStyle { get => Get<byte>(); set => Set(value); }
    public byte holdStyle { get => Get<byte>(); set => Set(value); }
    public byte dye { get => Get<byte>(); set => Set(value); }
    public byte paint { get => Get<byte>(); set => Set(value); }
    public byte paintCoating { get => Get<byte>(); set => Set(value); }
    public short glowMask { get => Get<short>(); set => Set(value); }
    public short makeNPC { get => Get<short>(); set => Set(value); }
    public short hairDye { get => Get<short>(); set => Set(value); }
    public sbyte handOnSlot { get => Get<sbyte>(); set => Set(value); }
    public sbyte handOffSlot { get => Get<sbyte>(); set => Set(value); }
    public sbyte backSlot { get => Get<sbyte>(); set => Set(value); }
    public sbyte frontSlot { get => Get<sbyte>(); set => Set(value); }
    public sbyte shoeSlot { get => Get<sbyte>(); set => Set(value); }
    public sbyte waistSlot { get => Get<sbyte>(); set => Set(value); }
    public sbyte wingSlot { get => Get<sbyte>(); set => Set(value); }
    public sbyte shieldSlot { get => Get<sbyte>(); set => Set(value); }
    public sbyte neckSlot { get => Get<sbyte>(); set => Set(value); }
    public sbyte faceSlot { get => Get<sbyte>(); set => Set(value); }
    public sbyte balloonSlot { get => Get<sbyte>(); set => Set(value); }
    public sbyte beardSlot { get => Get<sbyte>(); set => Set(value); }
    public sbyte voiceSlot { get => Get<sbyte>(); set => Set(value); }

    public void DefaultToPlaceableTile<T>(int style = 0) where T : ModTile
    {
        DefaultToPlaceableTile(0, style);
        SetField(nameof(createTile), ModContent.TileType<T>);
    }

    public void DefaultToPlaceableTile(int tileType, int style = 0)
    {
        createTile = tileType;
        placeStyle = style;
        useStyle = 1;
        useTime = 10;
        useAnimation = 15;
        useTurn = true;
        autoReuse = true;
        consumable = true;
        maxStack = 9999;
    }
}
