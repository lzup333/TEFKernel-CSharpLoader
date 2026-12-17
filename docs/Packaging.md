<!-- SPDX-License-Identifier: MIT -->

# 打包与安装

在 Mod 项目目录运行 `dotnet build -c Release`，从 `bin/Release/net11.0/` 取出入口 DLL 和所需的托管依赖。以包名 `example.woodcharm` 为例，ZIP 打开后应直接看到这些文件：

```text
Info.json
Manifest.json
csharpmod.json
icon.png
Resources/
├── WoodCharm.png
└── lib/
    └── example.woodcharm.dll
```

## Info.json

填写 TEFManager 列表显示的信息和发布版本。

```json
{
  "pkgId": "example.woodcharm",
  "name": "木护符",
  "author": "你的名字",
  "description": "为游戏添加一个木护符。",
  "version": "1.0.0",
  "versionCode": 1,
  "dependence": [],
  "support": { "android": { "arm64": true } }
}
```

- `pkgId` 是 Mod 的唯一标识。入口 DLL 必须叫 `<pkgId>.dll`。可在项目文件中设置 `<AssemblyName>example.woodcharm</AssemblyName>`。
- `version` 是显示给玩家的版本，`versionCode` 是每次发布时递增的正整数。
- `dependence` 没有额外依赖时填 `[]`，`support` 声明这个包支持 Android arm64。

## Manifest.json

告诉 TEFManager 这个包交给哪个加载器，以及从哪里取入口、资源和图标。

```json
{
  "type": "mod",
  "parentLoader": "lzup333.csharploader",
  "file": "csharpmod.json",
  "resources": "Resources",
  "iconFile": "icon.png"
}
```

前三项可照抄。`resources` 对应 ZIP 里的资源目录，大小写须一致。

**添加图标**时，把 PNG 放在 ZIP 根目录，并用 `iconFile` 填写文件名。它用于 TEFManager 的 Mod 列表。没有图标时，省略 `iconFile` 和 `icon.png`。

## csharpmod.json

```json
{
  "entry": "example.woodcharm.dll",
  "versionCode": 1
}
```

`entry` 填入口 DLL 文件名。当前加载器按包名在 `Resources/lib/` 中查找 DLL，因此这里的文件名也要与 `pkgId` 对应。两个 JSON 的 `versionCode` 要一致。TEFKernel 用 `csharpmod.json` 中的值比对联机双方的 Mod 版本，旧包缺少此字段时按版本 0 处理。

## 资源与安装

- 入口 DLL 和额外的托管依赖放在 `Resources/lib/`。加载器已经提供 `TEF.ModLoader.dll`，打包时可省略。
- 游戏内贴图放在 `Resources/`。例如代码里的 `Texture => "WoodCharm.png"` 对应 `Resources/WoodCharm.png`。可以建子目录，代码中填写相对 `Resources/` 的路径。

把这些文件直接压到 ZIP 根目录。通过 TEFManager 导入并启用 Mod，再重启游戏。
