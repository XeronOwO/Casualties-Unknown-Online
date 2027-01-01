# 模组接口契约

[文档总览](../README.md) > [参考](README.md) > 模组接口契约

---

**读完这一页**，你能查到模组可以声明什么、CUO 真正强制什么、有哪些接口面，以及每一个接口面承诺到什么程度。这是模组作者写代码所依据、框架也照此履行的契约；背后的道理在[模组的一生](../internals/mod-loading-lifecycle.md)与[权限与安全](../internals/permissions-and-security.md)。还没写过模组的话，先读[你的第一个模组](../start/your-first-mod.md)。

## 模组可以引用什么

通过 `CasualtiesUnknownOnline.Abstractions.dll` 调用 CUO 的公开服务。编译插件外壳还需要 BepInEx 和 Unity。
调用游戏私有代码时，模组需声明[原生绑定](glossary.md)。按名称对 CUO 内部实现打[补丁](glossary.md)时，
要自行核对目标版本。[修改策略](modification-policy.md)列出了各层的兼容承诺和诊断方式。

## 模组是怎么被加载的

BepInEx 依次加载各个插件，并调用各自的 `Awake`。CUO 等到第一次更新时再读取全部声明和本机的启动选择。它只在启用的模组中解析依赖，按顺序调用 `Bind`、`Initialize` 和 `Start`，之后每帧调用 `Update`，退出时按加载的逆序关闭。

普通 CUO 模组的 BepInEx 外壳应留空。即使 BepInEx 已经载入程序集，玩家禁用的模组也不应执行任何功能。请在获准启动的模组入口里安装补丁、注册命令并启用其他功能。拼音搜索这类也能独立使用的模组可声明对 CUO 的软依赖。仅在未安装 CUO 时走独立安装补丁的路径，安装了 CUO 就由模组入口决定是否执行。

布局必须避开两个坑：

- **双实例陷阱。** BepInEx 实例化外壳（`BaseUnityPlugin`），CUO 实例化 `[CuoMod]` 类。让同一个类型同时扮演两个角色，会得到两个各自持有状态的实例，所以外壳与模组类永远是两个类型；`src/CasualtiesUnknownOnline.ModExample/` 就是标准布局。
- **编译外壳时带上加载所需的依赖。** 仓库示例引用 `BepInEx.Core` 包。生成的入门项目在设置
  `GameDir` 后引用已安装的 `BepInEx.dll`。两个项目还会引用 `BaseUnityPlugin` 所需的 Unity 类型。

## 清单

`[CuoMod]` 是唯一的清单元数据来源：id、显示名、版本、`NetworkMode`、`Permissions`、`Dependencies`、描述、`Namespace` 与 `NativeBinding`。

```csharp
[CuoMod("com.example.mymod", "My Mod", "1.0.0", NetworkMode = NetworkMode.Synchronized,
        Permissions = ModPermission.SendNetworkMessage | ModPermission.RegisterCommand,
        Dependencies = new[] { "com.example.dependency" }, Description = "...")]
public sealed class MyMod : ICuoMod   // ICuoService lifecycle + Bind
{
    public void Bind(IModContext context) { ... }   // once, before Initialize
    // ICuoService: Initialize / Start / Update / Stop / Dispose
}
```

**`NetworkMode`** 默认是 `Unspecified`，并在发现阶段被拒。其他拒绝原因：id 重复、类型是抽象或非公开、缺少公开无参构造函数、版本不符合 SemVer、权限位不认识、在 `ClientOnly`／`Cosmetic` 上声明了主机／状态类权限，以及依赖不合法或无法满足（目标缺失、自依赖、重复、成环 —— 传递失败会波及依赖它的模组）。声明了 `Namespace` 还会多三条：语法不合法、占用了保留的内置命名空间 `casualties_unknown`，或者该命名空间已被另一个已加载模组声明。一个被拒的模组永远不挡扫描：逐模组 fail-closed。

**`Permissions`** 从不隐含 —— 默认是 `ModPermission.None`。十个可声明标志与它们真正的执行点：

| 标志 | 它管住什么 |
|---|---|
| `SendNetworkMessage` | `IModNetwork` 的**发送与接收** |
| `RegisterCommand` | 主机命令注册（`IModCommands`） |
| `RegisterLocalCommand` | 允许通过 `IModConsoleCommands` 在本机注册斜杠命令，`ClientOnly` 和 `Cosmetic` 模组也可声明。使用 `HostRelayed` 时，主机也要注册同一条命令。 |
| `ExecuteHostAction` | 另外还管住 `ModCommand.IsHostAction` |
| `WriteGameState` | 主机持久化写入 `IModState`，以及当前世界的实验性 `IModWorldState`／物品数据 |
| `RegisterContent` | 模组内容注册（`IModContent`） |
| `ReadGameState` | 只读的游戏状态投影（`IModGameState`） |
| `SpawnEntity` | 世界实体生成（`IModEntitySpawn`）、世界物品生成（`IModItemSpawn`），以及地块／方块、结构与液体的放置接口面（`IModTilePlacement`、`IModStructurePlacement`、`IModLiquidPlacement`） |
| `AccessNativeApi` | 经过筛选的原生／游戏私有操作[注册表](glossary.md)（`IModNativeApi`） |
| `AuthorEffects` | 模组自写效果与物品动作接口面（`IModLiquidEffects`、`IModItemActions`）：通过 `IModEffectBody`／`IModEffectLimb`／`IModEffectItem` 的[命名操作](glossary.md)写一具**活着的**玩家身体、肢体或物品 |

**`Dependencies`** 列出的模组 id 会先于依赖方加载。**`NativeBinding`** 声明模组绑定的是游戏自己的哪些代码 —— 即[修改策略](modification-policy.md)里的 Tier 2。它是声明出来的**事实**，不是权限，也不是拒绝原因：`ModPermission` 才是 CUO 强制的部分，而这里 CUO 什么都不强制，所以未声明也无从探测，这条声明是「自愿坦白」，唯一的作用力来自同伴的对等规则。发现阶段会把空值（空串或纯空白）归一成「没有声明」，并写进 `[Mods] discovered …` 那行日志，于是主机的日志不用读任何模组源码就能回答「哪个模组绑了游戏自己的代码」。它买到的是可见性，绝不是稳定性：它点名的是游戏的东西，一次游戏更新就可能弄坏它，而 CUO 无从置喙。这条声明还会随[握手](glossary.md)一起走（每个 `ModInfoMsg` 都带着它），由主机的 `NativeBindingParity` 规则按模组 id 判定 —— 见[握手一致性](mod-api-network.md#握手一致性)。

## 生命周期与上下文

`ICuoMod : ICuoService` —— 标准生命周期由框架的泵在 Unity 主线程上驱动，每个阶段都被异常隔离。`Bind` 拿到的是 `IModContext`：

| 成员 | 语义 |
|---|---|
| `Session` | 每次读取都得到当前房间的快照。一次回调用同一份，下次回调再读。`MemberSteamIds` 列出其他成员，`LocalSteamId` 标识本机。先检查 `SessionActive` 再看 `IsHost`，因为临时断线时房主仍可能拥有 Steam 大厅。 |
| `Logger` | 模组自己的日志器，行里带模组 id（`[Mod:<id>]`）。 |
| `Network` | 模组消息通道，即[匿名通道](glossary.md)（anonymous tunnel）那一种形式。 |
| `Packets` | [声明数据包](glossary.md)（declared packet）：模组自己拥有的消息 id，带自己的发送方与投递策略和自己的[处理链](glossary.md)（packet chain），实验性。 |
| `Commands` | 主机权威命令。 |
| `ConsoleCommands` | 用 `ConsoleCommandDefinition` 声明[斜杠命令](../how-to/write-console-commands.md)的名称、别名、语法、补全、权限和作用域。`Local` 在本机执行，`HostRelayed` 由主机上的同一模组执行，结果回复发起人，已完成的共享作弊操作也会通知其他玩家。`ICommandInvocation.LocalSteamId` 是执行端的玩家 ID，`RequesterSteamId` 是发起人的 ID。`ResolvePlayers(selector)` 需要 `ReadGameState` 权限，以发起人为基准返回选中的玩家 ID。用 `PlayerName(id)` 标明每条结果对应的玩家。主机转发的作弊命令可以通过 `AwaitPlayer` 等待接收端调用 `ConfirmPlayerResult` 确认执行结果。 |
| `Localisation` | `RegisterCatalog(language, json)` 注册扁平语言表，键须在本模组命名空间下，框架内置文本保持不变。`Format(key, args)` 按本机语言生成界面文字，缺少翻译时依次回退到英文和键名。 |
| `State` | 主机持久化的模组状态。 |
| `WorldState` | 随当前 CUO 世界保存的实验性模组值；物品值使用 CUO 已有的物品 id。 |
| `Data` | 运行时按作用域声明的模组数据。 |
| `StatusRuntime` | 运行时的逐玩家／逐肢体模组状态值。 |
| `MoodleRuntime` | 本地逐状态的心情图标（moodle）表现解析器。 |
| `BuildingRuntime` | 逐模组的建筑预制体／实例钩子。 |
| `Configuration` | 本模组的[本地配置与主机规则](mod-api-services.md#模组配置)，支持自定义编辑器（实验性）。 |
| `Ui` | 本地浮窗和[原生设置分区](../how-to/add-a-ui-panel.md)（`RegisterLayout`，实验性）。 |
| `Content` | 模组内容注册。 |
| `LiquidEffects` | 为这个模组自己注册的液体内容登记自写效果函数，实验性。 |
| `ContentOwners` | 框架范围内的内容归属查询。 |
| `ResourceCompletion` | 逐模组的资源补全阶段。 |
| `GameState` | 只读投影：玩家状态，以及按[实例编号](glossary.md)读取任意一件物品。 |
| `EntitySpawn` / `ItemSpawn` | 世界实体生成／世界物品生成。 |
| `TilePlacement` / `StructurePlacement` / `LiquidPlacement` | 地块方块／多格结构／液体地块放置。 |
| `NativeApi` | 经过筛选的原生／游戏私有操作注册表。 |
| `SessionActivated` | 第一个成员的握手完成。**主机侧：永不触发** —— 读快照。 |
| `PlayerJoined` / `PlayerLeft` | 某个成员的握手完成／某个成员被移除（主机侧）。这不是世界内实体的加入。每个成员各触发一次，包括你自己。 |
| `SessionEnded` | 会话拆掉了。主机退出时客机不会收到针对主机的 `PlayerLeft`，只有 `SessionEnded`。 |

## 按用途查阅接口

要对照查看当前可做的扩展任务和仍存在的缺口，请读[模组 API 能力图](mod-api-capabilities.md)。

- [模组通信与会话兼容性](mod-api-network.md)
- [模组命令、界面与游戏状态](mod-api-services.md)
- [模组内容注册](mod-api-content.md)
- [模组自定义游戏行为](mod-api-behavior.md)
- [模组状态、数据与状态效果](mod-api-data.md)

## 一个模组的布局

```text
BepInEx/plugins/MyMod/MyMod.dll        <- BepInEx loads this (the shell)
```

外壳（`[BepInPlugin]` 加一个空的 `BaseUnityPlugin`）、`[CuoMod]` 类和清单元数据装在**同一个**程序集里。照抄示例：`src/CasualtiesUnknownOnline.ModExample/` 注册了 `echo`／`whoami` 命令，并且仍是双进程验证的目标。

## 版本纪律

- 线上版本就是 `ProtocolVersion.Current` 声明的值（`src/CasualtiesUnknownOnline.Runtime/Protocol/ProtocolVersion.cs`）。那个常量自己的注释写着政策，并保存着发布前那串已退役的线上变更日志 —— 这一页刻意不写任何数字，而且有门禁会让复述该值的现行治理文档变红。
- 这个号怎么走由决定 241 定，并不是「每次线上改动都抬」：首个正式发布之前，这条常量是冻结的基线（`UnreleasedBaseline`），协议变更不会移动它，所以发布前的线上改动随它的提交与票面走；自那次发布起，每一次有行为变化的线上改动都在同一次改动里抬高它。增加线上行为的模组遵循同一节奏，只在本地生效、只读、不引入线上变更的模组接口面则永远不碰它。声明数据包是模组自己的消息搭在既有模组帧上，所以声明一个数据包并不新增 CUO 自己的线上**种类**，数据包自己的版本就是模组的版本，和其他模组行为一样在握手时比较。帧本身归 CUO：框架给它加成员时（比如这次加的数据包 id），那就是一次普通的 CUO 线上变更，按同样的方式记录。
- 模组版本是严格的 SemVer 字符串，在发现阶段校验，带状态的模式按优先级比较。
- 64 KiB 上限是策略常量（`ModChannel.MaxPayloadBytes`）；调高它是一个与协议相邻的决定，不是线上格式的变更。

## 怎么知道它真的管用

上面每一条模组行为都有覆盖生产栈的纯托管测试（`tests/.../Mods/`）：发现与依赖排序、权限策略、SemVer、生命周期、消息路由与权限／限流门、声明数据包的策略矩阵及其失败路径（`ModPacketsTests`、`ModPacketsFailureTests`、`ModPacketsRailsTests`）、主机命令、模组状态存盘、本地模组界面、内容注册与内容目录、运行时模组数据与状态、建筑运行时钩子、读取游戏状态、实体／物品生成、地块放置、原生操作及其 GameAdapter 契约、握手矩阵、限流器、方向约定与线上往返。

测试全绿不等于开了一局游戏。示例模组同时是**双进程运行时验证目标**：把它部署到两台机器上并加入 —— 日志里会出现 `[Mods] discovered …`、准入这一对的握手、客机到主机的命令结果，以及 echo 往返；示例里的机器模组还带一条 `/machineuse` 控制台命令，用来在真实会话里驱动一次声明数据包。两台真实客户端由智能体按[验收工作流](../../acceptance/workflow.md)执行验收。

## 相关阅读

- [模组的一生](../internals/mod-loading-lifecycle.md) —— 加载顺序、泵与失败隔离
- [权限与安全](../internals/permissions-and-security.md) —— 一条声明买到了什么，以及 CUO 拒绝防什么
- [你的第一个模组](../start/your-first-mod.md) —— 最小的可用模组，一步步搭起来
- [给其他玩家发消息](../how-to/send-a-network-message.md) —— 网络接口面的实际用法
- [注册内容](../how-to/register-content.md) —— 内容接缝的实际用法
- [术语表](glossary.md) —— 权限、网络模式、原生绑定、内容 id、结构版本

---

[文档总览](../README.md) > [参考](README.md) > 模组接口契约
