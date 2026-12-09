# 实体资源

| 文件 | 用途 |
| --- | --- |
| `000-Display.yml` | 图鉴分类和显示顺序 |
| `010-Base.yml` | 通用实体和动物基类 |
| `020-Land Animals.yml` | 陆生动物和颜色变体 |
| `030-Water Animals.yml` | 水生动物 |
| `040-Birds.yml` | 鸟类 |
| `050-Players and Special.yml` | 玩家、船只和方块实体 |

每个实体只定义一次。实体条目上方只写中文名称。字段名和资源引用使用英文。[模板规则](../README.md#模板规则)

颜色变体继承所属实体，按需覆盖贴图、显示名和其他差异。组件参数可省略并沿用继承值。

## 怎么读一条实体定义

奶牛继承陆地动物，通过 `Components` 增加组件或填写自己的参数。[奶牛定义](./020-Land%20Animals.yml)

```yaml
Creatures:
  Cow:
    Inherit: LandAnimal
    Components:
      - Body:
          Mass: 350                           # 沿用父实体的 Body，只改质量
      - WalkAroundBehavior                 # 挂载同名组件模板，使用模板默认值
      - FeedBehavior: RandomFeedBehavior      # 左边是组件名，右边是模板名
      - FourLeggedModel:
          ModelName: Models/Cow
  Cow_Black:
    Inherit: Cow
    Components:
      - FourLeggedModel:
          TextureOverride: Textures/Creatures/Cow_Black
```

只改黑奶牛的贴图时，只写贴图字段。已有组件和其他参数自动继承。改通用质量时，在物理体组件模板的 `Body` 下改 `Mass`。[物理体组件模板](../Components/040-Physics%20and%20Movement.yml)

`Components` 按列表书写。单独写名称会挂载同名模板。无参数的别名写成 `- FeedBehavior: RandomFeedBehavior`。有参数时，在组件名下展开字段，优先沿用父实体的同名组件。父实体没有该组件时使用同名模板。用 `Use` 可显式选择其他模板。

```yaml
    Components:
      - FeedBehavior:
          Use: RandomFeedBehavior
          AutoFeed: true
```

## 显示配置

大类使用英文键，上方写一行中文注释。小类上方写一行中文说明，首项写 10、20、30 等递增锚点，其余条目用 `_` 按声明顺序排列在两个锚点之间。

```yaml
Display:
  # 陆地动物
  Land Animals:
    # 奶牛系列
    Cow: 10
    Cow_Black: _
    Cow_Brown: _
    # 骆驼系列
    Camel: 20
    Camel_Saddled: _
  # 玩家与特殊实体
  Players and Special:
    # 玩家系列
    Player: 10
    FemalePlayer: _
    MalePlayer: _
    # 船只
    Boat: 20
    IntroShip: _
```

## 完整实体示例

```yaml
Creatures:
  # 奶牛
  Cow:
    # 父实体名，继承组件、掉落和食物属性。
    Inherit: LandAnimal
    # 普通死亡时的掉落列表。
    Loot:
      # 方块资源 ID，见 Blocks 目录。
      - Block: raw_meat
        # 数量下限，默认 1。
        MinCount: 2
        # 数量上限，默认 1。
        MaxCount: 4
        # 掉落概率，范围 0 到 1，默认 1。
        Probability: 1
        # 方块状态数据，默认 0。
        Data: 0
    # 着火死亡时的掉落，使用与 Loot 相同的字段。
    LootOnFire:
      - Block: cooked_meat
        MinCount: 2
        MaxCount: 4
    # 主动进食的食物类型和权重，省略的类型默认 0。
    FoodFactors:
      # 食物标签权重，键使用 Food.Tags 中的标签名。
      grass: 1
    # 增加组件并设置该实体的参数。父实体已有的组件自动继承。
    Components:
      - WalkAroundBehavior                  # 挂载同名模板
      - FeedBehavior:                          # 按组件名访问该条目
          Use: RandomFeedBehavior              # 选择不同名模板
          AutoFeed: true                       # 启用随机进食
      - Body:
          # 碰撞盒大小，按 X、Y、Z 顺序填写。
          BoxSize: [1.3, 1.4, 1.3]
          # 实体质量。
          Mass: 350
      - Locomotion:
          # 行走速度。
          WalkSpeed: 4.5
      - CreatureSounds:
          # 闲置时播放的音效资源。
          IdleSound: 'Audio/Creatures/CowIdle'
      - FourLeggedModel:
          # 四足动物模型的资源路径。
          ModelName: 'Models/Cow'
  # 黑奶牛
  Cow_Black:
    # 复用奶牛的掉落和食物属性。
    Inherit: Cow
    Components:
      - Creature:
          # 黑奶牛的本地化名称。
          DisplayName: '[DisplayName:10]'
      - FourLeggedModel:
          # 黑奶牛使用的贴图。
          TextureOverride: 'Textures/Creatures/Cow_Black'
```

默认值直接省略。需要清除父资源的列表或映射时，显式填写 `[]` 或 `{}`。

## Components 字段参考

下面列出所有当前实体资源可覆盖的组件字段。每个代码块是独立字段参考，按需复制对应组件。

### `AutoJump`

```yaml
Components:
  - AutoJump:
      # int，默认值 0
      LoadOrder: 0
      # bool，默认值 False
      IsOptional: false
      # float，默认值 1
      JumpStrength: 1
      # bool，默认值 True
      AlwaysEnabled: true
```

### `AvoidPlayerBehavior`

```yaml
Components:
  - AvoidPlayerBehavior:
      # int，默认值 0
      LoadOrder: 0
      # bool，默认值 False
      IsOptional: false
      # float，默认值 16
      DayRange: 16
      # float，默认值 8
      NightRange: 8
```

### `BirdModel`

```yaml
Components:
  - BirdModel:
      # int，默认值 0
      LoadOrder: 0
      # bool，默认值 False
      IsOptional: false
      # int，默认值 0
      PrepareOrder: 0
      # float，默认值 1
      ModelScale: 1
      # float，默认值 1
      Transparent: 1
      # string，默认值 空
      ModelName: ''
      # string，默认值 空
      TextureOverride: ''
      # bool，默认值 False
      DisableAnimation: false
      # bool，默认值 False
      DisableDrawing: false
      # bool，默认值 False
      VisibleInFppCamera: false
      # bool，默认值 True
      CastsShadow: true
      # float，默认值 1
      BoundingSphereRadius: 1
      # float，默认值 1
      WalkAnimationSpeed: 1
      # float，默认值 1
      FlyAnimationSpeed: 1
      # float，默认值 2
      PeckAnimationSpeed: 2
      # float，默认值 0
      WalkBobHeight: 0
      # string，默认值 Bird
      AnimationConfigName: 'Bird'
```

### `Body`

```yaml
Components:
  - Body:
      # int，默认值 0
      LoadOrder: 0
      # bool，默认值 False
      IsOptional: false
      # Quaternion，默认值 0,0,0,1
      Rotation: [0, 0, 0, 1]
      # Vector3，默认值 0,0,0
      Position: [0, 0, 0]
      # bool，默认值 False
      CanCrouch: false
      # float，默认值 10
      Mass: 10
      # float，默认值 0.51
      MaxSmoothRiseHeight: 0.51
      # float，默认值 0.05
      WaterTurnSpeed: 0.05
      # Vector3，默认值 0,0,0
      Velocity: [0, 0, 0]
      # Vector2，默认值 5,4
      WaterDrag: [5, 4]
      # float，默认值 0.025
      WaterSwayAngle: 0.025
      # Vector3，默认值 0,1,0
      WaterTurnAxis: [0, 1, 0]
      # Vector3，默认值 1,0,0
      WaterSwayAxis: [1, 0, 0]
      # bool，默认值 False
      CanEmbedInIce: false
      # Vector3，默认值 1,1,1
      BoxSize: [1, 1, 1]
      # Quaternion，默认值 0,0,0,1
      ParentBodyRotationOffset: [0, 0, 0, 1]
      # float，默认值 0.8
      Density: 0.8
      # Vector3，默认值 0,0,0
      ParentBodyPositionOffset: [0, 0, 0]
      # Game.EntityReference，默认值 null:
      ParentBody: null:
      # Vector2，默认值 0.25,0.25
      AirDrag: [0.25, 0.25]
```

### `ChaseBehavior`

```yaml
Components:
  - ChaseBehavior:
      # int，默认值 0
      LoadOrder: 0
      # bool，默认值 False
      IsOptional: false
      # float，默认值 1
      ChaseWhenAttackedProbability: 1
      # float，默认值 10
      NightChaseTime: 10
      # float，默认值 1.5
      DayChaseRange: 1.5
      # float，默认值 1
      ChaseOnTouchProbability: 1
      # float，默认值 10
      DayChaseTime: 10
      # float，默认值 1.5
      NightChaseRange: 1.5
      # Game.CreatureCategory，默认值 LandOther, Bird
      AutoChaseMask: LandOther, Bird
      # float，默认值 0
      ChaseNonPlayerProbability: 0
```

### `CraftingTable`

```yaml
Components:
  - CraftingTable:
      # int，默认值 0
      LoadOrder: 0
      # bool，默认值 False
      IsOptional: false
      # int，默认值 0
      SlotsCount: 0
      Slots:
```

### `Creature`

```yaml
Components:
  - Creature:
      # bool，默认值 False
      IsOptional: false
      # int，默认值 -1
      LoadOrder: -1
      # string，默认值 [Description:45]
      Description: '[Description:45]'
      # Game.CreatureCategory，默认值 0
      Category: 0
      # string，默认值 [DisplayName:99]
      DisplayName: '[DisplayName:99]'
      # bool，默认值 False
      ConstantSpawn: false
      # string，默认值 killed
      KillVerbs: 'killed'
```

### `CreatureSounds`

```yaml
Components:
  - CreatureSounds:
      # int，默认值 0
      LoadOrder: 0
      # bool，默认值 False
      IsOptional: false
      # string，默认值 空
      PukeSound: ''
      # string，默认值 空
      PainSound: ''
      # float，默认值 4
      PainSoundMinDistance: 4
      # float，默认值 2.5
      IdleSoundMinDistance: 2.5
      # string，默认值 空
      MoanSound: ''
      # string，默认值 空
      CoughSound: ''
      # float，默认值 2.5
      RareIdleSoundMinDistance: 2.5
      # float，默认值 4
      PukeSoundMinDistance: 4
      # string，默认值 空
      SneezeSound: ''
      # float，默认值 4
      MoanSoundMinDistance: 4
      # float，默认值 4
      SneezeSoundMinDistance: 4
      # string，默认值 空
      RareIdleSound: ''
      # float，默认值 4
      CoughSoundMinDistance: 4
      # string，默认值 空
      IdleSound: ''
      # string，默认值 空
      AttackSound: ''
      # float，默认值 4
      AttackSoundMinDistance: 4
      # float，默认值 0.1
      RareIdleSoundProbability: 0.1
      CustomFootstepSounds:
```

### `Damage`

```yaml
Components:
  - Damage:
      # int，默认值 0
      LoadOrder: 0
      # bool，默认值 False
      IsOptional: false
      # float，默认值 7.5
      FallResilience: 7.5
      # float，默认值 1
      Hitpoints: 1
      # int，默认值 4
      DebrisTextureSlot: 4
      # float，默认值 10
      AttackResilience: 10
      # string，默认值 Audio/Impacts/Wood
      DestructionSoundName: 'Audio/Impacts/Wood'
      # float，默认值 20
      FireResilience: 20
      # float，默认值 1.5
      DebrisStrength: 1.5
      # float，默认值 1.5
      DebrisScale: 1.5
```

### `DigInMudBehavior`

```yaml
Components:
  - DigInMudBehavior:
      # int，默认值 0
      LoadOrder: 0
      # bool，默认值 False
      IsOptional: false
      # string，默认值 空
      DigInBlockName: ''
      # float，默认值 0
      MaxDigInDepth: 0
```

### `FirstPersonModel`

```yaml
Components:
  - FirstPersonModel:
      # int，默认值 0
      LoadOrder: 0
      # bool，默认值 False
      IsOptional: false
      # string，默认值 空
      HandModelName: ''
```

### `FishModel`

```yaml
Components:
  - FishModel:
      # int，默认值 0
      LoadOrder: 0
      # bool，默认值 False
      IsOptional: false
      # int，默认值 0
      PrepareOrder: 0
      # float，默认值 1
      ModelScale: 1
      # float，默认值 1
      Transparent: 1
      # string，默认值 空
      ModelName: ''
      # string，默认值 空
      TextureOverride: ''
      # bool，默认值 False
      DisableAnimation: false
      # bool，默认值 False
      DisableDrawing: false
      # bool，默认值 False
      VisibleInFppCamera: false
      # bool，默认值 True
      CastsShadow: true
      # bool，默认值 False
      HasVerticalTail: false
      # float，默认值 1
      SwimAnimationSpeed: 1
      # float，默认值 1
      BoundingSphereRadius: 1
      # string，默认值 Fish
      AnimationConfigName: 'Fish'
```

### `FlightlessBirdModel`

```yaml
Components:
  - FlightlessBirdModel:
      # int，默认值 0
      LoadOrder: 0
      # bool，默认值 False
      IsOptional: false
      # int，默认值 0
      PrepareOrder: 0
      # float，默认值 2
      BoundingSphereRadius: 2
      # float，默认值 1
      ModelScale: 1
      # float，默认值 1
      Transparent: 1
      # string，默认值 空
      ModelName: ''
      # string，默认值 空
      TextureOverride: ''
      # bool，默认值 False
      DisableAnimation: false
      # bool，默认值 False
      DisableDrawing: false
      # bool，默认值 False
      VisibleInFppCamera: false
      # bool，默认值 True
      CastsShadow: true
      # float，默认值 0.55
      WalkLegsAngle: 0.55
      # float，默认值 1
      WalkAnimationSpeed: 1
      # float，默认值 0.025
      WalkBobHeight: 0.025
      # string，默认值 FlightlessBird
      AnimationConfigName: 'FlightlessBird'
```

### `FourLeggedModel`

```yaml
Components:
  - FourLeggedModel:
      # int，默认值 0
      LoadOrder: 0
      # bool，默认值 False
      IsOptional: false
      # int，默认值 0
      PrepareOrder: 0
      # float，默认值 2
      BoundingSphereRadius: 2
      # float，默认值 1
      ModelScale: 1
      # float，默认值 1
      Transparent: 1
      # string，默认值 空
      ModelName: ''
      # string，默认值 空
      TextureOverride: ''
      # bool，默认值 False
      DisableAnimation: false
      # bool，默认值 False
      DisableDrawing: false
      # bool，默认值 False
      VisibleInFppCamera: false
      # bool，默认值 True
      CastsShadow: true
      # float，默认值 1.5
      CanterLegsAngleFactor: 1.5
      # bool，默认值 True
      CanCanter: true
      # bool，默认值 True
      UseCanterSound: true
      # float，默认值 0.55
      WalkFrontLegsAngle: 0.55
      # float，默认值 0.4
      WalkHindLegsAngle: 0.4
      # float，默认值 0.025
      WalkBobHeight: 0.025
      # float，默认值 1
      WalkAnimationSpeed: 1
      # bool，默认值 False
      CanTrot: false
      # bool，默认值 False
      MoveLegWhenFeeding: false
      # string，默认值 FourLegged
      AnimationConfigName: 'FourLegged'
```

### `Furnace`

```yaml
Components:
  - Furnace:
      # int，默认值 0
      LoadOrder: 0
      # bool，默认值 False
      IsOptional: false
      # int，默认值 0
      SlotsCount: 0
      Slots:
      # float，默认值 0
      FireTimeRemaining: 0
      # float，默认值 0
      HeatLevel: 0
```

### `GlowingEyes`

```yaml
Components:
  - GlowingEyes:
      # int，默认值 0
      LoadOrder: 0
      # bool，默认值 False
      IsOptional: false
      # Vector3，默认值 0,0,0
      GlowingEyesOffset: [0, 0, 0]
      # Color，默认值 0,0,0,0
      GlowingEyesColor: [0, 0, 0, 0]
```

### `Health`

```yaml
Components:
  - Health:
      # int，默认值 0
      LoadOrder: 0
      # bool，默认值 False
      IsOptional: false
      # float，默认值 1
      Health: 1
      # double，默认值 -1
      DeathTime: -1
      # float，默认值 10
      AttackResilience: 10
      # float，默认值 7.5
      FallResilience: 7.5
      # float，默认值 8
      CorpseDuration: 8
      # float，默认值 1
      Air: 1
      # Game.BreathingMode，默认值 Air
      BreathingMode: Air
      # bool，默认值 False
      CanStrand: false
      # float，默认值 20
      FireResilience: 20
      # string，默认值 空
      CauseOfDeath: ''
      # float，默认值 10
      AirCapacity: 10
      # float，默认值 1
      HealFactor: 1
      # float，默认值 1
      VoidDamageFactor: 1
      # float，默认值 8.333
      AirLackResilience: 8.333
      # float，默认值 0.5
      MagmaResilience: 0.5
      # float，默认值 5
      CrushResilience: 5
      # float，默认值 10
      SpikeResilience: 10
      # float，默认值 1
      ExplosionResilience: 1
```

### `HerdBehavior`

```yaml
Components:
  - HerdBehavior:
      # int，默认值 0
      LoadOrder: 0
      # bool，默认值 False
      IsOptional: false
      # bool，默认值 False
      AutoNearbyCreaturesHelp: false
      # string，默认值 KaalusGlitch
      HerdName: 'KaalusGlitch'
      # float，默认值 32
      HerdingRange: 32
```

### `HowlBehavior`

```yaml
Components:
  - HowlBehavior:
      # int，默认值 0
      LoadOrder: 0
      # bool，默认值 False
      IsOptional: false
      # string，默认值 空
      HowlSoundName: ''
```

### `HumanModel`

```yaml
Components:
  - HumanModel:
      # int，默认值 0
      LoadOrder: 0
      # bool，默认值 False
      IsOptional: false
      # int，默认值 0
      PrepareOrder: 0
      # float，默认值 2
      BoundingSphereRadius: 2
      # float，默认值 1
      ModelScale: 1
      # float，默认值 1
      Transparent: 1
      # string，默认值 空
      ModelName: ''
      # string，默认值 空
      TextureOverride: ''
      # bool，默认值 False
      DisableAnimation: false
      # bool，默认值 False
      DisableDrawing: false
      # bool，默认值 False
      VisibleInFppCamera: false
      # bool，默认值 True
      CastsShadow: true
      # float，默认值 1
      WalkAnimationSpeed: 1
      # float，默认值 0.5
      WalkLegsAngle: 0.5
      # float，默认值 0.05
      WalkBobHeight: 0.05
      # string，默认值 Human
      AnimationConfigName: 'Human'
      # Vector3，默认值 0.05, 0.05, -0.56
      BaseInhandItemOffset: [0.05, 0.05, -0.56]
      # Vector3，默认值 0, 0, 0
      BaseInhandItemRotation: [0, 0, 0]
```

### `LayEggBehavior`

```yaml
Components:
  - LayEggBehavior:
      # int，默认值 0
      LoadOrder: 0
      # bool，默认值 False
      IsOptional: false
      # float，默认值 0.004
      LayFrequency: 0.004
```

### `Locomotion`

```yaml
Components:
  - Locomotion:
      # bool，默认值 False
      IsOptional: false
      # float，默认值 6
      FlySpeed: 6
      # float，默认值 0.3
      WalkSpeedWhenTurning: 0.3
      # bool，默认值 True
      LookAutoLevelY: true
      # int，默认值 -1
      LoadOrder: -1
      # float，默认值 0
      Roll: 0
      # bool，默认值 True
      LookAutoLevelX: true
      # float，默认值 2.5
      LadderSpeed: 2.5
      # float，默认值 0
      MinFrictionFactor: 0
      # float，默认值 5
      SwimSpeed: 5
      # float，默认值 0
      Heading: 0
      # float，默认值 8
      LookSpeed: 8
      # float，默认值 0.4
      InAirWalkFactor: 0.4
      # float，默认值 4
      WalkSpeed: 4
      # float，默认值 4.5
      TurnSpeed: 4.5
      # float，默认值 0
      Pitch: 0
      # bool，默认值 False
      IsCreativeFlyEnabled: false
      # float，默认值 16
      CreativeFlySpeed: 16
      # float，默认值 1
      AccelerationFactor: 1
      # float，默认值 4.5
      JumpSpeed: 4.5
```

### `Miner`

```yaml
Components:
  - Miner:
      # int，默认值 0
      LoadOrder: 0
      # bool，默认值 False
      IsOptional: false
      # float，默认值 0
      AutoInteractRate: 0
      # float，默认值 1
      AttackPower: 1
      # float，默认值 0.66
      HitInterval: 0.66
```

### `Model`

```yaml
Components:
  - Model:
      # int，默认值 0
      LoadOrder: 0
      # bool，默认值 False
      IsOptional: false
      # int，默认值 0
      PrepareOrder: 0
      # float，默认值 2
      BoundingSphereRadius: 2
      # float，默认值 1
      ModelScale: 1
      # float，默认值 1
      Transparent: 1
      # string，默认值 空
      ModelName: ''
      # bool，默认值 False
      CastsShadow: false
      # string，默认值 空
      TextureOverride: ''
      # string，默认值 空
      AnimationConfigName: ''
      # bool，默认值 False
      DisableAnimation: false
      # bool，默认值 False
      DisableDrawing: false
      # bool，默认值 False
      VisibleInFppCamera: false
```

### `Mount`

```yaml
Components:
  - Mount:
      # int，默认值 0
      LoadOrder: 0
      # bool，默认值 False
      IsOptional: false
      # Vector3，默认值 0,0,0
      DismountOffset: [0, 0, 0]
      # Vector3，默认值 0,0,0
      MountOffset: [0, 0, 0]
```

### `OuterClothingModel`

```yaml
Components:
  - OuterClothingModel:
      # int，默认值 0
      LoadOrder: 0
      # bool，默认值 False
      IsOptional: false
      # float，默认值 2
      BoundingSphereRadius: 2
      # float，默认值 1
      ModelScale: 1
      # float，默认值 1
      Transparent: 1
      # string，默认值 空
      ModelName: ''
      # bool，默认值 False
      CastsShadow: false
      # string，默认值 空
      TextureOverride: ''
      # string，默认值 空
      AnimationConfigName: ''
      # bool，默认值 False
      DisableAnimation: false
      # bool，默认值 False
      DisableDrawing: false
      # bool，默认值 False
      VisibleInFppCamera: false
      # int，默认值 1
      PrepareOrder: 1
```

### `Player`

```yaml
Components:
  - Player:
      # bool，默认值 False
      IsOptional: false
      # int，默认值 -1
      LoadOrder: -1
      # string，默认值 [Description:45]
      Description: '[Description:45]'
      # Game.CreatureCategory，默认值 0
      Category: 0
      # string，默认值 [DisplayName:99]
      DisplayName: '[DisplayName:99]'
      # bool，默认值 False
      ConstantSpawn: false
      # int，默认值 1
      PlayerIndex: 1
      # string，默认值 murdered,killed
      KillVerbs: 'murdered,killed'
```

### `Rider`

```yaml
Components:
  - Rider:
      # int，默认值 0
      LoadOrder: 0
      # bool，默认值 False
      IsOptional: false
      # Vector3，默认值 0,0,0
      RiderOffset: [0, 0, 0]
```

### `Shapeshifter`

```yaml
Components:
  - Shapeshifter:
      # int，默认值 0
      LoadOrder: 0
      # bool，默认值 False
      IsOptional: false
      # string，默认值 空
      NightEntityTemplateName: ''
      # string，默认值 空
      DayEntityTemplateName: ''
      # float，默认值 0
      Probability: 0
```

### `SimpleModel`

```yaml
Components:
  - SimpleModel:
      # int，默认值 0
      LoadOrder: 0
      # bool，默认值 False
      IsOptional: false
      # int，默认值 0
      PrepareOrder: 0
      # float，默认值 2
      BoundingSphereRadius: 2
      # float，默认值 1
      ModelScale: 1
      # float，默认值 1
      Transparent: 1
      # string，默认值 空
      ModelName: ''
      # bool，默认值 False
      CastsShadow: false
      # string，默认值 空
      TextureOverride: ''
      # string，默认值 空
      AnimationConfigName: ''
      # bool，默认值 False
      DisableAnimation: false
      # bool，默认值 False
      DisableDrawing: false
      # bool，默认值 False
      VisibleInFppCamera: false
```

### `Spawn`

```yaml
Components:
  - Spawn:
      # int，默认值 0
      LoadOrder: 0
      # bool，默认值 False
      IsOptional: false
      # bool，默认值 True
      AutoDespawn: true
      # double，默认值 -1
      DespawnTime: -1
      # double，默认值 -1
      SpawnTime: -1
```

### `StareBehavior`

```yaml
Components:
  - StareBehavior:
      # int，默认值 0
      LoadOrder: 0
      # bool，默认值 False
      IsOptional: false
      # float，默认值 12
      StareRange: 12
```

### `StubbornSteedBehavior`

```yaml
Components:
  - StubbornSteedBehavior:
      # int，默认值 0
      LoadOrder: 0
      # bool，默认值 False
      IsOptional: false
      # float，默认值 0.005
      StubbornProbability: 0.005
      # double，默认值 0
      StubbornEndTime: 0
```

### `SummonBehavior`

```yaml
Components:
  - SummonBehavior:
      # int，默认值 0
      LoadOrder: 0
      # bool，默认值 False
      IsOptional: false
      # bool，默认值 False
      IsEnabled: false
```

### `Udder`

```yaml
Components:
  - Udder:
      # int，默认值 0
      LoadOrder: 0
      # bool，默认值 False
      IsOptional: false
      # float，默认值 300
      MilkRegenerationTime: 300
      # double，默认值 -1
      LastMilkingTime: -1
```

### `VitalStats`

```yaml
Components:
  - VitalStats:
      # int，默认值 0
      LoadOrder: 0
      # bool，默认值 False
      IsOptional: false
      # float，默认值 1
      Stamina: 1
      # float，默认值 0
      Wetness: 0
      # float，默认值 1
      Food: 1
      # float，默认值 1
      Water: 1
      # float，默认值 1
      Sleep: 1
      # float，默认值 12
      Temperature: 12
      Satiation:
```

### `VrHandsModel`

```yaml
Components:
  - VrHandsModel:
      # int，默认值 0
      LoadOrder: 0
      # bool，默认值 False
      IsOptional: false
      # string，默认值 空
      VrHandModelName: ''
```
