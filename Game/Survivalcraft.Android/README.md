# Android 游戏项目

负责 Android 启动、窗口接入和外部内容导入。项目负责生成 APK 并配置随包资源及联机模组。

## 文件说明

- [`ImportExternalContentActivity.cs`](ImportExternalContentActivity.cs) · 接收来自系统分享或文件关联的内容并转交游戏导入。
- [`MainActivity.cs`](MainActivity.cs) · 启动 Android 游戏 Activity 并衔接原生生命周期、输入和模式。
- [`Signing.keystore`](Signing.keystore) · Android 项目构建使用的签名密钥库。
- [`Survivalcraft.Android.csproj`](Survivalcraft.Android.csproj) · 配置 Android 目标、APK 打包、资源和联机模组。

## 相关入口

- [主 Activity](MainActivity.cs)
- [外部内容导入](ImportExternalContentActivity.cs)
- [项目文件](Survivalcraft.Android.csproj)

## 子目录

- [`Properties/`](Properties/) · Android 应用清单
- [`Resources/`](Resources/) · Android 应用资源
- [`libs/`](libs/) · Android 原生库
