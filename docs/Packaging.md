<!-- SPDX-License-Identifier: MIT -->

# 打包与安装

在 Mod 项目目录运行 `dotnet build -c Release`，从 `bin/Release/net11.0/` 取出入口 DLL 和所需的托管依赖。

```text
Info.json
Manifest.json
csharpmod.json
Resources/
├── WoodCharm.png
└── lib/
    └── example.woodcharm.dll
```

- `Info.json` 中的 `pkgId` 与入口 DLL 的文件名一致，例如 `example.woodcharm`。
- `Manifest.json` 使用 `type: Mod`、`parentLoader: lzup333.csharploader`、`file: csharpmod.json` 和 `resources: Resources`。
- 自己的托管依赖放入 `Resources/lib/`。SDK 由加载器提供，无需放入 ZIP。

将三个清单和 `Resources/` 放在 ZIP 根目录。通过 TEFManager 导入后启用 Mod，再重启游戏。
