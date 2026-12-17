// SPDX-License-Identifier: MIT

namespace Terraria.ModLoader;

/// <summary>物品配方。材料和合成站使用游戏 ID。</summary>
public sealed class Recipe
{
    private readonly ModItem item;
    private bool registered;

    internal Recipe(ModItem item, int stack)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(stack, 1);
        this.item = item;
        Stack = stack;
    }

    internal int Stack { get; }
    internal int Station { get; private set; } = -1;
    internal List<int> Materials { get; } = [];

    public Recipe AddIngredient(int itemId, int stack = 1)
    {
        EnsureEditable();
        ArgumentOutOfRangeException.ThrowIfLessThan(itemId, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(stack, 1);
        if (Materials.Count == 30)
            throw new InvalidOperationException("单个配方最多添加 15 种材料");
        Materials.Add(itemId);
        Materials.Add(stack);
        return this;
    }

    public Recipe AddTile(int tileId)
    {
        EnsureEditable();
        ArgumentOutOfRangeException.ThrowIfNegative(tileId);
        if (Station >= 0)
            throw new InvalidOperationException("每个配方只支持一个合成站");
        Station = tileId;
        return this;
    }

    public void Register()
    {
        EnsureEditable();
        if (Materials.Count == 0)
            throw new InvalidOperationException("配方至少需要一种材料");
        item.Recipes.Add(this);
        registered = true;
    }

    private void EnsureEditable()
    {
        if (registered)
            throw new InvalidOperationException("配方已注册");
    }
}
