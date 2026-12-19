# CSharpLoader

**用 C# 写 TEFKernel Mod，tML-Style Mod编写风格**

CSharpLoader 是面向 Android arm64 的 TEFKernel 模组加载器。

## 示例Mod

```csharp
using Terraria.ModLoader;

public sealed class MyMod : Mod
{
    public override void Load() { }
    public override void Unload() { }
}

public sealed class ExampleItem : ModItem
{
    public override void SetDefaults()
    {
        Item.width = 24;
        Item.height = 24;
        Item.damage = 12;
    }
}
```

开发指南见 [编写 Mod](docs/Modding.md)。

## 新建 Mod 项目

在 Rider 里直接新建，或用 `dotnet new` 生成（无需手改模板名）：

```bash
dotnet new install ./templates/tefmod
dotnet new tefmod -n WoodCharm -o WoodCharm --pkgId yourname.woodcharm
cd WoodCharm && dotnet build -c Release   # 自动在 dist/ 生成可安装 zip
```

详见 [docs/Setup.md](docs/Setup.md)。

## 构建

```bash
bash build.sh --package
```

需要 .NET 11 SDK、CMake、Linux版的 `TEFKERNEL_LIB` 和 `ANDROID_NDK_HOME`。构建输出位于 `dist`。
Windows 用户建议使用 `WSL` 或 `Github Workflow` 进行构建

## 许可证

CSharpLoader 的原生加载器、托管宿主和构建工具采用 [AGPL-3.0-or-later](LICENSE)。
Mod 作者使用的 SDK 和开发指南采用 [MIT](TEF.ModLoader/LICENSE)。
随附依赖保留各自的许可，见 [第三方组件与致谢](THIRD_PARTY_NOTICES.md)。
