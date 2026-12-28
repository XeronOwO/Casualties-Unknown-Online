using CasualtiesUnknownOnline.Abstractions;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.RecursiveCrafting;

/// <summary>
/// The CUO half of the mod: the entry CUO discovers in this assembly. It installs the recipe panel's third state
/// (the Harmony patch on the row's name and tooltip) and registers the local console command that makes the
/// resolver explainable — the panel shows the marker, the command says which steps. It is local-only
/// (<see cref="NetworkMode.ClientOnly"/>): nothing here changes the session, so a client and a host may run
/// different versions without moving the wire.
/// </summary>
[CuoMod("cuo.recursivecrafting", "Recursive Crafting", "0.1.0", NetworkMode = NetworkMode.ClientOnly,
	Icon = "cuo.recursivecrafting.png", Url = "https://github.com/XeronOwO/Casualties-Unknown-Online/tree/master/src/CasualtiesUnknownOnline.RecursiveCrafting",
	Permissions = ModPermission.RegisterLocalCommand,
	NativeBinding = "PlayerCamera.RefreshRecipeList, Recipe.fullName and Recipe.description",
	Description = "See which recipes you can make in several steps. Hover for the steps or use /craftchain.")]
public sealed class RecursiveCraftingMod : ICuoMod
{
	/// <inheritdoc />
	public void Bind(IModContext context)
	{
		RecursiveCraftingGate.Bind(context);
		if (CraftingPanelInstaller.Ensure())
		{
			context.Logger.LogInformation("[Recursive] recipe-panel third state installed (name marker + tooltip steps).");
		}
		context.Localisation.RegisterCatalog("zh", """
			{
			  "cuo.recursivecrafting.catalog.name": "连锁合成",
			  "cuo.recursivecrafting.catalog.description": "标出能通过中间配方合成的物品。悬停查看步骤，或用 /craftchain 查询。",
			  "cuo.recursivecrafting.cmd.craftchain.desc": "查看物品的合成步骤，或了解无法合成的原因。",
			  "cuo.recursivecrafting.cmd.craftchain.usage": "/craftchain [物品 ID]",
			  "cuo.recursivecrafting.steps": "依次合成 {0}",
			  "cuo.recursivecrafting.table": "共 {0} 条配方，可推算 {1} 条。输入 /craftchain <物品 ID> 查询，例如 {2}。",
			  "cuo.recursivecrafting.unsupported": "暂时无法推算 {0} 的配方。",
			  "cuo.recursivecrafting.unknown": "没有能合成 {0} 的配方。",
			  "cuo.recursivecrafting.now": "现有材料可以直接合成{0}。",
			  "cuo.recursivecrafting.chain": "合成{0}前，请先依次合成 {1}。",
			  "cuo.recursivecrafting.missing": "无法合成{0}，还缺少{1}。"
			}
			""");
		if (context.ConsoleCommands.Register(new ConsoleCommandDefinition(
			"craftchain",
			"Show how a recipe is reachable (now, through steps, or why not)",
			RecursiveCraftingCommand.Execute,
			syntax: [new(CommandArgument.Value("itemId").Optional())],
			usage: "/craftchain [itemId]")))
		{
			context.Logger.LogInformation("[Recursive] console command /craftchain registered.");
			return;
		}

		context.Logger.LogWarning("[Recursive] the console refused the /craftchain registration; the mod has no active surface.");
	}

	/// <inheritdoc />
	public void Initialize() => RecursiveCraftingGate.Log?.LogInformation("[Recursive] mod entry initialized.");

	/// <inheritdoc />
	public void Start()
	{
	}

	/// <inheritdoc />
	public void Update()
	{
	}

	/// <inheritdoc />
	public void Stop()
	{
	}

	/// <inheritdoc />
	public void Dispose()
	{
	}
}
