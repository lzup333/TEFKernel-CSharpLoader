using System.Runtime.InteropServices;

namespace Terraria.ModLoader;

public static unsafe partial class Patch
{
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
    public static ObjectReference CreateObject(nint type)
    {
        nint constructor = FindMethod(type, ".ctor", 0);
        if (constructor == 0)
            throw new ArgumentException("找不到无参构造函数", nameof(type));
        var reference = KeepAlive(Call(18, type));
        try
        {
            InvokeVoid(constructor, reference.Handle);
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
