// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Globalization;
using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using Terraria.ModLoader;

namespace TEF.CSharpLoader;

internal static unsafe class Program
{
    private static readonly ModHost Host = new();
    private static readonly ManualResetEventSlim Exit = new(false);
    private static readonly ConcurrentDictionary<nint, ModType> Content = new();
    private static readonly ConcurrentDictionary<nint, Action<nint>> Defaults = new();

    [StructLayout(LayoutKind.Sequential)]
    private struct ContentOptions
    {
        public byte* DisplayName, Description, Png;
        public int PngSize, Kind, Flags, Extra, MapColor;
        public int DropItem, DropStack;
        public float LightRed, LightGreen, LightBlue, SpawnWeight;
        public int First, Second, Third;
        public byte* Group;
        public TileOptions* Tile;
        public int VanillaTextureId;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TileOptions
    {
        public int Flags, Shine, Dust, SoundType, SoundStyle;
        public int Style, Width, Height, OriginX, OriginY, CoordinateWidth, CoordinatePadding;
        public int WrapLimit, Multiplier, LineSkip, DrawYOffset, ContainerSlots;
        public float MineResist;
        public byte* DropItemName;
        public int* MergeWith;
        public int* AdjTiles;
        public int* CoordinateHeights;
        public int MergeCount, AdjCount, HeightCount;
    }

    private enum ContentEventKind
    {
        UseItem, CanUseItem, AI, Kill, HitNpc, HitPlayer, TileCollide,
        BuffUpdate, BuffApply, RightClick, CanSpawn, SetDefaults,
        PrefixCanRoll, PrefixRollChance, PrefixStats, PrefixValue, TileLight, TileDrop
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ContentEvent
    {
        public ContentEventKind Kind;
        public int First, Second, Flags;
        public float X, Y;
        public void* Output;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PrefixStats
    {
        public float Damage, Knockback, UseTime, Scale, ShootSpeed, Mana;
        public int Crit, TagDamage, ArmorPenetration;
    }

    private static void Main(string[] args)
    {
        var ready = (delegate* unmanaged[Cdecl]<nint, nint, nint, nint, void>)
            nuint.Parse(args[0], CultureInfo.InvariantCulture);
        var register = (delegate* unmanaged[Cdecl]<byte*, byte*, ContentOptions*, nint>)
            nuint.Parse(args[1], CultureInfo.InvariantCulture);
        Patch.Bridge = (nint)nuint.Parse(args[2], CultureInfo.InvariantCulture);
        var addRecipe = (delegate* unmanaged[Cdecl]<nint, int, int, int*, int, int>)
            nuint.Parse(args[3], CultureInfo.InvariantCulture);
        Host.RegisterContent = entry =>
        {
            (int kind, EntityDefaults? defaults, int flags, int extra) = entry switch
            {
                ModItem item => (0, (EntityDefaults)item.Item, 0, item.ResearchUnlockCount),
                ModProjectile projectile => (1, projectile.Projectile, 0, projectile.Frames),
                ModNPC npc => (2, npc.NPC, 0, npc.Frames),
                ModBuff buff => (3, null, (buff.Debuff ? 1 : 0) |
                    (buff.NoTimeDisplay ? 2 : 0) | (buff.PersistOnDeath ? 4 : 0) |
                    (buff.PvP ? 8 : 0) | (buff.LightPet ? 64 : 0) |
                    (buff.VanityPet ? 128 : 0), buff.Priority),
                ModTile tile => (4, null, (tile.Solid ? 1 : 0) | (tile.SolidTop ? 2 : 0) |
                    (tile.MergeDirt ? 4 : 0) | (tile.BlockLight ? 8 : 0), tile.MinPick),
                ModPrefix prefix => (5, null, 0, (int)prefix.Category),
                _ => throw new NotSupportedException($"无法注册内容 {entry.Name}")
            };

            flags |= CallbackFlags(entry);
            Action<nint>? applyDefaults = defaults?.Bind(kind switch
            {
                0 => "Item",
                1 => "Projectile",
                _ => "NPC"
            });

            string description = entry switch
            {
                ModItem item => item.Tooltip,
                ModBuff buff => buff.Description,
                _ => ""
            };
            int mapColor = entry is ModTile { MapColor: { } color }
                ? color.Red << 16 | color.Green << 8 | color.Blue : -1;
            ModTile? tileOptions = entry as ModTile;
            var light = tileOptions?.LightColor ?? (Red: 0f, Green: 0f, Blue: 0f);
            var parameters = entry switch
            {
                ModItem item => ((int)item.PrefixCategory, item.AnimationFrames, item.AnimationTicks),
                ModNPC npc => ((int)npc.SpawnTime, (int)npc.SpawnDepth, (int)npc.SpawnBiomes),
                _ => (0, 0, 0)
            };
            int? vanillaTexture = (entry as ModProjectile)?.VanillaTextureId;
            if (vanillaTexture is < 0)
                throw new ArgumentOutOfRangeException(nameof(ModProjectile.VanillaTextureId));
            byte[] png = vanillaTexture.HasValue ? [] : ReadTexture(entry);

            fixed (byte* id = Utf8(entry.Mod.Name))
            fixed (byte* name = Utf8(entry.Name))
            fixed (byte* display = Utf8(entry.DisplayName))
            fixed (byte* tip = Utf8(description))
            fixed (byte* pixels = png)
            fixed (byte* group = Utf8((entry as ModBuff)?.Group ?? ""))
            fixed (byte* drop = Utf8(tileOptions?.DropItemName ?? ""))
            fixed (int* merge = tileOptions?.MergeWith)
            fixed (int* adjacent = tileOptions?.AdjTiles)
            fixed (int* heights = tileOptions?.CoordinateHeights)
            {
                TileOptions tile = tileOptions is null ? default :
                    GetTileOptions(tileOptions, drop, merge, adjacent, heights);
                var options = new ContentOptions
                {
                    DisplayName = display, Description = tip, Png = pixels,
                    PngSize = png.Length, Kind = kind, Flags = flags, Extra = extra, MapColor = mapColor,
                    DropItem = tileOptions?.DropItem ?? 0, DropStack = tileOptions?.DropStack ?? 1,
                    LightRed = light.Red, LightGreen = light.Green, LightBlue = light.Blue,
                    SpawnWeight = entry is ModNPC npc ? npc.SpawnWeight : 0,
                    First = parameters.Item1, Second = parameters.Item2, Third = parameters.Item3,
                    Group = group, Tile = tileOptions is null ? null : &tile,
                    VanillaTextureId = vanillaTexture ?? -1
                };
                nint registration = register(id, name, &options);
                if (registration == 0)
                    throw new InvalidOperationException($"无法注册内容 {entry.Name}");

                if (entry is ModItem item)
                {
                    foreach (Recipe recipe in item.Recipes)
                    {
                        fixed (int* materials = CollectionsMarshal.AsSpan(recipe.Materials))
                        {
                            if (addRecipe(registration, recipe.Stack, recipe.Station, materials,
                                          recipe.Materials.Count / 2) == 0)
                                throw new InvalidOperationException($"无法注册配方 {entry.Name}");
                        }
                    }
                }

                Content[registration] = entry;
                if (applyDefaults is not null)
                    Defaults[registration] = applyDefaults;
                return registration;
            }
        };
        ready((nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, nint, int>)&Load,
              (nint)(delegate* unmanaged[Cdecl]<nint, int>)&Unload,
              (nint)(delegate* unmanaged[Cdecl]<void>)&Stop,
              (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, ContentEvent*, int>)&OnContent);
        Exit.Wait();
    }

    private static TileOptions GetTileOptions(ModTile tile, byte* drop, int* merge,
                                              int* adjacent, int* heights)
    {
        if (tile.CoordinateHeights.Length != 0 &&
            (tile.Height < 1 || tile.CoordinateHeights.Length != tile.Height))
            throw new InvalidOperationException("CoordinateHeights 需要与 Height 一致");

        return new TileOptions
        {
            Flags = (tile.FrameImportant ? 1 : 0) | (tile.Cut ? 2 : 0) |
                (tile.NoFail ? 4 : 0) | (tile.NoAttach ? 8 : 0) |
                (tile.Table ? 16 : 0) | (tile.LavaDeath ? 32 : 0) |
                (tile.WaterDeath ? 64 : 0) | (tile.Spelunker ? 128 : 0) |
                (tile.Bouncy ? 256 : 0) | (tile.BlendAll ? 512 : 0) |
                (tile.LavaImmuneObject ? 1024 : 0) | (tile.StyleHorizontal ? 2048 : 0) |
                (tile.AnchorWall ? 4096 : 0) | (tile.Container ? 8192 : 0) |
                (tile.DustType.HasValue ? 16384 : 0) | (tile.HitSound.HasValue ? 32768 : 0),
            Shine = tile.Shine, Dust = tile.DustType ?? 0, SoundType = tile.HitSound?.Type ?? 0,
            SoundStyle = tile.HitSound?.Style ?? 0, Style = (int)tile.ObjectStyle,
            Width = tile.Width, Height = tile.Height, OriginX = tile.Origin.X, OriginY = tile.Origin.Y,
            CoordinateWidth = tile.CoordinateWidth, CoordinatePadding = tile.CoordinatePadding,
            WrapLimit = tile.StyleWrapLimit, Multiplier = tile.StyleMultiplier,
            LineSkip = tile.StyleLineSkip, DrawYOffset = tile.DrawYOffset,
            ContainerSlots = tile.ContainerSlots, MineResist = tile.MineResist,
            DropItemName = drop, MergeWith = merge, AdjTiles = adjacent, CoordinateHeights = heights,
            MergeCount = tile.MergeWith.Length, AdjCount = tile.AdjTiles.Length,
            HeightCount = tile.CoordinateHeights.Length
        };
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int Load(nint id, nint path, nint directory, nint manifest)
    {
        try
        {
            string name = Read(id);
            int versionCode = 0;
            using var document = JsonDocument.Parse(Read(manifest));
            if (document.RootElement.TryGetProperty("versionCode", out var version))
            {
                if (version.ValueKind != JsonValueKind.Number ||
                    !version.TryGetInt32(out versionCode) || versionCode <= 0)
                    throw new InvalidDataException("csharpmod.json 的 versionCode 必须为正整数");
            }
            else
                Console.Error.WriteLine($"CSharpLoader: Mod {name} has no versionCode; using legacy version 0.");

            Host.Load(name, Read(path), Read(directory));
            return versionCode;
        }
        catch (Exception error)
        {
            ForgetContent(Read(id));
            Console.Error.WriteLine(error);
            return -1;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int Unload(nint id)
    {
        try
        {
            return Host.Unload(Read(id)) ? 0 : -3;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            return -1;
        }
        finally
        {
            ForgetContent(Read(id));
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void Stop()
    {
        try
        {
            Host.Dispose();
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
        }
        finally
        {
            Content.Clear();
            Defaults.Clear();
            Exit.Set();
        }
    }

    private static void ForgetContent(string owner)
    {
        foreach (var entry in Content)
        {
            if (entry.Value.Mod.Name == owner)
            {
                Content.TryRemove(entry.Key, out _);
                Defaults.TryRemove(entry.Key, out _);
            }
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int OnContent(nint registration, nint instance, nint other, ContentEvent* data)
    {
        int fallback = data->Kind == ContentEventKind.CanUseItem ? 1 : 0;
        if (!Content.TryGetValue(registration, out ModType? content))
            return fallback;
        try
        {
            switch (data->Kind, content)
            {
                case (ContentEventKind.SetDefaults, _):
                    if (Defaults.TryGetValue(registration, out var apply))
                        apply(instance);
                    break;
                case (ContentEventKind.UseItem, ModItem item):
                    item.UseItem(new(instance), new(other));
                    break;
                case (ContentEventKind.CanUseItem, ModItem item):
                    return item.CanUseItem(new(instance), new(other), data->First != 0) ? 1 : 0;
                case (ContentEventKind.AI, ModProjectile projectile):
                    projectile.AI(new(instance));
                    break;
                case (ContentEventKind.AI, ModNPC npc):
                    npc.AI(new(instance));
                    break;
                case (ContentEventKind.Kill, ModProjectile projectile):
                    projectile.OnKill(new(instance));
                    break;
                case (ContentEventKind.Kill, ModNPC npc):
                    npc.OnKill(new(instance));
                    break;
                case (ContentEventKind.CanSpawn, ModNPC npc):
                    return npc.CanSpawn(new(instance)) ? 1 : 0;
                case (ContentEventKind.HitNpc, ModProjectile projectile):
                    projectile.OnHitNPC(new(instance), new(other), data->First, data->Second, data->Flags != 0);
                    break;
                case (ContentEventKind.HitPlayer, ModProjectile projectile):
                    projectile.OnHitPlayer(new(instance), new(other), data->First, data->Second,
                        (data->Flags & 2) != 0, (data->Flags & 1) != 0);
                    break;
                case (ContentEventKind.TileCollide, ModProjectile projectile):
                    projectile.OnTileCollide(new(instance), data->X, data->Y);
                    break;
                case (ContentEventKind.BuffUpdate, ModBuff buff):
                    buff.Update(new(instance), data->First);
                    break;
                case (ContentEventKind.BuffApply, ModBuff buff):
                    buff.OnApply(new(instance), data->First, other);
                    break;
                case (ContentEventKind.RightClick, ModTile tile):
                    return tile.RightClick(data->First, data->Second, data->Flags) ? 1 : 0;
                case (ContentEventKind.TileLight, ModTile tile):
                    float* light = (float*)data->Output;
                    tile.ModifyLight(data->First, data->Second, ref light[0], ref light[1], ref light[2]);
                    return 1;
                case (ContentEventKind.TileDrop, ModTile tile):
                    if (tile.GetItemDrop(data->First, data->Second) is not { } drop)
                        return 0;
                    ((int*)data->Output)[0] = drop.Item;
                    ((int*)data->Output)[1] = drop.Stack;
                    return 1;
                case (ContentEventKind.PrefixCanRoll, ModPrefix prefix):
                    return prefix.CanRoll(instance) ? 1 : 0;
                case (ContentEventKind.PrefixRollChance, ModPrefix prefix):
                    *(float*)data->Output = prefix.RollChance(instance);
                    return 1;
                case (ContentEventKind.PrefixStats, ModPrefix prefix):
                    ref PrefixStats stats = ref *(PrefixStats*)data->Output;
                    prefix.SetStats(ref stats.Damage, ref stats.Knockback, ref stats.UseTime,
                        ref stats.Scale, ref stats.ShootSpeed, ref stats.Mana, ref stats.Crit);
                    prefix.SetExtraStats(ref stats.TagDamage, ref stats.ArmorPenetration);
                    return 1;
                case (ContentEventKind.PrefixValue, ModPrefix prefix):
                    prefix.ModifyValue(ref *(float*)data->Output);
                    return 1;
            }
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
        }
        return fallback;
    }

    private static int CallbackFlags(ModType entry)
    {
        // 只为真正覆写的方法注册原生回调。
        int Flag(string name, int bit, params Type[] signature) =>
            entry.GetType().GetMethod(name, signature) is { } method &&
            method.GetBaseDefinition().DeclaringType != method.DeclaringType ? bit : 0;

        return entry switch
        {
            ModItem => Flag(nameof(ModItem.UseItem), 16, typeof(PlayerView), typeof(ItemView)) |
                       Flag(nameof(ModItem.CanUseItem), 32, typeof(PlayerView), typeof(ItemView), typeof(bool)),
            ModProjectile projectile => Flag(nameof(ModProjectile.AI), 16, typeof(ProjectileView)) |
                (projectile.AIAfterVanilla ? 32 : 0) |
                Flag(nameof(ModProjectile.OnKill), 64, typeof(ProjectileView)) |
                Flag(nameof(ModProjectile.OnHitNPC), 128, typeof(ProjectileView), typeof(NpcView),
                     typeof(int), typeof(int), typeof(bool)) |
                Flag(nameof(ModProjectile.OnHitPlayer), 256, typeof(ProjectileView), typeof(PlayerView),
                     typeof(int), typeof(int), typeof(bool), typeof(bool)) |
                Flag(nameof(ModProjectile.OnTileCollide), 512, typeof(ProjectileView), typeof(float), typeof(float)),
            ModNPC npc => Flag(nameof(ModNPC.AI), 16, typeof(NpcView)) |
                (npc.AIAfterVanilla ? 32 : 0) | Flag(nameof(ModNPC.OnKill), 64, typeof(NpcView)) |
                Flag(nameof(ModNPC.CanSpawn), 128, typeof(PlayerView)) | (npc.AutoFacing ? 256 : 0),
            ModBuff => Flag(nameof(ModBuff.Update), 16, typeof(PlayerView), typeof(int)) |
                Flag(nameof(ModBuff.OnApply), 32, typeof(PlayerView), typeof(int), typeof(nint)),
            ModTile tile => Flag(nameof(ModTile.RightClick), 16, typeof(int), typeof(int), typeof(int)) |
                (tile.LightColor.HasValue ? 32 : 0) |
                Flag(nameof(ModTile.ModifyLight), 64, typeof(int), typeof(int),
                    typeof(float).MakeByRefType(), typeof(float).MakeByRefType(), typeof(float).MakeByRefType()) |
                Flag(nameof(ModTile.GetItemDrop), 128, typeof(int), typeof(int)),
            _ => 0
        };
    }

    private static byte[] ReadTexture(ModType entry)
    {
        if (string.IsNullOrEmpty(entry.Texture))
            return [];
        string root = Path.GetFullPath(entry.Mod.Directory) + Path.DirectorySeparatorChar;
        string path = Path.GetFullPath(Path.Combine(root, entry.Texture));
        if (!path.StartsWith(root, StringComparison.Ordinal))
            throw new InvalidOperationException("贴图路径必须位于 Mod 资源目录内");
        if (!File.Exists(path))
            return [];
        using FileStream file = File.OpenRead(path);
        if (file.Length > 16 * 1024 * 1024)
            throw new InvalidDataException("贴图文件超过 16 MiB");
        byte[] bytes = new byte[(int)file.Length];
        file.ReadExactly(bytes);
        return bytes;
    }

    private static byte[] Utf8(string value) => System.Text.Encoding.UTF8.GetBytes(value + "\0");

    private static string Read(nint value) => Marshal.PtrToStringUTF8(value)!;
}
