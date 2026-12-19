using Terraria.ModLoader;

/// <summary>
/// 模组入口。加载器会扫描本程序集里的 Mod / ModItem / ModBuff 等子类并自动注册。
/// 示例物品在同目录的 ExampleItem.cs，不需要可以整个删掉。
/// </summary>
public sealed class TemplateMod : Mod
{
    public override void Load()
    {
    }

    public override void Unload()
    {
    }
}
