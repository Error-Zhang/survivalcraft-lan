# 浏览器游戏项目

负责 WebAssembly 项目配置、内容包访问桥接、原生构建和网页发布文件。

## 文件说明

- [`ContentFileBridge.cs`](ContentFileBridge.cs) · 在浏览器端连接内容包访问所需的 JavaScript 和 C# 调用。
- [`GenerateContentInfo.csx`](GenerateContentInfo.csx) · 从内容包读取文件大小并生成浏览器用的 C# 内容信息。
- [`PatchJs.csx`](PatchJs.csx) · 在 WebAssembly 打包后调整生成的 JavaScript 运行时文件。
- [`Survivalcraft.Browser.csproj`](Survivalcraft.Browser.csproj) · 配置 WebAssembly 编译、原生桥接和网页文件部署。
- [`runtimeconfig.template.json`](runtimeconfig.template.json) · 为浏览器目标提供 .NET 运行时配置。

## 相关入口

- [项目文件](Survivalcraft.Browser.csproj)
- [内容文件桥接](ContentFileBridge.cs)

## 子目录

- [`Native/`](Native/README.md) · 浏览器原生桥接
- [`Properties/`](Properties/) · 浏览器调试配置
- [`wwwroot/`](wwwroot/README.md) · 浏览器网页入口
