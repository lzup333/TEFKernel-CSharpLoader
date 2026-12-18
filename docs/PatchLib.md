<!-- SPDX-License-Identifier: MIT -->

# PatchLib · 游戏接口

用 `Patch.FindType`、`FindNestedType`、`FindBaseType`、`FindField` 和 `FindMethod` 查找类型和成员，未找到时返回 `0`。

用 `GetField<T>` 和 `SetField<T>` 读写字段。用 `Invoke<T>` 或 `InvokeVoid` 调用方法，参数用 `Patch.Scalar.From(value)` 包装。支持 8、16、32、64 位整数、`bool`、`float` 和 `double`，类型要与游戏签名一致。访问静态成员时将实例传为 `0`。

在 `Mod` 子类中注册后置钩子：

```csharp
public override void Load()
{
    nint player = Patch.FindType("Terraria", "Player");
    nint reset = Patch.FindMethod(player, "ResetEffects", 0);
    nint mana = Patch.FindField(player, "statMana");
    if (reset != 0 && mana != 0)
        HookPostfix(reset, instance => Patch.SetField(mana, instance, 20));
}
```

后置钩子随 Mod 卸载。回调传入的游戏实例仅在回调期间有效，静态方法收到 `0`。请在游戏线程访问游戏对象。

前置钩子用 `HookPrefix(method, instance => ...)`。无返回值回调会继续执行原方法。对于 `void` 方法，也可以传入返回 `bool` 的回调，返回 `false` 跳过原方法。

需要读参数时可传入 `Patch.HookHandler`。回调中用 `args.Get<int>(index)` 读取标量，用 `args.GetObject(index)` 读取对象参数。返回 `Continue` 继续执行，`SkipVoid` 跳过 `void` 方法，`ReturnTrue` 或 `ReturnFalse` 替换 `bool` 方法的结果。

**C# 和原生前置钩子的布尔约定相反。** C# 的 `HookPrefix` 布尔回调返回 `false` 时跳过原方法，返回 `true` 时允许继续。原生 `patchlib_install_prepost_hook` 的 prefix 返回 `true` 时跳过，返回 `false` 时继续。CSharpLoader 会转换这两种约定。对于 `HookHandler`，`ReturnTrue` 和 `ReturnFalse` 都会跳过原方法，枚举名里的真假是交给游戏调用方的返回值。

同名方法的参数数量相同时，可以按参数类型查找：

```csharp
nint math = Patch.FindType("System", "Math");
nint int32 = Patch.FindType("System", "Int32");
nint abs = Patch.FindMethod(math, "Abs", [int32]);
if (abs != 0)
    Console.WriteLine(Patch.Invoke<int>(abs, 0, Patch.Scalar.From(-5)));
```

## 对象与集合

`GetVector2` 和 `SetVector2` 可读写游戏的 XNA `Vector2` 字段，C# 侧使用 `System.Numerics.Vector2`。

`GetObject` 读取引用字段，`InvokeObject` 调用返回对象的方法。传入游戏对象参数时，用 `Patch.Scalar.FromObject(handle)`。用 `ReadString` 读取游戏字符串。需要跨回调保留对象时，用 `KeepAlive` 并在游戏线程释放。要修改对象内容，可调用游戏对象自己的方法。

```csharp
using var values = Patch.CreateArray<int>(3);
Patch.SetArrayElement(values.Handle, 0, 42);
int first = Patch.GetArrayElement<int>(values.Handle, 0);
```

用 `GetArrayObject` 读取引用元素。操作数组时，泛型参数须与游戏数组的元素类型一致。游戏的 `List<T>` 可用 `GetListElement<T>`、`SetListElement`、`AddListElement`，字典可用 `TryGetDictionaryValue<T>` 和 `SetDictionaryValue`。把 `GetFieldType(field)` 返回的集合类型作为第一个参数。请在游戏线程使用。

[返回代码目录](Coding.md)
