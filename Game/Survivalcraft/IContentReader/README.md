# 资源读取器

定义内容管理器使用的读取接口，以及程序集、内容流和各种资源格式的读取器。

## 文件说明

- [`AssemblyReader.cs`](AssemblyReader.cs) · 读取程序集并转换为游戏代码使用的数据或资源对象。
- [`ContentStreamReader.cs`](ContentStreamReader.cs) · 读取内容流并转换为游戏代码使用的数据或资源对象。
- [`IContentReader.cs`](IContentReader.cs) · 规定资源读取器接受的扩展名和从内容流构造资源的接口。

## 相关入口

- [读取器接口](IContentReader.cs)
- [内容管理器](../Managers/Content/ContentManager.cs)

## 子目录

- [`Audio/`](Audio/) · 音频读取器
- [`Fonts/`](Fonts/) · 字体读取器
- [`Graphics/`](Graphics/README.md) · 图形资源读取器
- [`Models/`](Models/) · 模型资源读取器
- [`Text/`](Text/) · 文本资源读取器
