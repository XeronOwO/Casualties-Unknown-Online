# 配置项

[文档总览](../README.md) > [参考](README.md) > 配置项

---

**读完这一页**，你能找到 CUO 的设置文件、查到每一个配置项的默认值与合法范围，并分清哪些开关是[主机规则](glossary.md)、哪些值是写死在代码里的策略。存档相关的键在[世界怎么存档](../internals/save-archive.md)里讲，日志相关的键在[日志速查](logs.md)里讲。

## 设置在哪里

| 什么 | 在哪 |
|---|---|
| 设置文件 | `BepInEx/config/CasualtiesUnknownOnline.cfg` —— BepInEx 按插件 GUID 命名，也就是 `CasualtiesUnknownOnline` |
| 拼音搜索等独立插件 | BepInEx 为每个插件分别提供文件。例如拼音搜索使用 `BepInEx/config/CasualtiesUnknownOnline.PinyinSearch.cfg`。 |
| [CUO 模组配置](mod-api-services.md#模组配置) | 默认每个模组一份 `BepInEx/config/CasualtiesUnknownOnline.Mods/mod.<id>.cfg`。兼作独立插件的模组可以沿用自己的插件文件。 |
| 跨世界模组状态（`IModState`） | `BepInEx/config/CasualtiesUnknownOnline.mod-state.bin` |
| 主机的封禁名单 | `BepInEx/config/CasualtiesUnknownOnline.host-bans.bin` |
| [规则模板](glossary.md) | `BepInEx/config/CasualtiesUnknownOnline.Profiles/<name>.cfg` |

- 插件在启动时绑定全部配置项并保存文件，所以某个更新新加的段（比如 `[UI]`）会出现在老安装里，而不是悄悄藏着。
- 下表的默认值、取值范围与合法取值都是精确的；文字说明是本页对 BepInEx 写在配置文件里那一行旁白的转述。声明本身在 `src/CasualtiesUnknownOnline.Plugin/PluginDependencyRegistrar.cs` 和 `src/CasualtiesUnknownOnline.Plugin/PluginHost.cs`。
- **[热重载](glossary.md)**：运行时在每次做决定时读一次选项监视器，所以改完文件不用重启游戏就生效。联机界面的规则页与控制台的 `/gamerule` 命令改的是同一批配置项。
- BepInEx 的注解会在 CUO 读到文件值之前先夹一次，而且夹得很硬：`AcceptableValueRange` 把越界数字替换成边界值；`AcceptableValueList` 把任何它不接受的文本——拼写错误，或者只是大小写不同，因为匹配是逐字符的——替换成列表的**第一项**。所以两条三档主机规则各自声明一个回退档，插件把它放在第一位（`RemoteBackpackAccess` 是 `deny`，`NativeBindingParity` 是 `warn`），不认识的取值只会落在这个回退档上，绝不会落在开放的 `allow`；对 `NativeBindingParity` 来说这个回退档就是文档里的默认档，不是最严档，所以把 `require` 写成别的形式会变成 `warn`，而不是继续拒绝。声明在 `HostRuleCensus.ConservativeValue`，顺序由 `HostRuleValueText.ChoicesForClamp` 决定；存档选项自己还会再夹一次，那是给直接构建选项的调用方的第二道防线，而不是文件值之所以安全的原因。
- 房主可以把一套联机规则保存为**规则模板（rule template）**。开房后进入**规则 → 规则模板**，输入不超过 32 个字符的名称，点**保存当前规则**。
  下次开房时，先点**查看差异**，确认哪些设置会变，再点**应用规则**。房主的设置会保存，成员也会收到新规则。
  **覆盖**会把当前规则写入已有模板。删除模板不会改变当前规则。
- 模板包含是否允许成员使用作弊命令的总开关。对个人的授权、封禁记录、个人偏好和连接设置都不会随模板变动。
  模板不完整或内容无效时，当前规则保持不变。可在规则页用当前规则覆盖该模板。

## `[Sync]`

| 键 | 默认值 | 合法范围 | 作用 |
|---|---|---|---|
| `StateStreamHz` | 20 | 1–60 | 本机向每个对端发送实时状态的频率上限（Hz）。调高可能增加带宽占用。 |

## `[Logging]`

| 键 | 默认值 | 合法范围 | 作用 |
|---|---|---|---|
| `MinimumLevel` | `Information` | `Information`、`Trace`、`Debug`、`Warning`、`Error`、`Critical`、`None` | 写进 BepInEx 与 `latest.log` 的 CUO 日志最低级别。默认的 `Information` 应以简洁上下文和结果帮助大致框定问题；`Debug` 与 `Trace` 提供更细的逐事件测试信息。预期的热路径重复事件会做汇总，但不能为了减少日志量而降级或静音有意义的警告与错误。 |

## `[Respawn]`

主机权威的救活与重生规则，都在做决定的那一刻读取。其中四条——`KeepInventory`、`ReviveFromTrader`、`ReviveOnNextLevel`、`Permadeath`——作为主机规则随公告下发（见下面的 `[HostRules]`），因为成员的规则页会展示这个规则面；`KeepSkills` 只留在主机本地的配置里（它不是主机规则，也不下发）。

| 键 | 默认值 | 作用 |
|---|---|---|
| `Permadeath` | `false` | true = 死亡即终结：既不能在商人处救活，也不会在下一层自动重生。 |
| `ReviveFromTrader` | `true` | true = 活着的玩家可以在友好的商人处救活死亡的队友。 |
| `ReviveOnNextLevel` | `true` | true = 主机完成下一层世界生成时，死亡玩家自动重生。 |
| `KeepInventory` | `true` | true = 自动重生保留角色随身与穿戴的物品。 |
| `KeepSkills` | `true` | true = 自动重生保留技能与经验；false 则清零。 |

## `[HostRules]`

`[Respawn]` 之外的主机规则面，同样在做决定时读取。控制台的 `/gamerule <rule name> [<value>]` 按名字读取或设置一条主机规则——名字使用这条规则的 camelCase 规范写法（例如 `remoteBackpackAccess`、`saveInventory`，输入未知名称会列出所有规则）——省略取值就是查询。它属于作弊动词：主机直接用；主机授予了作弊权限的成员（作弊开关加 `/op` 名单）通过一次主机往返改的是**主机的**配置项，成员自己的配置永远不写，因为写了自己也会被公告集覆盖。会随主机规则一起下发的四条 `[Respawn]` 规则也照此办理：`saveInventory`、`reviveFromTrader`、`reviveOnNextLevel`、`permadeath`。

**这些值会送到成员端。** 成员客户端会依据它们行事——成员列表里的取物按钮、自己控制台的物品数据写入、自己背着别人时身体多出的负重、以及规则页的只读摘要——所以主机会在成员握手完成的那一刻，把这套规则整套（绝对集，普查判定为「成员会读」的规则各占一个字段）发给它，之后随世界进入组与 60 秒会话内修复组重发，并在会话进行中每次改动时立即广播。规则的所有权仍归主机：成员只按收到的公告拒绝被禁止的操作，主机在背后检查同一件事，所以过期、丢失或被伪造的认知永远不能成为「允许」的理由。没收到公告的成员读自己的配置项并跳过本地检查，这与没有这条公告的构建行为一致，而不是去猜主机想要什么。下表里的「仅主机」说的是这条规则由主机设定并执行，**不是**说它的值只留在主机上：那几行恰好就是成员客户端会读的。

| 键 | 默认值 | 合法范围 | 作用 |
|---|---|---|---|
| `AllowLateJoin` | `true` | | true = 全新玩家可以加入主机已经开了的世界。 |
| `RemoteBackpackAccess` | `allow` | `allow`、`unconscious_or_dead`、`deny` | 仅主机：谁能打开并操作其他玩家的背包。`allow` = 任何看得见的玩家（模组一直以来的合作规则）。`unconscious_or_dead` = 清醒玩家的背包以**只读**方式打开——物品看得见，但拿、移、丢、用、给这些操作全部被拒，界面用游戏自己的红色槽位标出来——只有昏迷或死亡的玩家才能被操作。`deny` = 谁都不行，背包根本打不开，任何操作都被拒。规则由主机执行，成员客户端读它来决定成员卡上的背包与取物按钮，每条拒绝都会点名这条规则。 |
| `AllowMemberCheatVerbs` | `false` | `true`、`false` | 房主设置的成员作弊指令总开关。成员传送、编辑地形、使用 `/give`、`/summon`、`/heal`、`/gamerule` 或 `/data` 写入操作时，还须取得本次会话授权。房主自己的指令不受这两项限制。 |
| `WidenRunSettings` | `true` | | 仅主机：在联机时放宽游戏自带的自定义开局设置滑块，好让这一局按真实大厅人数调整。数值仍然走既有的世界初始参数。 |
| `PiggybackWeightMultiplier` | `0.8` | 0.0–3.0 | 仅主机：背负关系生效期间，被背一方全部负重加到背负者身上的比例。`0` 关闭这项移动惩罚。读它的是背人的那一方自己的客户端，所以成员背人时用的是主机的值。 |
| `NativeBindingParity` | `warn` | `allow`、`warn`、`require` | 玩家加入时，房主会核对双方都安装的模组声明的[原生绑定](glossary.md)。规则页将这项规则显示为“同一模组声明的游戏功能不同时”。`allow` 允许加入，`warn` 允许加入并在房主日志中记录差异，`require` 拒绝加入并告知对方是哪个模组、双方各自声明了什么。 |
| `RadiationLineStopsAboveTheFloor` | `true` | `true`、`false` | 仅主机：辐射线停在地板上方一段距离、不再继续下探，于是层底仍然可住，一队人可以在那里分补给、歇一歇。`false` = 游戏原本不封顶的下探。 |
| `LayerCompleteLivingShare` | `1.0` | `0.0`–`1.0` | 仅主机：存活玩家中“完成当前层”的比例达到多少，主机屏幕上的层末面板才显示那两个选项。`1.0` = 所有存活玩家。与主机自己身体的状态无关：比例没达标时，主机就算完成了本层也看不到面板；比例达标时，即使主机身体已死面板也会出现。 |
| `ManualWorldSpeedPermission` | `disabled` | `disabled`、`host_only`、`anyone` | 仅主机：谁可以通过右下角流速控件或 `/gamerule manualWorldSpeedPermission` 手动调整共享世界速度。`disabled` = 所有人都不行；`host_only` = 只有主机；`anyone` = 所有成员。自动加速由单独的规则控制。 |
| `SleepAcceleration` | `unconscious` | `unconscious`、`sleeping`、`never` | 世界自动加速只计算存活玩家。原版中睡着、被击昏都会加速，因此默认允许两种状态混合。`sleeping` 要求全员睡着，`never` 关闭自动加速。只要有人清醒就不会自动加速。修改后立即生效。 |
| `EnergyRecoveryRate` | `1.0` | `0.1`–`10.0` | 房主修改后立即对全员生效。睡眠或昏迷时，精力按此倍率恢复。睡眠期间，低落的心情也按同一倍率额外恢复，最多回到平静。日常心情变化、清醒时的精力消耗、体力、睡眠质量和世界流速不受影响。也可通过 `/gamerule energyRecoveryRate` 调整。 |
| `AllowVoluntaryWake` | `false` | `true`、`false` | 房主可允许玩家在睡眠面板上提前结束普通小睡。有人睡觉时，面板保留睡眠人数，可以反复展开或收起名单。房主禁用提前醒来或角色因药物等效果强制入睡时，面板会说明原因。也可通过 `/gamerule allowVoluntaryWake` 调整。 |
| `PvpEnabled` | `false` | `true`、`false` | 允许直接攻击其他玩家，包括用 CasualtiesCraft 的箭矢攻击。可用 `/gamerule pvpEnabled` 查询。关闭时取消尚未结算的命中，自伤和环境危险不受影响。 |
| `ShareBlueprintUnlocks` | `true` | `true`、`false` | 开启时，阅读蓝图解锁的配方对本局所有玩家开放，包括之后加入的人。关闭时只有阅读者学会。切换不影响此前学会的配方。智力成长和首次制作奖励始终归个人。可用 `/gamerule shareBlueprintUnlocks` 调整。 |
| `AllowSleepWhileRiding` | `false` | `true`、`false` | 开启后，玩家可以在队友背上主动小睡。关闭时药物等效果仍能使人入睡。能否提前醒来由另一项规则决定。也可通过 `/gamerule allowSleepWhileRiding` 调整。 |
| `AllowSpectating` | `true` | `true`、`false` | 允许玩家在睡眠、昏迷、死亡或达成个人结局后观战队友。关闭时普通观战立即结束。作弊命令 `/gamemode spectator` 的优先级更高。 |
| `AllowSpectatorFreeCamera` | `false` | `true`、`false` | 允许观战者切换到自由镜头，用方向键移动。关闭时普通观战者的镜头会回到队友身上。通过命令进入观战模式的玩家仍可使用自由镜头。 |
| `SpectatorMirrorEffects` | `true` | `true`、`false` | 让所有观战者在跟随队友时看到对方的屏幕特效，听到对方的危急音效。使用自由镜头时，两者始终关闭。 |

房主可在“玩家”页中授予或撤销本次权限，也可用 `/op` 和 `/deop`。成员在自己的条目下查看房主同步的授权状态。总开关关闭时，房主仍可以调整名单，成员暂时不能使用这些指令。

**开启跨局作弊授权**后，房主会记住这名成员。成员下次通过身份验证加入，或已在大厅时房主开新局、读档，都会自动获得作弊权限。这个设置不影响谁能加入游戏。要立即授权，请点**本局授予作弊权限**。关闭跨局作弊授权会保留当前权限。要一并取消，请再点**本局撤销作弊权限**。

Steam 世界存档可以在继续游戏时恢复本次授权。直连授权仅在当次直连会话有效。用直连方式打开 Steam 世界时，会忽略存档中的授权。跨平台找回角色不会转移权限。

### 查看坐标和编辑当前层

在联机游戏中轻按 **F3** 可以显示或隐藏当前层、角色位置和指针位置。每行先显示精确的 X Y 坐标，方括号里是对应的方格。按住 **F3** 再按 **C** 可以复制一条让自己回到原位的传送指令，坐标显示的开关状态保持不变。单按 C 仍执行原来的操作。游戏或 CUO 已将 F3 绑定到其他操作时，已有绑定优先。使用这些快捷键前请先退出文字输入。

传送和编辑地形都受上文的房主授权限制。在 `/tp` 或 `/teleport` 后填写玩家、`cursor` 或一对 X Y 坐标。在目的地前加上玩家或选择器，就能移动指定的目标。`cursor` 取提交指令时发送者自己的指针位置。玩家名恰好叫 cursor 时，写成 `"cursor"`。

一格为一个单位。世界原点所在的方格在每个轴上都从 0 开始，到 1 之前结束。坐标 −0.2 属于第 −1 格。传送时，整数表示该格中心，小数表示精确位置。`~` 保留该轴坐标，`~1` 在每名目标自己的坐标上加一个单位。地形编辑的偏移量以发令者为准。

| 操作 | 前景 | 装饰背景 | 参数顺序 |
| --- | --- | --- | --- |
| 替换一格 | `/setblock` | `/setblockbg` | 方格、方块 |
| 填充矩形 | `/fill` | `/fillbg` | 两个对角、方块 |
| 复制矩形 | `/clone` | `/clonebg` | 源区域两个对角、目的地左下角 |

输入 `/fillbg` 和一个空格，指向第一个角，按 Tab 一次填入两个坐标。再输入空格，指向对角，再按 Tab。加一个空格，选择 `casualties_unknown:glass` 等方块后提交。候选列表也包含已注册并绑定的模组方块。两个角都算在范围内，顺序任意。整个矩形必须在当前层内，最多 4,096 格。

复制会先读完整个源区域，因此允许区域重叠。复制的内容仅限方块，建筑、物品和角色留在原处。装饰背景没有碰撞，用 `casualties_unknown:air` 覆盖即可露出原有景物。重新加入和读档时，前景、背景分别恢复。

## `[Save]`

世界归档策略，归主机所有，运行时每次做决定都读一次。

| 键 | 默认值 | 合法范围 | 作用 |
|---|---|---|---|
| `AutosaveEnabled` | `true` | | 仅主机：世界正在游玩期间写定时自动存档。关掉之后，玩家的 `/save`、层末切片与返回菜单时的切片照旧。 |
| `AutosaveIntervalMinutes` | 10 | 1–1440 | 仅主机：两次定时自动存档之间的分钟数（即 `auto-*.cuoz` 归档）。每次已提交的切片都会重新开始计时，不论切片是谁触发的。 |
| `BackupRetentionCount` | 10 | 1–1000 | 仅主机：一个世界保留多少份备份归档。每次已提交切片之后裁剪最旧的；最新那份归档永远不裁。 |

## `[UI]`

| 键 | 默认值 | 合法范围 | 作用 |
|---|---|---|---|
| `Language` | `en` | `en`、`zh` | CUO 界面语言。本地化服务把以 `zh` 开头的值归一到中文，其余一律归到英文。 |
| `TrustedModSites` | （空） | 带端口的主机名，用英文逗号分隔 | 在「设置 → 模组」里信任的外部网站。清空此项即可撤销自行添加的信任记录。 |
| `PlayerColor` | （空） | （空）、`#RRGGBB`、`#RRGGBBAA` | 玩家标记颜色。留空 = 按 SteamId 稳定的自动配色；其余情况直接写颜色本身，用游戏自己的十六进制写法（`#RRGGBB`，半透明就再加两位 `#RRGGBBAA`）。这项个人偏好通过握手和花名册消息共享，不受规则模板影响。 |

## `[IpDirect]`

不走 Steam 的连接方式。端口由 BepInEx 的范围校验把关。

| 键 | 默认值 | 合法范围 | 作用 |
|---|---|---|---|
| `ListenPort` | 7777 | 1–65535 | 直连主机监听的 TCP 端口。 |
| `JoinAddress` | `127.0.0.1` | | 要加入的直连主机地址或主机名。 |
| `JoinPort` | 7777 | 1–65535 | 要加入的直连主机 TCP 端口。 |
| `DisplayName` | （空） | | 直连会话里自定义的游戏内显示名；留空表示 `player-<id>`。Steam 会话仍用 Steam 昵称。 |

## `[Diagnostics]`

分模块耗时统计和卡顿自动采集是两项独立的本机设置，默认只开启卡顿自动采集。
在联机 → 偏好 → 性能采集中也可以手动开始采集，直到手动停止或退出游戏。
详见[采集与分析卡顿](logs.md#采集与分析卡顿)。

| 键 | 默认值 | 合法范围 | 作用 |
|---|---|---|---|
| `AutoProfile` | `true` | | 检测游戏卡死和持续掉帧，每次单独采集。 |
| `ProfileThresholdMs` | 2000 | 100–10000 | 游戏停止更新多久后开始自动采集，单位为毫秒。首帧和生成世界时按 10 秒判断。 |
| `ProfileMinimumFps` | 24 | 0–240 | 帧率持续低于此值时采集。主动限帧生效时，门槛最高为上限的 80%。填 0 关闭此项。 |
| `ProfileDropPercent` | 50 | 0–99 | 相比近期正常帧率中位数，降幅持续达到此百分比时采集。填 0 关闭此项。 |
| `LatencyInstrumentation` | `false` | | true = 采集并记录逐领域的 CUO 更新泵耗时。 |
| `LatencyLogIntervalSeconds` | 1.0 | 0.1–60.0 | 相邻两行聚合延迟日志之间的秒数。 |
| `SlowFrameThresholdMs` | 25.0 | 0.0–1000.0 | 整帧的 GameAdapter 更新总耗时达到这个毫秒数，就算一次慢帧／掉帧样本。 |

## `[Input]`

| 键 | 默认值 | 作用 |
|---|---|---|
| `PushToTalk` | `V` | 加入会话后按住说话。打开原版设置的按键绑定页，可以更改或重置这个键和观战快捷键。 |

按下时才会打开默认麦克风。松开按键、切到别的窗口、在输入框里打字或离开会话，都会停止采集。遇到中断或设备报错，松开后重新按键即可重试。CUO 不保存录音，日志里也不写入音频。

主菜单中的人声居中播放。进入世界后，空间语音会随方位、距离和周围空间的开阔程度而变化。隔墙说话或任意一方头部浸入液体时，声音都会变闷。在「玩家」页可以单独调节每个人的「语音音量」，拖到零就能静音。调整只影响自己，离开本次会话后恢复默认音量。

## `[Session]`

| 键 | 默认值 | 作用 |
|---|---|---|
| `SpectatorFreeFlyKey` | `F7` | 观战某人时切换镜头自由飞行的热键。接受任何 `UnityEngine.KeyCode` 名字。 |
| `SkipIntroCover` | `false` | 普通启动进主菜单时是否跳过游戏的内容警告/开场封面。通过 Steam「加入好友」启动时，无论这个选项如何都会显示封面。 |

## 配方颜色

在原版的“设置 → 游戏”中开启“配方列表高对比度”（`clearerrecipes`）。这项设置默认关闭，由游戏保存。开启后，配方边框和名称会随材料变化而变色。亮绿表示身上或附近够得着的材料已齐，暗红表示还缺材料。关掉后恢复白色和灰色。浏览配方时，其他人拿走附近的材料，屏幕上的颜色也会随之更新。材料齐全时仍有可能因智力不足而失败，风险看原有的智力提示。

## 哪些不是配置项

下面这些值看着像可以调，其实不是：它们是代码里的策略常量，改一个就是改代码（其中载荷上限还与协议相邻）。

| 常量 | 值 | 来源 |
|---|---|---|
| `ModChannel.MaxPayloadBytes` | 64 KiB | `src/CasualtiesUnknownOnline.Runtime/Session/Mods/ModChannel.cs` |
| `ModRateLimitPolicy` 模组消息速率 | 持续 20 条每秒，突发 40 条 | `src/CasualtiesUnknownOnline.Runtime/Session/Mods/ModRateLimitPolicy.cs` |
| `ModCommandPolicy` | 名字 ≤64、参数 ≤16 个、每个 ≤256 字符、合计 ≤4 KiB、输出 ≤32 KiB、错误 ≤4 KiB、请求超时 10 秒、挂起请求 ≤32 | `src/CasualtiesUnknownOnline.Runtime/Session/Mods/ModCommandPolicy.cs` |
| `ModStatePolicy` / `ModDataPolicy` | 键 ≤128 字符、≤1024 条、单值 ≤64 KiB | `src/CasualtiesUnknownOnline.Runtime/Session/Mods/` |
| `ContentId` 路径长度 | ≤95 字符 | `src/CasualtiesUnknownOnline.Abstractions/ContentId.cs` |
| `WorldLease.StaleAfter` | 30 分钟 | `src/CasualtiesUnknownOnline.Runtime/Persistence/WorldLease.cs` |

## 相关阅读

- [日志速查](logs.md) —— `[Logging]` 与 `[Diagnostics]` 两段在实际排查里的用法
- [模组接口契约](mod-api.md) —— 上面那些策略常量在模组作者眼里的样子
- [世界怎么存档](../internals/save-archive.md) —— 切片、备份，以及存档那几个键到底管什么
- [构建、测试与部署插件](../contributing/build-and-test.md) —— 部署那个会读这份配置文件的插件
- [术语表](glossary.md) —— 主机规则、热重载、规则模板、原生绑定

---

[文档总览](../README.md) > [参考](README.md) > 配置项
