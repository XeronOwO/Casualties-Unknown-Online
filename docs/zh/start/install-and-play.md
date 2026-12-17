# 装起来玩

[文档总览](../README.md) > [从这里开始](README.md) > 装起来玩

---

**读完这一页**，你已经装好 CUO、开过或加入过一次会话，并且知道最常见的那三种失败是什么意思。模组作者跑自己构建的版本，步骤也一样。

## 装了什么，装在哪

CUO 是一个 BepInEx 插件，它不改动游戏安装目录：

| 东西 | 位置 |
|---|---|
| 模组本体 | `BepInEx/plugins/CasualtiesUnknownOnline/` |
| 它的设置 | `BepInEx/config/` |
| 它的世界 | CUO 自己的存档目录 |
| 游戏自己的存档文件 | CUO 从不写入 |

CUO 有两种形态，装法一样：

- **插件文件夹** —— `CasualtiesUnknownOnline.dll` 和它需要的库放在一起。
- **[单文件包](../reference/glossary.md)** —— 只有一个 `CasualtiesUnknownOnline.dll`，那些库都装在里面；另外把原生的 `steam_api64.dll` 放在旁边，Steam 自己的封装要从磁盘加载它。

发布用的 ZIP 装的是插件文件夹，里面有 Steam 所需的库，也可能附带独立的可选扩展 DLL。压缩包里的 `install.txt` 列出这份包附带的扩展，以及停用各扩展时要移出 `BepInEx/plugins/` 的文件。单文件程序集不内嵌这些扩展。

## 安装

1. 如果游戏目录里还没有 **BepInEx 5**，先装上。
2. 把 CUO 的插件文件夹复制到 `BepInEx/plugins/CasualtiesUnknownOnline/`；用单文件包的话，把那一个 `CasualtiesUnknownOnline.dll` 和 `steam_api64.dll` 放进同一个文件夹。
3. 启动一次游戏，让 BepInEx 生成配置文件，然后关掉。

## 开一次会话

开新局时，主机可以在原版自定义设置的**额外挑战**里逐项调整难度。勾选会增加挑战，取消勾选就按当前原版规则玩。把鼠标移到选项名称上，可以看到具体影响。**荒凉**默认勾选全部七项，其他预设（包括未植入芯片和无尽）默认都不勾选。先选预设，再按需调整；重新选择预设会重置这些选项。继续游戏和中途加入都使用该世界保存的选择。

主机（host）照常启动游戏并照常玩 —— 已经打开的那个世界就是共享世界。打开 CUO 的联机面板，创建一个 Steam 大厅（lobby）并开始会话。朋友会通过这个大厅看到你并加入，所以游玩期间保持它开着。

## 加入会话

客机（guest）启动游戏，打开同一个面板，在好友列表里加入主机的大厅。

不使用 Steam 的话，配置文件里有 `IpDirect` 段的直连模式：把 `JoinAddress` 设成主机地址，`JoinPort` 设成主机监听的端口。

## 不工作时怎么办

- **加入被拒绝，或者客机刚连上就退回菜单。** 两边对[协议版本](../reference/glossary.md)的认知不一致，通常发生在版本不同的构建之间。所有人跑同一个构建就好。
- **大厅里什么都没有。** 检查 Steam 是否在运行、游戏是否通过 Steam 启动。
- **游戏更新后某个功能不对劲。** 适配器（Game Adapter）找不到它依赖的东西，于是停用那部分而不是崩溃；日志里会写明它跳过了什么。
- **日志位置：** 加载期的问题看 `BepInEx/LogOutput.log`，这一局做了什么看 `BepInEx/logs/latest.log`（详见[日志速查](../reference/logs.md)）。

## 相关阅读

- [CUO 是什么](what-is-cuo.md) —— 会话是什么、谁决定什么
- [搭好开发环境](set-up-dev-environment.md) —— 自己构建 CUO
- [术语表](../reference/glossary.md) —— 主机、客机、大厅、协议版本

---

[文档总览](../README.md) > [从这里开始](README.md) > 装起来玩
