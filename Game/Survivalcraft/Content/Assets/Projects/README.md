# 项目模板

`010-World.yml` 定义新建世界使用的 `GameProject` 和它的父模板 `Project`。各子系统的 C# 类与参数在 [Subsystems](../Subsystems/README.md) 中维护。

```yaml
Projects:                         # 项目模板映射
  # 游戏项目
  GameProject:                    # 存档使用的项目模板名
    Folder: Projects              # 运行时目录，省略时位于根目录
    Description: 游戏世界          # 可选说明，支持文字或本地化键
    Inherit: Project              # 父项目模板名，省略时无父模板
    Subsystems:                   # 子系统列表，未列出的父级子系统继续继承
      - BlocksManager             # 用同名子系统模板挂载 BlocksManager
      - Views: GameWidgets        # 用 GameWidgets 模板挂载名为 Views 的子系统
      - TimeOfDay: _              # 沿用父项目中同名的子系统定义
```
