# 模组内容注册

[文档总览](../README.md) > [参考](README.md) > 模组内容注册

---

查阅内容标识、定义类型、注册规则和绑定行为。

## 内容注册

```csharp
// 写在自己模组旁边：这个类本身就是那份声明，类别由它实现的契约决定 ——
// 没有任何注册调用，发现阶段会替你登记。
[ModContent]
public sealed class HealingRecipe : IModRecipeDefinition
{
    public string Id => "healing.recipe";
    public string Kind => ModContentKind.Recipe;
    public int SchemaVersion => 2;
    public string ResultItemId => "casualties_unknown:bandage";
    public bool ResultIsLiquid => false;
    public int ResultAmount => 1;
    public float ResultCondition => 1f;
    public bool DontDrainResultLiquid => false;
    public int Intelligence => 0;
    public string Category => ModRecipeCategory.Medicine;
    public bool IsRepair => false;
    public List<IModRecipeIngredient> Ingredients => [new ModRecipeIngredient { ItemId = "casualties_unknown:rippeddressing" }];
}

// 也可以用代码注册 —— 批量生成的内容走这条路。
if (context.Content.CanRegister)
{
    context.Content.TryRegister(new ModItemDefinition
    {
        Id = "wooden.sword",
        DisplayName = "Wooden Sword",
        Description = "A simple wooden sword.",
        Weight = 1f,
        Value = 5,
        Usable = true,
        Tags = "weapon",
        TemplateId = "stone",
        SpawnComponents = ["Example.WoodenSwordBehaviour, ExampleMod"]
    });

    context.Content.TryRegister(new ModRecipeDefinition
    {
        Id = "healing.recipe",
        SchemaVersion = 2,
        ResultItemId = "casualties_unknown:bandage",
        Ingredients = [new ModRecipeIngredient { ItemId = "casualties_unknown:rippeddressing" }]
    });
}
var itemDefs = context.Content.Definitions; // the registered instances, not copies
context.Content.TryUnregister("wooden.sword");
```

- **用特性声明内容**：写在自己模组旁边的一个类挂上光秃秃的 `[ModContent]`（特性本身不带任何数据，连 id 都不带），框架就会替你登记它 —— 声明因此就写在拥有它的代码旁边，一行注册调用都不用写。发现阶段会读每一个引用了这套接口的程序集，从**类实现的类别契约**得出它的类别（`IModItemDefinition` 对应 `ModContentKind.Item` 这件事只有一处，在 `ModContentContract` 里），把这个类实例化，然后交给和代码路径同一个 `IModContent.TryRegister` —— 一个登记表、一道权限栏、一个绑定器，内容从哪条路来都一样。扫描跑在 `ICuoMod.Bind` **之前**，所以模组自己的 `Bind` 已经能看到它声明的内容。
- **扫描要求什么，又会点名拒绝什么**：类必须是公开的具体类，并且有公开的无参构造函数；必须恰好实现**一个**类别契约 —— 实现两个、一个都不实现、或者它的 `Kind` 成员与自己实现的契约对不上，都会被拒绝，日志里点名这个类；类别从不靠猜。成员必须读得出来 —— 扫描会把契约的每个成员都读一遍，所以某个 getter **抛异常**时，被拒的只有这一条声明，它的同伴照样绑定。同时挂着 `[CuoMod]` 与 `[ModContent]` 的类也会被拒：模组不是它自己的内容。
- **归属看嵌套**：嵌套在某个模组类里的声明就归那个模组；没有嵌套在任何模组里的声明归它所在程序集声明的那个模组 —— 所以那种程序集只能声明一个模组：一个程序集里有多个模组时，顶层声明没有归属，会被拒绝并点名，而模组本身照常加载。本仓库自带的示例程序集正是声明了两个模组、于是把声明嵌进模组类里的例子。只声明了 `[ModContent]` 类、却没有 `[CuoMod]` 模组的程序集什么都不会登记，并在加载时把这件事说出来。
- **定义是代码，不是数据**：登记一份定义就是执行模组的代码，所以成员可以按模组自己的状态算出来，游戏拿到的就是建表那一刻读到的那个数 —— 世界重建会重新读它，同一个 id、同一个模组版本，换一个新世界就可以带不同的数字。定义永远不会被序列化（见「进程本地」一条），扫描也不新增任何 id 规则：同一个模组里 id 写了两遍，或者两个模组撞了同一个 id，被拒的方式与代码路径完全一样。
- **作用域**：`IModContent` 是逐模组的有类型内容定义登记表。模组要么填好下面某一张自带的数据类，要么在某个成员需要计算时自己实现该类别的接口；给它 id 与正数的 `schemaVersion`（默认 1），然后把对象本身登记进来。定义自带类别 —— 数据类的类别由类型固定 —— 所以类别不可能和数据对不上；框架也从不解释模组的成员：读它们的是按类别注册进来的那个提供者。登记表留下的是模组交出来的那个实例，并且从不改写它，所以注册之后就不要再改它。
- **类别表列出的，就是框架真正能绑的**：`ModContentKind` 只有九个类别 —— `item`、`recipe`、`liquid`、`liquidtile`、`tile`、`building`、`structure`、`status`、`moodle` —— 每一个都对应下面的一张有类型 DTO。类别本身仍是模组自定义的标签，策略只校验它的形状、不校验它是否在这张表里，所以模组完全可以自造类别；但没有任何提供者的类别不会被实体化。这样的登记照样被接受，也照样可被枚举（运行时目录、归属查询与控制台的资源 id 补全都会列出它），而运行时绑定器会在加载时以警告级别点名这个类别与这条定义 —— 信息级别的「registered content」不是它的最终结论。CUO 有意不提供 `entity`、`setting`、`locale` 三个类别：设置与本地化是模组自己的事，模组实体类型是搁置的能力；在能绑它们的提供者出现之前，类别表里就不列它们。
- **带命名空间的内容 id（content id）**：每个 CUO 内容 id 都是规范的 `namespace:path`。在清单里声明命名空间（`[CuoMod(..., Namespace = "mymod")]`），就能用 `mymod:wooden.sword` 指定自己的物品。游戏为内置内容保留了 `ContentId.BuiltInNamespace`（`casualties_unknown`）。例如，物品用 `casualties_unknown:fentanyl`，方块用 `casualties_unknown:glass`，按玩家类型筛选用 `@a[type=casualties_unknown:player]`。[命名空间](glossary.md)的语法是 `[a-z][a-z0-9_]{0,31}`，路径是 `[a-z0-9][a-z0-9_.-]{0,94}`；Abstractions 里的 `ContentId` 负责解析、格式化，并把输入统一成小写。没声明命名空间的模组保留裸 id（按模组划分；跨模组重复仍会被报成冲突）。裸 id 同时也是内容提供者落到游戏表里的键，所以两个不同命名空间的模组为同一类别注册同一个裸 id，仍然是冲突 —— 规范地址能解析开，但游戏里只能存在一个条目。控制台的 `ResourceLocation` 补全支持标识符前缀，也可以按路径或本地化显示名的一部分查找。指定命名空间后，只在该范围内查找。选中后填入完整标识符。
- **权限**：注册需要 `ModPermission.RegisterContent`。`CanRegister` 反映这份模组拷贝有没有声明该标志；每次 `TryRegister` 还会再强制一次。权限策略本来就拒绝在 `ClientOnly`／`Cosmetic` 上出现这个标志，所以只有带状态的模组才能注册内容。
- **进程本地**：内容定义不过网络。内容是模组自身的一部分，所以一致性边界就是握手（模组 id／SemVer／权限／网络模式）；需要按客户端动态生成内容的模组要改用 `IModNetwork`／`IModCommands` 协调。
- **规则**：定义是 null、id 或类别为空、类别超过 64 字符、结构版本不是正数、同一个模组内 id 重复，都会被拒；`TryUnregister` 撤掉一条定义。内容 id 必须已经是规范的小写路径段（`ContentId.IsValidPath`）：大写、空白、`:` 分隔符，以及超过 95 字符的 id 都被拒。安全栏：类别 ≤64 字符、结构版本必须为正、每个模组 ≤1024 条定义。越界是拒绝加一行日志，绝不静默截断。
- **框架读取视图**：`IModContentControl.Entries` 把每个模组登记的定义以只读快照的形式暴露给 CUO 的其他层（插件，以及将来的原生内容消费者）。运行时内容目录（`IModContentCatalog`）在此之上加了类别筛选、按类别加 id 的唯一解析，以及跨模组重复／结构版本冲突的诊断，而不去读定义里的成员；它是将来原生内容绑定器的既定基础。
- **内容归属查询**：`context.ContentOwners.TryGetOwner(kind, id, out owner)` 能查出任一框架范围内注册内容的归属模组 id。它是 CUCoreLib 那套逐类别 `TryGetOwnerModGuid` 的迁移替代；查询只读、不需要权限，匹配与歧义策略与运行时目录一致 —— 类别加 id 重复就返回 false。
- **共享内容的绑定边界**：运行时内容绑定器只接收那些网络模式能保证「每个可能收到这些内容实例的玩家都有同一份」的模组内容（`Synchronized`、`Authoritative`、`RequiresAllPlayers`）。`HostOnly`、`ClientOnly` 与 `Cosmetic` 的内容永远不绑进共享世界状态：没装同一个模组的客机无法安全地把主机专属物品实体化出来。这是「本地模组数据」与「公开／共享模组数据」之分在静态内容上的第一次具体实现。

**有类型的内容定义。** Abstractions 为每个众所周知的类别提供一个**类别接口**（`IModItemDefinition` 及其八个同类），以及框架自带的实现（`ModItemDefinition` 等）。模组交哪一种都行，框架一视同仁：每个值都是常量就填数据类，有值要算就实现接口。提供者读的是**接口**，所以绑定不依赖框架的那个类；数据类把 `Kind` 固定在自己类别的常量上，所以绑它的正好就是读它的那个提供者；想自造类别的模组直接实现 `IModContentDefinition`。实现契约的类要把契约的**每一个**成员都写出来 —— 接口实现要求返回类型完全一致，所以集合成员用的就是数据类那套 `List<T>`／`Dictionary<K,V>` 类型 —— 只想改一部分则是**组合**：不去碰的成员交回一份填好的默认实现，而**不要**去继承数据类，那是 `sealed` 的。下面这张表用各自带的实现来描述每个类别；接口声明的是同一批成员。

**往下嵌一层的成员也是契约。** 每个类别的行为切片所携带的值 —— `Tool`、`Gun`、`Container`、`Battery`、`Light`、`Visual` 以及它里面的逐帧动画、`Qualities` 与 `Ingredients` 的条目、建筑的 `DropOnDestroy`／`AlwaysDrop`、地块的 `Drops`、心情图标的 `IconAnimation`、逐肢体绑定 —— 同样都是接口，各自带一份自带数据类（`IModItemTool`／`ModItemTool`、`IModCraftingQuality`／`ModCraftingQuality`、`IModRecipeIngredient`／`ModRecipeIngredient`、`IModItemSpriteAnimation`／`ModItemSpriteAnimation`、`IModItemLimbWornSprite`／`ModItemLimbWornSprite`、`IModBuildingDrop`／`ModBuildingDrop`、`IModTileDrop`／`ModTileDrop`、`IModMoodleAnimation`／`ModMoodleAnimation`、`IModLimbMoodleBinding`／`ModLimbMoodleBinding`、`IModItemGun`／`ModItemGun`、`IModItemContainer`／`ModItemContainer`、`IModItemBattery`／`ModItemBattery`、`IModItemLight`／`ModItemLight`、`IModItemVisual`／`ModItemVisual`）。所以「要算出来的嵌套值」和「要算出来的声明」走同一条路 —— 实现那一层的接口，再从成员上把它交出去；集合成员的类型是这些接口的列表，于是一条材料、一枚品质标签、一条掉落条目也都可以是模组自己的实现。嵌套值上不再叠第二层行为，所以框架自己的答案留在原处：掉落条目的状况掷值在提供者里夹进作者给的范围，而不是走一个定义能覆写的成员。

`Tags` 是逗号分隔的字符串，也可以留空，表示这件物品不带任何标签：游戏自己的派生标签数组照样存在，所以它自己的 `HasTag` 对调用方问的每个标签都答 `false`，不会因为数组缺失而抛异常 —— 一条声明永远不必为了保险而硬造一个标签出来。

| DTO（类别） | 它携带什么，适配器怎么绑 |
|---|---|
| `ModItemDefinition`（`Item`，第一个） | 显示名、描述、分类、重量、价值、可用／可毁标志、识别门槛（`RecognitionMinimum`）、物品自身的行为标志（`OnlyHoldInHands`、`Combineable`、`IgnoreDepression`、`ScaleWeightWithCondition`、`AutoAttack`）、作者写的两个数值（`JumpHeightMultiplierChange`、`SlotRotation`）、标签、可选的 `Qualities`：物品自带的制作品质标签（crafting-quality label），按品质匹配的配方因此能命中它、生成频率、可选的游戏自带 `TemplateId`（运行时预制体基底）、可选的 `SpawnComponents`（构建模板时挂上的组件类型名）、可选的 `WorldSpawnPerChunk`（散落式世界生成分布）、可选的 `DropSources`（显式固定的尸体／箱子／商人掉落池）、可选的 `DecayMinutes` 连同游戏自带的 `DecayConditions` 标志集，以及可选的 `Container`／`Battery`／`Light`／`Tool`／`Gun`／`Wearable` 行为 DTO、可选的 `Visual`（穿戴精灵、液体遮罩资源路径，以及基础、穿戴与注液三种精灵的逐帧动画）和一个可扩展的 `CustomData` 字典。提供者把物品注册进 `Item.GlobalItems`，并在设置了 `TemplateId` 时用那个预制体构建一个未激活的运行时模板、改名为自定义 id、挂上请求的组件，然后通过 CUO 的物品预制体解析接缝供出去 —— 于是 CUO 自己的恢复／生成路径、一个窄的 `Utils.Create` 前缀，以及针对 `BuildingEntity.Update` 与 `SaveSystem.TryLoadGame` 资源加载的定点 transpiler，都能把自定义物品实体化出来。`DropSources` 让自定义物品进入显式的游戏自带掉落容器，而不是（或同时外加）通用分类池：它按稳定的合成 `ItemLootPool` 类别注册到尸体、内置的医疗／食物／容器箱、空投舱、舱体容器与商人 1-3 库存之下，再由窄补丁 `CorpseScript.Start`、`BuildingEntity.Start` 与主机侧 `TraderScript.GenerateSingleItemList` 把这些类别接进原版掉落流程；物品同时从通用池里移除，所以「固定来源」意味着作者指定的来源就是权威。`Container`／`Battery`／`Light`／`Tool`／`Gun`／`Visual` 负责作者能写的那一小片原版行为与表现：数值会被校验，工具／枪械的静态使用默认值与电池衰减标志写进 `ItemInfo`，组件配到运行时模板上，`Light` 通过 GameAdapter 既有的反射约定拿到 URP 的 `Light2D` 类型（URP 不在引用图里），`Visual` 把精灵解析成逐实例的表现状态组件 —— 穿戴精灵钩子在穿戴／丢下以及远端克隆／恢复路径上应用与还原精灵，液体遮罩钩子在 `WaterContainerItem.Start` 之后重新套用注液精灵。`Visual.MultiWornSprites` 通过游戏的 `Wearable.CreateSprites` 路径把叠加精灵写到具名的原版肢体上，穿戴时过滤掉缺失的肢体，创建后再按肢体设偏移与排序；`Visual.BaseSpriteAnimation`、`WornSpriteAnimation` 与 `LiquidMaskAnimation` 接受有序帧路径加每秒帧数与循环设置，落成本地的精灵动画器。`Wearable` 写明衣物挂在哪里：`Limb` 是游戏自己的 `Body.WearWearable` 用 `Body.LimbByName` 解析的原版肢体名，`SlotId` 是它占用判定比较的槽位；可穿标志只与这套落位数据一起装上。 |
| `ModRecipeDefinition`（`Recipe`，第二个） | 产物物品／液体、产物数量与状况、智力要求、配方分类、修理标志，以及有序的 `IModRecipeIngredient` 列表（指定物品 id 或制作品质、是否液体、最低状况、是否销毁）。提供者等 `Recipes.recipes` 就绪，与已有配方表去重，把接受的配方连同它的游戏分类映射注入；按品质匹配的材料，若同方向上没有任何提供者能达到它要求的数量，就带警告拒收 —— 而不是注入成一张永远做不出来的配方。 |
| `ModLiquidDefinition`（`Liquid`，第三个） | 显示与描述文本、RGBA 色调、每升价值、health／injection 标志、注射致病、按物品取本地化、制作品质。提供者等 `Liquids.Registry` 就绪，拒绝覆盖已知液体，写入静态字段和本地化文本。注册的液体可用于指定灌装和配方，迷你桶和无标签罐头随机生成内容时会排除这些液体。 |
| `ModLiquidTileDefinition`（`LiquidTile`） | 设置 `LiquidId`、填充液体、浮力、阻力、接触效果、色调、生成量、层数和漫灌上限。`VisualLiquidByte` 选用原版 1 至 7 号粒子样式，7 号是红泥。`ConsumeOnDrink=false` 时仍触发饮用效果，各端都保留液体格。提供者按 ID 的序号顺序从 8 开始分配空闲编号，注册到 `FluidManager.WorldFluidToLiquidID`。`LiquidTileWorldGenDistribution` 在原版 `GenerateOres` 执行后使用 CUO 隔离的生成随机流。主机通过 `IModLiquidPlacement` 处理放置与漫灌，通过 `FluidRegion` 和 `FluidInteraction` 同步网格。 |
| `ModBuildingDefinition`（`Building`，第四个） | 显示与描述文本、原版预制体 `TemplateId` 或内嵌图片 `SpritePath`、可选的 `BuildingEntity` 字段覆盖、可选的 `SpawnComponents`、作者的 `DropOnDestroy`／`AlwaysDrop`／`ItemCategoriesToAdd` 掉落规则、可选的世界生成密度（`SpawnMinPerChunk`、`SpawnMaxPerChunk`、`SpawnLayers`、`GenerationStyle`、`Placement`、`SpawnInGround`、`SurfaceOffset`、`RandomFlip`）和一个可扩展的 `CustomData` 字典。提供者用基础预制体构建未激活的运行时模板，把掉落表写进 `BuildingEntity`，再通过既有的 `Utils.Create`／`EntitySpawned` 实体化路径供出去；开启世界生成的定义稍后由 `PlaceCrystals` 生成流确定性地分布，生成期的 `Start` 被抑制，所以不需要任何线上消息。 |
| `ModTileDefinition`（`Tile`，第五个） | 显示与描述文本、可选的精灵资源路径、可选的游戏自带地块索引（作为视觉基础）、`BlockInfo` 风格的静态字段（生命、击中／脚步音效、睡眠质量、金属／毒性／湿滑标志、变化标志、RGBA 色调、碰撞体类型）和一个可扩展的 `CustomData` 字典。提供者从 36 开始分配确定性的自定义方块索引，把构建好的 Unity `Tile` 注入每一份新的 `WorldGeneration.tiles` 调色板，并通过窄的 `GetBlockInfo` 前缀回答自定义索引的查询。`SpawnAmount`、`SpawnLayers` 与 `GenerationStyle` 由 `TileWorldGenDistribution` 在隔离生成流里从原版 `GenerateOres` 后置钩子消费，于是两端生成出同样的自定义矿藏；本地自定义地块被挖开时的 `Drops` 由适配器生成，走既有的方块破坏／掉落上报。静态地块出现在哪里由模组决定 —— 不涉及随机世界生成，也没有线上消息。 |
| `ModStructureDefinition`（`Structure`，第六个） | 显示与描述文本、一个按行给出的宽×高网格、从单字符标记到游戏自带方块索引或自定义地块内容 id 的映射、逐深度的生成数量和一个可扩展的 `CustomData` 字典。提供者校验并编译网格；逐深度生成数量非空时，由 `StructureWorldGenDistribution` 在世界生成期放置 —— 它跑在 `WorldGenRandomIsolation` 里，在 `generatingWorld` 为 true 时通过原版 `SetBlock` 路径写入（既有的方块转发因此把它当作基线），并拒绝教学世界。多格运行时放置由 `IModStructurePlacement` 负责。 |
| `ModStatusDefinition`（`Status`，第七个） | 显示与描述文本、身体／肢体作用域、可存盘元数据、可选的心情图标 id、可选的逐肢体心情图标路由（`ShowPerLimbMoodles` 加 `LimbMoodles`）和一个可扩展的 `CustomData` 字典。提供者校验作用域／id／存盘字段，把静态描述符存下作为迁移基底；它不创建逐玩家或逐肢体的状态袋 —— 动态运行值属于状态运行时接缝。 |
| `ModMoodleDefinition`（`Moodle`，第八个） | 显示与描述文本、游戏自带的心情图标强度、稳定的图标／资源 id 键、critical／chipped／important 表现标志、持续秒数、可选的 `ModMoodleAnimation` 逐帧路径图标动画、可选的逐肢体显示／描述模板（`LimbDisplayNameFormat`／`LimbDescriptionFormat`）和一个可扩展的 `CustomData` 字典。提供者存下静态描述符；`ModStatusMoodleProjection` 把活跃的状态关联心情图标喂给原版心情图标管理器，`Moodle.Start` 补丁按作者的帧驱动原版界面图像。心情图标内容依旧不是线上特性。 |

**null 就是「没有」。** 上述每份定义里的集合成员 —— 列表或字典 —— 为 null 时都表示「没有」，而这条规则由读取的那一端负责：往数据类成员赋 null，读出来就是空集合；自己实现类别接口的类，若某个它并不携带的成员返回 null，读到的同样是「没有」（消费者统一问 `ModDeclarationCollections`，所以两种形状都不会在提供者里抛异常）。整条规则现在只剩这一半：登记表留的是那个有类型对象，没有任何东西会去序列化一份定义，所以既没有需要解码步骤去修补的载荷，也没有第二处能决定这条规则的地方。真正必需的成员并不是例外：空集合会流进那个提供者自己的校验，由它带原因拒收 —— 没有帧路径的物品精灵动画、没有材料的配方、网格里一行都没有的结构。同一条规则也覆盖模组在代码里构造的那些集合（`CuoModAttribute.Dependencies`、`ModConsoleCommand.ArgumentKinds`、`ModManifest.Dependencies`、`ModPacket.Handlers`）；`ModNullCollectionRuleTests` 这份普查会枚举程序集里公开类上的每一个集合成员 —— 模组要填的那些声明，加上只能通过带参构造函数构建的那四个 —— 对每个成员都验证一次 null 写入，新增一个都绕不过这条规则。声明里那种「值模型」成员不算集合：`ModValue` 的 items 与 fields 是只读视图，普查把它们点名列出，而不是计成行。

**血迹外观。** 液体可以通过实验性属性 `BloodAppearance` 提供 `IModBloodAppearance`。普通液体保留空值即可。模组需要声明命名空间，并用 `ModSprite.Embedded` 指定 `WallSprite`。本机角色留下血迹时，CUO 按液体完整 ID 的字典序检查 `AppliesToLocalPlayer`，取游戏注册表中第一个符合条件的液体。这个属性应当只读取当前状态，避免耗时操作。血迹消息只附带选中的液体 ID。各端使用本地注册的液体颜色绘制地面血迹，使用对应贴图绘制墙面血迹，透明度沿用原版。找不到液体或相应贴图时保留原版外观。患者状态变化只影响新血迹。血量条和空中的血滴需要单独处理。

**配方开放条件。** 如果配方受房主规则或个人解锁进度限制，可同时实现 `IModRecipeDefinition` 和 `IModRecipeAccess`。
每端都要按相同顺序注册全部配方。游戏主线程会定期读取开放条件，请避免在属性中执行耗时操作。
关闭配方后，列表会隐藏它，玩家也不能再制作，但编号和已学会的进度会保留。
只有另有解锁条件、无需再看智力时才打开 `AlwaysVisible`。`ExcludeFromRandomBlueprints` 可将配方从随机蓝图中排除。
`StartsCrafted` 只在建表时将配方标记为已制作，不会授予经验。

**配方引用。** 配方的 `Id` 只写本地路径。产物 `ResultItemId` 和材料的 `ItemId` 或 `Quality` 都要填写
规范的小写 `namespace:path` 地址。每张配方至少需要一种材料，每种材料只能指定具体内容或品质标签中的一项。
液体产物设置 `ResultIsLiquid`，液体材料设置 `IsLiquid`。CUO 依次注入液体、物品和配方。适配层确认目标表中
实际条目的归属后，才把本地键交给游戏。遇到重名、缺失或类型不符时，不会改用其他来源的同名条目。
要让配方能引用模组中的物品或液体，模组必须声明命名空间。

**制作品质。** 物品和液体提供的品质标签与配方所需的标签都要写全名，例如
`casualties_unknown:cutting` 或 `mymod:material`。适配层将原版地址还原为游戏标签，保留自定义标签的全名。
物品提供的数值必须达到配方要求。液体的数值随体积变化，因此只检查是否有液体提供该标签。因冲突而未注入的
声明不能提供标签。

**持续损耗。** 工具在持续操作中逐渐消耗耐久时，可在 `ModItemDefinition` 或自定义的 `IModItemFlags`
上启用 `ReportsWear`。主机只接受当前持有者上报的耐久损耗，不足 1% 也会记录。修理仍需单独处理。

**随身设备。** 如果物品用耐久值表示可补充的燃料余量，请在 `ModItemDefinition` 或自定义的
`IModItemPower` 上启用 `UsesFuel`。如果容器能给直接放在里面的电池或设备充电，请启用
`ChargesBatteries`。持有者一端负责模拟油耗和充电，CUO 将实际余量同步给主机，微小的变化也会记录。
只有单独存放的电池和已装电池的设备可以这样充电。设备离开充电容器后仍可耗电。装卸电池请走游戏原有的
操作流程。这两个标志本身不会消耗燃料、转移液体或提供电力。

**盛液容器。** 在 `ModItemDefinition` 上通过 `LiquidCapacity` 按毫升设置容量，也可以让物品实现
`IModLiquidVessel`。容量为零表示普通物品。`AutoFill` 允许浸入液体时自动灌装。新容器若需预装液体，
将 `InitialLiquidId` 设为液体完整地址，`InitialLiquidAmount` 设为不超过容量的正数。空容器保留两者默认值。
读档时以存档中的内容为准。

容器如果能用于其他玩家，请根据已注册的操作设置 `VesselActions`。背包操作需开启 `Usable`，
可选饮用（`Drink`）或抽血（`DrawBlood`）。肢体操作需开启 `UsableOnLimb`，可选注射（`Inject`）
或外用（`ApplyToLimb`）。每类最多选一项，两类可用 `|` 组合。例如，既能抽血又能注射的容器
可填 `ModVesselActions.DrawBlood | ModVesselActions.Inject`。主机据此判断能否执行该操作，
每次用量由注册的函数决定。仅用于给自己的工具加油等本地操作时，保留默认值 `None`。

**声明了行为、却没有函数可用。** 有两处声明会走到游戏自己的委托，框架对两处都给出答案，而不是让游戏去调用一个空的函数。`IModItemDefinition.Usable`／`UsableWithLmb` 通向 `ItemInfo.useAction`，游戏自己的 `Body.UseItem` 与 `Body.UseItemInHand` 只凭物品自己的 `usable` 标志就调用它（手持使用还要 `usableWithLMB`）：一份声明了「可使用」、却没有 `Tool` 或 `Gun` 行为的定义，注册时会拿到一个「点名这份内容、什么也不改」的使用动作，而这条声明会在加载期上报。`IModLiquidDefinition.HealthUsable`／`Injectable` 通向液体的 `onHealthUse`（`WaterContainerItem.ApplyToLimb` 与 `Inject`），而每一种模组液体的 `onDrink` 都能被 `WaterContainerItem.Drink` 走到 —— 那处调用前面没有任何标志拦着：所以提供者构建的每一种液体都同时带着这两个委托。于是模组液体照常能喝、能抹、能注射，该消耗的照常消耗 —— 而这两个委托真正**跑**的，要么是液体归属者按内容 id 在代码里登记的那个函数（见[模组自写液体效果](mod-api-behavior.md#模组自写液体效果)），要么在没有登记时，是一个点名这份内容、什么也不改的空操作。声明了效果标志却没有登记函数的定义，会在液体注入游戏注册表时上报；而效果永远跑在拥有这份状态的那个客户端上。

**自己写这个函数**是另一项能力，有自己的权限、自己的契约和自己的操作面 —— 就是下一节。

**可穿的衣物必须带落位。** `IModItemDefinition.Wearable` 是整份声明，不是一个标志：`Limb` 是游戏自己的 `Body.WearWearable` 用 `Body.LimbByName` 解析的原版肢体**名字**，`SlotId` 是它占用判定比较的槽位（`Body.GetWearableBySlotID`）。这两个字段游戏读的时候都不判空，而且解析结果在紧接着的下一行就被解引用 —— 所以物品提供者把可穿标志与这两个字段**一起**装上：一份没写肢体名、或没写槽位的声明，注册时不会带上可穿标志，并在加载期上报，而不是把一次必然抛异常的原生调用递过去。这一片其余成员写进的是穿戴流程同样读取的那些 `ItemInfo` 字段 —— `wearableArmor`、`wearableIsolation`、`wearableHitDurabilityLossMultiplier`、`wearableCanBeHeld`（背包拖拽门）与 `wearableVisualOffset`（穿戴精灵的排序偏移，原版默认 5）—— 负数与物品其余的数值校验一样被拒收。提供者看不到的唯一状态，是**身体身上没有这个肢体名**：那需要一具活的身体，于是交给 CUO 自己的穿戴守卫在游戏开口问的那一刻回答，记一行日志并拒绝这次穿戴，而不是让原生调用抛出去；它问的规则与跨玩家穿戴链落位用的是同一条 —— 所以模组衣物和游戏自带的衣物一样能跨玩家携带，不需要任何 id 表。

**游戏自带物品类型上的每个字段都能声明。** 游戏读的是 `ItemInfo` —— 背包悬停提示与手上物品在 HUD 里的名字（`PlayerCamera.ItemHoverDescription`）、槽位拾取与合并规则（`Body`）、医疗门槛、框架自己的负重计算、按住攻击键的连发、以及衰减节拍（`Item.HandleDecay`）—— 而它的每个公开字段背后都站着一个声明成员，所以模组物品与原版物品是同一种东西，而不是压缩版。`ItemDeclarationParityTests` 用一个把每个成员都写满的定义驱动构建点，只要还有任何一个公开字段无法声明就会失败：游戏更新加一个字段时，它会被回答，而不是被默默继承。其中三个是拒绝而不是写入：`RecognitionMinimum` 为负、`SlotRotation` 不是有限值、以及 `JumpHeightMultiplierChange` 小于等于 `-1` —— 游戏那边是 `height *= value + 1`，因子会变成零或负数。衰减词汇里故意没有电池那一位：它由声明 `Battery` 设上，因为游戏的衰减节拍会去排空那个组件；带词汇之外任何一位的值会被拒绝，而声明了条件却没有正的 `DecayMinutes` 时，物品照常注册，只在加载时报告这些条件管不到任何东西。

`RecognitionMinimum` 默认为 **0**。游戏自己的数据类留下的是 2（`public Recognition rec = new Recognition(2)`）；它自己按局部变量构建的 218 个物品定义里有 201 个覆盖了它、24 个继承它（那几个背包和整套衣物就在其中），而模组作者两条路都没有，所以模组物品拿到的就是这个初始值。后果是玩家看得见的：悬停提示和 HUD 读到的是 `unknownobject`，提示里还打印着一个声明从未选过、也没有任何成员能改的 INT 要求 2 —— 只要玩家 INT 低于 2 就会这样，而一次洗脑就会把 INT 打到 0。声明一个正值就是主动启用游戏自己的这套机制，提示里打印的就是声明的那个数。

**使用自绘图片的静态建筑。** 固定在原地、无需继承原版行为的物件可以直接使用图片。将 `ModBuildingDefinition.SpritePath` 设为 `ModSprite.Embedded("sign.png", 16)`，留空 `TemplateId`，并将 `Health` 设为不小于 0.5 的有限数值。PNG 必须内嵌在注册该建筑的模组程序集中。每单位 16 像素时，32 × 16 像素的图片对应居中的 2 × 1 矩形碰撞框。`Solid` 默认为 `true`，会阻挡移动。路牌、笔记等只需选中且允许玩家穿过的物件可设为 `false`。通过 `SpawnComponents` 或下方的钩子添加交互。自行编写声明类时可以实现 `IModBuildingVisual`。

**建筑运行时钩子。** `context.BuildingRuntime` 让模组为每个自定义建筑 id 注册一个预制体钩子和／或一个实例钩子。预制体钩子收到一个朴素的 `ModBuildingPrefabRequest`（建筑／模板 id），返回组件类型名；Game Adapter 在运行时模板被缓存之前把它们挂上去。实例钩子收到一个 `ModBuildingInstanceRequest`（建筑／模板 id 加世界 X／Y／旋转），返回组件类型名；Game Adapter 在每一个自定义建筑克隆体变成活跃之前把它们挂上去。只会咨询归属模组自己的钩子。没有活的 `GameObject`、游戏类型或 Unity 类型穿过 Abstractions，也不新增线上消息；模组自己写的组件负责自己的初始化。

这些内容既不让内容字节过网络，也不新增 `NetMsg`：Game Adapter 在每个装了该模组的机器上本地绑定。

## 嵌入 PNG 贴图

`ModSprite.Embedded(resourceName, pixelsPerUnit = 16)` 返回的路径可用于
`IModItemVisual.BaseSpritePath`、穿戴贴图（含多个肢体的附加贴图）、液体遮罩、动画帧、
`IModTileDefinition.SpritePath` 和状态图标及其动画。原版资源路径和状态图标键仍可使用。
物品预览优先使用指定的静态基础图，未指定时使用基础动画的首个有效帧。缺失的动画帧会被跳过。
状态图标使用可选动画时，可以保留原版图标键作为后备。若静态图标与动画均不可用，则跳过该状态行。

资源逻辑名称长度为 1 至 240 个字符，不能包含控制字符、正反斜杠或冒号。每单位像素数为
1 至 1024 的整数。参数无效时会抛出 `ArgumentException` 或 `ArgumentOutOfRangeException`。
`ModSprite.TryParseEmbedded` 只解析引用。PNG 必须直接嵌入声明模组的程序集，宽高各不超过
512 像素，文件不超过 1 MiB。贴图以中心为轴心，采用点采样。方块需要将
`TemplateTileIndex` 设为原版方块索引（1 至 35），碰撞类型选择 `Grid` 或 `None`。
嵌入贴图的方块若依赖图片决定碰撞形状，框架会拒绝绑定。

各内容提供器按程序集和名称缓存图片，按缩放比例缓存贴图，销毁时释放。包括中途加入者在内，
各端都读取本地安装的资源。内容指纹只检查标识和结构版本，更新美术资源时应提升模组版本。
网络消息和存档都不包含图片数据。

## 相关阅读

- [模组接口契约](mod-api.md)
- [修改策略](modification-policy.md)
- [术语表](glossary.md)
- [为模组注册内容](../how-to/register-content.md)
- [模组自定义游戏行为](mod-api-behavior.md)

---

[文档总览](../README.md) > [参考](README.md) > 模组内容注册
