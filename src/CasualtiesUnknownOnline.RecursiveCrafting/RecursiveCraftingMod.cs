using CasualtiesUnknownOnline.Abstractions;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.RecursiveCrafting;

/// <summary>Plan from local supplies and use ordinary native crafts for every step.</summary>
[CuoModText("zh", "连锁合成", "黄色扳手表示能现场制作的材料。点击合成会按顺序制作所需材料，悬停查看步骤。")]
[CuoMod("cuo.recursivecrafting", "Recursive Crafting", "0.1.0", NetworkMode = NetworkMode.ClientOnly,
	Icon = "cuo.recursivecrafting.png", Url = "https://github.com/XeronOwO/Casualties-Unknown-Online/tree/master/src/CasualtiesUnknownOnline.RecursiveCrafting",
	Permissions = ModPermission.RegisterLocalCommand,
	NativeBinding = "PlayerCamera.RefreshRecipeList, IngredientTextForRecipe, TryCraft, Recipe.fullName and Recipe.description",
	Description = "A yellow wrench marks materials you can make. Hover to see the steps. Craft makes the intermediates in order.")]
public sealed class RecursiveCraftingMod : ICuoMod
{
	/// <inheritdoc />
	public void Bind(IModContext context)
	{
		RecursiveCraftingGate.Bind(context);
		if (CraftingPanelInstaller.Ensure())
		{
			context.Logger.LogInformation("[Recursive] recipe planning, material hints and crafting installed.");
		}
		context.Localisation.RegisterCatalog("zh", """
			{
			  "cuo.recursivecrafting.cmd.craftchain.desc": "查看物品的合成步骤，或了解无法合成的原因。",
			  "cuo.recursivecrafting.cmd.craftchain.usage": "/craftchain [物品 ID]",
			  "cuo.recursivecrafting.steps": "依次合成 {0}",
			  "cuo.recursivecrafting.table": "共 {0} 条配方，可推算 {1} 条。输入 /craftchain <物品 ID> 查询，例如 {2}。",
			  "cuo.recursivecrafting.unsupported": "暂时无法推算 {0} 的配方。",
			  "cuo.recursivecrafting.unknown": "没有能合成 {0} 的配方。",
			  "cuo.recursivecrafting.now": "现有材料可以直接合成{0}。",
			  "cuo.recursivecrafting.chain": "合成{0}时会依次制作 {1}。",
			  "cuo.recursivecrafting.limit": "合成路线太多，暂时无法确定能否合成{0}。",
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
