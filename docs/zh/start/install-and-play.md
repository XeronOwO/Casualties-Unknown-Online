# 装起来玩

[文档总览](../README.md) > [从这里开始](README.md) > 装起来玩

---

**读完这一页**，你已经装好 CUO、开过或加入过一次会话，并且知道最常见的那三种失败是什么意思。模组作者跑自己构建的版本，步骤也一样。

## 装了什么，装在哪

CUO 是一个 BepInEx 插件，不替换游戏的可执行文件或数据文件：

| 东西 | 位置 |
|---|---|
| 模组本体 | `BepInEx/plugins/CasualtiesUnknownOnline/` |
| 它的设置 | `BepInEx/config/` |
| 它的世界 | CUO 自己的存档目录 |
| 游戏自己的存档文件 | CUO 从不写入 |

CUO 有两种形态，装法一样：

- **插件文件夹**：主插件、依赖库和随包扩展都在同一目录。保留 CUO 各个 DLL 旁边的同名 PDB，方便从[异常日志](../reference/logs.md)定位到源码行。
- **[单文件包](../reference/glossary.md)**：`CasualtiesUnknownOnline.dll` 内含托管依赖和调试符号。原生的 `steam_api64.dll` 仍放在旁边，供 Steam 从磁盘加载。

ZIP 采用插件文件夹形式。包内分别提供英文 `CUO-install.txt` 和简体中文 `CUO-install.zh-CN.txt`，两份说明都会列出该包附带的可选扩展，以及停用各扩展时要移出 `BepInEx/plugins/` 的文件。

## 安装

1. 退出游戏，备份已有模组和配置。Windows x64 首次安装请将 **Base-Full** 解压到 `CasualtiesUnknown.exe` 所在目录。确认 `BepInEx`、`winhttp.dll`、`doorstop_config.ini` 和 `steam_appid.txt` 与游戏程序同级。若已装好 BepInEx 5.4.23.4 x64，且 `steam_appid.txt` 的内容为 `4576490`，可以改用 **Base-Plugins**。
2. 按需将同一版本的扩展包解压到游戏目录。**Addon-Pinyin** 方便在本机用[拼音搜索](../reference/glossary.md)中文名称，其他玩家可以不装。**Addon-CasualtiesCraft** 会增加游戏内容，参与该世界的所有人都需要安装并启用相同版本。
3. 启动 Steam 和游戏。新装的模组默认启用。可以在**设置 → 模组**中切换启用状态，重启游戏后生效。在主菜单打开 CUO。

更新时退出游戏，分别解压要更新的包，覆盖同名文件即可。保留已有配置和其他扩展。所有人使用同一版 CUO 和相同的同步模组。

## 开一次会话

开新局时，主机可以在原版自定义设置的**额外挑战**里逐项调整难度。勾选会增加挑战，取消勾选就按当前原版规则玩。把鼠标移到选项名称上，可以看到具体影响。**荒凉**默认勾选全部七项，其他预设（包括未植入芯片和无尽）默认都不勾选。先选预设，再按需调整；重新选择预设会重置这些选项。继续游戏和中途加入都使用该世界保存的选择。

主机（host）照常启动游戏并照常玩 —— 已经打开的那个世界就是共享世界。打开 CUO 的联机面板，创建一个 Steam 大厅（lobby）并开始会话。朋友会通过这个大厅看到你并加入，所以游玩期间保持它开着。

## 加入会话

客机（guest）在主菜单打开 CUO，输入主机的 Steam 大厅 ID，点击加入。

使用 IP 直连时，双方都在 CUO 面板选择 IP。主机指定监听端口，客机输入主机地址和同一个端口加入。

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
