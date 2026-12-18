// SPDX-License-Identifier: AGPL-3.0-or-later

using Terraria.ModLoader;

namespace TEF.CSharpLoader;

internal sealed class WorldEvents : IDisposable
{
    private sealed class HookOwner : Mod { }

    private readonly Mod owner = new HookOwner();
    private readonly object gate = new();
    private readonly List<ModSystem> systems = [];
    private readonly List<(Mod Mod, Type Type)> playerTypes = [];
    private readonly Dictionary<int, (nint Player, List<ModPlayer> Entries)> players = [];
    private bool clientWorld;
    private bool installed;
    private bool worldLoaded;

    public void Add(Mod mod, IEnumerable<Type> types)
    {
        ModSystem[] entries = types.Where(type => !type.IsAbstract && !type.ContainsGenericParameters &&
            typeof(ModSystem).IsAssignableFrom(type)).Select(type =>
        {
            var system = (ModSystem)Activator.CreateInstance(type)!;
            system.Mod = mod;
            return system;
        }).ToArray();
        var playerEntries = types.Where(type => !type.IsAbstract && !type.ContainsGenericParameters &&
            typeof(ModPlayer).IsAssignableFrom(type)).ToArray();
        if (entries.Length == 0 && playerEntries.Length == 0)
            return;

        lock (gate)
        {
            if (!installed)
                Install();
            systems.AddRange(entries);
            foreach (Type type in playerEntries)
                playerTypes.Add((mod, type));
        }
    }

    public void Remove(Mod mod)
    {
        lock (gate)
        {
            systems.RemoveAll(system => ReferenceEquals(system.Mod, mod));
            playerTypes.RemoveAll(entry => ReferenceEquals(entry.Mod, mod));
            foreach (var player in players.Values)
                player.Entries.RemoveAll(entry => ReferenceEquals(entry.Mod, mod));
        }
    }

    private void Install()
    {
        nint world = Patch.FindType("Terraria", "WorldGen");
        nint file = Patch.FindType("Terraria.IO", "WorldFile");
        nint success = Patch.FindField(world, "loadSuccess");
        nint failure = Patch.FindField(world, "loadFailed");
        nint load = Patch.FindMethod(file, "LoadWorld", 1);
        nint quit = Patch.FindMethod(world, "SaveAndQuit", 0);
        nint quitCompleted = Patch.FindMethod(world, "SaveAndQuitCallBack", 1);
        nint update = Patch.FindMethod(world, "UpdateWorld", 0);
        nint main = Patch.FindType("Terraria", "Main");
        nint player = Patch.FindType("Terraria", "Player");
        nint frame = Patch.FindMethod(main, "Update", 1);
        nint menu = Patch.FindMethod(main, "get_gameMenu", 0);
        nint netMode = Patch.FindField(main, "netMode");
        nint localPlayer = Patch.FindMethod(main, "get_myPlayer", 0);
        nint slot = Patch.FindField(Patch.FindType("Terraria", "Entity"), "whoAmI");
        nint active = Patch.FindField(player, "active");
        nint playerUpdate = Patch.FindMethod(player, "Update", 1);
        nint reset = Patch.FindMethod(player, "ResetEffects", 0);
        nint dead = Patch.FindMethod(player, "UpdateDead", 0);
        if (success == 0 || failure == 0 || load == 0 || quit == 0 || quitCompleted == 0 || update == 0)
            throw new InvalidOperationException("当前游戏版本缺少 ModSystem 所需的世界接口");
        if (frame == 0 || menu == 0 || netMode == 0 || localPlayer == 0 || slot == 0 ||
            active == 0 || playerUpdate == 0 || reset == 0 || dead == 0)
            throw new InvalidOperationException("当前游戏版本缺少玩家事件所需的接口");

        try
        {
            owner.HookPostfix(load, _ =>
            {
                lock (gate)
                {
                    if (Patch.GetField<int>(netMode) == 1 ||
                        !Patch.GetField<bool>(success) || Patch.GetField<bool>(failure))
                        return;
                    players.Clear();
                    worldLoaded = true;
                    Dispatch(static system => system.OnWorldLoad());
                }
            });
            owner.HookPrefix(quit, (Action<nint>)(_ => Raise(static system => system.PreSaveAndQuit())));
            owner.HookPostfix(quitCompleted, _ =>
            {
                lock (gate)
                {
                    if (!worldLoaded || clientWorld)
                        return;
                    EndWorld();
                }
            });
            owner.HookPrefix(update, (Action<nint>)(_ =>
            {
                if (Patch.GetField<int>(netMode) != 1)
                    Raise(static system => system.PreUpdateWorld());
            }));
            owner.HookPostfix(update, _ =>
            {
                if (Patch.GetField<int>(netMode) != 1)
                    Raise(static system => system.PostUpdateWorld());
            });
            owner.HookPostfix(frame, _ =>
            {
                lock (gate)
                {
                    bool connected = Patch.GetField<int>(netMode) == 1 && !Patch.Invoke<bool>(menu);
                    if (connected == clientWorld)
                        return;
                    clientWorld = connected;
                    if (connected)
                    {
                        players.Clear();
                        worldLoaded = true;
                        Dispatch(static system => system.OnWorldLoad());
                    }
                    else
                        EndWorld();
                }
            });
            void PlayerHook(nint instance, bool create, Action<ModPlayer> callback)
            {
                lock (gate)
                {
                    if (!worldLoaded || playerTypes.Count == 0 || instance == 0)
                        return;
                    int index = Patch.GetField<int>(slot, instance);
                    if (index < 0 || index >= 255)
                        return;
                    if (!Patch.GetField<bool>(active, instance))
                    {
                        players.Remove(index);
                        return;
                    }
                    bool exists = players.TryGetValue(index, out var current) && current.Player == instance;
                    if (create && !exists)
                    {
                        current = (instance, []);
                        players[index] = current;
                        bool local = Patch.GetField<int>(netMode) != 2 && index == Patch.Invoke<int>(localPlayer);
                        foreach (var (mod, type) in playerTypes)
                        {
                            try
                            {
                                var entry = (ModPlayer)Activator.CreateInstance(type)!;
                                entry.Mod = mod;
                                entry.Player = instance;
                                current.Entries.Add(entry);
                                if (local)
                                    entry.OnEnterWorld();
                            }
                            catch (Exception error) { Console.Error.WriteLine(error); }
                        }
                        exists = true;
                    }
                    if (exists)
                        foreach (var entry in current.Entries)
                        {
                            try { callback(entry); }
                            catch (Exception error) { Console.Error.WriteLine(error); }
                        }
                }
            }
            owner.HookPrefix(playerUpdate, (Action<nint>)(instance =>
                PlayerHook(instance, true, static entry => entry.PreUpdate())));
            owner.HookPostfix(playerUpdate, instance => PlayerHook(instance, false, static entry => entry.PostUpdate()));
            owner.HookPostfix(reset, instance => PlayerHook(instance, false, static entry => entry.ResetEffects()));
            owner.HookPostfix(dead, instance => PlayerHook(instance, false, static entry => entry.UpdateDead()));
            installed = true;
        }
        catch
        {
            Patch.RemoveHooks(owner);
            throw;
        }
    }

    private void EndWorld()
    {
        worldLoaded = false;
        Dispatch(static system => system.OnWorldUnload());
        players.Clear();
    }

    private void Raise(Action<ModSystem> callback)
    {
        lock (gate)
            if (worldLoaded)
                Dispatch(callback);
    }

    // 单个系统出错时，其他模组仍然收到这个回调。
    private void Dispatch(Action<ModSystem> callback)
    {
        foreach (ModSystem system in systems)
        {
            try { callback(system); }
            catch (Exception error)
            {
                Console.Error.WriteLine($"ModSystem {system.Mod.Name}/{system.GetType().Name}: {error}");
            }
        }
    }

    public void Dispose()
    {
        lock (gate)
        {
            systems.Clear();
            playerTypes.Clear();
            players.Clear();
            worldLoaded = false;
            clientWorld = false;
            if (installed)
                Patch.RemoveHooks(owner);
            installed = false;
        }
    }
}
