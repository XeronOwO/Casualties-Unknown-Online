# 写一条控制台命令

[文档总览](../README.md) > [做一件事](README.md) > 写一条控制台命令

---

**读完这一页**，你就能为[模组](../reference/glossary.md)注册一条斜杠命令，让补全和执行共用一套参数规则，并用玩家的语言显示结果。

**难度：中级。** 先读[你的第一个模组](../start/your-first-mod.md)。引入 `CasualtiesUnknownOnline.Abstractions`，在 `Bind(IModContext context)` 中注册。下文把 [ExampleConsoleCommands.cs](../../../src/CasualtiesUnknownOnline.ModExample/ExampleConsoleCommands.cs) 中的处理函数写进了注册代码，便于对照。可以直接运行随仓示例；移植到自己的模组时，请换用自己的命令名和翻译键前缀，避免重复注册。

## 选择执行位置

通过 `context.ConsoleCommands` 注册命令时，两种作用域都要在 `[CuoMod]` 中声明 `ModPermission.RegisterLocalCommand`。`scope` 决定在哪台机器上执行，`permission` 决定谁能发起请求。

| `scope` | 处理函数在哪执行 |
|---|---|
| `CommandScope.Local`（默认） | 输入命令的玩家本机。适合调整本地设置或查看诊断信息。 |
| `CommandScope.HostRelayed` | 在[主机](../reference/glossary.md)上执行。两端都要注册这条命令。可用 `NetworkMode.Synchronized` 要求加入者安装模组。 |

`permission` 默认为 `CommandPermission.Anyone`。选择 `HostOnly` 会拒绝客机请求，模组还要声明 `ModPermission.ExecuteHostAction`。选择 `Cheat` 时会检查主机的作弊开关；若由客机发起，还会检查该玩家是否在主机的授权名单中。详见[权限与安全](../internals/permissions-and-security.md)。

## 声明命令接受的参数

每个 `CommandSyntax` 描述命令名**之后**的一种写法。比如先选颜色，再选尺寸，颜色既决定能补全哪些尺寸，也决定提交时允许哪些尺寸：

```csharp
context.ConsoleCommands.Register(new ConsoleCommandDefinition(
    "exampledress", "Choose a colour and size", ctx =>
    {
        var colour = ctx.Arguments[0].ToLowerInvariant();
        var size = ctx.Arguments[1].ToLowerInvariant();
        return ConsoleAnswer.Ok($"dressed the example in {colour} ({size})",
            "cuo.example.dress.ok", colour, size);
    },
    syntax:
    [
        new(CommandArgument.Literal("red"), CommandArgument.Choice("size", "small", "large")),
        new(CommandArgument.Literal("green"), CommandArgument.Literal("medium")),
        new(CommandArgument.Literal("blue"), CommandArgument.Choice("size", "tiny", "huge")),
    ],
    usage: "/exampledress <colour> <size>"));
```

补全时，控制台按声明顺序合并仍然匹配的分支，去掉重复候选。提交时采用第一条完整匹配的分支；没有匹配项就显示用法，不调用处理函数。若存在接受任意内容的分支，把它放在更具体的分支后面。

| 声明 | 处理函数收到的内容 |
|---|---|
| `Literal("red")` 或 `Choice("size", "small", "large")` | 只接受列出的值。匹配时忽略大小写，`Arguments` 包含 `red` 这样的固定词，并保留玩家输入的大小写。 |
| `Value("name")` | 单个参数。比如输入 `"two words"`，收到的是去掉外层引号的 `two words`。 |
| `Value("who", CommandArgumentKind.Selector)` | 玩家目标。与 `PlayerOrSteamId` 一样，会保留玩家输入的引号，以区分名字、选择器和 ID。 |
| `Value("where", CommandArgumentKind.WorldPosition)` | 发起命令的客户端在转发前将 `cursor`、`player` 或 `random` 转为单个 `x,y` 参数。最后一个可选的位置参数省略时，默认使用光标位置。主机仍须校验坐标和权限。 |
| `RemainingText("text")` | 从正文第一个词到行尾，合成最后一个参数，保留引号、词间空格和行尾空格。 |
| `Literal("all").Optional()` | 玩家填写时才会收到该参数。可选参数必须连续放在末尾。 |

省略 `syntax` 表示**不接受参数**。若既允许裸命令也允许带参数的写法，在分支中加上 `new CommandSyntax()`。`usage` 只负责显示用法，不参与解析。`ctx.Arguments` 不包含命令名或别名。

## 提供候选，但不限制取值

示例的 `/exampleweight`（别名 `/eweight`）推荐 `0.5` 和 `1`，玩家也可以填 `0.75`。它的参数这样声明：

```csharp
var weight = CommandArgument.Value("weight", CommandArgumentKind.Number,
    new FixedChoiceCompleter("0.5", "1"));
```

在定义里传入 `syntax: [new CommandSyntax(weight)]`。处理函数仍要解析数字并检查范围。未指定补全器时，框架根据 `Kind` 选择候选来源，例如 `Selector` 或 `ResourceLocation`。指定补全器后，即使它返回空列表，框架也不会再补一批候选。可以通过 `Value` 的 `hintKey` 给没有独立提示的自定义候选提供默认说明。

分步补全结构化参数时，每次都返回**完整的替换文本**。`ICompletionContext.Arguments` 是之前的参数，`Partial` 是当前正在输入的前缀。中间步骤设置 `ResetCycle`；不需要控制台自动加引号时，设置 `verbatim: true`：

```csharp
var state = CommandArgument.Value("state", completer: new DelegateCompleter(ctx => ctx.Partial switch
{
    "" => [new CommandCompletion("{", verbatim: true) { ResetCycle = true }],
    "{" => [new CommandCompletion("{Mode:", verbatim: true) { ResetCycle = true }],
    "{Mode:" => [new CommandCompletion("{Mode:calm}"), new CommandCompletion("{Mode:rough}")],
    _ => [],
}));
```

传入 `syntax: [new CommandSyntax(state)]` 后，连续按 Tab 会先得到 `{`、`{Mode:`，再在两个完整值间切换。结构是否合法，仍由处理函数判断。

## 解析玩家选择器

用 `CommandArgument.Value("target", CommandArgumentKind.Selector)` 声明需要补全的参数。模组声明 `ModPermission.ReadGameState` 后，处理函数可以用 `var ids = ctx.ResolvePlayers(ctx.Arguments[0]);` 解析第一个参数。解析使用命令开始执行时在场的角色。对于 `HostRelayed` 命令，主机以发起人的位置为基准。`@s` 选中发起人，`@p[distance=1..]` 选中距离发起人至少一个单位的最近玩家。

输入 `@a` 后，候选列表会提示 `[`。直接回车就按当前选择器执行。选中方括号可以查看筛选条件。如果刚用 Tab 切换到某个选择器，可以用方向键选中旁边的 `[` 再按 Tab，也可以直接点击它。

用 `kind=exp`、`kind=milky` 或 `kind=dune` 按玩家操控的实验体种类筛选。例如，`@p[kind=milky,distance=1..]` 会在距离至少一个单位的 Milky 中选出最近的一位。尚未收到角色信息的玩家不匹配任何种类。`kind` 可以与 `type=player` 等条件一起使用，每个筛选项只能写一次。

把参数原样交给 `ResolvePlayers`，不要先去掉引号。名字唯一时可以直接输入，也可以写成 `@a[name="Blue Moon"]`。名字含空格要加引号。`@a` 表示所有玩家，`"@a"` 只指名叫 `@a` 的人；`"1001"` 是名字，`1001` 和 `@a[id=1001]` 指定 ID。重名时请用 ID，补全列表会显示可供区分的信息。目标和物品共用一个命令时，分开声明两个参数，例如 `/give @s casualties_unknown:bandage`。

发起人不在场、缺少权限、选择器无效或无人匹配时，结果为空列表。执行操作前先检查人数。随机选择会在每次调用时重新抽取，同一次操作要复用第一次的结果。选中玩家不会授予修改其状态的权限。

用 `ctx.PlayerName(id)` 标明每条结果对应的玩家。玩家不在本次命令的在场名单中，或模组没有 `ReadGameState` 权限时，返回 `null`。玩家参数可省略时，默认解析 `@s`。只有实际需要指定位置时才用 `WorldPosition`。可以单独声明 `at <位置>` 分支，避免让玩家在选人时看到坐标候选。

如果 `HostRelayed` 作弊命令需要在其他玩家的客户端上修改角色，主机可以返回 `ctx.AwaitPlayer(id, success, send)`。发送回调会收到回执编号。把编号放进仅允许主机发送的模组消息中，返回消息是否发出。接收端先核对当前场景，确保每条指令只执行一次。在执行或拒绝后调用 `context.ConsoleCommands.ConfirmPlayerResult(receiptId, applied)`。目标是主机自己时，直接在本机处理。

成功发出消息后，命令暂时不显示结果。多人操作要为每位玩家分别保留回执。只有指定玩家的同一模组能在当前层确认结果。操作被拒绝、目标离开或等待超时时，只有发起人会看到提示。其他人能看到已确认的成功结果。以上三个方法均为实验性接口。

## 让客机用自己的语言显示主机回复

两端都要注册语言表。示例把[英文](../../../src/CasualtiesUnknownOnline.ModExample/Localization/en.json)和[中文](../../../src/CasualtiesUnknownOnline.ModExample/Localization/zh.json)两个 JSON 文件嵌入程序集，由 [SampleCatalogues.cs](../../../src/CasualtiesUnknownOnline.ModExample/SampleCatalogues.cs) 读取。以下用模组 ID `cuo.example` 直接注册同一条回复：

```csharp
context.Localisation.RegisterCatalog("en", """{ "cuo.example.hostecho.answer": "the host answered {0}: {1}" }""");
context.Localisation.RegisterCatalog("zh", """{ "cuo.example.hostecho.answer": "主机回答 {0}：{1}" }""");

context.ConsoleCommands.Register(new ConsoleCommandDefinition(
    "examplehost", "Ask the host to echo a line", ctx =>
    {
        var text = ctx.Arguments[0];
        return ConsoleAnswer.Ok($"host echo for {ctx.RequesterSteamId}: {text}",
            "cuo.example.hostecho.answer", ctx.RequesterSteamId.ToString(), text);
    },
    scope: CommandScope.HostRelayed,
    syntax: [new(CommandArgument.RemainingText("text"))],
    usage: "/examplehost <text>"));
```

客机发送解析好的参数，最多 16 个，每个最长 256 个 UTF-16 代码单元。主机会核对模组 ID、正式命令名和玩家使用的别名，确认它们指向同一条 `HostRelayed` 命令，再检查请求人的权限和参数语法，不会重新拆分正文。通过 `context.Commands` 注册的命令即使同名，也不会接到斜杠命令的请求。

要知道谁发起了请求，读 `ctx.RequesterSteamId`；要知道处理函数在哪台机器上运行，读 `ctx.LocalSteamId`。客机请求主机执行时，前者是客机玩家的 ID，后者是主机玩家的 ID。本机执行自己的命令时，两者相同。`ctx.Name` 始终是正式命令名，`ctx.Alias` 保留玩家输入的别名及其大小写，直接使用正式命令名时为 `null`。

客机用自己的语言显示结果。拒绝请求时用 `ConsoleAnswer.Refused(text, key, args)`，翻译和文本回退规则相同。控制台最多同时等待 32 条回复，等待 10 秒后提示超时，迟到的回复不再显示。**超时不代表主机没有执行。** 对会改变状态的命令，重试前先检查结果。

用 `ConsoleAnswer.Ok` 返回执行结果，需要时写明作用对象。发起者的名字由 CUO 按读者添加。例如小满治疗了小安，小满看到的是“已为小安完成治疗。”其他玩家看到的是颜色较淡的“小满：已为小安完成治疗。”模组通过 `HostRelayed` 在主机执行的作弊命令成功后，结果会发给同一世界的其他玩家，请勿在其中写入私密信息。建议使用翻译键，让每位玩家按自己的语言阅读。拒绝原因只发给执行者，静默结果不显示。

## 排查问题

- 检查 `Register` 的返回值。权限不足、命令名或别名重复、语法无效都会返回 `false`，原因写入日志。`Choice` 至少需要一个非空白值，忽略大小写后也不能重复。
- `RegisterCatalog` 遇到格式错误或不以 `<modId>.` 开头的键，会拒绝整张表。帮助说明和用法分别使用 `<modId>.cmd.<name>.desc` 和 `<modId>.cmd.<name>.usage`，其中 `name` 是正式名称，不是别名。`descriptionKey` 可以指定其他说明键。缺少翻译时，说明和用法分别回退到 `description` 和 `usage`。翻译时保留玩家需要输入的固定词。

## 验证结果

1. 运行示例，输入 `/exampledress red` 和一个空格，按 Tab 应该只有 `small` 和 `large` 两项。提交 `/exampledress red medium`，应提示正确用法。
2. 执行 `/help eweight` 和 `/eweight 0.75`，检查别名和候选以外的重量值。
3. 从客机提交 `/examplehost hello   "abc"`。检查回复中是否显示客机玩家的 ID，是否保留三个空格和引号，以及是否采用客机的语言。

## 相关阅读

- [你的第一个模组](../start/your-first-mod.md)
- [声明权限与主机命令](declare-permissions-and-commands.md)
- [模组接口参考](../reference/mod-api.md)
- [命令语法测试](../../../tests/CasualtiesUnknownOnline.Tests/Mods/ModCommandSyntaxTests.cs)

---

[文档总览](../README.md) > [做一件事](README.md) > 写一条控制台命令
