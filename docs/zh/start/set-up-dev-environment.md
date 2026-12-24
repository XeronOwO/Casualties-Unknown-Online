# 搭好开发环境

[文档总览](../README.md) > [从这里开始](README.md) > 搭好开发环境

---

**读完这一页**，你的机器上能构建这个解决方案，也能跑通测试。建议在 Windows 上使用 .NET 11 SDK 和供独立测试及工具使用的 .NET 10 桌面运行时。
游戏侧工程面向 `netstandard2.1`，仍由 BepInEx 5 在游戏自带的 Mono 上加载，无需安装 .NET Framework 目标包。

## 拿到代码、构建、跑测试

```bash
git clone <仓库地址>
cd CasualtiesUnknownOnline
```

按[本地引用说明](../../../references/README.md)准备游戏程序集和配套的 Steam 库。.NET Standard 引用程序集由 SDK 提供，HarmonyX 由 NuGet 还原。

```bash
dotnet build CasualtiesUnknownOnline.slnx
dotnet test CasualtiesUnknownOnline.slnx
```

`dotnet test` 会跑两个测试工程：行为测试套件，以及 `tests/CasualtiesUnknownOnline.NormativeGates.Tests` —— 后者装的是这个仓库自己的规则：协议编号、被评审过的接口面、文档配对、指令预算。只改文档的改动可以跳过它们；改代码或测试必须过。

## 解决方案里有什么

| 工程 | 它是什么 |
|---|---|
| `CasualtiesUnknownOnline.Abstractions` | 模组逻辑调用 CUO 的公开接口 |
| `CasualtiesUnknownOnline.Runtime` | 稳定层：协议、会话、模组加载、存档 |
| `CasualtiesUnknownOnline.GameAdapter` | 唯一认识游戏私有类型的层 |
| `CasualtiesUnknownOnline.Plugin` | 启动 CUO 的 BepInEx 入口 |
| `CasualtiesUnknownOnline.ModExample` | 一个能跑的示例模组 —— 下一篇就读它 |
| `tests/…` | 行为测试、规范门禁和独立验收套件 |
| `tools/…` | 契约工具和 Windows 验收宿主 |

## 把你构建出来的东西放进自己的游戏

```powershell
powershell -ExecutionPolicy Bypass -File tools/deploy.ps1 -GameDir "<游戏目录>"
```

部署和校验时用同一个游戏目录。测试前运行
`./tools/verify-deploy.ps1 -GameDir "<游戏目录>"`，比对本次构建的 DLL 和调试符号，确认插件版本。

默认开发部署包含 ModExample。脚本更新 CUO 插件文件，移除由它管理的过期文件，保留 BepInEx 自身的 DLL。
如果安装目录名为 `Casualties Unknown`，脚本还会在需要时把 Steam 应用 ID 写入 `steam_appid.txt`。
先关闭目标目录中运行的游戏，其他安装目录中的实例可以继续运行。

对 Sandboxie 影子目录，两条命令都要加 `-Sandboxed`。这个本地开发选项会保留并列出额外的 DLL，
只校验所选构建包含的文件。这个结果只说明本地开发部署是否正确。

## 相关阅读

- [你的第一个模组](your-first-mod.md) —— 从头到尾读一个能跑的模组
- [装起来玩](install-and-play.md) —— 玩家拿同一个文件夹做什么
- [术语表](../reference/glossary.md) —— 运行时、适配器、内核

---

[文档总览](../README.md) > [从这里开始](README.md) > 搭好开发环境
