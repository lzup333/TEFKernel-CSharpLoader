// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Reflection;
using System.Runtime.Loader;
using Terraria.ModLoader;

namespace TEF.CSharpLoader;

/// <summary>管理托管模组的加载上下文和生命周期。</summary>
public sealed class ModHost : IDisposable
{
    private readonly Dictionary<string, LoadedMod> mods = new(StringComparer.Ordinal);
    private readonly WorldEvents worldEvents = new();
    internal Func<ModType, nint>? RegisterContent { get; set; }

    public void Load(string name, string assemblyPath, string privateDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (mods.ContainsKey(name))
            throw new InvalidOperationException($"模组已加载：{name}");

        string path = Path.GetFullPath(assemblyPath);
        var context = new ModLoadContext(path);
        Mod? mod = null;
        try
        {
            Assembly assembly = context.LoadFromAssemblyPath(path);
            Type[] types = assembly.GetTypes();
            Type[] entries = types.Where(t => !t.IsAbstract &&
                typeof(Mod).IsAssignableFrom(t)).ToArray();
            if (entries.Length != 1)
                throw new InvalidOperationException("模组程序集必须包含一个 Mod 入口类");
            mod = (Mod?)Activator.CreateInstance(entries[0])
                ?? throw new InvalidOperationException("无法创建 Mod 入口");
            mod.Name = name;
            mod.Directory = Path.GetFullPath(privateDirectory);
            foreach (Type type in types.Where(t =>
                         !t.IsAbstract && typeof(ModType).IsAssignableFrom(t)))
            {
                var entry = (ModType)Activator.CreateInstance(type)!;
                entry.Mod = mod;
                mod.Content.Add(type, entry);
                ModContent.Register(entry);
            }

            mod.Load();
            // 先建立内容实例，供 SetDefaults 查找同一模组的其他内容。
            foreach (ModType entry in mod.Content.Values)
            {
                entry.SetStaticDefaults();
                entry.SetDefaults();
                if (entry is ModItem item)
                    item.AddRecipes();
            }

            // 完成默认属性和配方配置后再注册内容，减少加载失败时的回滚。
            foreach (ModType entry in mod.Content.Values)
            {
                entry.Registration = (RegisterContent ?? throw new InvalidOperationException(
                    "内容接口尚未连接"))(entry);
            }
            worldEvents.Add(mod, types);
            GlobalEvents.Add(mod, types);
            mods.Add(name, new LoadedMod(context, mod));
        }
        catch
        {
            if (mod is not null)
                worldEvents.Remove(mod);
            try { mod?.Unload(); }
            finally
            {
                if (mod is not null)
                    Release(mod);
                context.Unload();
            }
            throw;
        }
    }

    public bool Unload(string name)
    {
        if (!mods.Remove(name, out LoadedMod? entry)) return false;
        worldEvents.Remove(entry.Instance);
        try { entry.Instance.Unload(); }
        finally
        {
            Release(entry.Instance);
            entry.Context.Unload();
        }
        return true;
    }

    public void Dispose()
    {
        List<Exception> errors = [];
        foreach (string name in mods.Keys.ToArray())
        {
            try { Unload(name); }
            catch (Exception ex) { errors.Add(ex); }
        }
        worldEvents.Dispose();
        if (errors.Count != 0) throw new AggregateException(errors);
    }

    private static void Release(Mod mod)
    {
        Patch.RemoveHooks(mod);
        foreach (ModType content in mod.Content.Values)
        {
            content.Registration = 0;
            ModContent.Unregister(content);
        }
        mod.Content.Clear();
    }

    private sealed record LoadedMod(ModLoadContext Context, Mod Instance);

    private sealed class ModLoadContext(string path) : AssemblyLoadContext(isCollectible: true)
    {
        private readonly string directory = Path.GetDirectoryName(path)!;

        protected override Assembly? Load(AssemblyName name)
        {
            if (name.Name is null || name.Name == typeof(Mod).Assembly.GetName().Name)
                return null;

            // Android 不支持 AssemblyDependencyResolver。托管依赖与入口 DLL 同目录。
            string candidate = Path.Combine(directory, name.Name + ".dll");
            return File.Exists(candidate) ? LoadFromAssemblyPath(candidate) : null;
        }
    }
}
