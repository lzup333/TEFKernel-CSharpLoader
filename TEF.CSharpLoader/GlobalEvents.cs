// SPDX-License-Identifier: AGPL-3.0-or-later

using Terraria.ModLoader;
using static Terraria.ModLoader.Patch;

namespace TEF.CSharpLoader;

internal static class GlobalEvents
{
    private static readonly ThreadLocal<bool> dispatchingShot = new();
    private sealed record ShootingContext(PlayerView Player, ItemView Item)
    {
        public nint Source { get; set; }
        public bool Evaluated { get; set; }
        public bool Allow { get; set; } = true;
        public ShotStats Original { get; set; }
        public ShotStats Modified { get; set; }
    }

    public static void Add(Mod mod, IEnumerable<Type> types)
    {
        List<GlobalItem> items = [];
        foreach (Type type in types)
        {
            if (type.IsAbstract || type.ContainsGenericParameters)
                continue;
            if (typeof(GlobalItem).IsAssignableFrom(type))
            {
                var global = (GlobalItem)Activator.CreateInstance(type)!;
                global.Mod = mod;
                BindItem(global);
                items.Add(global);
            }
            else if (typeof(GlobalProjectile).IsAssignableFrom(type))
            {
                var global = (GlobalProjectile)Activator.CreateInstance(type)!;
                global.Mod = mod;
                BindProjectile(global);
            }
        }
        BindShooting(mod, items);
    }

    private static void BindShooting(Mod mod, List<GlobalItem> globals)
    {
        var custom = mod.Content.Values.OfType<ModItem>().ToArray();
        var holders = globals.Where(g => Overrides(g, nameof(GlobalItem.HoldItem))).ToArray();
        ModItem? FindItem(ItemView item) => custom.FirstOrDefault(entry => entry.Type == item.Type);
        if (holders.Length != 0 || custom.Any(item => Overrides(item, nameof(ModItem.HoldItem))))
        {
            nint held = Method("Player", "get_HeldItem", 0);
            mod.HookPostfix(Method("Player", "ItemCheck", 0), instance =>
            {
                nint handle = InvokeObject(held, instance);
                if (handle == 0)
                    return;
                var item = new ItemView(handle);
                if (item.Type == 0)
                    return;
                var player = new PlayerView(instance);
                FindItem(item)?.HoldItem(player);
                foreach (var global in holders)
                    global.HoldItem(item, player);
            });
        }
        string[] names = [nameof(ModItem.ModifyShootStats), nameof(ModItem.Shoot)];
        var shooters = globals.Where(g => names.Any(name => Overrides(g, name))).ToArray();
        if (shooters.Length == 0 && !custom.Any(item => names.Any(name => Overrides(item, name))))
            return;

        // 各线程独立跟踪施法上下文，嵌套调用按栈成对退出。
        var shots = new ThreadLocal<Stack<ShootingContext>>(static () => new());
        nint shoot = Method("Player", "ItemCheck_Shoot", 4);
        mod.HookPrefix(shoot, (HookArguments call) =>
        {
            shots.Value!.Push(new ShootingContext(new(call.Instance), new(call.GetObject(1))));
            return HookResult.Continue;
        });
        mod.HookPostfix(shoot, instance => shots.Value!.TryPop(out _));
        AddPostfix(mod, Method("Player", "GetProjectileSource_Item_WithPotentialAmmo", 2),
            (HookArguments call) =>
            {
                if (shots.Value!.TryPeek(out var context) && context.Player.Handle == call.Instance &&
                    context.Item.Handle == call.GetObject(0))
                    context.Source = call.GetObjectResult();
            });
        mod.HookPrefix(Method("Projectile", "NewProjectile", 13), call =>
        {
            if (dispatchingShot.Value || !shots.Value!.TryPeek(out var context) ||
                context.Source == 0 || call.GetObject(0) != context.Source ||
                call.Get<int>(8) != context.Player.Index)
                return HookResult.Continue;
            if (!context.Allow)
                return (HookResult)4;
            var item = FindItem(context.Item);
            if (item is null && shooters.Length == 0)
                return HookResult.Continue;
            var source = new ShotSource(call.GetObject(0));
            ShotStats stats = new(new(call.Get<float>(1), call.Get<float>(2)),
                new(call.Get<float>(3), call.Get<float>(4)), call.Get<int>(5), call.Get<int>(6), call.Get<float>(7));
            if (context.Evaluated)
            {
                // 把第一次的修改量叠到每颗弹幕上，保留原版散布和不同的弹幕类型。
                var original = context.Original;
                var modified = context.Modified;
                stats.Position += modified.Position - original.Position;
                stats.Velocity += modified.Velocity - original.Velocity;
                if (stats.Type == original.Type)
                    stats.Type = modified.Type;
                stats.Damage = (int)Math.Clamp((long)stats.Damage + modified.Damage - original.Damage, 0, int.MaxValue);
                stats.Knockback += modified.Knockback - original.Knockback;
                call.WriteShot(stats);
                return HookResult.Continue;
            }
            context.Evaluated = true;
            context.Original = context.Modified = stats;
            dispatchingShot.Value = true;
            try
            {
                item?.ModifyShootStats(context.Player, ref stats.Position, ref stats.Velocity,
                    ref stats.Type, ref stats.Damage, ref stats.Knockback);
                foreach (var global in shooters)
                    global.ModifyShootStats(context.Item, context.Player, ref stats.Position, ref stats.Velocity,
                        ref stats.Type, ref stats.Damage, ref stats.Knockback);
                bool allow = item?.Shoot(context.Player, source, stats.Position, stats.Velocity,
                    stats.Type, stats.Damage, stats.Knockback) ?? true;
                foreach (var global in shooters)
                    allow &= global.Shoot(context.Item, context.Player, source, stats.Position, stats.Velocity,
                        stats.Type, stats.Damage, stats.Knockback);
                context.Modified = stats;
                context.Allow = allow;
                if (!context.Allow)
                    return (HookResult)4;
                call.WriteShot(stats);
                return HookResult.Continue;
            }
            finally { dispatchingShot.Value = false; }
        });
    }

    private static nint Method(string type, string method, int count)
    {
        nint result = FindMethod(FindType("Terraria", type), method, count);
        return result != 0 ? result : throw new MissingMethodException(type, method);
    }

    private static bool Overrides<T>(T instance, string name) =>
        instance!.GetType().GetMethods().Any(method =>
            method.Name == name && method.DeclaringType != typeof(T));

    private static void BindItem(GlobalItem global)
    {
        if (Overrides(global, nameof(GlobalItem.CanUseItem)))
            global.Mod.HookPrefix(Method("Player", "ItemCheck_CanUse", 2), call =>
                global.CanUseItem(new(call.GetObject(0)), new(call.Instance))
                    ? HookResult.Continue : HookResult.ReturnFalse);

        if (Overrides(global, nameof(GlobalItem.UseItem)))
            foreach (int count in new[] { 1, 2 })
                AddPostfix(global.Mod, Method("Player", "ApplyItemTime", count),
                    (HookArguments call) => global.UseItem(new(call.GetObject(0)), new(call.Instance)));
    }

    private static void BindProjectile(GlobalProjectile global)
    {
        Mod mod = global.Mod;
        if (Overrides(global, nameof(GlobalProjectile.PreAI)))
            mod.HookPrefix(Method("Projectile", "AI", 0), instance => global.PreAI(new(instance)));
        if (Overrides(global, nameof(GlobalProjectile.PostAI)))
            mod.HookPostfix(Method("Projectile", "AI", 0), instance => global.PostAI(new(instance)));
        if (Overrides(global, nameof(GlobalProjectile.PreDraw)))
            mod.HookPrefix(Method("Main", "DrawProjDirect", 2), call =>
                global.PreDraw(new(call.GetObject(0))) ? HookResult.Continue : HookResult.SkipVoid);
        if (Overrides(global, nameof(GlobalProjectile.PostDraw)))
            AddPostfix(mod, Method("Main", "DrawProjDirect", 2),
                (HookArguments call) => global.PostDraw(new(call.GetObject(0))));

        bool npc = Overrides(global, nameof(GlobalProjectile.OnHitNPC));
        bool player = Overrides(global, nameof(GlobalProjectile.OnHitPlayer));
        if (!npc && !player)
            return;

        // 命中方法也用于近战和其他伤害，只有弹幕 Damage 作用域内才分发。
        var scope = new ThreadLocal<Stack<nint>>(static () => new());
        nint damage = Method("Projectile", "Damage", 0);
        mod.HookPrefix(damage, (Action<nint>)(instance => scope.Value!.Push(instance)));
        mod.HookPostfix(damage, instance => scope.Value!.TryPop(out _));
        if (npc)
            AddPostfix(mod, Method("NPC", "StrikeNPC", 6), (HookArguments call) =>
            {
                if (scope.Value!.TryPeek(out nint projectile) && !call.Get<bool>(4))
                    global.OnHitNPC(new(projectile), new(call.Instance), call.Get<int>(0),
                        call.Get<int>(2), call.Get<bool>(3), call.GetResult<int>());
            });
        if (player)
            AddPostfix(mod, Method("Player", "Hurt", 8), (HookArguments call) =>
            {
                if (scope.Value!.TryPeek(out nint projectile))
                    global.OnHitPlayer(new(projectile), new(call.Instance), call.Get<int>(1),
                        call.Get<int>(2), call.Get<bool>(3), call.Get<bool>(5), call.GetResult<double>());
            });
    }
}
