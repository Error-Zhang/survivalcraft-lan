# 健康组件

处理生命值、伤害、疾病、着火和状态修正。

## 文件说明

- [`ComponentDamage.cs`](ComponentDamage.cs) · 提供伤害组件，挂载模板为 `Damage`。主要入口包括 `Damage`。
- [`ComponentFactors.cs`](ComponentFactors.cs) · 提供属性修正组件，挂载模板为 `Factors`。主要入口包括 `GetOtherFactorResult`、`CalculateFactorsResult`、`CalculateOtherFactorsResult`。
- [`ComponentFlu.cs`](ComponentFlu.cs) · 提供感冒组件，挂载模板为 `Flu`。主要入口包括 `StartFlu`、`Sneeze`、`Cough`。
- [`ComponentHealth.cs`](ComponentHealth.cs) · 提供生命值组件，挂载模板为 `Health`。主要入口包括 `OnSpiked`、`CalculateFallDamage`、`Heal`。
- [`ComponentOnFire.cs`](ComponentOnFire.cs) · 提供着火组件，挂载模板为 `OnFire`。主要入口包括 `SetOnFire`、`Extinguish`、`OnEntityRemoved`。
- [`ComponentSickness.cs`](ComponentSickness.cs) · 提供疾病组件，挂载模板为 `Sickness`。主要入口包括 `StartSickness`、`NauseaEffect`。
