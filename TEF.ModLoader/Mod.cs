// SPDX-License-Identifier: MIT

using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("TEF.CSharpLoader")]

namespace Terraria.ModLoader;

/// <summary>模组入口。加载器在载入和卸载时调用对应方法。</summary>
public abstract class Mod
{
    internal Dictionary<Type, ModType> Content { get; } = [];

    public string Name { get; internal set; } = string.Empty;
    public string Directory { get; internal set; } = string.Empty;

    public virtual void Load() { }
    public virtual void Unload() { }

    /// <summary>取得本模组的内容实例。</summary>
    public T GetContent<T>() where T : ModType =>
        Content.TryGetValue(typeof(T), out ModType? content) ? (T)content :
            throw new KeyNotFoundException($"找不到模组内容：{typeof(T).Name}");

    /// <summary>在游戏方法执行后运行回调，卸载 Mod 时自动注销。</summary>
    public void HookPostfix(nint method, Action<nint> callback) =>
        Patch.AddPostfix(this, method, callback);

    /// <summary>运行原方法之前调用。返回 false 可跳过 void 方法。</summary>
    public void HookPrefix(nint method, Func<nint, bool> callback) =>
        Patch.AddPrefix(this, method, callback, canSkip: true);

    public void HookPrefix(nint method, Patch.HookHandler callback) =>
        Patch.AddPrefix(this, method, callback);

    public void HookPrefix(nint method, Action<nint> callback)
    {
        ArgumentNullException.ThrowIfNull(callback);
        Patch.AddPrefix(this, method, instance =>
        {
            callback(instance);
            return true;
        }, canSkip: false);
    }
}
