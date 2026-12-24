# 修改策略

[文档总览](../README.md) > [参考](README.md) > 修改策略

---

**读完这一页**，你能分清 CUO 的哪些接口面是[契约](glossary.md)、哪些只是实现，知道模组可以给什么打[补丁](glossary.md)、这份自由换来什么，也清楚一个需求要怎样才变成接口的一部分。契约本身在[模组接口契约](mod-api.md)；一个**新**系统该待在哪里，在[仓库地图与坑](../contributing/repository-map-and-pitfalls.md)；这一页点名的[稳定性分级](glossary.md)（stability level）逐条记在 [`../../contracts/abstractions-api-baseline.txt`](../../contracts/abstractions-api-baseline.txt) 里。
- [模组通信与会话兼容性](mod-api-network.md#握手一致性) —— 声明如何影响握手与准入

## 什么是契约

| 接口面 | 地位 |
|---|---|
| `CasualtiesUnknownOnline.Abstractions` 的公开 API | **契约。** 通过这个程序集调用 CUO 对模组提供的公开接口。插件外壳还要引用 BepInEx 和 Unity。 |
| `CasualtiesUnknownOnline.Runtime` | **实现。** 它公开只是因为插件要把自己组合起来；对模组没有任何承诺，形状可以在任何一次提交里改。 |
| `CasualtiesUnknownOnline.GameAdapter` | **实现。** 框架正式运行时，由这一层绑定 `Assembly-CSharp`。其内部实现依赖具体的游戏版本。 |
| 游戏程序集（`Assembly-CSharp`、Unity 各模块） | **原生代码。** CUO 公开接口独立于这些程序集。外壳通过 Unity 加载。模组调用游戏代码时，需按下方的[层级](#层级)声明绑定。 |

**可见性规则。** 一个类型或成员默认取它实现所需的最小可见性。只有经过设计、写入文档并复核过的能力，才成为对第三方的公开契约 —— 「它编译得过，因为它当时是 public」不算契约；框架要和自己测试共享的一切，正常形态是 `internal` 加 `InternalsVisibleTo`。这条规则、它的理由和强制它的门禁，写在[门禁与绑定规则](../contributing/gates-and-rules.md)第 14 条。

## 层级

兼容性是分层的，不是一刀切；模组取**能表达自己特性的最窄那一层**。这些层级存在的意义，是让「不在契约里」永远不必等于「不许做」：

| 层级 | 模组绑的是什么 | 它得到什么 | 它要承担什么 |
|---|---|---|---|
| 0 | `Abstractions` 的公开 API | 契约：[稳定性分级](#稳定性分级)与受门禁看管的基线 | 除了 API 自身的规则，没有别的 |
| 1 | CUO 自己的实现（`Runtime`、`GameAdapter`），按名字打[补丁](glossary.md) | 被允许，且不被当作敌意行为 | 接受补丁不带任何承诺 |
| 2 | 游戏自己的代码 | 一份**声明出来的**绑定：仍然是 CUO 模组，对主机可见、可做对等检查 | `[CuoMod]` 的 `NativeBinding` 声明，以及游戏更新带来的变动 |
| 3 | 任何东西，作为不受管理的 BepInEx 插件 | 完全不受约束 | 完全没有可见性 —— 没有主机看得见它 |

第 3 层不是要被打倒的敌人；它正是第 2 层存在的理由，因为一个在 CUO 之外绑定游戏的模组，对每一台主机都是隐形的。CUO 不探测未声明的绑定（见[给 CUO 自己打补丁](#给-cuo-自己打补丁)），所以这份声明是自愿的坦白，唯一的作用力来自主机自己的对等规则：声明随[握手](glossary.md)一起走，主机用自己的 `NativeBindingParity` 规则去判 —— 允许、告警（默认）或要求（见[握手一致性](mod-api.md)）。

只要精心维护的原生操作注册表能表达这个特性，它就是更好的答案 —— 注册表是契约的一部分，层级不是。当好几个模组绑同一样东西时，那就是[提升漏斗](#提升漏斗)所说的信号：该做的是往 API 里加一项，而不是把层级放宽。

## 稳定性分级

| 面向模组作者的支持级别 | 适用范围 |
|---|---|
| 支持级 | 归为 `Stable` 的公开 API。 |
| 有限支持级 | 标为 `Experimental` 的公开 API 可以随 CUO 开发而调整。标为 `Advanced` 的公开 API 可以随游戏版本变化。 |
| 不保证稳定兼容级 | 直接修改 CUO 实现或游戏代码的补丁，以及未纳入 CUO 管理的 BepInEx 集成。原生绑定声明供会话进行对等检查。 |

`Obsolete` 标记处于迁移期的现有 API。它在迁移期间可用，之后可以移除。

`Abstractions` 的每一个公开接口面都有分级，写在类型上 —— 当某个成员和它所属类型不同时，写在那个成员上 —— 用 `[ApiStability(ApiStabilityLevel.<级别>)]` 声明。**没有这个特性的接口面就是 `Stable`**，所以分级是有人做过的声明，绝不是碰巧发生的默认值。

| 级别 | 作者可以依赖什么 |
|---|---|
| `Stable` | 当前构建正式支持的模组 API。 |
| `Experimental` | 有文档、可以用，但在定型之前允许变动。新接口面从这里开始；它变成 `Stable` 的路子就是下面的提升漏斗。 |
| `Advanced` | 按文档支持，但形状跟着**游戏**走、而不是跟着 CUO 自己的模型走，所以一次游戏更新可以在没有任何 CUO 接口决定的情况下挪动它。原生逃生口就是典型例子：`IModNativeApi`（精挑的原生操作注册表，可用操作跟着适配器的注册走）与 `IModNativeLocalPlayerState`（游戏自己的身体字段的投影）。 |
| `Obsolete` | 仍然能用，新模组不许再采用，等没人用了就可以删掉。 |

首次正式发布前，稳定性分级只说明当前构建对接口的支持程度，不保证不同构建间的兼容性。编译模组时，请引用实际运行的 `Abstractions` 程序集。

## 公开接口面基线

`docs/contracts/abstractions-api-baseline.txt` 只记录 `Abstractions` 当前公开的 API，包括类型及其基类列表、成员及其签名，以及各自的稳定性分级。`ApiSurfaceGateTests` 从源码生成完整快照，除平台换行符外，内容必须与基线完全一致。门禁还检查扫描到的文件、类型和接口条目数量是否达到下限，并拒绝相互冲突的声明或无效的稳定性分级。

基线缺失或不匹配时，门禁会把完整候选快照写到 `artifacts/api-surface/abstractions-api-baseline.txt`。复核后用整份快照替换基线，再跑一次门禁。只把复核过的基线提交到 Git。

归一化规则也是契约的一部分。类型引用只记简单名，连续空白会折叠，所以调整 `using` 不影响快照。隐式枚举值记为 `implicit #<序号>`，调整顺序会反映在快照里。C# 14 的 `extension` 块把接收者放进每个成员的参数表。门禁无法解析 `[ApiStability]` 参数时会报错，不会退回默认级别。

**加一行之前，先回答三个问题。** 这里的每一次增加都是一次受审的改动，而「形状」该由**复核**来判 —— 这是刻意的，不交给扫描：同一个 `byte[]` 作为显式的二进制叶子合法、作为信封就不合法，而一个用 JSON 字符串包起来的信封能从任何拼写检查底下走过去。

- **载荷**：它是类型化的定义，还是框架自己的数据模型？在形状归 CUO 所有的契约里放一块不透明的东西，等于擦掉了 CUO 自己的类型；在形状归**模组**所有的地方放一块不透明的东西，则把结构从校验、日志和其余所有诊断手段面前藏起来。
- **句柄**：它是 CUO 定义的类型或引擎类型（`GameObject`）吗？绝不是 `object` —— 无类型的句柄没法写文档、没法做类型检查，也说不清它到底是什么。
- **二进制值**：它是显式的叶子吗，并且写明了为什么这个值真的是字节？那是字节唯一该在的地方，而且它是类型化形状里的一个值，绝不是形状本身。

有一条不满足，这个成员就还没到能加进来的时候；修法是把接口面本身类型化，而不是加一条约定。这条规则催生的三张 `Critical` 票（`done/mod-content-typed-registration.md`、`done/mod-api-no-opaque-envelopes.md`、`done/mod-api-typed-seams.md`）如今都已落地，所以这份契约不再欠着它当初要还的账；守住这一点靠的是这道评审加基线门禁，而不是扫描。

## 给 CUO 自己打补丁

用 Harmony 给 CUO 自己的代码打补丁是**被允许的，而且不被当作敌意行为**：`Runtime` 与 `GameAdapter` 是实现，补丁是扩展它们的正当方式，CUO 里没有任何东西试图探测或对抗补丁。这里没有反作弊立场，也没有混淆。

补丁**买不到**的是承诺。Harmony 补丁绑的是一个方法的身份和它的参数名，所以它可能在任意一次 CUO 提交上失效 —— 包括一次改的是别的东西的提交 —— 这份风险属于补丁，不属于 CUO。具体地说：

- 优先用契约。API 能表达这个特性就用 API；补丁是逃生口，不是首选。
- 尽量绑得精确 —— 补丁类的完整类名与目标签名正是框架自己的补丁清单契约要核对的东西 —— 并且只上报你核实过的写入。
- 别指望被补的方法挪动时会有人通知你。线上协议版本是 CUO 强制的唯一兼容边界（见[线上与存档兼容](#线上与存档兼容)），它管的是网络，不是你的补丁。
- 如果好几个模组最后都需要同一样东西，那就是下面说的提升信号 —— 把它带进 API，而不是各自维护一份补丁。

## 作者可以指望的诊断信息

CUO 的诊断[信息](glossary.md)就是日志行，这是刻意的：没有调试器集成，也没有秘密通道。模组作者可以依赖下面这些，它们缺失就是值得上报的缺陷：

- **你自己的日志器。** `IModContext.Logger` 以 `[Mod:<id>]` 写出，所以你的行在一份共享日志里能归到名下。
- **发现与校验。** 每个被接受的模组都会有一行 `[Mods] discovered <Id> <Version> (<Mode>, permissions <Permissions>, namespace <Namespace>, binds <NativeBinding>) — <DisplayName>.`（模组没有声明原生绑定时是 `binds -`）；每个被拒的模组都有一行 `[Mods] <Id> … — skipped.` 写明原因：id 为空、缺 `NetworkMode`、SemVer 非法、权限非法、命名空间冲突、依赖缺失、依赖成环或 id 重复。
- **生命周期隔离。** 抛异常的模组会被隔离：加载时 `[Mods] <Id> failed to load — skipped, the other mods continue.`，每个帧阶段 `[Mods] <Id> threw in <Stage> — isolated, the pump continues.`。其他模组照常运行。
- **权限与形状拒绝。** 每道关口都用同一种形状说清拒了什么、为什么：`[Mods] <ModId> does not declare <Permission> — the call is refused.`、`… is already declared … the duplicate is refused.`、`… reached the <Cap>… cap — … refused.`
- **指令结果。** 客机发起的主机指令请求会以可观察的方式结清：`[Mods] <ModId>/<Name> result for <Requester> (request <RequestId>, success <True/False>).`；而一个得不到回答的请求会在请求方自己的期限上以具名的失败结清。
- **本机控制台命令。** `[Mods] <ModId> registered local console command /<Name>.`
- **框架自身的健康状况。** 适配器在启动时打印一次 `Game Adapter capability report:` —— 每项能力一行，带它的 Required／Optional 归类、契约数量与失败原因 —— 当报告拒绝这一局时以 `Error` 级别打印。如果框架自己拒绝联机，那一行会点名是哪个玩法系统坏了。

## 提升漏斗

1. **一个补丁。** 有人需要一个 API 没有的接口面；一个 Harmony 补丁，或一个私下的绕行做法，证明了这份需要，而不必先为 API 付账。
2. **好几个模组需要同一样东西。** 一个模组图方便不算 API。两个互不相干的消费者，或者一个消费者的补丁反复失效，才是触发条件。
3. **实验性 API。** 接口面针对真实消费者设计，写进[模组接口契约](mod-api.md)，标上 `[ApiStability(ApiStabilityLevel.Experimental)]`，并记进基线。它允许变动。
4. **稳定 API。** 经过一轮实际使用后复核设计，确认支持的接口按[稳定性分级](#稳定性分级)标为 `Stable`。

提升是一次决定，不是自然漂移：它以一张票或一条决策落盘，并点名消费者，绝不是「它公开了一阵子，所以现在稳定了」。

## 线上与存档兼容

兼容边界就是握手时的协议版本校验：主机丢弃 `Protocol` 不一致的 `HandshakeMsg`，客机在 `HandshakeAckMsg.Protocol` 不匹配时结束会话。于是混合版本的会话根本不存在，这也正是一次线上改动永远不必为兼容性让路的原因。

- 这个号按自己的节奏走（决定 241）：首个正式发布之前，`ProtocolVersion.Current` 是冻结的基线（`UnreleasedBaseline`），协议变更不会移动它，所以发布前的线上改动随它的提交与票面走；自那次发布起，每一次有行为变化的线上扩展都在同一次改动里抬高它，并在常量注释里补上自己的逐号条目。增加线上行为的模组遵循同一条规则。那个常量自己的文档注释写着政策、并保存发布前那串已退役的日志，任何活文档都不复述这个数字 —— 记录过去状态的文档保留它当时写下的数字，`ProtocolNumberGateTests` 会让复述它的现行治理文档变红。
- 只动本地或只读接口面、不增加线上变更的模组永远不碰它。
- 模组版本是严格的 SemVer；带状态的模式按优先级比较。握手矩阵在[模组接口契约](mod-api.md)里，那才是契约。

## 相关阅读

- [模组接口契约](mod-api.md) —— 模组声明什么、CUO 强制什么
- [仓库地图与坑](../contributing/repository-map-and-pitfalls.md) —— 新系统该待在哪里，以及那六个问题
- [权限与安全](../internals/permissions-and-security.md) —— 一份声明买到什么，CUO 又拒绝防什么
- [门禁与绑定规则](../contributing/gates-and-rules.md) —— 可见性规则与其余绑定约定
- [CUO 的整体结构](../internals/architecture-overview.md) —— 这些层级谈论的那几层

---

[文档总览](../README.md) > [参考](README.md) > 修改策略
