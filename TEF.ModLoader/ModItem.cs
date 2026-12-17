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
    public virtual void UseItem(nint player, nint item) { }
    public virtual bool CanUseItem(nint player, nint item, bool ignoreCursed) => true;
}

