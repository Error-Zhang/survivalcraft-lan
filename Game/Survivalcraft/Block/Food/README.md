# 食物方块

包含面粉、牛奶和南瓜汤等食物物品的专用定义。

## 文件说明

- [`FlourBlock.cs`](FlourBlock.cs) · 定义面粉的方块或物品形态，对应内置资源 ID `flour`。
- [`FoodBlock.cs`](FoodBlock.cs) · 定义食物的方块或物品形态，沿用 `Block` 的基础实现。主要入口包括 `GetDrawDemand`。
- [`MilkBucketBlock.cs`](MilkBucketBlock.cs) · 定义牛奶桶的方块或物品形态，对应内置资源 ID `milk_bucket`。主要入口包括 `GetDrawDemand`。
- [`PumpkinSoupBucketBlock.cs`](PumpkinSoupBucketBlock.cs) · 定义南瓜汤桶的方块或物品形态，对应内置资源 ID `pumpkin_soup_bucket`。主要入口包括 `GetDrawDemand`、`GetProceduralCraftingRecipes`。
- [`RottenMilkBucketBlock.cs`](RottenMilkBucketBlock.cs) · 定义腐烂牛奶桶的方块或物品形态，对应内置资源 ID `rotten_milk_bucket`。主要入口包括 `GetDrawDemand`。
- [`RottenPumpkinSoupBucketBlock.cs`](RottenPumpkinSoupBucketBlock.cs) · 定义腐烂南瓜汤桶的方块或物品形态，对应内置资源 ID `rotten_pumpkin_soup_bucket`。主要入口包括 `GetDrawDemand`。
