# 方块贴图规则

- 源图使用 32×32 RGBA PNG。新增源图写成 `贴图ID.png`。已有本体源图保留 `三位逻辑槽号-贴图ID.png`，例如 `002-dirt_tile.png`。
- 贴图 ID 使用小写字母、数字和下划线，以字母开头。本体和模组共用同一套 ID。
- `Appearance.Texture` 填默认贴图 ID。`FaceTextures` 按方块实现使用 `Top`、`Side`、`Bottom`、`End`、`Front`、`Back`、`Wired`、`Unwired` 或 `Inventory`。
- `Appearance.PartTextures` 按模型部件填贴图。`Appearance.Variants` 按方块实现支持的状态名分组，每个状态可覆盖 `Texture`、`FaceTextures` 和 `PartTextures`。省略的字段沿用默认外观。
- 方块代码按方向、部件和状态取贴图。用 `BlockMesh.BindTextureTile` 为模型部件绑定贴图。实体模板中的蛋贴图使用 `EggTexture`。
- 多个方块共用贴图时，在 YAML 直接引用同一个 ID。模型 UV 中没有源图的编号使用 `placeholder_tile`。
- 模组贴图目录作为打包器的附加位置参数传入。Windows 构建用 `BlockTextureSourceDirectories` 传目录列表，分号写成 `%3B`。方块可在初始化时用 `BlockTextureAtlas.GetSlot("贴图ID")` 取槽号，或在模组的方块数据表中直接填 ID。
- 新增贴图的运行时槽号由打包器分配。方块代码和数据按 ID 查找。模型用 `BlockTextureAtlas.GetCoordinates` 从贴图内的 UV 计算图集 UV，并设置 `BlockMesh.UsesAtlasCoordinates`。
- 打包器将本体和指定模组的贴图写入同一份 `Content.zip`，生成 `Assets/Textures/Blocks/BlockAtlas.webp` 和同目录的 `BlockAtlas.json`。按解码后的像素合并相同的静态贴图。无法刚好铺满的边缘延伸最后一块贴图。
- 方块动画区域在 [方块配置](../../../Config/Blocks/README.md) 中维护。
- 世界纹理包使用本次构建生成的图集尺寸和格子顺序。
