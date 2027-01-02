# 协议消息

[文档总览](../README.md) > [参考](README.md) > 协议消息

---

**读完这一页**，你能查到 CUO 在线上到底发了什么：装下所有权威流量的那一帧、帧里的四种[信封](glossary.md)、每种信封共用的头部、恢复路径，以及信封之外每一条直连消息的 id。这样设计的原因在[四种信封](../internals/envelope-protocol.md)；没见过内核的话先读那一页。

## 一帧一信封

所有权威流量都搭在同一个传输帧上（`NetMsg.KernelEnvelope`，id 122），载荷是 `ProtocolFrame`。一帧只装一个信封，而且信封种类是显式的，所以接收方在碰载荷之前就能拒掉自己看不懂的东西。

任何人在动这个帧之前，它先过结构校验。`src/CasualtiesUnknownOnline.Protocol/Wire/ProtocolFrameValidator.cs` 会拒绝：

- 帧里没有信封，或者装了不止一个；
- 头部与信封种类对不上；
- 头部的发送方不是传输层的发送方；
- 载荷判别值不属于这一类信封；
- 未知的**关键**载荷。

表现类载荷是刻意豁免的：未知的表现载荷不作致命错误，这样将来可选的表现效果能直接搭在协议上，不必为此抬一次关键版本号。`KernelProtocolService` 对每一个收到的帧都调用这个校验器（`src/CasualtiesUnknownOnline.Application/Kernel/KernelProtocolService.cs`）。

## 四种信封

| 信封 | 方向 | 它代表什么 | 源码 |
|---|---|---|---|
| `CommandEnvelope` | 客机 → 主机；拒绝时也有主机 → 客机 | 一条意图或一条原生观察，外加回答它的那份拒绝 | `src/CasualtiesUnknownOnline.Protocol/Wire/CommandEnvelope.cs` |
| `CommittedBatchEnvelope` | 主机 → 各客机 | 一个原子的已提交批次 —— 权威状态变了的唯一确认 | `src/CasualtiesUnknownOnline.Protocol/Wire/CommittedBatchEnvelope.cs` |
| `CheckpointEnvelope` | 主机 → 客机 | 完整状态副本的一个分片，用于加入、重连或补差 | `src/CasualtiesUnknownOnline.Protocol/Wire/CheckpointEnvelope.cs` |
| `StateStreamEnvelope` | 主机 → 各客机；玩家上报时也有客机 → 主机 | 收敛性的高频字段更新 | `src/CasualtiesUnknownOnline.Protocol/Wire/StateStreamEnvelope.cs` |

帧与它的枚举：`ProtocolFrame.cs`、`EnvelopeKind.cs`、`EnvelopeHeader.cs` 与 `WirePayloadType.cs`，都在 `src/CasualtiesUnknownOnline.Protocol/Wire/` 下。

## 共用的头部

每种信封都带同一份 `EnvelopeHeader` 字段：

```text
ProtocolVersion
RunEpoch
SenderId
MessageId
OperationId (when applicable)
BaseGlobalRevision
PayloadType
```

[运行纪元](glossary.md)的作用是挡住上一局的流量污染新的一局：指令、批次与状态流按各自的纪元比对，不匹配就丢弃；检查点分片则按主机在世界加入指令（`WorldJoinMsg.RunEpoch`）里公布的那份局身份校验收下的分片 —— 在任何一个分片被缓冲之前就拒掉。一条公布某局的指令，也管着它后面那些分片：主机持有本局时发出的 `WorldJoin` 会承诺紧随其后的运行基线检查点集（`WorldJoinMsg.RunBaselineFollows`）。主机在指令之后立刻送出该集（指令必须在前 —— 成员从未被告知的那一局发来的集会被拒收），成员则丢掉手里仍握着的上一局参数，在承诺的集恢复之前不让生成消耗随机数。握手路径保持自己的次序：它的入口组（含检查点）先于加入指令，而且不作任何承诺，因为基线已经在手。

## 一个动作的路径

1. 客机把一条玩法意图变成 `CommandEnvelope` 发出去。指令覆盖生成、拾取、丢下、销毁、更新、转移、容器同步、烹饪、玩家状态、背负，以及敌人／流体事实。
2. 主机校验这个帧，把解码后的指令送过应用层的[准入](glossary.md)接缝（`KernelProtocolCommandHandler`）。
3. 内核检查运行纪元与幂等性，路由到正确的领域模块，产出「已接受的 `CommittedBatch`」或「有类型的 `Rejection`」。
4. 被接受的批次以 `CommittedBatchEnvelope` 广播给每个客机，主机同时把它投影进自己的运行时世界表、远端克隆与其他投影。
5. 每个客机把批次应用到自己的重放内核再投影出结果。`Apply` 按 `OperationId` 幂等，所以重复批次会被忽略。

## 加入与追赶

客机从不从头重放整局。它拿到一份检查点，以及检查点之后的那段日志尾：

```text
Host: checkpoint at revision N
Host: checkpoint chunks
Host: batches N+1..M (journal tail)
Guest: restore checkpoint → apply tail → Ready(M)
Host: start normal Batch/Stream
```

客机发现批次有缺口时，会发一个区间请求（`RequestRange` / `WireCommandKind.RangeRequest`）。如果请求的区间已经掉出主机那扇有界日志窗口，主机就直接再发一份检查点，而不是发一段它已经服务不了的区间。两条路都会把客机带到主机点名的那个修订号上，正常流量从那里继续（`KernelProtocolService.SendCheckpoint`、`RequestRange`、`HandleRangeRequest`，都在 `src/CasualtiesUnknownOnline.Application/Kernel/KernelProtocolService.cs`）。

## 状态按频率分层

| 层 | 例子 | 复制方式 | 日志 |
|---|---|---|---|
| 权威离散状态 | 归属、死亡、容器内容、陷阱触发 | 可靠批次 | 有 |
| 收敛连续状态 | 位置、速度、瞄准、区域流体体积 | 不可靠状态流 | 无 |
| 表现状态 | 动画相位、本地粒子、非关键音效 | 本地派生 | 无 |
| 检查点 | 完整的局／玩家／物品／世界实体／敌人／流体状态 | 可靠分片 | 另存一份 |

以墙洞外的天空为例。房主在开局时确定天空颜色和是否下雨，将这次取样的结果写入
`WireRunState.SkySample`（字段 18）。各端依照相同的取样结果绘制天空，光照和画面偏好仍由本地处理。
即使换过层，中途加入或读档继续时也能恢复开局时的天空。

状态流只能更新已存在的收敛字段。它不能创建或销毁聚合体、不能改归属或容器关系、不能推进关键的玩法状态机 —— 一个允许被丢弃的值，永远不能决定谁拥有什么。后续逻辑要依赖的终态必须变成领域事件，搭批次走。

## 版本校验就是兼容边界

双方在加入[握手](glossary.md)时比对协议版本，数字不同，任一方都会结束这次尝试。整个兼容故事就这一句话，而且它不依赖这个号移动：首个正式发布之前，这条常量是冻结的基线，协议变更不会移动它，所以发布前的线上改动随它的提交与票面走，而不是随号码走；自那次发布起，每一次有行为变化的线上改动都在同一次改动里抬高它。两种情况下的结论一致：代码永远不用留着旧形状。当前值活在 `src/CasualtiesUnknownOnline.Runtime/Protocol/ProtocolVersion.cs` —— 那个常量自己的注释写着政策，并保存着发布前那串已退役的线上变更日志，这一页刻意不复述任何数字。

协议自己的版本纪律：

- 显式的信封版本与检查点结构版本；
- 事件载荷用数字 id（`WireEventKind` 携带逐个事件的判别值）；
- 未知的关键事件拒绝；未知的非关键表现效果忽略；
- 黄金线上契约测试。

## 错误与恢复

| 失败 | 处理 |
|---|---|
| 指令重传 | 返回原来的判定 |
| 重复批次 | 按修订号／操作 id 静默幂等 |
| 批次缺口 | 请求日志区间 |
| 缺口过大 | 重发检查点 |
| 不变量失败 | 不提交；输出完整的事务诊断 |
| 运行纪元不对 | 丢弃 —— 指令、批次与状态流按各自信封／批次的纪元，检查点分片按主机在世界加入指令里公布的局身份 |
| 未知关键载荷 | 丢弃该帧并记日志；不实现自动断连 |
| 投影抛异常 | 该领域被标脏，由主线程泵从内核只读模型重建（`ProjectionHealthCoordinator`）；已提交的批次不回滚 |

## 指令被拒绝

被拒的指令以 `CommandEnvelope` 回来，带 `WirePayloadType.CommandRejected`（以及 `WireCommandKind.CommandRejected`），不再是独立帧类型。这替掉了旧的专用 `NetMsg.ItemReject` 帧；比如破坏方块时的掉落拒绝，现在用 `RejectionReason.BlockAlreadyBroken`。如果某个消息族以前有自己的拒绝消息，那条消息已经没了：答案跟着问题走，搭在同一个信封里（`src/CasualtiesUnknownOnline.Application/Kernel/KernelProtocolCommandHandler.cs`、`IKernelProtocolControl.cs`）。

答案还会点名它判的是哪一份报告（`WireCommand.RefusedKind`）：同一名成员可能同时有好几份针对同一个物品的报告在飞，而它们在发送方那侧的善后方式各不相同 —— 被拒的拾取要回滚，被拒的控制台物品数据写入则要把物品记录里的状态放回去。所以读它的一方必须按这个字段分支，不能假设物品编号就认得出是哪一份报告。

## 信封之外的消息

不是每一帧都是那四种。会话与控制、世界变更与表现、角色表现、敌人快照与攻击、交易与聊天、模组接口，以及玩家交互请求，仍然各有自己的直连 `NetMsg` 帧。它们是现役的单路径协议，不是「权威状态还存了第二份」：需要其他玩家达成一致的玩法事实属于已提交批次，只有单个接收方会据以行动的东西才可以直连。

下面的 id 来自 `src/CasualtiesUnknownOnline.Runtime/Protocol/NetMsg.cs`，那份枚举是真相源；代码里用标识符，线上传的是 id。

**会话控制与成员**

| id | 消息 | 方向 | 它带什么 |
|---|---|---|---|
| 16 | `Handshake` | 客机 → 主机 | 协议版本、身份、模组列表，以及在 Steam 会话中可选的角色关联证明 |
| 17 | `HandshakeAck` | 主机 → 客机 | 确认握手和重试，告知本次连接的语音标识 |
| 58 | `HandshakeAckAck` | 客机 → 主机 | 端到端确认；主机只在这一步把成员标成已握手 |
| 18 | `SceneState` | 主机 → 客机 | 场景／加载状态 |
| 20 | `WorldJoin` | 主机 → 客机 | 开始加载世界；携带检查点校验所依据的局身份；主机持有本局时，还承诺紧随其后送达的运行基线检查点集 |
| 21 | `WorldReady` | 主机 → 客机 | 所有人都加载完了 —— 开始玩 |
| 32 | `PlayerJoin` | 主机 → 客机 | 自我激活加花名册公布 |
| 33 | `PlayerLeave` | 主机 → 客机 | 一名已同步成员离开 |
| 110 | `WorldSnapshotComplete` | 主机 → 客机 | 世界加入快照组结束 |
| 111 / 112 | `Kicked` / `Banned` | 主机 → 客机 | 该成员被踢出／被封禁 |
| 144 | `HostRules` | 主机 → 客机 | 主机的房主规则取值，绝对集：在成员握手完成时发一次，随世界进入组与 60 秒修复组重发，并在会话进行中每次改动时立即广播——成员按公告的规则在本地拒绝被禁止的操作，主机在背后检查同一件事 |
| 146 | `CheatPermissions` | 主机 → 客机 | 主机的作弊权限名单，绝对集：被授予作弊动词的 Steam id，走同样四个边（准入、进入组、修复组、每次授权／剥夺）——成员按公告的名单在本地拒绝没被点名的人，主机在背后判断这次请求 |
| 1 / 2 | `Ping` / `Pong` | 双向 | 诊断 |

**角色状态与表现**

| id | 消息 | 方向 | 它带什么 |
|---|---|---|---|
| 37 | `CharacterData` | 客机 → 主机上报，主机 → 客机恢复 | 1 Hz 角色快照；恢复还带着快照所在的世界/层戳（来自别的层的位置不采用），以及“是否为复活”的标记 |
| 53 | `HostCharacterData` | 主机 → 客机 | 主机自己的 1 Hz 角色快照 |
| 93 | `LimbStateEvent` | 上报加转发 | 某个肢体锁存变了（断裂／接上／截断），或者当事人判定的一次受伤改变了它的肢体／身体状态（受伤的触发是某条肢体的出血量上升）；带事后完整的肢体与生命状态；主机保留自己拥有的两个连续血液值 |
| 94 | `CharacterSound` | 上报加转发 | 一次性动作音效（枪声还带后坐力） |
| 113 | `CharacterAttackAnim` | 上报加转发 | 本人攻击动画的重放 |
| 114 | `CharacterLandingVisual` | 上报加转发 | 落地动画与尘土的重放 |
| 120 | `CharacterRagdoll` | 上报加转发 | 本人的布娃娃姿态 |
| 121 | `WorldBloodSpawn` | 上报加转发 | 世界坐标上的一次性血迹贴花 |
| 123 | `PlayerColorUpdate` | 上报加转发 | 纯外观的标记颜色（不带权威） |
| 124 | `LocationPing` | 上报加转发 | 一次性的界面位置标记 |

**世界变更、方块与世界事件**

| id | 消息 | 方向 | 它带什么 |
|---|---|---|---|
| 40 | `BlockDamaged` | 上报加转发 | 方块的局部损伤 |
| 136 | `BlockDamageReport` | 客机 → 主机 | 客机逐格上报自己造成、尚未确认的累计损伤。方块材质由主机决定。 |
| 41 | `WorldBlockState` | 主机 → 客机 | 当前层中每格的前景与装饰背景分别记录。字段 5（`Background`）缺省为前景。房主编辑后立即发送变更，入场时发送完整变更表，对账时只发有变化的记录。 |
| 89 | `BlockDamageSnapshot` | 主机 → 客机 | 每个受损方块的材质和损伤量。入场时发送，每 60 秒重发，也用于单独答复上报的客机。答复中两项均为零才清除裂纹。 |
| 42 | `BlockPlaced` | 上报加转发 | 一次方块写入；上报方收到自己的回声即为确认 |
| 51 | `BuildingEntityDamaged` | 上报加转发 | 伤害和命中效果。移动目标按主机名册里的 ID 识别，建筑按创建记录、生成位置或命中点识别。 |
| 52 | `BuildingEntityOpened` | 上报加转发 | 某个箱子／锁被打开 |
| 55 | `EarthquakeStart` | 主机 → 客机 | 地震开始（带时长）；客机抑制自己那份独立地震 |
| 57 | `KeypadCode` | 主机 → 客机 | 键盘锁密码，由主机在世界加入时生成 |
| 66 | `EntityEvent` | 上报加转发 | 一次被触发的陷阱／机关事件 |
| 183 | `HazardMotion` | 主机 → 客机 | 主机按安装位置或创建标识同步风扇和探测器球舱的位置、速度与朝向。数据还可携带扇叶转动进度或一次弹跳声。伤害和掉落物单独同步。 |
| 68 | `EntitySpawned` | 上报加转发 | 一个运行时世界实体的创建 |
| 69 | `GeyserStateSnapshot` | 主机 → 客机 | 间歇泉的液体类型（世界加入与每 60 秒重发） |
| 79 | `TrapLayoutSnapshot` | 主机 → 客机 | 陷阱实体的权威位置 |
| 106 | `RadiationLineState` | 主机 → 客机 | 辐射线的 active／timeGone 状态 |
| 134 / 135 | `RuntimeEntitySnapshot` / `RuntimeEntityRejected` | 主机 → 客机／主机 → 上报方 | 运行时创建实体的绝对表／让挂起的重报停下来的拒绝 |
| 140 | `RunFacts` | 主机 → 客机 | 发送时点读到的局计时与本层辐射计时，盖上局基线那代的戳（接收端把读数换算成本世界的基数） |
| 141 | `ItemImpact` | 主机 → 客机 | 权威侧自己在某个位置播下的世界物品落地表现（落地音、落地方块脚步声、扬尘或毛绒玩具的吱声） |
| 142 | `LayerAdvanceRequest` | 客机 → 主机 | 某成员走到本层尽头并选择继续，盖上自己的内核世代戳——戳等于主机当前世代时，主机才驱动本层的推进 |
| 156 | `ReentryRequest` | 客机 → 主机 | 被主机自己的离开世界带回菜单的成员请求重新进入；主机用寻常的定向 `WorldJoin` 与它的局基线检查点回应，于是进入指令不再是只发一次的孤本 |
| 157 | `LayerDescent` | 主机 → 客机 | 新一层的生成标识、钻舱尝试编号、是否跨两层，以及可选的目标层。各端并行生成同一层，等主机放行。 |
| 173 | `TravelInstruction` | 主机 → 客机 | 当前世界内获准的传送位置、穿墙飞行或芯片状态变更，由目标角色所在的客户端应用。 |
| 174 | `StoryProgress` | 客机 → 主机 | 当前世界、所在场景、芯片状态、是否读完突破剧情、是否进门、逃脱进度与结局编号。主机按实际发送者记录。 |
| 175 | `StoryDecision` | 主机 → 客机 | 队伍准备状态、路线分流、已离场成员、攻击许可、逃脱进度，以及需要一起过场的玩家和其中还没看完剧情的玩家。进门离场和看完剧情分别记录。 |
| 176 | `GameplayInstruction` | 主机 → 客机 | 主机核准操作后，将操作和发起者信息发给指定玩家或当前层的每位参与者。 |
| 181 | `CommandFeedback` | 主机 → 客机 | 向其他玩家同步已确认的结果，或向执行者返回延迟结果。各端按原始翻译键和参数显示，只有执行者收到错误信息。 |
| 182 | `CommandApplied` | 客机 → 主机 | 收到移动或游戏指令（173 或 176）的目标端回传编号和执行结果。主机核对发送者、世界轮次、层级和时限。 |
| 177 | `LoadingParty` | 主机 → 客机 | 加载画面中的同行名单，包括还在进场的玩家。名单只用于显示，不决定何时开始游戏。 |
| 184 | `CharacterReady` | 客机 → 主机 | 确认本次选角，或用 0 撤回确认。只能修改发送者自己的选择。 |
| 185 | `PartyReadiness` | 主机 → 客机 | 同步本次新开局的成员、昵称、选角结果和等待状态。房主可以取消等待。全员确认后，主机先锁定选择，再通知大家进入世界。 |
| 178 | `PlayerStrike` | 攻击者 → 主机 → 目标 | 每次即时命中各有一个序号。攻击者当场判定最近且无遮挡的肢体。主机核对规则、场景、双方身份和上报的攻击路径。只有当时被击中的身体才能结算伤势。 |

**流体、世界时间与教学**

| id | 消息 | 方向 | 它带什么 |
|---|---|---|---|
| 70 | `FluidRegion` | 主机 → 客机（不可靠） | 网格区域的 RLE 绝对快照，按自适应频率发送变化区域，视口移动或周期校正时发送完整视口 |
| 71 | `FluidInteraction` | 上报加转发 | 一格被消耗的流体 |
| 96 | `FluidPresentation` | 主机 → 客机 | 某个网格格子上的一次推水或水流声 |
| 90 | `WorldTimeRequest` | 客机 → 主机 | 客机已在本地套用的时间速度及来源（手动或脚本重置） |
| 91 | `WorldTime` | 主机 → 客机 | 权威的世界时间速度 |
| 104 | `TutorialClawState` | 主机 → 客机（不可靠） | 教学爪子的表现快照（自适应频率，按序号门控） |

**物品与背包**

| id | 消息 | 方向 | 它带什么 |
|---|---|---|---|
| 64 | `ItemIdWatermark` | 双向 | 客机 → 主机：它已分配到的计数；主机 → 客机：它必须从此续上的授权 |
| 65 | `CarriedInventory` | 客机 → 主机 | 客机随身背包与它自己分配的 id |
| 105 | `DynamiteExplosion` | 上报加转发 | 一次炸药起爆（地形／建筑／物品事实各走自己的通道） |
| 186 | `HazardPulse` | 上报后转发 | 低温核心、重力背包或密码锁触发的范围效果由物品控制端或密码锁使用者上报。各端只结算一次，重连后不重放。 |
| 97 | `PlayerInventoryTakeRequest` | 客机 → 主机 | 从另一名世界内玩家身上拿走一件随身物品 |
| 125 / 126 | `RemoteInventoryIntentRequest` / `RemoteInventoryIntent` | 客机 → 主机／主机 → 本人 | 从操作者本地拖放中捕获的一次原生背包意图（原生调用加其操作数 id），以及物主在真实物品上重放该调用，沿用游戏自身的判定、动画与音效 |

**交易、说话与聊天**

| id | 消息 | 方向 | 它带什么 |
|---|---|---|---|
| 72 | `TraderState` | 主机 → 客机 | 商人的完整权威状态与库存（每次交互，外加可靠的 5 秒兜底） |
| 73 | `TraderAction` | 客机 → 主机 | 一次在本地执行的商人交互 |
| 115 | `TraderSwing` | 上报加转发 | 商人挥击的动画 |
| 74 | `SpeechMsg` | 上报加转发 | 一句对话气泡（文本是数据：说话方已经做过本地化、随机与失真） |
| 109 | `Chat` | 客机 → 主机上报，主机 → 客机转发 | 一行文字聊天 |
| 179 | `VoiceFrame` | 说话者 → 主机 → 其他听者 | 每帧包含 20 毫秒的单声道 Opus 语音，并标明当前连接、说话者、语音流和帧序号。Steam 使用不可靠传输，IP 直连沿用 TCP。 |
| 180 | `VoiceMember` | 主机 → 客机 | 可靠通知其他说话者的加入或离开。接收端根据连接标识和允许的首个语音流编号排除旧连接的语音。 |

**敌人与制作**

| id | 消息 | 方向 | 它带什么 |
|---|---|---|---|
| 81 | `EnemySnapshot` | 主机 → 客机 | 完整的敌人名册——逐只一行（id、种类、匹配提示位置、当前状态），带世界/层代号，运行时行的创建键与色调在明细表里；空名册同样是权威事实 |
| 83 | `EnemyAttack` | 主机 → 客机 | 主机公布敌人的动作和对应序号。守卫挥击时额外发送朝向，射击时发送枪口位置、射击方向和准星位置。各端在本机判定是否命中。 |
| 76 | `CraftReport` | 上报加转发 | 一整个制作操作：消耗与变化的材料加产物 |
| 77 | `RecipeUnlock` | 上报加转发 | 一次图纸解锁 |
| 139 | `RecipeUnlockSnapshot` | 双向 | 已解锁配方索引集合（世界加入、每 60 秒修复，以及结束客机重报的那次回答） |

**玩家交互与医疗操作**

| id | 消息 | 方向 | 它带什么 |
|---|---|---|---|
| 99 / 100 | `PlayerCarryStartRequest` / `PlayerCarryStopRequest` | 客机 → 主机 | 开始／停止背负一名昏迷或死亡的世界内玩家 |
| 102 | `PlayerHealRequest` | 客机 → 主机 | 用随身医疗物品治另一名世界内玩家 |
| 116 | `PlayerItemUseRequest` | 客机 → 主机 | 对另一名世界内玩家使用随身的饮品／食物 |
| 143 | `PlayerItemActionOutcome` | 受影响一方 → 主机 | 物品自己的动作在本机跑完了（固体食物进食或肢体工具使用）：这件物品变成了什么样，以及这次动作有没有把它消耗掉 |
| 118 / 119 | `PlayerPushRequest` / `PlayerPushResult` | 客机 → 主机／主机 → 所有人 | 一次推搡请求与权威的推力结果 |
| 107 / 108 | `TraderRecruitRequest` / `TraderRecruitResult` | 客机 → 主机／主机 → 目标 | 在商人处招募一名死亡玩家，以及权威的事后身体状态 |
| 127–133 | `MedicalOperationStartRequest`、`StartAck`、`Update`、`State`、`EndRequest`、`EndCommitted`、`Cancel` | 操作方 ↔ 主机 ↔ 各客户端 | 医疗操作会话：主机持有登记表与预留、增量进度，以及唯一一次终态提交 |
| 137 / 138 | `MedicalOperationTargetCheckRequest` / `Answer` | 主机 → 目标／目标 → 主机 | 目标自己的客户端回答它这具活体身体允不允许开始这次操作 |
| 147 / 148 | `PlayerInventoryGiveRequest` / `PlayerInventoryGiveResult` | 客机 → 主机／主机 → 请求者 | 控制台 `/give` 作弊动词：成员的请求（一个目标身体、物品定义、槽位，以及物品状态的标准 SNBT），以及主机自己的答复（创建的物品与落点，或拒绝）——物品本身走普通的背包转移事实到达 |
| 149 / 150 | `WorldSummonRequest` / `WorldSummonResult` | 客机 → 主机／主机 → 请求者 | 控制台 `/summon` 作弊动词：成员的请求（类型字——`item` 或预制体 id——预制体、该成员自己的场景解析出的坐标——指针、自身身体、随机点或字面坐标——物品状态的标准 SNBT，以及世界／图层代际）与主机自己的答复（创建的物品实体的实例 id，或拒绝）——创建出的实体、动物或物品实体走各自家族的既有报告，图层代际过期的请求按名拒绝 |
| 151 / 152 / 153 | `HealResetRequest` / `HealResetInstruction` / `HealResetResult` | 客机 → 主机 / 主机 → 角色所属端 / 主机 → 执行者 | 提交目标和身体操作，由主机下达带编号的指令，并返回即时结果或拒绝原因。远端执行结果通过 155 和 181 确认。 |
| 154 | `PlayerVitals` | 主机 → 客机 | 主机为某一名玩家算出的连续生命体征行：身体血容量、身体级流血速度，以及每条肢体各自的出血量；10 Hz、不可靠（丢一行由下一行补上）——只带主机自己拥有的值，事件与终局事实仍归当事人判定并上报，接收方只把它写到自己身上。同一行还带回答：主机拒绝该客机的角色上报时，在这里点出那个非有限字段 |
| 155 | `HealResetApplied` | 角色所属端 → 主机 | 发送者必须与待确认指令的目标一致。治疗成功后上报健康、肢体和恢复详情，主机按重置表核对三个受保护的值。拒绝和击杀回执不携带身体快照。过期或重复的回报不生效。 |
| 161 / 162 | `HostRuleChangeRequest` / `HostRuleChangeResult` | 客机 → 主机／主机 → 请求者 | 2026-10-24 裁决后接入 op 体系的 `/gamerule` 作弊动词：成员的请求（规则在普查表里的编号，以及标准取值文本，主机用自己那套文法重新解析），以及主机自己的答复（写完自己配置项后读回的实际取值——被夹取或写入被拒时，答复不会声称写进去了——或拒绝及其理由）；成员自己的配置永不写入，主机写完由变更边把新规则集公告给所有成员（消息 144） |
| 163 | `LayerAdvanceRefused` | 主机 → 请求者 | 主机无法接受该成员的层级推进请求（消息 142）：没有活着的世界，或已有重新生成在跑。成员在提问时已经压住了自己的下降，所以这一行——带主机自己的理由句子——是它得知“层没有动”的唯一途径 |

**模组与内核**

| id | 消息 | 方向 | 它带什么 |
|---|---|---|---|
| 75 | `ModMessage` | 上报加转发 | 共用的模组消息帧：发送模组的 id、一个可选的模组自有数据包 id（为空即匿名通道形式），加一份发送模组自己的[值](glossary.md) |
| 86 / 87 | `ModCommandRequest` / `ModCommandResult` | 客机 → 主机／主机 → 请求方 | 主机校验并执行转发的模组或内置命令，结果返回给发起人 |
| 122 | `KernelEnvelope` | 双向 | 四信封内核协议 |

## 相关阅读

- [四种信封](../internals/envelope-protocol.md) —— 内核为什么长成这个形状
- [状态流与快照](../internals/state-and-snapshots.md) —— 状态流怎么变成能读的状态
- [世界怎么存档](../internals/save-archive.md) —— 检查点落到磁盘上是什么
- [谁来决定玩家身上发生的事](../internals/judgment-ownership.md) —— 发出去之前由哪一侧判定
- [模组接口契约](mod-api.md) —— 面向模组的那些消息在契约里的位置
- [术语表](glossary.md) —— 信封、批次、检查点、状态流、运行纪元、修订号、握手

---

[文档总览](../README.md) > [参考](README.md) > 协议消息
