# iOS 游戏项目

负责 iOS 应用生命周期、游戏视图、触摸输入和发布配置。图标素材位于 `Assets.xcassets/AppIcon.appiconset`，由其中的 `Contents.json` 声明。

## 文件说明

- [`AppDelegate.cs`](AppDelegate.cs) · 处理 iOS 应用生命周期并创建游戏主视图。
- [`Assets.xcassets/AppIcon.appiconset/Contents.json`](Assets.xcassets/AppIcon.appiconset/Contents.json) · 把不同尺寸的 iOS 图标登记到 AppIcon 资源集。
- [`Assets.xcassets/AppIcon.appiconset/Icon1024.png`](Assets.xcassets/AppIcon.appiconset/Icon1024.png) · 应用图标清单引用的 1024 像素图标。
- [`Assets.xcassets/AppIcon.appiconset/Icon120.png`](Assets.xcassets/AppIcon.appiconset/Icon120.png) · 应用图标清单引用的 120 像素图标。
- [`Assets.xcassets/AppIcon.appiconset/Icon152.png`](Assets.xcassets/AppIcon.appiconset/Icon152.png) · 应用图标清单引用的 152 像素图标。
- [`Assets.xcassets/AppIcon.appiconset/Icon167.png`](Assets.xcassets/AppIcon.appiconset/Icon167.png) · 应用图标清单引用的 167 像素图标。
- [`Assets.xcassets/AppIcon.appiconset/Icon180.png`](Assets.xcassets/AppIcon.appiconset/Icon180.png) · 应用图标清单引用的 180 像素图标。
- [`Assets.xcassets/AppIcon.appiconset/Icon20.png`](Assets.xcassets/AppIcon.appiconset/Icon20.png) · 应用图标清单引用的 20 像素图标。
- [`Assets.xcassets/AppIcon.appiconset/Icon29.png`](Assets.xcassets/AppIcon.appiconset/Icon29.png) · 应用图标清单引用的 29 像素图标。
- [`Assets.xcassets/AppIcon.appiconset/Icon40.png`](Assets.xcassets/AppIcon.appiconset/Icon40.png) · 应用图标清单引用的 40 像素图标。
- [`Assets.xcassets/AppIcon.appiconset/Icon58.png`](Assets.xcassets/AppIcon.appiconset/Icon58.png) · 应用图标清单引用的 58 像素图标。
- [`Assets.xcassets/AppIcon.appiconset/Icon60.png`](Assets.xcassets/AppIcon.appiconset/Icon60.png) · 应用图标清单引用的 60 像素图标。
- [`Assets.xcassets/AppIcon.appiconset/Icon76.png`](Assets.xcassets/AppIcon.appiconset/Icon76.png) · 应用图标清单引用的 76 像素图标。
- [`Assets.xcassets/AppIcon.appiconset/Icon80.png`](Assets.xcassets/AppIcon.appiconset/Icon80.png) · 应用图标清单引用的 80 像素图标。
- [`Assets.xcassets/AppIcon.appiconset/Icon87.png`](Assets.xcassets/AppIcon.appiconset/Icon87.png) · 应用图标清单引用的 87 像素图标。
- [`Entitlements.plist`](Entitlements.plist) · 声明 iOS 应用代码签名需要的权限。
- [`GameViewController.cs`](GameViewController.cs) · 管理 iOS 游戏视图及其运行生命周期。
- [`Info.plist`](Info.plist) · 声明 iOS 应用显示信息、系统能力和启动设置。
- [`LaunchScreen.storyboard`](LaunchScreen.storyboard) · 描述 iOS 启动时的界面布局。
- [`Main.cs`](Main.cs) · iOS 进程入口，启动 UIKit 应用生命周期。
- [`Survivalcraft.IOS.csproj`](Survivalcraft.IOS.csproj) · 配置 iOS 游戏构建、音频框架及嵌入内容包。
- [`TouchView.cs`](TouchView.cs) · 将 iOS 视图收到的触摸事件传入游戏输入。
- [`app.mobileprovision`](app.mobileprovision) · iOS 应用签名使用的描述文件。
- [`app.p12`](app.p12) · iOS 签名流程使用的 PKCS#12 文件。

## 相关入口

- [应用生命周期](AppDelegate.cs)
- [游戏视图](GameViewController.cs)
- [应用图标清单](Assets.xcassets/AppIcon.appiconset/Contents.json)
- [iOS 构建](../../../docs/BuildIOS.md)

## 子目录

- [`Resources/`](Resources/) · iOS 应用资源
- [`native/`](native/) · iOS 原生音频框架
