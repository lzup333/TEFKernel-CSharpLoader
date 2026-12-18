// SPDX-License-Identifier: MIT

using System.Runtime.InteropServices;

namespace Terraria.ModLoader;

/// <summary>访问游戏的 IL2CPP 类型。实例句柄只能在其有效期内使用。</summary>
public static unsafe partial class Patch
{
    internal static nint Bridge { get; set; }
    private static readonly object HookLock = new();
    private sealed record Hook(Mod Owner, Action<nint>? Postfix, Func<nint, bool>? Prefix,
                               HookHandler? WithArguments = null, HookObserver? After = null);
    private static readonly Dictionary<nint, List<Hook>> Hooks = [];

    internal static void AddPostfix(Mod owner, nint method, Action<nint> callback)
    {
        ArgumentNullException.ThrowIfNull(callback);
        AddHook(method, new Hook(owner, callback, null));
    }

    internal static void AddPostfix(Mod owner, nint method, HookObserver callback) =>
        AddHook(method, new Hook(owner, null, null, After: callback));

    internal static void AddPrefix(Mod owner, nint method, Func<nint, bool> callback, bool canSkip)
    {
        ArgumentNullException.ThrowIfNull(callback);
        if (canSkip && Call(31, method) == 0)
            throw new ArgumentException("可跳过的前置钩子需要 void 方法", nameof(method));
        AddHook(method, new Hook(owner, null, callback));
    }

    internal static void AddPrefix(Mod owner, nint method, HookHandler callback)
    {
        ArgumentNullException.ThrowIfNull(callback);
        AddHook(method, new Hook(owner, null, null, callback));
    }

    private static void AddHook(nint method, Hook hook)
    {
        lock (HookLock)
        {
            if (!Hooks.TryGetValue(method, out var callbacks))
            {
                if (Call(7, method, (nint)(delegate* unmanaged[Cdecl]<nint, nint, int, nint, nint, nint, int>)&Dispatch) == 0)
                    throw new InvalidOperationException("无法安装 PatchLib 钩子");
                Hooks.Add(method, callbacks = []);
            }
            callbacks.Add(hook);
        }
    }

    internal static void RemoveHooks(Mod owner)
    {
        lock (HookLock)
        {
            foreach (nint method in Hooks.Keys.ToArray())
            {
                List<Hook> callbacks = Hooks[method];
                callbacks.RemoveAll(entry => ReferenceEquals(entry.Owner, owner));
                if (callbacks.Count != 0)
                    continue;
                Call(8, method);
                Hooks.Remove(method);
            }
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvCdecl)])]
    private static int Dispatch(nint method, nint instance, int before, nint arguments, nint signature, nint result)
    {
        bool skip = false;
        bool cancelShot = false;
        try
        {
            Hook[] pending;
            lock (HookLock)
            {
                if (!Hooks.TryGetValue(method, out var callbacks))
                    return 0;
                pending = callbacks.ToArray();
            }
            foreach (Hook hook in pending)
            {
                try
                {
                    if (before != 0)
                    {
                        HookResult decision = hook.WithArguments is { } callback
                            ? callback(new HookArguments(instance, arguments, signature))
                            : HookResult.Continue;
                        if (decision is HookResult.ReturnFalse or HookResult.ReturnTrue)
                            return (int)decision;
                        cancelShot |= (int)decision == 4;
                        skip |= decision == HookResult.SkipVoid;
                        skip |= hook.Prefix?.Invoke(instance) == false;
                    }
                    else
                    {
                        hook.Postfix?.Invoke(instance);
                        hook.After?.Invoke(new HookArguments(instance, arguments, signature, result));
                    }
                }
                catch (Exception error)
                {
                    Console.Error.WriteLine(error);
                }
            }
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
        }
        return cancelShot ? 4 : skip ? 1 : 0;
    }

    public enum HookResult { Continue, SkipVoid, ReturnFalse, ReturnTrue }

    public delegate HookResult HookHandler(HookArguments arguments);
    internal delegate void HookObserver(HookArguments arguments);

    public readonly ref struct HookArguments
    {
        private readonly nint arguments;
        private readonly nint signature;
        private readonly nint result;
        public nint Instance { get; }

        internal HookArguments(nint instance, nint arguments, nint signature, nint result = 0)
        {
            Instance = instance;
            this.arguments = arguments;
            this.signature = signature;
            this.result = result;
        }

        internal T GetResult<T>() where T : unmanaged
        {
            T value = default;
            nint* request = stackalloc nint[] { result, (nint)(&value) };
            if (Call(50, signature, (nint)request, Scalar.TypeOf<T>()) == 0)
                throw new InvalidOperationException("钩子返回值类型不匹配");
            return value;
        }

        internal nint GetObjectResult()
        {
            nint value = 0;
            nint* request = stackalloc nint[] { result, (nint)(&value) };
            return Call(50, signature, (nint)request, 13) != 0 ? value : 0;
        }

        private T Read<T>(int index, int type) where T : unmanaged
        {
            T value = default;
            nint* request = stackalloc nint[] { arguments, (nint)(&value), type };
            if (Call(38, signature, (nint)request, index) == 0)
                throw new ArgumentException("钩子参数索引或类型不匹配", nameof(index));
            return value;
        }

        public T Get<T>(int index) where T : unmanaged => Read<T>(index, Scalar.TypeOf<T>());
        public nint GetObject(int index) => Read<nint>(index, 13);

        internal void WriteShot(ShotStats stats)
        {
            nint* data = stackalloc nint[] { arguments, (nint)(&stats) };
            if (Call(55, signature, (nint)data) == 0)
                throw new InvalidOperationException("弹幕发射参数签名不匹配");
        }
    }

    private static nint Call(int operation, nint handle = 0, nint data = 0, int value = 0)
    {
        if (Bridge == 0)
            throw new InvalidOperationException("PatchLib 尚未初始化");
        return ((delegate* unmanaged[Cdecl]<int, nint, nint, int, nint>)Bridge)(
            operation, handle, data, value);
    }

    private static nint Lookup(int operation, nint handle, string name, int value = 0)
    {
        byte[] utf8 = System.Text.Encoding.UTF8.GetBytes(name + "\0");
        fixed (byte* pointer = utf8)
            return Call(operation, handle, (nint)pointer, value);
    }

    public static nint FindType(string @namespace, string name)
    {
        byte[] utf8 = System.Text.Encoding.UTF8.GetBytes(@namespace + "\0");
        fixed (byte* pointer = utf8)
            return Lookup(0, (nint)pointer, name);
    }

    public static nint FindField(nint type, string name) => Lookup(1, type, name);
    public static nint FindNestedType(nint type, string name) => Lookup(15, type, name);
    public static nint FindBaseType(nint type) => Call(16, type);
    public static nint FindMethod(nint type, string name, int parameterCount) =>
        Lookup(2, type, name, parameterCount);

    /// <summary>根据实际参数类型选择重载，每个参数传入 FindType 的结果。</summary>
    public static nint FindMethod(nint type, string name, ReadOnlySpan<nint> parameterTypes)
    {
        byte[] utf8 = System.Text.Encoding.UTF8.GetBytes(name + "\0");
        fixed (byte* method = utf8)
        fixed (nint* parameters = parameterTypes)
        {
            var lookup = new MethodLookup { Name = method, Parameters = parameters };
            return Call(14, type, (nint)(&lookup), parameterTypes.Length);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MethodLookup
    {
        public byte* Name;
        public nint* Parameters;
    }

    internal static int BuffOperation(int operation, nint content, nint player,
                                      int time = 0, nint source = 0)
    {
        nint* arguments = stackalloc nint[] { player, source };
        return (int)Call(operation, content, (nint)arguments, time);
    }

    internal static int SpawnNpc(nint content, float x, float y)
    {
        float* position = stackalloc float[] { x, y };
        return (int)Call(13, content, (nint)position);
    }

    internal static int DropNpcItem(int item, float x, float y, int stack)
    {
        float* position = stackalloc float[] { x, y };
        return (int)Call(37, item, (nint)position, stack);
    }

    internal static bool TileContainer(int operation, nint tile, Span<int> arguments)
    {
        fixed (int* data = arguments)
            return Call(operation, tile, (nint)data) != 0;
    }

    /// <summary>调用不接受参数且没有返回值的游戏方法。</summary>
    public static bool TryInvokeVoid(nint method, nint instance = 0) =>
        Call(6, method, instance) != 0;

    /// <summary>调用返回标量的方法。参数与返回类型必须和游戏签名一致。</summary>
    public static T Invoke<T>(nint method, nint instance = 0, params Scalar[] arguments)
        where T : unmanaged
    {
        ulong result = InvokeCore(method, instance, Scalar.TypeOf<T>(), arguments);
        return *(T*)&result;
    }

    /// <summary>调用返回 void 的方法，可传入标量参数。</summary>
    public static void InvokeVoid(nint method, nint instance = 0, params Scalar[] arguments) =>
        InvokeCore(method, instance, 0, arguments);

    [StructLayout(LayoutKind.Sequential)]
    public readonly struct Scalar
    {
        private readonly ulong bits;
        private readonly int type;

        private Scalar(ulong bits, int type)
        {
            this.bits = bits;
            this.type = type;
        }

        public static Scalar From<T>(T value) where T : unmanaged
        {
            int type = TypeOf<T>();
            ulong bits = 0;
            *(T*)&bits = value;
            return new Scalar(bits, type);
        }

        internal static int TypeOf<T>() where T : unmanaged
        {
            Type type = typeof(T);
            if (type == typeof(sbyte)) return 1;
            if (type == typeof(short)) return 2;
            if (type == typeof(int)) return 3;
            if (type == typeof(long)) return 4;
            if (type == typeof(byte)) return 5;
            if (type == typeof(ushort)) return 6;
            if (type == typeof(uint)) return 7;
            if (type == typeof(ulong)) return 8;
            if (type == typeof(bool)) return 9;
            if (type == typeof(float)) return 10;
            if (type == typeof(double)) return 11;
            if (type == typeof(char)) return 14;
            throw new NotSupportedException($"不支持的 PatchLib 标量类型：{type.Name}");
        }

        public static Scalar FromObject(nint value) => new((ulong)value, 13);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Invocation
    {
        public nint Instance;
        public Scalar* Arguments;
        public fixed ulong Result[2];
        public int Count;
        public int ReturnType;
    }

    private static ulong InvokeCore(nint method, nint instance, int returnType, Scalar[] arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        if (arguments.Length > 16)
            throw new ArgumentException("最多支持 16 个参数", nameof(arguments));
        fixed (Scalar* data = arguments)
        {
            var call = new Invocation
            {
                Instance = instance,
                Arguments = data,
                Count = arguments.Length,
                ReturnType = returnType
            };
            if (Call(9, method, (nint)(&call)) == 0)
                throw new ArgumentException("方法签名或实例句柄无效", nameof(method));
            return call.Result[0];
        }
    }

    public static T GetField<T>(nint field, nint instance = 0) where T : unmanaged =>
        Transfer(3, field, instance, Scalar.TypeOf<T>(), default(T));

    public static void SetField<T>(nint field, nint instance, T value) where T : unmanaged =>
        Transfer(4, field, instance, Scalar.TypeOf<T>(), value);

    public static int GetInt32(nint field, nint instance = 0) =>
        GetField<int>(field, instance);

    public static void SetInt32(nint field, nint instance, int value) =>
        Transfer(4, field, instance, 3, value);

    public static float GetSingle(nint field, nint instance = 0) =>
        Transfer(3, field, instance, 10, 0f);

    public static void SetSingle(nint field, nint instance, float value) =>
        Transfer(4, field, instance, 10, value);

    public static double GetDouble(nint field, nint instance = 0) =>
        Transfer(3, field, instance, 11, 0d);

    public static void SetDouble(nint field, nint instance, double value) =>
        Transfer(4, field, instance, 11, value);

    public static bool GetBoolean(nint field, nint instance = 0) =>
        Transfer(3, field, instance, 9, (byte)0) != 0;

    public static void SetBoolean(nint field, nint instance, bool value) =>
        Transfer(4, field, instance, 9, (byte)(value ? 1 : 0));

    internal static int ReadContentId(nint registration) => (int)Call(5, registration);

    [StructLayout(LayoutKind.Sequential)]
    private struct FieldAccess
    {
        public nint Instance;
        public nint Value;
    }

    // 类型编号来自 TEFKernel 的 patch_type_t。
    private static T Transfer<T>(int operation, nint field, nint instance, int type, T value)
        where T : unmanaged
    {
        var access = new FieldAccess { Instance = instance, Value = (nint)(&value) };
        if (Call(operation, field, (nint)(&access), type) == 0)
            throw new ArgumentException("字段类型或实例句柄无效", nameof(field));
        return value;
    }
}
