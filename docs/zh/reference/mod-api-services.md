# 模组命令、界面与游戏状态

[文档总览](../README.md) > [参考](README.md) > 模组命令、界面与游戏状态

---

查阅运行中的模组能调用哪些服务，以及它们的权限、结果和失败行为。

## 主机命令

```csharp
context.Commands.Register(new ModCommand("heal", ctx =>
    $"healed {string.Join(" ", ctx.Arguments)} for {ctx.RequesterSteamId}",
    description: "Heal a member", isHostAction: true));
context.Commands.TryExecute("heal", new[] { "alice" }, result => { /* ... */ });
```

- **主机权威执行**：处理函数只在主机那份模组上跑。主机自己调用是同步完成的（回调先于返回）；客机调用会发出 `ModCommandRequest`（`NetMsg` 86），主机校验并执行自己那份，再用定向的 `ModCommandResult`（`NetMsg` 87）回答，按请求 id 结算客机挂起的回调。
- 执行前的框架检查：请求形状上限（名字 ≤64、参数 ≤16 个、每个 ≤256 字符、合计 ≤4 KiB）、发送方是已握手的成员、模组 id 与命令已注册、权限标志、逐客机请求速率上限（每秒 4 条、突发 8）。模组的处理函数仍是语义校验者，可以按 `ctx.RequesterSteamId` 做逐客机授权。
- 处理函数抛出的异常变成 `Success=false` 的结果，带上异常消息；输出上限 32 KiB（错误 4 KiB）。会话结束或框架停机时，挂起的客机回调以失败结算；下面的截止时间会更早结算其余的。
- **请求截止时间与有界的挂起表**：客机请求由结果帧、请求方自己的截止时间（`ModCommandPolicy.CommandRequestTimeoutMs`，10 秒，每帧扫一次），或上面的会话结束／停机失败来结算。截止时间是所有静默丢失的统一答案：主机丢掉的请求（限流、形状超限、不是已握手成员）与结果丢失的请求，都会让调用方拿到 `Success=false` 和 `timed out` 错误，而不是一直挂到会话结束。主机也从不回答超突发额度的帧 —— 回答会让一个灌流的同伴把主机的出站流量推过限制单个成员的令牌桶 —— 所以丢帧与结果丢失在调用方看到的是同一个可观测原因。每个模组最多同时有 `ModCommandPolicy.MaxPendingRequests`（32）个未结算请求；超过上限的调用在发送端被拒（`false`、无回调，与其他发送端拒绝同一个契约）。
- 客机侧的结果回调只发给请求方。请求 id 不认识的结果（已经超时的请求，或这份拷贝从没发过的请求）会被丢弃并留日志；失败结果里带着它的请求 id 与命令名。

## 模组界面

```csharp
context.Ui.Register("status", "My Mod Status", window =>
{
    window.Label($"session active: {context.Session.SessionActive}");
    if (window.Button("ping"))
    {
        context.Network.Broadcast(ModValue.Text("ping"));
    }
    var text = window.TextField(_lastText);
    _lastText = text; // the mod owns persistent UI state
});
context.Ui.Unregister("status");
```

- **作用域**：`IModUi` 是每个模组独有的本地界面注册表。在 `Bind` 中登记 id、标题和绘制回调，CUO 在界面可见时每帧调用回调。模组无需引用 Unity 类型。
- **不需要权限**：一个界面窗口本身碰不到网络、会话或游戏权威状态，所以任何网络模式都能用。要共享的界面状态仍然走 `IModNetwork`／`IModCommands`；窗口只是在本地把那份状态显示出来。
- **独立浮窗**：`Register` 向回调传入 `IModUiWindow`，可调用 `Label`、`Button`（点击时返回 true）、`TextField`（返回编辑后的文本）和 `Separator`。
- **独立联机页签（实验性）**。使用 `RegisterOnlineTab`、`ToggleOnlineTab`、`Preview`、`PreviewButton` 和 `ScrollPage` 构建[独立的任务页面](../how-to/add-a-ui-panel.md)。
- **原生设置分区（实验性）**：用 `context.Ui.RegisterLayout(id, title, draw)` 注册分区，联机窗口会出现[「模组」页](../how-to/add-a-ui-panel.md)。`IModUiLayout` 提供 `Row`、`Label`、`Button`、`TextField`、`Toggle`、`Dropdown` 和 `Slider`。交互控件的 id 在分区内必须唯一，模组在输入回调中保存新值。
- **规则**：id 或标题为空、绘制回调为 `null` 会被拒绝。浮窗和分区在同一模组内不能重名，均可通过 `WindowIds`、`IsRegistered`、`Unregister` 查询或注销。
- **失败隔离**：绘制回调抛异常，会在窗口里显示一行错误并由插件记日志；它永远不会破坏界面帧。
- **不改线上格式**：纯粹是本地表现。

## 模组配置

在 `Bind` 里通过实验性的 `context.Configuration` 注册一次，保留返回的 `IModSetting<T>`。在功能生效处读取 `Value`，用 `CanEdit` 判断当前能否编辑。输入无效、规则只读、模组已卸载或写入失败时，`TrySet(value)` 返回 `false`。传入 `DefaultValue` 即可重置。

想让玩家自行改键，可以在 `Bind` 中调用 `context.Configuration.Keybind("Inspect", "K", () => "检查物品")`，保存返回的实验性接口 `IModKeybind`。在 `Update` 中用 `Pressed` 判断刚按下的那一帧，用 `Held` 判断是否仍按住，提示文字用 `KeyName` 显示当前按键。默认键填写 Unity 的按键名。原版按键绑定页会显示模组名称和你提供的标签。改键和重置都会写回该模组的 BepInEx 文件，分区为 `[Input]`。输入文字、改键或切出游戏会中断持续按键，回来后需重新按下。

| 范围 | 文件分区 | 谁决定实际值 |
|---|---|---|
| `ModSettingScope.Local`（默认） | `[General]` | 各自决定，只保存在本机。 |
| `ModSettingScope.Rule` | `[Rules]` | 房主决定。成员收到首次公告前使用声明的默认值，收到后以本局为准。 |

成员加入或规则变化时，房主会发送完整规则。成员本机的开房默认值始终保留，离开会话后恢复使用。接收端会跳过未安装的可选模组，撤销本次公告中已消失的规则覆盖。已知规则中只要有一项无效，整次更新就会被拒绝。规则模板把模组规则放在 `[Mod.<id>]` 分区。只有 `HostOnly`、`Synchronized`、`Authoritative` 或 `RequiresAllPlayers` 模式可以注册规则。

- 默认每个模组使用[独立的 BepInEx 文件](configuration.md)。如果模组也能作为独立的 BepInEx 插件运行，可在注册首项前通过 `context.Configuration` 上的 `IModConfigurationFile<ConfigFile>.UseFile` 传入已有的 `Config`，沿用相同分区、键名和类型。只有使用这项可选功能时才需要引入 `BepInEx.Configuration`。
- 模组 ID 和键名长度为 1 至 96 个字符，允许英文字母、数字、下划线、连字符和点。点不能出现在首尾或连续出现。同一范围内的键名忽略大小写后也不能重复。每局最多 96 条模组规则，每条序列化后最多 512 个字符。
- `Toggle` 保存布尔值。`Slider` 使用有限的浮点数，包含两端边界。`Dropdown` 保存稳定的选项键。`Text` 的字数上限必须为正。字符串只能有一行，首尾不能留空，也不能包含控制字符。用函数提供标签和可选的悬浮说明，切换语言后下次绘制即可更新。
- `Custom<T>` 支持 `bool`、`int`、`float` 和 `string`，需要提供校验函数和绘制回调。自定义规则可通过 `valueLabel` 向客机展示本地化说明，避免直接显示编码后的值。某个编辑器绘制失败时，其他编辑器仍可使用。[编辑器示例](../how-to/add-a-ui-panel.md)展示了如何提交修改。

## 读取游戏状态

```csharp
if (context.GameState.CanRead)
{
    if (context.GameState.TryGetPlayer(steamId, out var player))
    {
        var hp = player.Vitals?.BrainHealth;
        var items = player.Inventory?.Items;
    }

    if (context.GameState.TryGetItem(itemId, out var item))
    {
        var where = item.Location;   // World、Carried、Contained、Applied 或 Terminal
        var limb = item.LimbIndex;   // 位置是 Applied 时，就是那条肢体
    }
}
```

- **作用域**：框架手里最新状态的只读投影，来源与内置联机界面完全相同 —— 玩家那一半走本来就在跑的 1 Hz 角色流，按编号读的物品那一半走框架自己的物品事实。局基线来自确定性内核。此视图只读取现有同步数据。
- **权限**：`ModPermission.ReadGameState` 控制此视图的读取权限。`CanRead` 表示模组是否声明了该权限。每次读取仍会检查权限，拒绝时记录日志并返回 false。
- **暴露的形状**：`IModPlayerState` 带 `SteamId`、`InWorld`、`Vitals`（`BrainHealth`、`Hunger`、`Thirst`、`Stamina`、`Energy`、`Temperature`、`Alive`、`Conscious`）与 `Inventory`（递归的 `IModInventoryEntry` 树：实例编号、物品 id、槽位／穿戴索引、状况、收藏标志、容器内容）。缺的那一半在对应快照到达之前是 null。
- **读取局与地层**。使用 `TryGetRun(out run)` 获取客户端已提交的局状态。快照提供局 ID、从零开始的地层序号、生态深度、教学标记和已完成的无尽重置次数（`EndlessLoops`）。钻地舱可以让生态深度前进两层，而地层序号只增加一次。缺少重置次数的旧基线按零读取。基线尚未到达时返回 `false`。此 API 为 `Experimental`。
- **按编号读物品**：`TryGetItem(instanceId, out item)` 回答「这件东西是什么、现在在哪」，用的是模组自己已经记下的编号，无论它此后搬到了哪里 —— 包括任何背包投影都到不了的地方。`IModItemState` 带实例编号、物品 id、`Location`、状况，以及物品自己的收藏标志，再加上该位置用得上的那些事实：作为[已装物品](glossary.md)（applied item）装在身上时是 `OwnerSteamId` 与 `LimbIndex`，随身或装在容器里时是 `OwnerSteamId`，掉在世界里则是 `X`／`Y`；只要这件东西属于某个容器就有 `ParentItemId` —— 装在容器里的物品是在它**里面**，而一件掉在世界里的物品也可能挂在容器上（世界容器的内容物就是记成挂在容器上的世界物品），所以父编号非 0 与「装在容器里」并不是同一件事。其余成员一律取中性值（`0`，肢体那条是 `-1`），所以「哪些成员有意义」由 `Location` 决定。
- **实时读取、不可变快照**：每次调用返回那一刻最新的缓存事实；返回的对象是副本，可以安全持有。远端离开世界或会话结束会清空玩家那一半的缓存。
- **不在这一片里**：本机玩家自己的角色状态不从这里暴露，它在原生操作的只读本机玩家投影里。方块与实体表同样不从这里暴露，按编号读里唯一的世界事实是一件已知物品的位置。

### 一件物品的编号跨过变换之后还算不算同一件

**一个实例编号只指一件物品，从出生到结束，而且永不复用。** 这件东西可以搬很多次，编号跟着它走：

| 这件东西经历了什么 | 编号会怎样 |
|---|---|
| 被捡起、被丢下、被穿戴、被放进容器、被交给别人 | 不变；`Location` 说明它去了哪 |
| 作为夹板、尸骸夹板或止血带装到某条肢体上 | 不变；`Location` 是 `Applied`，带那名玩家与那条肢体，而且它**不是**背包条目 —— 玩家并没有随身带着它 |
| 从那条肢体上取下来 | 不变；`Location` 变成取下它那个人的 `Carried` |
| 被消耗、被毁、被烹饪或被制作掉 | `Location` 变成 `Terminal`，这个编号就此结束 |

- **只有那三个定义能跨变换保住编号**，也就是 `splint`、`carcasssplint` 与 `tourniquet` 这三件东西，因为这由游戏决定：只有它们会被游戏重新变回一件物品。
- **其余肢体工具根本不会把这件东西变成别的什么。** 没有任何组件持有它，也没有任何路径把它变回物品，所以它永远不会变成已装物品：它留在原处，只是被扣掉一些状况 —— 冰袋、绷带、止痛纱布与缝合线都是如此。「不能保持形态」说的是没有回去的路，不是这件东西死了。
- **真正会结束原来那一行的是烹饪与制作**，出来的东西拿一个**新**编号：生肉的编号不是熟肉的编号，两者之间没有任何联系。
- **`Terminal` 不等于「没见过」。** 那一行仍然可读，好让「这个编号结束了」与「这个编号从未存在」分得开：前者 `TryGetItem` 返回 `true`，后者返回 `false`。编号永不复用，所以一个已经结束的编号不可能被后来的物品冒认。
- **`0` 不是物品，而 `false` 的意思是「这台客户端手里没有这份事实」。** `0` 是框架盖章之前 `IModInventoryEntry.InstanceId` 报的「还没分配」，所以 `TryGetItem(0, …)` 是 `false`；刚加入、还没收到加入检查点的客机手里一条物品事实都没有，于是那段时间里任何编号都返回 `false` —— 这也是 `false` 永远不等同于 `Terminal` 的第二个理由。
- **已装物品的状况是框架自己那份记录**，由身体自己的采集与画面上那条肢体组件保持同步，所以最多落后一步。取下来时交出去的是组件本身，不受这一步影响。

## 生成与放置

| 接口面 | 权限 | 前提与复制方式 |
|---|---|---|
| `IModEntitySpawn`（`context.EntitySpawn`） | `SpawnEntity` | 按游戏预制体 id（`BuildingEntity.id`，也就是 `Utils.Create` 接受的那个 id）创建运行时世界实体 —— `CanSpawn` 与 `TrySpawn(prefabId, worldX, worldY, rotation)` 就是这一片公开接口的全部。需要活跃会话且本机玩家在世界内。适配器通过 `Utils.Create` 创建本地 `BuildingEntity`，随后正常的 `BuildingEntity.Start` 上报路径发出既有的 `EntitySpawned` 消息，于是每一侧都在同一位置、同一旋转创建同一个预制体，并按同样的创建期数据处理（间歇泉液体类型、键盘锁密码、水晶色调）。支持游戏自带预制体与注册成静态内容的自定义建筑定义；它是生成／复制接口面，不是通用的组件或状态注入机制。 |
| `IModItemSpawn`（`context.ItemSpawn`） | `SpawnEntity` | 按游戏物品 id 或经 `ModContentKind.Item` 注册的自定义 id 创建一个世界物品预制体 —— `CanSpawn` 与 `TrySpawn(itemId, worldX, worldY, rotation)`。适配器通过 `Utils.Create` 创建本地 `Item`，随后正常的 `Item.Start` 上报路径发出既有的 `ItemSpawned` 通道。支持游戏自带与自定义物品预制体；模组自己的状态仍然属于 `IModState` 或显式的 `IModNetwork`／`IModCommands` 协调。 |
| `IModTilePlacement`（`context.TilePlacement`） | `SpawnEntity` | 在整数方块坐标上放置一格自定义地形地块，用注册为 `ModContentKind.Tile` 的稳定内容 id 寻址 —— `CanPlace` 与 `TryPlaceBlock(tileId, blockX, blockY)` 就是它的接口；适配器把它解析成确定性的自定义方块索引，调用原版 `WorldGeneration.SetBlock` 路径 —— 该路径早已被 CUO 的 `BlockPlaced` 转发监视（客机上报加主机仲裁／广播）。需要活跃的世界内会话，且目标格当前是空气；它只写一格方块 —— 不写结构，也不做世界生成分布。游戏自带方块索引不从这里暴露。 |
| `IModStructurePlacement`（`context.StructurePlacement`） | `SpawnEntity` | 在整数方块坐标上放置一座静态结构（`originX`、`originY` 是结构左下角方块），用 `ModContentKind.Structure` 的 id 寻址 —— `CanPlace` 与 `TryPlaceStructure(structureId, originX, originY)` 就是它的接口；每个非空气格解析成游戏自带方块索引或自定义地块内容 id，走同一条 `SetBlock` 路径。适配器在第一次写入之前预检整座结构 —— 每个非空气格都必须在当前世界内、且落在空气上 —— 所以失败的请求绝不会留下半座结构。这条运行时接口面不套用世界生成分布，也不消费生成数量：自动放置是另一条生成期接缝。 |
| `IModLiquidPlacement`（`context.LiquidPlacement`） | `SpawnEntity` | 用 `ModContentKind.LiquidTile` 的 id 放置一格自定义世界液体（`TryPlaceLiquid`）或发起一次漫灌（`TryFloodFill`），走原版 `FluidManager.SetLiquid`／`StartFill` 路径。`CanPlace` 反映声明的标志，每次调用也会再强制一次。需要活跃的世界内会话：`TryPlaceLiquid` 要求世界内的空气格，`TryFloodFill` 要求世界内的种子格（`maxFill` 非正数时用定义里作者写的 `MaxFloodFill` 上限），而且未知或映射失败的液体地块会在任何写入之前被适配器拒掉。CUO 的流体网格是主机权威的，所以这个接口面只在主机／单人那份上写入 —— 客机调用会被拒绝并留日志，客机发起的放置应放进主机权威的 `IModCommands` 调用里。游戏自带的流体字节与资源支持的视觉模式不从这里暴露；自动的世界生成分布仍是另一条生成期接缝。 |

这里的每个接口面都复用表里点名的那个标志：`CanSpawn` 与 `CanPlace` 反映这份模组拷贝有没有声明它，每次调用也会再强制一次（否则返回 false 并留日志）。策略本来就拒绝在 `ClientOnly`／`Cosmetic` 上出现这些标志，所以只有带状态的模组能生成或放置。

预制体 id 非法、坐标不是有限值、会话不在世界内、缺权限，或适配器拒绝（预制体未知或不是 `BuildingEntity`），都会返回 false 并留日志；适配器创建出来的非实体预制体会被销毁，绝不留成只在本地存在的幽灵。这些接口面都不新增 `NetMsg`。

### 联机世界中的爆炸

`context.Explosions` 需要 `AuthorEffects` 和 `SpawnEntity` 权限。模组应使用 `Synchronized`、`Authoritative` 或 `RequiresAllPlayers` 模式，并在进入世界后调用。主机核实触发条件后调用一次 `TryDetonate(blast)`。成功后，通过仅主机可发送的模组数据包通知客机，附上事件的唯一标识和约定的伤害参数。每台客机对这次事件调用一次 `TryReplay(blast)`，播放声效和画面效果，并计算本地角色受到的影响。地形和建筑的变化沿用 CUO 的同步机制。这两个方法本身都不发包。中途加入和读档时不要重放已经发生的爆炸。

`ModExplosion` 使用世界坐标，默认伤害参数与原版一致。数值必须有限。半径须大于 0 且不超过 100，速度范围为 0 到 1,000，概率范围为 0 到 1，伤害和出血量范围为 0 到 100,000。出血量下限不能大于上限。参数无效或调用方身份不符时返回 `false`。

### 为肢体止血

在物品或液体的使用回调里，通过患者的 `IModEffectLimb` 调用 `SetVital` 或 `AddVital`，修改 `ModLimbVital.Bleed`。CUO 会上报本机角色实际止住的出血量。主机对每次治疗只结算一次，并继续模拟自然凝血。直接改写游戏的 `bleedAmount` 字段会漏掉这次上报。

分阶段治疗时，如果某一步发生在回调之外，可在患者这一端的游戏线程上调用 `context.Treatments.TryReduceBleeding(limb.GetInstanceID(), 0.8f)`，止住当前出血量的 80%。这个实验性接口供拥有 `AuthorEffects` 权限的联机模组在进入世界后使用。请传入本机角色当前的 Limb 组件实例 ID，切勿把它发给其他玩家。止血比例必须大于 0 且不超过 1。比例无效、肢体不存在或已断离、目标是其他玩家的显示副本，或伤口没有出血时，调用返回 `false`。同一次治疗只用一种方式，回放事件时不要重复治疗。

## 原生操作

```csharp
if (context.NativeApi.CanAccess)
{
    // The registered operation set (Game Adapter-curated, not arbitrary reflection):
    // the probe answers whether this adapter build provides an operation at all.
    if (context.NativeApi.CanInvoke(ModNativeApiOperations.LocalPlayerState))
    {
        // ... and every operation is reached through its own typed projection.
        if (context.NativeApi.TryGetLocalPlayerState(out var local))
        {
            var x = local.X;
            var y = local.Y;
            var hp = local.BrainHealth;
        }
    }
}
```

Game Adapter 按名称注册只读操作。`CanAccess` 只检查模组是否声明了 `ModPermission.AccessNativeApi` 权限。`CanInvoke` 还会检查当前版本是否注册了该操作。`IModNativeApi` 的每个读取方法都会再次检查这两项。缺少权限时，读取返回 false 并记录日志。

- `local.player.state`（`ModNativeApiOperations.LocalPlayerState`）通过 `IModNativeLocalPlayerState` 返回本机角色的位置、生命体征、意识值及存活和清醒状态。
- `player.body.owner`（`ModNativeApiOperations.PlayerBodyOwner`）查询当前角色属于哪位玩家，本机角色和远端角色都可以查。在游戏线程调用 `TryGetPlayerBodyOwner(body.GetInstanceID(), out var playerId)`，传入 **Body 组件**的实例 ID。负数也有效。查看队友的医疗面板时，面板使用的临时身体副本也能查到对应的队友。其他未激活的身体、已销毁的身体或不属于玩家的身体都会返回 false，玩家 ID 为零。未进入游戏时结果相同。实例 ID 只在本机当前场景中有效，不能存档或发给其他玩家。查询结果可用于显示角色信息。处理网络请求时仍须独立核实发送者身份。

操作可以返回标量 ID、类型明确的快照或[值](mod-api-network.md#值)。接口不传递 Unity 对象或游戏程序集中的对象。要新增操作，先声明有明确类型的方法，在运行时和 Game Adapter 中实现它，再在 `ModNativeApiOperations` 中添加常量，通过 `IsRegistered` 注册，并更新 `docs/contracts/abstractions-api-baseline.txt`。新增写操作前，需要明确使用场景、裁决方和同步方式。

## 控制台参数补全

`IArgumentCompleter` 为一个参数返回一组 `CommandCompletion` 候选。默认情况下，Tab 在这组候选里循环。如果某个候选会引出一组新选项，例如复合参数中的键，就为它设置 `ResetCycle = true`（实验性）。下一次查询时，`ICompletionContext.Partial` 就是刚插入的前缀。完整示例见[写一条控制台命令](../how-to/write-console-commands.md)。

## 资源补全

`IModResourceCompletion`（`context.ResourceCompletion`）让模组为控制台的资源位置参数（`CommandArgumentKind.ResourceLocation`）注册自己的补全阶段。它是控制台补全扩展点在模组接口面上的化身：一个阶段收到 `ResourceLocationEntry`（规范 id、内容类别，以及归属来源的显示名），只回答一个问题 —— 这条条目匹配这个前缀吗？

```csharp
[CuoMod("cuo.pinyinsearch", "Pinyin Search", "0.1.0", NetworkMode = NetworkMode.ClientOnly,
    NativeBinding = "PlayerCamera.RefreshRecipeList")]
public sealed class PinyinSearchMod : ICuoMod
{
    public void Bind(IModContext context) =>
        context.ResourceCompletion.TryRegisterMatchStage("pinyin", new PinyinSearchStage());

    public void Initialize() { } public void Start() { } public void Update() { }
    public void Stop() { } public void Dispose() { }
}

internal sealed class PinyinSearchStage : IResourceLocationMatchStage
{
    public bool Matches(ResourceLocationEntry entry, string prefix) =>
        entry.DisplayName.Length > 0 && PinyinMatcher.Contains(entry.DisplayName, prefix);
}
```

- **候选顺序**先看完整标识符是否精确匹配，再依次匹配标识符、路径和显示名的前缀。
  之后查找路径或显示名中包含输入片段的条目，最后按注册顺序调用模组的匹配阶段。
  例如，输入 `jam` 或 `example:jam` 都能找到 `example:chipjammer`。指定 `example:` 后，
  所有阶段都只在这个命名空间内查找。滚动列表或使用方向键可以查看全部结果，选中后填入完整标识符。
- **逐模组且本地**：阶段表属于注册它的模组（同一个 id 在两个模组里就是两条注册），只活在本地进程里，从不发送到任何地方 —— 控制台补全发生在玩家正在打字的那个客户端上，所以主机上从来不需要有阶段。
- **不需要权限标志**：阶段能做的只是拓宽本机玩家自己控制台的候选，所以任何模组都能注册。`ModPermission` 管的是会改变共享状态或他人状态的那些接口面，不是这一个。
- **生命周期与查询快照**：这张表与进程同寿（模组每个进程只发现一次，和它的内容注册一样），`TryUnregisterMatchStage` 是阶段离开它的唯一途径。一次补全查询按它开始时已注册的阶段排序，所以查询进行中又有阶段注册或注销，改变的是下一次查询，不是正在跑的那次。（阶段在 `Matches` 里回调目录自己的查询，那是模组自己的递归 —— 目录在那里不做任何承诺。）
- **安全栏**：一个模组最多持有 8 个阶段。阶段为 null、id 为空白、id 超过 128 字符、id 重复以及超过上限，都会返回 `false` 并留日志（`[ContentId]`）；`TryUnregisterMatchStage` 只会移除调用方模组自己的阶段。
- **失败隔离**：目录里有一个阶段抛异常时，这条条目按「不匹配」算，其余阶段照常运行，失败按 debug 级别记录 —— 因为这条路径是逐按键、逐条目在跑。模组的异常永远不会弄坏控制台。
- **稳定性**：`IModResourceCompletion`、`IResourceLocationMatchStage` 与 `ResourceLocationEntry` 属于 `Experimental`（见[修改策略](modification-policy.md)）；已随仓库发布的拼音搜索模组是这条接缝的第一个消费者，也是注册方式的完整示例（`src/CasualtiesUnknownOnline.PinyinSearch.Core/PinyinSearchMod.cs`）。

## 相关阅读

- [模组接口契约](mod-api.md)
- [修改策略](modification-policy.md)
- [术语表](glossary.md)
- [读取游戏状态](../how-to/read-game-state.md)
- [编写控制台命令](../how-to/write-console-commands.md)

---

[文档总览](../README.md) > [参考](README.md) > 模组命令、界面与游戏状态
