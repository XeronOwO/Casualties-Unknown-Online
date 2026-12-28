# 你的第一个模组

[文档总览](../README.md) > [从这里开始](README.md) > 你的第一个模组

---

**读完这一页**，你就能从 CUO 发现[模组](../reference/glossary.md)开始，跟着示例运行第一条控制台命令。

**难度：入门。** 先[搭好开发环境](set-up-dev-environment.md)，打开 `src/CasualtiesUnknownOnline.ModExample/`。

## 在游戏外运行第一个模组

在仓库根目录运行下面的命令，给新工程选一个尚不存在的目录。模板面向 .NET Standard 2.1，
只引用工程内的 CUO 公共接口副本。工具本身使用 .NET 10。`check`、`custody` 和 `pack` 都会运行模组代码，
包括第一次更新，请只传入可信的 DLL。

```powershell
$tool = 'tools/CasualtiesUnknownOnline.ModTool'
$dir = Join-Path $env:TEMP 'MyFirstMod'
dotnet run --project $tool -- new $dir org.example.custody
dotnet build $dir
$dll = Join-Path $dir 'bin/Debug/netstandard2.1/org.example.custody.dll'
dotnet run --project $tool --no-build -- check $dll
dotnet run --project $tool --no-build -- custody $dll org.example.custody
dotnet run --project $tool --no-build -- api (Join-Path $dir 'api.md')
```

`check` 用 JSON 输出程序集哈希、已加载的模组清单、注册内容、内容指纹和诊断。依赖其他 CUO 模组时，
把对应的 DLL 依次加在后面。声明或依赖被拒绝时，退出码非零。

`custody` 会测试新项目 `StarterMod.cs` 中的房主命令 `holder`。成功时，JSON 中能看到
`"ok": true`、`"custody": "org.example.custody"` 和空的 `diagnostics` 数组。工具在内部逐项核对回复。
未开房时，命令应拒绝执行。开房后，工具跟踪背包里同一件物品的持有人。房主携带时是 `1001`，
交给队友后是 `2001`，队友把背包扔到地上后是 `0`。查询未知物品应返回 `unknown`。

`api` 把公开类型、成员和稳定性分级写入新的 `api.md`。再次导出时，请换一个尚未使用的文件名。
原生绑定和真实网络收发仍需进游戏验证。

把 `$game` 设为已装好 BepInEx 的游戏目录，即可编译含插件外壳的版本。请给压缩包选一个新路径。

```powershell
dotnet build $dir "-p:GameDir=$game"
$plugin = Join-Path $dir 'bin/Plugin/Debug/netstandard2.1/org.example.custody.dll'
dotnet run --project $tool --no-build -- pack $plugin (Join-Path $dir 'mod.zip') --plugins (Join-Path $game 'BepInEx/plugins')
```

可选的插件目录扫描只读取元数据，会检查文件名、程序集名、插件 GUID、CUO 模组 ID 和内容命名空间。
压缩包里只有 `BepInEx/plugins` 下的目标插件，工具不会修改安装目录。依赖的模组需单独提供。

## 同一个程序集里的两种职责

下面改用仓库自带的 [ModExample](../../../src/CasualtiesUnknownOnline.ModExample/ExampleMod.cs)。
后面要试的 `/exampledress` 和 `/examplehost` 都由它提供。上一步生成的入门项目演示的是 `holder`。

`Plugin.cs` 里的**外壳**只负责让 BepInEx 加载程序集。它继承 `BaseUnityPlugin`，带 `[BepInPlugin(...)]` 特性，类体留空：

```csharp
[BepInPlugin("CasualtiesUnknownOnline.ModExample", "CUO Mod Example", "0.1.0")]
public sealed class Plugin : BaseUnityPlugin
{
}
```

BepInEx 创建外壳实例。等所有插件的 `Awake` 执行完毕，CUO 在第一次更新时为每个获准加载的模组创建实例。把两种职责写进同一个类，会得到两个各自持有状态的对象。

**模组类**实现 `ICuoMod`，并标注 `[CuoMod(...)]`。同一程序集里的 `ExampleMachineMod.cs` 还单独注册了第二个模组。

## 声明部分

```csharp
[CuoMod("cuo.example", "CUO Example", "0.1.0", NetworkMode = NetworkMode.Synchronized,
	Icon = "cuo.example.png", Url = "https://github.com/XeronOwO/Casualties-Unknown-Online/tree/master/src/CasualtiesUnknownOnline.ModExample",
	Description = "Try custom items, status effects and multiplayer commands.",
	Permissions = ModPermission.SendNetworkMessage | ModPermission.RegisterCommand | ModPermission.ExecuteHostAction
		| ModPermission.RegisterContent | ModPermission.AuthorEffects | ModPermission.RegisterLocalCommand)]
public sealed class ExampleMod : ICuoMod
```

玩家打开「设置 → 模组」就能看到已安装的 CUO 模组，即使它没有本地配置。用 `Description` 简述用途，`Icon` 填写当前程序集内嵌 PNG 的资源名。例如，在 SDK 风格的项目文件中加入 `<EmbeddedResource Include="Icons\cuo.example.png" LogicalName="cuo.example.png" />`。图片宽高各不超过 512 像素，文件不超过 1 MiB。图片缺失或无效时显示通用图标。列表采用最近邻缩放，随附图标以 24 × 24 像素绘制。

在模组类上添加 `[CuoModText("zh", "星图", "查看附近的星体。")]`，即可翻译列表中的名称和简介。每种语言写一条，玩家禁用模组后仍能看到译文。没有匹配的声明时，CUO 会查找已启动模组注册的 `<id>.catalog.name` 和 `<id>.catalog.description`，找不到就使用清单里的名称和简介。玩家可以按 ID、原名或当前语言的译名搜索。

新安装的模组默认启用。玩家可以在列表里切换开关，重启游戏后生效。请在更新时保留原来的 ID，以便沿用玩家的选择。已禁用的模组没有可打开的配置页。

可选属性 `Url` 接受完整的 HTTP 或 HTTPS 地址。声明后，模组旁会出现用默认浏览器打开网页的按钮。GitHub 和 Nexus Mods 的主域名及 www 域名使用标准 HTTPS 端口时可以直接打开。其他网站会先展示完整地址，玩家可取消、复制地址、仅打开一次，或信任该主机和端口并打开。加载列表时不会访问网站。这些信息只在本机使用。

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

1. 按[开发环境部署步骤](set-up-dev-environment.md)给两端安装 ModExample。发行包不含这个示例。
2. 启动游戏：日志里会出现 `[Example] bound (session active: …, host: …)`。
3. 在 CUO 控制台输入 `/exampledress red` 和一个空格，用 Tab 选中 `small` 或 `large` 并提交。回复中应包含选择的颜色和尺寸。
4. 两端都装好示例后，从客机执行 `/examplehost hello`。检查主机日志中是否有该请求，客机收到的回复里是否有自己的 ID 和 `hello`。

## 常见坑

- **绝对不要在外壳里碰 CUO 或游戏。** 它的 `Awake` 可能早于也可能晚于 CUO 的，而且只有模组类持有状态。
- **模组逻辑通过公开接口调用 CUO。** 入门项目把 `CasualtiesUnknownOnline.Abstractions.dll` 复制到 `lib` 目录。
  设置 `GameDir` 后，编译外壳还会引用安装目录里的 `BepInEx.dll`、`UnityEngine.dll` 和 `UnityEngine.CoreModule.dll`。
  打包时把这些依赖留在原处。
- **先声明再使用。** 特性里没写的权限，用到时会被拒绝。

## 相关阅读

- [搭好开发环境](set-up-dev-environment.md) —— 构建并部署你刚读到的代码
- [装起来玩](install-and-play.md) —— 以玩家身份跑起来
- [术语表](../reference/glossary.md) —— 模组、补丁、适配器、握手
- [写一条控制台命令](../how-to/write-console-commands.md)
- [声明权限与主机命令](../how-to/declare-permissions-and-commands.md)

---

[文档总览](../README.md) > [从这里开始](README.md) > 你的第一个模组
