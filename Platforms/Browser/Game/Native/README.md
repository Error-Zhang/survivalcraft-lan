# 浏览器原生桥接

包含 Emscripten 侧的 EGL、OpenAL、WebAssembly 文件系统及相关互操作代码。

## 文件说明

- [`emscripten.c`](emscripten.c) · 为托管游戏代码提供 Emscripten 侧的原生互操作入口。
- [`libEGL.c`](libEGL.c) · 为 WebAssembly 构建暴露 EGL 图形接口。
- [`openal32.c`](openal32.c) · 为 WebAssembly 构建暴露 OpenAL 音频接口。
- [`wasmfsHelper.c`](wasmfsHelper.c) · 处理 WebAssembly 文件系统的原生互操作。

## 相关入口

- [文件系统桥接](wasmfsHelper.c)
