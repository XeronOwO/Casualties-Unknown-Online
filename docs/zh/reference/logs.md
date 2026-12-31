# 日志速查

[文档总览](../README.md) > [参考](README.md) > 日志速查

---

**读完这一页**，你知道该先开哪个文件、一行 CUO 日志长什么样、改哪个设置能把细节调出来，以及值得搜哪些字符串。产出部署、跑测试的命令在[构建、测试与部署插件](../contributing/build-and-test.md)；CUO 在每一步记了什么，见[世界怎么存档](../internals/save-archive.md)与[模组的一生](../internals/mod-loading-lifecycle.md)。

## 三条通道

| 文件 | 谁在写 | 它回答什么 |
|---|---|---|
| `BepInEx/LogOutput.log` | BepInEx 自己：链加载器、插件加载，以及每一条经过 BepInEx 日志接收器的 CUO 日志 | 插件到底加载了没有，以及在 CUO 日志存在之前发生了什么 |
| `BepInEx/logs/latest.log` | CUO 自己的滚动文件日志 —— `[Logging]` 设置管的就是它 | 这一局做了什么：启动、会话与世界事件、模组发现与握手、警告与错误 |
| `BepInEx/CUO.log` | 今天没有任何东西在写 | 滚动改造之前的那种单文件日志。如果它存在，下一次启动时会被压缩进 `BepInEx/logs/` 并删除；它是历史，不是现役通道 |

- `latest.log` 在会话期间持续追加（`FileShare.Read`，所以外部 tail 工具能跟），下一次启动时，上一份非空的文件被压缩成 `BepInEx/logs/<yyyy-MM-dd>-<n>.log.gz`。日期取原文件最后一次写入时的本地日期，跨午夜时按最后写入的那一天归档。编号取该日期下第一个空号。
- 压缩失败时 `latest.log` 会原地留下，本次会话继续往里追加，所以崩溃现场不会因为轮转失败而丢。
- 记日志永不抛异常：目录被占用或不可写时，只是关掉文件接收器，不会弄坏游戏。

## 一行日志长什么样

`BepInEx/logs/latest.log` 每条记录一行：

```text
[Info   :Casualties Unknown: Online] [CasualtiesUnknownOnline.Plugin] Plugin CasualtiesUnknownOnline is loaded - build 0.1.0+<commit>.
```

- 级别码是 `TRC`、`DBG`、`INF`、`WRN`、`ERR` 与 `CRT`。
- 异常和原始堆栈跟在消息下面。游戏自带的 Mono 可以用同次构建的 PDB 显示文件名和行号。按启动日志中的构建号查源码，同时看方法名和调用方。行号可能指向附近语句或方法末尾，Release 优化还可能省略部分调用。
- 记录异常时用 `logger.LogError(ex, "Loading failed")`，不要只传 `ex.Message`。如果堆栈显示 `:0`，先核对 DLL 和 PDB 是否配套。Unity 已经转成文本的日志无法靠事后补放 PDB 加上行号。
- 第三个字段是日志器的类别，通常就是记这一行的类，所以拿类名去搜能很快缩小范围。
- Unity 自己的错误会被转发进来：`Error`、`Exception` 与 `Assert` 以错误级别到达，并带 `[Unity:<Type>]` 标记；Unity 的警告以警告级别到达，带 `[Unity]`。所以带 `[Unity:Exception]` 的 `[ERR]` 行就是 Unity 侧抛出的运行时异常。
- 模组自己写的行带它的 id：`[Mod:<id>] …`。
- 模组发现阶段一个模组一行 —— 摘自 `src/CasualtiesUnknownOnline.Runtime/Session/Mods/ModRegistry.cs`：

```text
[Mods] discovered {Id} {Version} ({Mode}, permissions {Permissions}, namespace {Namespace}, binds {NativeBinding}) — {DisplayName}.
```

## 怎么把细节调出来

`[Logging] MinimumLevel`（默认 `Information`）设的是写进两个日志接收器的最低级别，而且由接收器自己执行，所以改完不用重启就生效。正常游玩默认使用 `Information`：简洁的上下文与结果应当足以大致框定问题，同时避免把每次正常更新都写进文件。预期的高频事件应当写一个样本，并汇总被折叠的事件数量。愿意在测试时打开详细日志的玩家可以用 `Debug` 或 `Trace` 查看逐事件细节；但即使打开详细日志，也不能让正常热路径产生无意义的工作或无界文件写入。真正有意义的警告或错误即使重复，也要保留其真实级别；不变量持续失败是需要关注的问题，不应被静音。`None` 则彻底静音 CUO 的两个日志接收器。各个键与取值范围见[配置项](configuration.md)。

节奏类问题由需要主动打开的 `[Diagnostics]` 仪表回答，默认关闭：`LatencyInstrumentation` 采集逐领域的更新泵耗时，`LatencyLogIntervalSeconds` 决定汇总行多久写一次，`SlowFrameThresholdMs` 决定多慢算一次慢帧。

## 采集与分析卡顿

默认开启自动监测。首帧和生成世界期间按 10 秒判断，正常游玩时连续 2 秒没有更新才开始采集。
打开 **联机 → 偏好 → 性能采集** 可调整阈值或关闭自动采集。
知道哪个操作容易卡顿，也可以在操作前开始手动采集。
主菜单和游戏内都能使用，只影响本机，与日志等级无关。
手动采集会跨过短时卡顿继续录制。点击联机按钮下方的“停止并保存”，或回到偏好中停止。
CUO 命令框里能查到触发原因、采样轮数、抓取调用栈的平均和最高耗时以及文件名。
采样和写盘可能降低帧率，单看抓栈耗时无法推算实际掉帧幅度。

自动监测期间保留最近约 5 秒的资源读数。达到阈值后开始采集托管调用栈，恢复更新后结束这一段。
关闭“自动采集卡顿”才会停止后续监测。采集时如果游戏连续至少 1.5 秒没有更新，Windows 通知区域会出现临时图标。
游戏界面失去响应时也能点击它停止并保存这一段。系统设置可能隐藏横幅或折叠图标。

反馈时可以附上 `BepInEx/logs/profiles` 下对应的 `.pftrace`。每轮采样都会写入文件。
即使强制结束游戏也能直接打开已有文件，末尾未写完的数据包可能丢失。文件不会自动上传。
方法名和程序集名可能反映安装了哪些模组，分享前请先检查。

用 Perfetto 打开文件，在主线程 Main 的调用栈采样轨道上选择时段，查看调用栈火焰图。
等待期间也会采样。结合主线程和进程 CPU（每个核心按 100% 计）、工作集、进程私有内存、
托管堆大小和垃圾回收次数来判断原因。调用栈很宽但 CPU 占用很低，可能是在等待。
文件不含原生调用栈、GPU 活动和具体内存对象。整个进程或 Mono 都暂停时，采样也会暂停。

## 分享网络测量结果

联机结束后，双方各自在自己的电脑上用 PowerShell 7 进入仓库目录，填入本机日志路径和一个新的输出文件名。下面是客机示例。房主使用 `-Role Host`，另取文件名。

```powershell
./tools/export-cadence.ps1 -Path ./latest.log -Role Guest -OutputPath ./guest.json
```

工具也能直接读轮换后的 `.log.gz`。如果只需要一段，给 `-From` 和 `-Until` 填入本机日志时间，例如 `2026-12-20T15:30:00`。范围包含起点，排除终点。每条流量记录汇总之前约十秒的数据。工具用该行时间决定是否保留整个统计窗口。

工具只在本地读取。JSON 采用相对时间，给每份文件里的玩家单独编号，省略姓名、地址、聊天和日志原文。分享前请检查内容，附上构建版本、双方角色、当时的操作和出现延迟的时刻。两台电脑的第一条记录可能相差几秒，应以双方经历的同一个操作对齐。

- `windows` 包含尝试发送、失败、接收和每个连接的统计。`messages` 列出液体区域和肢体事件，`payloads` 列出玩家状态和发送端的液体分类。两组数据有重叠，不能相加。每组只从日志中流量最大的十项里提取，没上榜的项目流量未知。大小分位数的单位是字节。
- `health` 给出往返时间、抖动和探测包丢失情况，无法单独定位哪一个方向变慢。可选的 `pump` 记录 CUO 更新耗时。这些汇总无法还原逐包抵达间隔或画面逐帧间隔。

## 值得搜什么

| 症状 | 通道 | 搜什么 |
|---|---|---|
| 插件根本没加载 | `LogOutput.log` | 插件 GUID 那一行，以及链加载器自己的错误 |
| Unity 侧崩溃 | `latest.log` | 带 `[Unity:Exception]` 的 `[ERR]` 行 |
| 某个模组没加载，或版本不对 | `latest.log` | `[Mods] discovered` 与握手判定那一行 |
| 某个模组自己的行为 | `latest.log` | `[Mod:` 加上模组 id |
| 负载下的帧节奏 | `latest.log` | `[Diagnostics]` 的延迟汇总行 |
| 世界打不开 | `latest.log` | 打开世界过程中写下的归档与租约警告 |
| 想和上一局对照 | `BepInEx/logs/*.log.gz` | 解压 `latest.log` 旁边那份带日期的归档 |

## 排查顺序

1. **`LogOutput.log`** —— 插件加载了吗？组合根是不是在 CUO 日志存在之前就失败了？启动阶段的异常同时也会被直接追加进 `latest.log`，所以那种情况下 CUO 日志不会是空的。
2. **`latest.log`** —— 读**第一条** `[ERR]`，不是最后一条：后面的行通常是它的后果。警告行写明 CUO 跳过了什么、为什么继续跑。
3. **带日期的归档** —— 某个症状是在一次更新之后才出现的，最快的定位方式是把上一局的日志与这一次对照。

测试全绿、日志干净都只是开发期证据：它们证明逻辑与走过的路径，从不证明两个客户端的画面是对的。那个检查属于智能体的[验收运行](../../acceptance/workflow.md)；只有确实主观的部分才回到人这里。

## 相关阅读

- [配置项](configuration.md) —— 这些文件背后的 `[Logging]` 与 `[Diagnostics]` 设置
- [构建、测试与部署插件](../contributing/build-and-test.md) —— 命令、分层与部署核对
- [模组的一生](../internals/mod-loading-lifecycle.md) —— 发现那几行日志记录的加载过程
- [复核与交付](../contributing/review-and-delivery.md) —— 一次改动交付前要带哪些证据
- [术语表](glossary.md) —— 热重载、证据、门禁

---

[文档总览](../README.md) > [参考](README.md) > 日志速查
