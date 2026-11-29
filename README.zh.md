# Casualties Unknown: Online（CUO）

**中文** | [English](README.md)

一款为 [*Casualties: Unknown*](https://store.steampowered.com/app/4576490)打造的多人联机模组框架，构建在 [BepInEx](https://github.com/BepInEx/BepInEx) 之上。适配层面向 1.0 正式版；此前的 demo 构建不再是兼容目标。

游戏本体不带联机。CUO 注入一套新的多人运行时，把原本只在本机成立的游戏状态重组为**主机权威模拟 + 客机输入与状态同步**，从而加上基于 Steam 的**主机 + 客机**合作（局域网／好友之间）—— 思路接近 Minecraft Forge，但先做扎实的联机内核，而不是一整套模组生态。

## 状态

**开发中，适配层基于游戏 1.0.2 程序集构建。** 本机 IP 直连已验证入局、物品与制作、医疗、世界变化和存档续玩。Steam 联机和双端结局仍有待验证的场景，详见[正式版适配审计](docs/development/release-baseline-audit.md)。项目资料见[文档地图](docs/README.md)、[当前架构](docs/architecture/README.md)和 [Mod API 契约](docs/zh/reference/mod-api.md)。

## 架构速览

```
模组 → 模组框架 API → 多人运行时 → 游戏适配层 → BepInEx / Unity / Steam
```

- **稳定的 CUO 运行时**：网络协议、主机/客机状态机、模组加载、序列化、tick/快照、日志、版本协商。
- **可替换的游戏适配层**：唯一认识游戏私有类型的层；每个游戏构建对应一个适配层，启动时做能力探测，游戏更新破坏兼容时安全降级。
- **先接受再仲裁的同步策略**：主机先信任每个客机的上报（先采纳并转发，绝不阻塞玩家的操作），只在明显冲突（例如竞态）时才纠正。已经有一条边界：任何游戏速率不可能产生的肢体上报（已截断的肢体复原、一次事件里跳变过大）会被拒绝，主机保留自己的记录，并把记录发回给客户端；严格校验与反作弊在功能补齐之前仍保持低优先级。

## 构建

需要 .NET SDK（见 [`AGENTS.md`](AGENTS.md)）。

```bash
dotnet build CasualtiesUnknownOnline.slnx
```

游戏插件面向 `net48`，用于 BepInEx 5 和游戏的 Mono 运行时。部分测试和验收工具面向 .NET 8。用 `tools/deploy.ps1` 部署插件，用 `tools/package-release.ps1` 生成面向玩家的 ZIP。

## 安装（玩家）

1. 在游戏目录里安装 BepInEx 5.4.23.4（x64）——`winhttp.dll`、`doorstop_config.ini` 和 `BepInEx` 文件夹与 `CasualtiesUnknown.exe` 同级。
2. 把发布包里的 `CasualtiesUnknownOnline` 文件夹复制到 `<游戏目录>\BepInEx\plugins\`。
3. 让 `steam_appid.txt`（内容为 `4576490`）留在 `CasualtiesUnknown.exe` 旁边——游戏要靠它初始化 Steam。
4. 启动游戏，主菜单右上角就是 CUO 的按钮。

两名玩家可以走 Steam 大厅（一人建房、另一人从联机界面加入），也可以走 IP：一方监听端口，另一方按地址加入。IP 方式不经过 Steam 大厅；游戏本身在两端仍会初始化 Steam。

## 文档

- [`docs/README.md`](docs/README.md) —— 语义化文档地图与阅读路径
- [`AGENTS.md`](AGENTS.md) —— 项目约定与面向 AI 辅助开发的说明
- [`docs/architecture/README.md`](docs/architecture/README.md) —— 当前架构与已完成的演进史
- [`docs/architecture/current.md`](docs/architecture/current.md) —— 当前的类型化确定性内核设计
- [`docs/architecture/domains.md`](docs/architecture/domains.md) —— 领域归属与投影
- [`docs/architecture/protocol.md`](docs/architecture/protocol.md) —— 四信封协议与数据流
- [`docs/en/contributing/build-and-test.md`](docs/en/contributing/build-and-test.md) —— 构建、测试与部署插件
- [`docs/evidence/verification.md`](docs/evidence/verification.md) —— 证据链、门禁、重放与模拟
- [`docs/decisions/active.md`](docs/decisions/active.md) —— 已落地的约束性决策
- [`docs/decisions/index.md`](docs/decisions/index.md) —— 决策编号索引
- [`docs/en/reference/mod-api.md`](docs/en/reference/mod-api.md) —— Mod API 契约
- [`docs/backlog/README.md`](docs/backlog/README.md) —— 待办缺陷、工作项、决策与未来项

## 开发

本项目借助 AI 开发：

- 项目代码主要由 **DeepSeek V4 Flash/Pro** 写就；**DeepSeek V4.1 Flash** 是目前主要使用的开发模型；少量架构设计由 **GPT 5.6 Sol** 贡献。
- 在 **DeepSeek Harness** 出现之前，开发使用 **Claude Code**；DeepSeek Harness 可用之后，本项目完全使用 **DeepSeek Harness** 开发。

## 致谢

- [KrokMP](https://github.com/Krokosha666/cas-unk-krokosha-multiplayer-coop) —— 本作更早的一次多人尝试。它的做法给了我们很有价值的启发，也帮助确定了 CUO 的整体方向。
- [CUCoreLib](https://github.com/jimmyking9999999/CUCoreLib) —— 本作的开源库，在游戏相关的接入细节上是有用的参考。
- [DeepSeek Harness](https://github.com/deepseek-ai/deepseek-harness) —— CUO 开发所用的开发装置。
- [BepInEx](https://github.com/BepInEx/BepInEx) —— CUO 所依托的模组框架。
- [Claude Code](https://github.com/anthropics/claude-code) —— 用于 CUO 的早期开发；因交付前出现可疑迹象，致谢已撤回。

## 许可

见 [LICENSE](LICENSE)。BepInEx 及其依赖各有自己的许可 —— 分发前请自行确认。

## 免责声明

*Casualties: Unknown* 是第三方游戏，官方不支持模组。CUO 是非官方社区项目；不保证与未来的游戏更新兼容，兼容性由游戏适配层维护。
