# 你的第一个模组

[文档总览](../README.md) > [从这里开始](README.md) > 你的第一个模组

---

**读完这一页**，你就能从 CUO 发现[模组](../reference/glossary.md)开始，跟着示例运行第一条控制台命令。

**难度：入门。** 先[搭好开发环境](set-up-dev-environment.md)，打开 `src/CasualtiesUnknownOnline.ModExample/`。

## 同一个程序集里的两种职责

`Plugin.cs` 里的**外壳**只负责让 BepInEx 加载程序集。它继承 `BaseUnityPlugin`，带 `[BepInPlugin(...)]` 特性，类体留空：

```csharp
[BepInPlugin("CasualtiesUnknownOnline.ModExample", "CUO Mod Example", "0.1.0")]
public sealed class Plugin : BaseUnityPlugin
{
}
```

BepInEx 创建外壳实例。等所有插件的 `Awake` 执行完毕，CUO 会在第一次更新时分别创建各个模组类的实例。把两种职责写进同一个类，会得到两个各自持有状态的对象。

**模组类**实现 `ICuoMod`，并标注 `[CuoMod(...)]`。从 [ExampleMod.cs](../../../src/CasualtiesUnknownOnline.ModExample/ExampleMod.cs) 开始看。同一程序集里的 `ExampleMachineMod.cs` 还单独注册了第二个模组。

## 声明部分

```csharp
[CuoMod("cuo.example", "CUO Example", "0.1.0", NetworkMode = NetworkMode.Synchronized,
	Permissions = ModPermission.SendNetworkMessage | ModPermission.RegisterCommand | ModPermission.ExecuteHostAction
		| ModPermission.RegisterContent | ModPermission.AuthorEffects | ModPermission.RegisterLocalCommand)]
public sealed class ExampleMod : ICuoMod
```

- **id**（`cuo.example`）是别的模组依赖它时用的名字，也是主机看到的名字；
- **`NetworkMode.Synchronized`** 表示两边必须跑同一个版本：没有装这个模组的成员会在加入[握手](../reference/glossary.md)时被拒绝，而不是等到后面才出错；
- **`Permissions`** 声明模组能做什么。注册斜杠命令需要 `RegisterLocalCommand`，注册由代码调用的主机命令需要 `RegisterCommand`。两者不能互相替代。

## 框架交给你什么

CUO 会调用一次 `Bind(IModContext context)`。`ExampleMod.Bind` 里的这三行依次注册供代码调用的命令、加载翻译、注册斜杠命令：

```csharp
context.Commands.Register(new ModCommand("echo", c => $"echo:{string.Join(" ", c.Arguments)}"));
SampleCatalogues.Register(context);
ExampleConsoleCommands.Register(context);
```

| 部件 | 它是干什么的 |
|---|---|
| `context.Logger` | 你写的日志和 CUO 自己的日志进同一个地方 |
| `context.Content` | 注册内容，框架之后把它当成世界的一部分 |
| `context.Network` 和 `context.Packets` | 收发模组消息与声明数据包 |
| `context.Commands` | 在代码里用 `TryExecute` 调用主机命令，例如 `echo` 和 `whoami` |
| `context.ConsoleCommands` | 注册斜杠命令，例如本地执行的 `/exampledress` 和发往主机的 `/examplehost` |
| `context.Localisation` | 注册语言表，按玩家的语言生成文本 |
| `context.Ui` | 示例模组在「联机 → 模组」里显示当前房间状态 |
| `context.Session` | 在每次回调里读取当前房间的快照 |
| 事件 | `PlayerJoined`、`PlayerLeft`、`SessionEnded` |

## 生命周期

```
发现那一帧:  Bind → Initialize → Start → Update
之后每帧:    Update
离开时:      Stop → Dispose
```

CUO 在第一次更新时才调用 `Bind`，因此也能发现比它晚加载的插件。`Update` 每帧调用一次。详见[模组的一生](../internals/mod-loading-lifecycle.md)。

## 看着它跑起来

1. 构建并部署你的构建 —— 见[搭好开发环境](set-up-dev-environment.md)。
2. 启动游戏：日志里会出现 `[Example] bound (session active: …, host: …)`。
3. 在 CUO 控制台输入 `/exampledress red` 和一个空格，用 Tab 选中 `small` 或 `large` 并提交。回复中应包含选择的颜色和尺寸。
4. 两端都装好示例后，从客机执行 `/examplehost hello`。检查主机日志中是否有该请求，客机收到的回复里是否有自己的 ID 和 `hello`。

## 常见坑

- **绝对不要在外壳里碰 CUO 或游戏。** 它的 `Awake` 可能早于也可能晚于 CUO 的，而且只有模组类持有状态。
- **逻辑只引用 `CUO.Abstractions`，外壳只引用 `BepInEx.Core`** —— 不引用游戏程序集，不引用 `CUO.Runtime`。
- **先声明再使用。** 特性里没写的权限，用到时会被拒绝。

## 相关阅读

- [搭好开发环境](set-up-dev-environment.md) —— 构建并部署你刚读到的代码
- [装起来玩](install-and-play.md) —— 以玩家身份跑起来
- [术语表](../reference/glossary.md) —— 模组、补丁、适配器、握手
- [写一条控制台命令](../how-to/write-console-commands.md)
- [声明权限与主机命令](../how-to/declare-permissions-and-commands.md)

---

[文档总览](../README.md) > [从这里开始](README.md) > 你的第一个模组
