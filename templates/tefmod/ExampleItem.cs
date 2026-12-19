using Terraria.ModLoader;

/// <summary>
/// 示例物品。贴图默认读取 Resources/TemplateModItem.png。
/// 复制本文件可以添加更多物品，记得同步修改类名和贴图文件名。
/// </summary>
public sealed class TemplateModItem : ModItem
{
    public override string DisplayName => "TemplateMod";
    public override string Tooltip => "由 TEFKernel C# Mod 模板生成的示例物品，在工作台用 2 个木材制作";

    public override void SetDefaults()
    {
        Item.accessory = true;
        Item.value = 100;
        ResearchUnlockCount = 1;
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient(9, 2)   // 9 = 木材
            .AddTile(18)           // 18 = 工作台
            .Register();
    }
}
