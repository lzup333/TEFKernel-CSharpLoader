// SPDX-License-Identifier: MIT

using System.Runtime.InteropServices;

namespace Terraria.ModLoader;

public static unsafe partial class Patch
{
    internal static bool BindCustomSound(nint style, nint audio) => Call(54, style, audio) != 0;
    /// <summary>设置游戏对象的音效字段。传入原版音效引用或 0。</summary>
    public static bool ApplySoundReference(nint field, nint instance, nint sound)
    {
        nint* data = stackalloc nint[] { instance, sound };
        return Call(51, field, (nint)data) != 0;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PcmRequest
    {
        public byte* Samples;
        public int Bytes, Rate, Channels;
    }

    internal static nint RegisterPcm(byte[] samples, int rate, int channels)
    {
        fixed (byte* pcm = samples)
        {
            var request = new PcmRequest { Samples = pcm, Bytes = samples.Length, Rate = rate, Channels = channels };
            return Call(52, data: (nint)(&request));
        }
    }

    internal static int PlayPcm(nint sound, System.Numerics.Vector2? position, float volume, float pitch)
    {
        if (!float.IsFinite(volume) || volume < 0 || volume > 1 || !float.IsFinite(pitch) || pitch <= 0)
            throw new ArgumentOutOfRangeException(nameof(volume), "需要有效的音量与播放速率");
        float* data = stackalloc float[] { volume, pitch, position?.X ?? 0, position?.Y ?? 0 };
        return (int)Call(53, sound, (nint)data, position.HasValue ? 1 : 0);
    }
    /// <summary>取得游戏方法的原生入口。调用方须匹配平台 ABI 和隐藏参数。</summary>
    public static nint GetMethodPointer(nint method) => Call(49, method);

    public static System.Numerics.Vector3 GetProjectileAI(nint projectile)
    {
        System.Numerics.Vector3 value = default;
        if (Call(43, projectile, (nint)(&value)) == 0)
            throw new InvalidOperationException("无法读取弹幕 AI 槽");
        return value;
    }

    public static void SetProjectileAI(nint projectile, System.Numerics.Vector3 value)
    {
        if (Call(43, projectile, (nint)(&value), 1) == 0)
            throw new InvalidOperationException("无法写入弹幕 AI 槽");
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct GlowRequest
    {
        public System.Numerics.Vector2 Center;
        public float Rotation, Scale, Intensity;
        public int Frame, Frames;
        public float Visible;
        public int FromBottom;
        public int Columns, Column, Flip;
    }

    public static bool DrawProjectileSlice(int textureId, System.Numerics.Vector2 bottom,
        int frame, int frames, float rotation, float visible, bool fromBottom,
        int columns = 1, int column = 0, bool flip = false)
    {
        if (columns <= 0 || (uint)column >= (uint)columns)
            return false;
        var request = new GlowRequest
        {
            Center = bottom, Frame = frame, Frames = frames, Rotation = rotation, Scale = 1f,
            Visible = Math.Clamp(visible, 0f, 1f), FromBottom = fromBottom ? 1 : 0,
            Intensity = 1f, Columns = columns, Column = column, Flip = flip ? 1 : 0
        };
        return Call(47, 0, (nint)(&request), textureId) != 0;
    }

    // 仅在游戏的弹幕绘制批次中调用，使用预乘 Alpha 叠加发光。
    public static bool DrawProjectileGlow(int textureId, System.Numerics.Vector2 center,
        int frame, int frames, float rotation, float scale, float intensity)
    {
        if (!float.IsFinite(intensity))
            return false;
        var request = new GlowRequest
        {
            Center = center, Rotation = rotation, Scale = scale,
            Intensity = Math.Clamp(intensity, 0f, 1f), Frame = frame, Frames = frames
        };
        return Call(42, 0, (nint)(&request), textureId) != 0;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DustRequest
    {
        public System.Numerics.Vector2 Position;
        public int Width, Height, Type;
        public System.Numerics.Vector2 Velocity;
        public int Alpha;
        public float Scale;
    }

    public static nint SpawnDust(System.Numerics.Vector2 position, int width, int height, int type,
        System.Numerics.Vector2 velocity, float scale = 1f, int alpha = 0)
    {
        var request = new DustRequest
        {
            Position = position,
            Width = width,
            Height = height,
            Type = type,
            Velocity = velocity,
            Alpha = alpha,
            Scale = scale
        };
        return Call(41, 0, (nint)(&request));
    }

    public static System.Numerics.Vector2 GetVector2(nint field, nint instance = 0) =>
        AccessVector2(39, field, instance, default);

    public static void SetVector2(nint field, nint instance, System.Numerics.Vector2 value) =>
        AccessVector2(40, field, instance, value);

    private static System.Numerics.Vector2 AccessVector2(
        int operation, nint field, nint instance, System.Numerics.Vector2 value)
    {
        nint* data = stackalloc nint[] { instance, (nint)(&value) };
        if (Call(operation, field, (nint)data) == 0)
            throw new ArgumentException("字段必须是游戏的 Vector2", nameof(field));
        return value;
    }

    public static nint GetFieldType(nint field) => Call(17, field);

    public static nint MakeGenericType(nint definition, params nint[] typeArguments)
    {
        ArgumentNullException.ThrowIfNull(typeArguments);
        if (typeArguments.Length == 0 || Array.IndexOf(typeArguments, (nint)0) >= 0)
            throw new ArgumentException("需要有效的泛型参数类型", nameof(typeArguments));
        fixed (nint* types = typeArguments)
            return Call(32, definition, (nint)types, typeArguments.Length);
    }

    public static nint GetObject(nint field, nint instance = 0)
    {
        nint* access = stackalloc nint[] { instance, 0 };
        if (Call(21, field, (nint)access) == 0)
            throw new ArgumentException("字段必须是游戏对象引用", nameof(field));
        return access[1];
    }

    public static nint InvokeObject(nint method, nint instance = 0, params Scalar[] arguments) =>
        (nint)InvokeCore(method, instance, 13, arguments);

    /// <summary>分配游戏对象并调用无参构造函数。</summary>
    public static ObjectReference CreateObject(nint type) =>
        CreateObject(type, FindMethod(type, ".ctor", 0));

    public static ObjectReference CreateObject(nint type, nint constructor, params Scalar[] arguments)
    {
        if (constructor == 0)
            throw new ArgumentException("找不到构造函数", nameof(constructor));
        var reference = KeepAlive(Call(18, type));
        try
        {
            InvokeVoid(constructor, reference.Handle, arguments);
            return reference;
        }
        catch
        {
            reference.Dispose();
            throw;
        }
    }

    public static ObjectReference CreateString(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (value.Contains('\0'))
            throw new ArgumentException("字符串不能包含空字符", nameof(value));
        return KeepAlive(Lookup(22, 0, value));
    }

    public static string? ReadString(nint value)
    {
        if (value == 0)
            return null;
        nint utf8 = Call(23, value);
        if (utf8 == 0)
            throw new InvalidOperationException("无法读取游戏字符串");
        try { return Marshal.PtrToStringUTF8(utf8); }
        finally { Call(24, data: utf8); }
    }

    /// <summary>建立游戏 GC 强引用，使用完后应在游戏线程释放。</summary>
    public static ObjectReference KeepAlive(nint value)
    {
        nint root = Call(19, value);
        if (root == 0)
            throw new ArgumentException("无法保留游戏对象", nameof(value));
        return new ObjectReference(value, root);
    }

    public sealed class ObjectReference : IDisposable
    {
        private readonly nint handle;
        private nint root;

        internal ObjectReference(nint handle, nint root)
        {
            this.handle = handle;
            this.root = root;
        }

        public nint Handle => root != 0 ? handle :
            throw new ObjectDisposedException(nameof(ObjectReference));

        public void Dispose()
        {
            nint token = Interlocked.Exchange(ref root, 0);
            if (token != 0)
                Call(20, token);
        }
    }

    public static ObjectReference CreateArray<T>(int length) where T : unmanaged
    {
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        nint element = Call(28, value: Scalar.TypeOf<T>());
        return KeepAlive(Call(29, element, value: length));
    }

    public static int GetArrayLength(nint array)
    {
        int length = checked((int)Call(25, array));
        return length >= 0 ? length : throw new ArgumentException("无法读取游戏数组", nameof(array));
    }

    public static T GetArrayElement<T>(nint array, int index) where T : unmanaged =>
        ArrayAccess(26, array, index, default(T), Scalar.TypeOf<T>());

    public static nint GetArrayObject(nint array, int index)
    {
        if ((uint)index >= (uint)GetArrayLength(array))
            throw new ArgumentOutOfRangeException(nameof(index));
        nint type = FindType("System", "Array");
        nint method = FindMethod(type, "GetValue", [FindType("System", "Int32")]);
        return InvokeObject(method, array, Scalar.From(index));
    }

    public static void SetArrayElement<T>(nint array, int index, T value) where T : unmanaged =>
        ArrayAccess(27, array, index, value, Scalar.TypeOf<T>());

    [StructLayout(LayoutKind.Sequential)]
    private struct ArrayElement
    {
        public void* Value;
        public int Type;
    }

    private static T ArrayAccess<T>(int operation, nint array, int index, T value, int type)
        where T : unmanaged
    {
        if ((uint)index >= (uint)GetArrayLength(array))
            throw new ArgumentOutOfRangeException(nameof(index));
        var access = new ArrayElement { Value = &value, Type = type };
        if (Call(operation, array, (nint)(&access), index) == 0)
            throw new ArgumentException("数组元素类型不匹配", nameof(array));
        return value;
    }

    public static int GetCollectionCount(nint type, nint collection) =>
        Invoke<int>(FindMethod(type, "get_Count", 0), collection);

    public static T GetListElement<T>(nint type, nint list, int index) where T : unmanaged
    {
        if ((uint)index >= (uint)GetCollectionCount(type, list))
            throw new ArgumentOutOfRangeException(nameof(index));
        return Invoke<T>(FindMethod(type, "get_Item", 1), list, Scalar.From(index));
    }

    public static void SetListElement<T>(nint type, nint list, int index, T value) where T : unmanaged
    {
        if ((uint)index >= (uint)GetCollectionCount(type, list))
            throw new ArgumentOutOfRangeException(nameof(index));
        InvokeVoid(FindMethod(type, "set_Item", 2), list, Scalar.From(index), Scalar.From(value));
    }

    public static void AddListElement(nint type, nint list, Scalar value) =>
        InvokeVoid(FindMethod(type, "Add", 1), list, value);

    public static nint GetListObject(nint type, nint list, int index)
    {
        if ((uint)index >= (uint)GetCollectionCount(type, list))
            throw new ArgumentOutOfRangeException(nameof(index));
        return InvokeObject(FindMethod(type, "get_Item", 1), list, Scalar.From(index));
    }

    public static bool TryGetDictionaryValue<T>(nint type, nint dictionary, Scalar key, out T value)
        where T : unmanaged
    {
        value = default;
        if (!Invoke<bool>(FindMethod(type, "ContainsKey", 1), dictionary, key))
            return false;
        value = Invoke<T>(FindMethod(type, "get_Item", 1), dictionary, key);
        return true;
    }

    public static void SetDictionaryValue(nint type, nint dictionary, Scalar key, Scalar value) =>
        InvokeVoid(FindMethod(type, "set_Item", 2), dictionary, key, value);

    public static bool TryGetDictionaryObject(nint type, nint dictionary, Scalar key, out nint value)
    {
        value = 0;
        if (!Invoke<bool>(FindMethod(type, "ContainsKey", 1), dictionary, key))
            return false;
        value = InvokeObject(FindMethod(type, "get_Item", 1), dictionary, key);
        return true;
    }
}
