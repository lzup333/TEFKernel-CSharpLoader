// SPDX-License-Identifier: MIT

namespace Terraria.ModLoader;

public abstract class ModItem : ModType
{
    public ItemDefaults Item { get; } = new();
    public virtual string Tooltip => "";
    public int ResearchUnlockCount { get; set; }
    public PrefixCategory PrefixCategory { get; set; }
    public int AnimationFrames { get; set; }
    public int AnimationTicks { get; set; }

    internal List<Recipe> Recipes { get; } = [];

    public Recipe CreateRecipe(int stack = 1) => new(this, stack);
    public virtual void AddRecipes() { }
    public virtual void UseItem(PlayerView player, ItemView item) { }
    public virtual bool CanUseItem(PlayerView player, ItemView item, bool ignoreCursed) => true;
    public virtual void HoldItem(PlayerView player) { }
    public virtual void ModifyShootStats(PlayerView player, ref System.Numerics.Vector2 position,
        ref System.Numerics.Vector2 velocity, ref int type, ref int damage, ref float knockback) { }
    public virtual bool Shoot(PlayerView player, ShotSource source, System.Numerics.Vector2 position,
        System.Numerics.Vector2 velocity, int type, int damage, float knockback) => true;
}

