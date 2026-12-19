# 模组状态、数据与状态效果

[文档总览](../README.md) > [参考](README.md) > 模组状态、数据与状态效果

---

查阅模组如何保存状态，以及怎样确定运行时数据的归属和有效期。

## 模组状态

```csharp
context.State.TrySet("loadout", ModValue.Map(                // host-only + WriteGameState
    ("weapon", ModValue.Text("rifle")),
    ("mags", ModValue.Integer(3))));
context.State.TryGet("loadout", out var loadout);
context.State.TrySetSchemaVersion(2);
```

- **作用域**：`IModState` 按模组 id 划分 —— 一个模组只能读写自己那一条。值是 `ModValue`（见[值](mod-api-network.md#值)），框架因此能编码它、给它设结构上限、把它写进日志，而字段含义仍然归模组：格式、结构与迁移都是模组自己的事。
- **存档权只属主机**：`TrySet`／`TrySetSchemaVersion`／`TryRemove`／`TryClear` 需要主机角色**并且**有 `ModPermission.WriteGameState`。客机那份 `CanWrite` 是 false，也读不到主机的表；需要主机状态的同步类模组要通过 `IModNetwork`／`IModCommands` 协调。
- **持久化**：主机在 `BepInEx/config/CasualtiesUnknownOnline.mod-state.bin` 写一个带版本的 protobuf 文件（临时文件加替换，原子写）。每次写入落盘整张表；内存中的表是进程级的，在发现／`Bind` 之前加载一次。每条记录存的是该值的规范编码。文件不存在视为空表；文件损坏或版本不认识则带一行警告退化成空表；单条值读不回来时，按名字带着原因丢掉它；文件版本 1 存的是模组自己选的字节，整份拒绝而不是重新解释。绝不启动崩溃，也绝不猜着迁移。
- **世界边界**：这张表跨世界共用。要保存只属于当前 CUO 世界的数据，请用 `context.WorldState`；不要用任一存储复制 CUO 已经拥有的事实。
- **元数据**：文件里带模组 id、模组版本（最后写入方）与模组自己声明的[结构版本](glossary.md)。`SchemaVersion` 默认 1；框架原样存下、不替你迁移。
- **模组缺失时的策略**：当前未加载的模组，它那条记录原样保留，模组回来时数据还在。
- **安全栏**：键 ≤128 字符、每个模组 ≤1024 个键、单值的编码 ≤64 KiB，另加数据模型自己的结构上限。越界是拒绝加一行日志，日志会点出模型内部的路径，绝不静默截断。

## 随世界保存的模组数据

`context.WorldState` 把模组数据保存在当前 CUO 世界中，而不是跨世界共用的配置表。该接口目前为实验性。`TryGet`、`TrySet`、`TryRemove`、`TryClear` 和结构版本写入都要求主机、活动的 CUO 世界及 `ModPermission.WriteGameState`；`CanWrite` 会报告当前是否满足这些条件。客机不会收到主机那份表。只有下一次成功完成世界归档切片时，数据才会进入存档；写入调用不会立即落盘，也不会自动发给客机。

```csharp
if (context.WorldState.CanWrite)
{
    context.WorldState.TrySetSchemaVersion(1);
    context.WorldState.TrySet("ritual", ModValue.Text("complete"));
    context.WorldState.TryGet("ritual", out var ritual);
}

// 若要从 GameState 查询该物品 id，请声明 ReadGameState 权限。
if (context.WorldState.CanWrite
    && context.GameState.CanRead
    && context.GameState.TryGetItem(itemInstanceId, out var item))
{
    context.WorldState.Items.TrySet(item.InstanceId, "quality", ModValue.Integer(3));
}
```

要让设置和进度跨世界跟随模组，使用 `IModState`；只属于当前世界的数据使用 `IModWorldState`。`WorldState.Items` 通过 CUO 已有的物品实例 id（`IModItemState.InstanceId`）附着数据，不支持任意原生对象或世界实体。若要通过[游戏状态投影的 `IModGameState.TryGetItem`](../how-to/read-game-state.md) 查询物品 id，还须声明 `ReadGameState`；物品数据操作需要主机权限。未知物品或已进入终端状态的物品不会提供数据。成功切片时未纳入归档的物品，其附加数据也不会保留。此接口不会创建通用实体身份或组件生命周期。

世界级与物品级数据共用每模组 1024 个值的上限，此外还受现有键和 `ModValue` 编码上限约束。`Keys` 与 `Count` 只统计世界级值。结构版本和迁移由模组负责；CUO 会保存版本号，但不会替模组迁移数据。联机实时共享仍须明确使用现有类型化网络消息或主机命令。

## 运行时模组数据

```csharp
// Local-only presentation/config/debug state: never leaves this process.
if (context.Data.TryDeclare("settings", ModDataScope.LocalOnly))
{
    context.Data.TrySet("settings", ModValue.Map(("volume", ModValue.Number(0.8))));
    context.Data.TryGet("settings", out var current);
}

// Shared state: the host owns the value; a guest keeps a mirror only after
// applying a host-originated value received over context.Network.
if (context.Data.TryDeclare("score", ModDataScope.Shared))
{
    var score = ModValue.Integer(42);
    context.Data.TrySet("score", score);                        // host only
    context.Network.Broadcast(score);                           // the same value, typed
    context.Data.TryApplyShared("score", value, senderSteamId);  // guest, in MessageReceived
}

// Host-authoritative state: the framework keeps no guest mirror.
if (context.Data.TryDeclare("hostSecret", ModDataScope.HostAuthoritative))
{
    if (context.Session.IsHost)
    {
        context.Data.TrySet("hostSecret", ModValue.Binary(secret));
    }
}
```

- **作用域**：`IModData` 是逐模组、进程本地、**临时**的运行时存储。它不是 `IModState`，也不是通用快照服务。模组为每个槽位声明一次作用域，然后以 `ModValue` 读写，上限与持久状态存储一致（键 ≤128、单值的编码 ≤64 KiB、每模组 ≤1024 个槽位）。值不可变，所以读回来的就是那个值本身，调用方之后再改自己的数组也够不到已存的槽位 —— 两个方向都没有副本要记。
- **不持久化，也不自动同步**：值只活在当前进程里。要持久化的值放 `IModState`；协作玩法事实放 CUO 有类型的内核领域。框架从不发送运行时数据值 —— 共享镜像由模组自己、用从 `IModNetwork` 收到的值显式套用，所以不存在隐藏的 JToken／JObject 快照协议。
- **作用域取值**：`LocalOnly` —— 任何网络模式都行，任何角色都能读写与移除。`Shared` —— 只有带状态的模式（`Synchronized`、`Authoritative`、`RequiresAllPlayers`），且模组必须声明 `SendNetworkMessage`（镜像要有意义就得有传输）；主机是唯一写入方，客机用会话主机的 SteamId 调 `TryApplyShared` 存一份本地镜像。`HostAuthoritative` —— 带状态的模式外加 `HostOnly`；框架存储里只有主机能读写，客机没有镜像，需要值就用 `IModCommands`／`IModNetwork` 协调。
- **角色门**：`Shared`／`HostAuthoritative` 槽位上的 `TrySet` 与 `TryRemove` 需要主机角色。`TryApplyShared` 需要客机那份拷贝、`Shared` 槽位，且发送方等于会话主机。这些检查都会留日志并返回 false，绝不静默忽略。
- **迁移对照**：CUCoreLib 那些零散的自定义数据／快照模块，迁移方式是声明一个作用域，再用既有的有类型 `IModNetwork`／`IModCommands` 接口面做传输。不要把通用的 JObject 快照登记表照搬过来。

## 运行时模组状态

```csharp
// Declare a typed body-formula status the GameAdapter knows how to project:
if (context.StatusRuntime.TryDeclare(
        "strength.potion",
        ModStatusScope.Body,
        ModDataScope.Shared,
        projectionKind: ModStatusProjectionKind.BodyFormula))
{
    var projection = new ModBodyFormulaProjection { MaxEncumbrance = 2f, Immunity = 5f, HeartRateOffset = 12f };
    context.StatusTransport.TryBroadcastBodyStatus(
        "strength.potion", playerSteamId, projection.ToValue());
}

if (context.StatusRuntime.TryDeclare("bleeding", ModStatusScope.Limb, ModDataScope.Shared))
{
    context.StatusTransport.TryBroadcastLimbStatus("bleeding", playerSteamId, limbSlot, value); // host only
    context.Network.MessageReceived += (sender, value) =>
    {
        if (context.StatusTransport.TryHandleStatusUpdate(sender, value))
        {
            return; // other mod-message traffic continues here
        }
    };
}
```

- **作用域**：`IModStatusRuntime` 是静态内容 `ModStatusDefinition` 在运行时的对应物。值临时、进程本地，以「状态 id、玩家 SteamId、可选肢体槽位」为键。值自身的结构与版本归模组自己。
- **作用域规则**：与 `IModData` 同一套 `ModDataScope` —— `LocalOnly` 任意角色；`Shared` 主机写、客机显式套用；`HostAuthoritative` 仅主机且客机无镜像。
- **有类型传输**：`IModStatusTransport` 把已提交的共享值以带版本的 `ModStatusUpdate` 帧发布到既有的 `IModNetwork` 通道上。主机调 `TryBroadcastBodyStatus`／`TryBroadcastLimbStatus`（以及对应的移除重载）；每一侧都在自己的模组消息处理函数里调 `TryHandleStatusUpdate`，于是来自主机的帧会自动套用或移除客机镜像。主机消费自己的广播回响，但不会重复套用。帧本身就是一个模型值，它的字段名就是它的契约（`id`、`scope`、`player`、`limb`、`schema`、`remove`、`value`）：不认识的字段被忽略，缺了必需字段的帧被点名拒收。
- **客机请求路径**：这条接缝不新增框架命令。需要主机修改共享或主机权威状态的客机仍然用 `IModCommands`；主机命令处理函数是语义校验者，校验通过后调用一个 `TryBroadcast*` 辅助方法发布已提交结果。
- **有类型投影**：`TryDeclare` 可以带一个可选的 `ModStatusProjectionKind`（`BodyFormula` 或 `LimbPhysiology`）。带了这个值，模组的状态值就应该是配套的投影（`ModBodyFormulaProjection`／`ModLimbProjection`，用 `ToValue()` 构造）；GameAdapter 只读这些众所周知的字段映射，并在本地原版 `Body`／`Limb` 完成自身更新之后套用叠加值。没有游戏或 Unity 类型穿过 Abstractions。
- **投影覆盖的字段**：身体侧有 `MaxEncumbrance`、`TotalEncumbrance`、`Immunity`、`JumpSpeed`、`AveragePain`，以及 `HeartRateOffset`、`RespiratoryRateOffset`、`BloodPressureOffset`；肢体侧有 `BleedAmount`、`SkinHealth`、`MuscleHealth`、`InfectionAmount`。循环系统的偏移通过专门的 `Body.HandleCirculation` 前缀／后置接缝套用：原生公式之前先去掉上一次的偏移，公式之后再套上当前偏移，于是这些每帧重算的值稳定在「原生基数加模组偏移」上，而不是每帧被抹掉。原版心情图标行由 `ModStatusMoodleProjection` 通过 `MoodleManager.AddAllMoodles` 的前缀／后置补丁喂给，不走身体叠加。肢体作用域的状态可以用 `ModStatusDefinition.ShowPerLimbMoodles` 选择「每个受影响肢体一行」，用 `LimbMoodles` 把不同肢体路由到不同心情图标描述符，并用心情图标层的 `LimbDisplayNameFormat`／`LimbDescriptionFormat` 模板生成带肢体名的提示文本。
- **本地心情图标解析器**：`IModMoodleRuntime` 让模组为每个运行时状态 id 注册一个解析器。解析器收到一个朴素的 `ModStatusMoodleRequest`（状态／玩家／肢体身份加模组自己的载荷），返回一个静态心情图标 id。GameAdapter 的本地心情图标行投影会对每个活跃的身体／肢体存在调用它，解析器缺失或返回 null 时退回静态的状态／心情图标路由。这是 CUCoreLib `RegisterBody`／`RegisterLimb` 回调的 CUO 安全替代：没有 `Body`／`Limb`／游戏委托穿过 Abstractions，而且它是只在本地生效的表现，没有线上消息。
- **边界**：`None` 状态是模组自己的值，永远不被 GameAdapter 解释 —— 只有身体／肢体投影状态会到达原版层，存储变更事件是内部的。不新增 `NetMsg`，也不抬协议号：有类型的帧搭在既有的 `NetMsg.ModMessage` 通道上，也不引入任何通用 JObject 快照。

## 相关阅读

- [模组接口契约](mod-api.md)
- [修改策略](modification-policy.md)
- [术语表](glossary.md)
- [跨会话保存模组数据](../how-to/save-mod-data-across-sessions.md)
- [模组通信与会话兼容性](mod-api-network.md)

---

[文档总览](../README.md) > [参考](README.md) > 模组状态、数据与状态效果
