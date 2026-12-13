# 声明权限与主机命令

[文档总览](../README.md) > [做一件事](README.md) > 声明权限与主机命令

---

**读完这一页**，你就能为[模组](../reference/glossary.md)声明需要的权限，并从代码里调用主机命令。

**难度：中级。** 先读[你的第一个模组](../start/your-first-mod.md)。如果要给玩家提供带帮助和补全的斜杠命令，见[写一条控制台命令](write-console-commands.md)。

## 选择命令接口

| 谁发起调用 | 注册接口 | 所需权限 | 在哪执行 |
|---|---|---|---|
| 模组代码调用 `TryExecute` | `context.Commands` | `RegisterCommand` | 始终在主机执行 |
| 玩家输入斜杠命令 | `context.ConsoleCommands` | `RegisterLocalCommand` | 默认在本机执行，指定 `CommandScope.HostRelayed` 时在主机执行 |

两种注册互相独立。注册名为 `echo` 的 `ModCommand` 不会产生 `/echo`。`isHostAction: true` 要求模组声明 `ExecuteHostAction`，但**不限制发起者必须是主机**。客机也能请求执行这项操作，因此修改共享状态前，应在处理函数中根据 `RequesterSteamId` 判断发起者是否有权操作。要把斜杠命令限定为只有主机能发起，请用 `CommandPermission.HostOnly`。

## 声明权限

在 `[CuoMod]` 中设置 `Permissions`，用 `|` 组合多个标志。默认值是 `ModPermission.None`。[ModPermission.cs](../../../src/CasualtiesUnknownOnline.Abstractions/ModPermission.cs) 中的各项标志控制以下操作：

| 标志 | 允许的操作 |
|---|---|
| `RegisterCommand` | 注册供代码调用的主机命令 |
| `RegisterLocalCommand` | 注册任一作用域的斜杠命令 |
| `ExecuteHostAction` | `isHostAction: true` 或 `CommandPermission.HostOnly` 额外需要的权限 |
| `SendNetworkMessage` | 收发模组消息与声明数据包 |
| `ReadGameState` | 读取游戏状态投影 |
| `WriteGameState` | 在主机上写入持久化的模组状态 |
| `RegisterContent` | 注册内容定义 |
| `AuthorEffects` | 为本模组的物品或液体注册动作或效果 |
| `SpawnEntity` | 生成实体和物品，放置地块、结构和液体 |
| `AccessNativeApi` | 使用原生操作注册表 |

必须明确声明 `NetworkMode`。`ClientOnly` 和 `Cosmetic` 可以使用 `RegisterLocalCommand`，但如果声明 `RegisterCommand`、`ExecuteHostAction`、`RegisterContent`、`WriteGameState` 或 `SpawnEntity`，模组会在发现阶段被拒绝。详见[权限与安全](../internals/permissions-and-security.md)。

## 注册并调用主机命令

随仓示例的网络模式是 `Synchronized`，声明的权限包括 `RegisterCommand | ExecuteHostAction`。在 `Bind` 阶段，[ExampleConsoleCommands.cs](../../../src/CasualtiesUnknownOnline.ModExample/ExampleConsoleCommands.cs) 在两端分别注册这条命令：

```csharp
context.Commands.Register(new ModCommand("whoami", c => $"requester:{c.RequesterSteamId}", isHostAction: true));
```

引入 `CasualtiesUnknownOnline.Abstractions` 和 `Microsoft.Extensions.Logging`。等会话建立后，从模组代码里调用它，例如在按钮回调中执行：

```csharp
var accepted = context.Commands.TryExecute("whoami", [], result =>
    context.Logger.LogInformation("[Whoami] ok={Ok} output={Output} error={Error}",
        result.Success, result.Output, result.Error));
if (!accepted)
{
    context.Logger.LogWarning("The whoami request was not accepted.");
}
```

权限不足、名称无效或重复注册时，`Register` 会返回 `false` 并记录原因。`TryExecute` 返回 `false` 表示**不会触发回调**，请检查名称、参数、会话和待处理的请求数。返回 `true` 只表示请求已受理，执行是否成功要看回调里的 `result.Success`。

## 处理限制与失败

- 主机本地调用时，回调在 `TryExecute` 返回前执行。客机发起请求时，主机检查发送方是否完成握手、模组和命令是否存在、权限与请求是否合规，再由处理函数判断参数是否合理。客机收到定向回复后，按请求 ID 找到回调。
- 命令名最长 64 个 UTF-16 代码单元，最多 16 个参数，每个参数最长 256 个代码单元。主机对每个客机限流为每秒 4 次，突发上限 8 次。客机上的每个模组最多同时等待 32 个请求。
- 不要阻塞游戏线程等待回复。请求丢失或被丢弃时，框架每帧检查一次，在 10 秒期限到达时触发失败回调。会话结束时，仍在等待的请求也会失败。这套回调规则适用于 `context.Commands.TryExecute`，不适用于斜杠命令。
- 处理函数返回字符串，返回 `null` 表示没有输出。处理函数抛出异常会产生失败结果。输出与错误文本分别限制在 32,768 和 4,096 个 UTF-16 代码单元以内。

## 验证结果

分别从主机和客机各调用一次。检查两次回调中是否均为 `Success == true`，输出的 `requester:` 后面是否为各自的发起者 ID。两次调用都由主机执行。客机发起请求的用例见 [ModCommandTests.cs](../../../tests/CasualtiesUnknownOnline.Tests/Mods/ModCommandTests.cs) 中的 `GuestHostAction_ExecutesOnHost_WithGuestAsRequester`。

## 相关阅读

- [写一条控制台命令](write-console-commands.md)
- [给其他玩家发消息](send-a-network-message.md)
- [你的第一个模组](../start/your-first-mod.md)
- [模组接口参考](../reference/mod-api.md)

---

[文档总览](../README.md) > [做一件事](README.md) > 声明权限与主机命令
