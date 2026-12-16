# 第三方组件与致谢

CSharpLoader 的原生加载器、托管宿主和构建工具采用 [AGPL-3.0-or-later](LICENSE)。
Mod 作者使用的 `TEF.ModLoader` SDK 和开发指南采用 [MIT](TEF.ModLoader/LICENSE)。安装包中的 SDK 许可位于 `LICENSES/TEF.ModLoader-MIT.txt`。第三方文件保留上游的版权声明和许可。

## 使用清单

| 组件 | 用途 | 许可与声明 |
| --- | --- | --- |
| [TEFKernel](https://github.com/eternalfuture-e38299/TEFKernel) | ModLoader ABI、PatchLib 和内容 API。宿主平台内核库另用于生成 TEFPKG | `includes/tefkernel/` 中的文件按各自文件头授权。带 MIT 文件头的接口见 [MIT 声明](LICENSES/TEFKernel-MIT.txt)。随源码提供的 `tefpackage/tefpkg.h` 和 `tefstd/log.h` 采用 [AGPL-3.0-or-later](LICENSES/TEFKernel-AGPL-3.0.txt)，版权归 eternalfuture-e38299 |
| [stb_image 2.30](https://github.com/nothings/stb/blob/master/stb_image.h) | 解码 Mod 的 PNG 贴图，编入原生加载器 | 采用上游提供的 MIT 选项，见 [stb_image 许可证](LICENSES/stb_image.txt) |
| [Microsoft.NETCore.App.Runtime.android-arm64 11.0.1](https://www.nuget.org/packages/Microsoft.NETCore.App.Runtime.android-arm64/11.0.1) | CoreCLR、JIT、基础类库及原生依赖 | .NET Foundation and Contributors，MIT。安装包附上游原件 `LICENSES/dotnet-android/LICENSE.txt` 和 `ThirdPartyNotices.txt` |
| [.NET 11.0.1 Linux Bionic arm64](https://builds.dotnet.microsoft.com/dotnet/release-metadata/11.0/releases.json) | `dotnet`、`hostfxr`、`hostpolicy` 宿主组件 | .NET Foundation and Contributors，MIT。安装包附上游原件 `LICENSES/dotnet-bionic/LICENSE.txt` 和 `ThirdPartyNotices.txt` |
| [Android NDK / LLVM](https://developer.android.com/ndk) | 构建原生库，并提供静态链接的 C++ 运行库 | 安装包附所用 NDK 的 `LICENSES/android-ndk/NOTICE.toolchain`，其中包含 LLVM、libc++ 与 libc++abi 的授权和例外条款 |

## 致谢

- 感谢 eternalfuture-e38299 和 TEFKernel 贡献者提供内核及公开接口。
- 感谢 LuaLoader 项目提供 TEFPKG 打包和 Mod 开发接口的参考。
- 感谢 xiaoyu1878107721 的早期 CSharpLoader 提供 Android 托管启动经验。
- 感谢 tModLoader 社区，其内容类和配方写法启发了 C# API。
