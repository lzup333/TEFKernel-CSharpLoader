// SPDX-License-Identifier: MIT

using System.Runtime.CompilerServices;

namespace Terraria.ModLoader;

/// <summary>由内核注册的内容。运行时 ID 在游戏分配后可用。</summary>
public abstract class ModType
{
    internal nint Registration { get; set; }
    public Mod Mod { get; internal set; } = null!;
    public string Name => GetType().Name;
    public int Type => Registration == 0 ? -1 : Patch.ReadContentId(Registration);
    public virtual string DisplayName => Name;
    public virtual string Texture => Name + ".png";
    public virtual void SetStaticDefaults() { }
    public virtual void SetDefaults() { }
}

public static class ModContent
{
    private static readonly ConditionalWeakTable<Type, ModType> Instances = new();

    internal static void Register(ModType content) => Instances.Add(content.GetType(), content);
    internal static void Unregister(ModType content) => Instances.Remove(content.GetType());

    public static T GetInstance<T>() where T : ModType =>
        Instances.TryGetValue(typeof(T), out ModType? content) ? (T)content :
            throw new KeyNotFoundException($"找不到已加载的内容：{typeof(T).Name}");

    public static int ItemType<T>() where T : ModItem => GetInstance<T>().Type;
    public static int ProjectileType<T>() where T : ModProjectile => GetInstance<T>().Type;
    public static int NPCType<T>() where T : ModNPC => GetInstance<T>().Type;
    public static int BuffType<T>() where T : ModBuff => GetInstance<T>().Type;
    public static int TileType<T>() where T : ModTile => GetInstance<T>().Type;
    public static int PrefixType<T>() where T : ModPrefix => GetInstance<T>().Type;
}

public abstract class ModProjectile : ModType
{
    public ProjectileDefaults Projectile { get; } = new();
    public int Frames { get; set; } = 1;
    /// <summary>复用指定原版弹幕的贴图。帧数由当前弹幕的 Frames 指定。</summary>
    public virtual int? VanillaTextureId => null;
    public bool AIAfterVanilla { get; set; } = true;
    public virtual void AI(ProjectileView projectile) { }
    public virtual void OnKill(ProjectileView projectile) { }
    public virtual void OnHitNPC(ProjectileView projectile, NpcView npc, int damage, int direction, bool critical) { }
    public virtual void OnHitPlayer(ProjectileView projectile, PlayerView player, int damage, int direction,
                                    bool pvp, bool critical) { }
    public virtual void OnTileCollide(ProjectileView projectile, float oldVelocityX, float oldVelocityY) { }
}

public abstract class ModNPC : ModType
{
    public NPCDefaults NPC { get; } = new();
    public int Frames { get; set; } = 1;
    public bool AIAfterVanilla { get; set; } = true;
    public float SpawnWeight { get; set; }
    public bool AutoFacing { get; set; }
    public NPCSpawnTime SpawnTime { get; set; }
    public NPCSpawnDepth SpawnDepth { get; set; }
    public NPCSpawnBiome SpawnBiomes { get; set; }
    public virtual void AI(NpcView npc) { }
    public virtual void OnKill(NpcView npc) { }
    public virtual bool CanSpawn(PlayerView player) => true;

    public int Spawn(float x, float y) => Patch.SpawnNpc(Registration, x, y);
    public int DropItem(int item, float x, float y, int stack = 1) =>
        Patch.DropNpcItem(item, x, y, stack);
}

public abstract class ModBuff : ModType
{
    public bool Debuff { get; set; }
    public bool NoTimeDisplay { get; set; }
    public bool PersistOnDeath { get; set; }
    public bool PvP { get; set; }
    public bool LightPet { get; set; }
    public bool VanityPet { get; set; }
    public string Group { get; set; } = "";
    public int Priority { get; set; }
    public virtual string Description => "";
    public virtual void Update(PlayerView player, int buffIndex) { }
    public virtual void OnApply(PlayerView player, int time, nint source) { }

    public int Apply(nint player, int time, nint source = 0) =>
        Patch.BuffOperation(10, Registration, player, time, source);

    public int GetTime(nint player) => Patch.BuffOperation(11, Registration, player);
    public void Remove(nint player) => Patch.BuffOperation(12, Registration, player);
}

public abstract class ModTile : ModType
{
    public bool Solid { get; set; }
    public bool SolidTop { get; set; }
    public bool MergeDirt { get; set; }
    public bool BlockLight { get; set; }
    public int MinPick { get; set; }
    public float MineResist { get; set; }
    public bool FrameImportant { get; set; }
    public bool Cut { get; set; }
    public bool NoFail { get; set; }
    public bool NoAttach { get; set; }
    public bool Table { get; set; }
    public bool LavaDeath { get; set; }
    public bool WaterDeath { get; set; }
    public bool Spelunker { get; set; }
    public bool Bouncy { get; set; }
    public bool BlendAll { get; set; }
    public int Shine { get; set; }
    public int? DustType { get; set; }
    public (int Type, int Style)? HitSound { get; set; }
    public int DropItem { get; set; }
    public int DropStack { get; set; } = 1;
    public string DropItemName { get; set; } = "";
    public int[] MergeWith { get; set; } = [];
    public int[] AdjTiles { get; set; } = [];
    public TileObjectStyle ObjectStyle { get; set; }
    public bool LavaImmuneObject { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public (int X, int Y) Origin { get; set; }
    public int CoordinateWidth { get; set; }
    public int CoordinatePadding { get; set; }
    public int[] CoordinateHeights { get; set; } = [];
    public int StyleWrapLimit { get; set; }
    public int StyleMultiplier { get; set; }
    public int StyleLineSkip { get; set; }
    public int DrawYOffset { get; set; }
    public bool StyleHorizontal { get; set; }
    public bool AnchorWall { get; set; }
    public bool Container { get; set; }
    public int ContainerSlots { get; set; }
    public (float Red, float Green, float Blue)? LightColor { get; set; }
    public (byte Red, byte Green, byte Blue)? MapColor { get; set; }

    public virtual bool RightClick(int x, int y, int playerIndex) => false;
    public virtual void ModifyLight(int x, int y, ref float red, ref float green, ref float blue) { }
    public virtual (int Item, int Stack)? GetItemDrop(int x, int y) => null;

    public (int Item, int Stack, int Prefix)? GetContainerSlot(int x, int y, int slot)
    {
        Span<int> arguments = stackalloc int[] { x, y, slot, 0, 0, 0 };
        return Patch.TileContainer(34, Registration, arguments) ?
            (arguments[3], arguments[4], arguments[5]) : null;
    }

    public bool SetContainerSlot(int x, int y, int slot, int item, int stack = 1, int prefix = 0) =>
        Patch.TileContainer(35, Registration, stackalloc int[] { x, y, slot, item, stack, prefix });

    public bool ClearContainer(int x, int y) =>
        Patch.TileContainer(36, Registration, stackalloc int[] { x, y });
}

[Flags]
public enum NPCSpawnTime { Any, Day = 1, Night = 2 }

[Flags]
public enum NPCSpawnDepth { Any, Surface = 1, Underground = 2, Cavern = 4, Underworld = 8 }

[Flags]
public enum NPCSpawnBiome
{
    Any, Forest = 1, Desert = 2, Snow = 4, Jungle = 8, Ocean = 16, Mushroom = 32,
    Hallow = 64, Corruption = 128, Crimson = 256, Meteor = 512, Dungeon = 1024
}

public enum TileObjectStyle
{
    None, Torch, Platform, Chair, Workbench, Table, Sapling, Banner, ClosedDoor,
    Style1x1, Style1x2, Style2x1, Style2x2, Style3x2, Style3x3, Style3x3Wall
}
