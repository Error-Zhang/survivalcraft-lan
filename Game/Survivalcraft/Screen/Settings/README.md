# 游戏设置页面

组织音频、图形、性能、控制、界面、字体及联机设置和键位映射。

## 文件说明

- [`GamepadMappingScreen.cs`](GamepadMappingScreen.cs) · 构建手柄键位映射页面并处理界面事件。主要入口包括 `GamepadKeyInfoWidget`、`ConvertGamepadName`、`Enter`。
- [`KeyboardMappingScreen.cs`](KeyboardMappingScreen.cs) · 构建键盘键位映射页面并处理界面事件。主要入口包括 `KeyInfoWidget`、`Enter`、`SetKeyboardMapping`。
- [`SettingsAudioScreen.cs`](SettingsAudioScreen.cs) · 构建音频设置页面并处理界面事件。
- [`SettingsCompatibilityScreen.cs`](SettingsCompatibilityScreen.cs) · 构建兼容性设置页面并处理界面事件。主要入口包括 `Enter`。
- [`SettingsControlsScreen.cs`](SettingsControlsScreen.cs) · 构建控制设置页面并处理界面事件。
- [`SettingsFontScreen.cs`](SettingsFontScreen.cs) · 字体设置屏（8 槽位 + 原版风格英文开关）。
- [`SettingsGraphicsScreen.cs`](SettingsGraphicsScreen.cs) · 构建图形设置页面并处理界面事件。
- [`SettingsMultiplayerScreen.cs`](SettingsMultiplayerScreen.cs) · 构建多人游戏设置页面并处理界面事件。
- [`SettingsPerformanceScreen.cs`](SettingsPerformanceScreen.cs) · 构建性能设置页面并处理界面事件。主要入口包括 `Enter`。
- [`SettingsScreen.cs`](SettingsScreen.cs) · 构建设置总览页面并处理界面事件。主要入口包括 `AddSettingButton`。
- [`SettingsUiScreen.cs`](SettingsUiScreen.cs) · 构建界面设置页面并处理界面事件。主要入口包括 `Enter`。
- [`VrControllerMappingScreen.cs`](VrControllerMappingScreen.cs) · 构建VR `Controller` 键位映射页面并处理界面事件。主要入口包括 `MappingInfoWidget`、`Enter`、`ResetAll`。
