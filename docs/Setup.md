<!-- SPDX-License-Identifier: MIT -->

# 安装环境

- 一款C# IDE(例如Microsoft Visual Studio, Jetbrains Rider)
- 开发电脑安装 [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0)，用 `dotnet --list-sdks` 确认已安装 11.x。
- 使用 Android arm64 设备，通过 TEFManager 安装并启用 TEFKernel 和 CSharpLoader。

## 新建Mod项目
以 JetBrains Rider 为例：
1. 新建解决方案
2. 管理模板，然后安装本仓库中的模板(templates/tefmod)
3. 点开高级设置，设置Mod包名
3. 创建该模板的项目


## 编译和打包

在 IDE 里点 **构建**, 构建结束后会自动在 `dist/` 生成Mod包

## 手动创建 Mod 类库

（不想用模板时）创建 Mod 类库：

```bash
dotnet new classlib -n WoodCharm -f net11.0
```

获取 `TEF.ModLoader.dll`。从 CSharpLoader 源码构建后，可在 `build/managed/` 找到它。把 DLL 放到 Mod 项目的 `sdk/`，在 `.csproj` 的 `<Project>` 内添加以下内容：

```xml
<PropertyGroup>
  <AssemblyName>example.woodcharm</AssemblyName>
</PropertyGroup>
<ItemGroup>
  <Reference Include="TEF.ModLoader">
    <HintPath>sdk/TEF.ModLoader.dll</HintPath>
    <Private>false</Private>
  </Reference>
</ItemGroup>
```

`AssemblyName` 使用 Mod ID。运行时由加载器提供 SDK。

下一步：[编写代码](Coding.md)。
