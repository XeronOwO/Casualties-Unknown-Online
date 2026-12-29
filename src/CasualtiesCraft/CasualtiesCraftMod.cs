using System;
using System.IO;
using System.Linq;
using CasualtiesUnknownOnline.Abstractions;

namespace CasualtiesCraft;

[CuoModText("zh", "CasualtiesCraft", "制作工作台、弓箭和医疗设备，探索新的手术路线。")]
[CuoMod(Catalog.ModId, "CasualtiesCraft", "1.4.0", Namespace = Catalog.ModId,
	NetworkMode = NetworkMode.RequiresAllPlayers, Permissions = ModPermission.RegisterContent
		| ModPermission.AccessNativeApi | ModPermission.AuthorEffects | ModPermission.ReadGameState
		| ModPermission.WriteGameState | ModPermission.SendNetworkMessage | ModPermission.SpawnEntity
		| ModPermission.RegisterLocalCommand | ModPermission.ExecuteHostAction,
	Icon = "precision_workbench.png", Url = "https://github.com/XeronOwO/Casualties-Unknown-Online/tree/master/src/CasualtiesCraft",
	NativeBinding = "Locale, CraftingQuality, PlayerCamera.UpdateWearables, Body.Update, Body.HandleVisuals, Body.Eat, Body.talker, WoundView.UpdateView, Limb.Awake, Item.totalWeight, Container.LoadItem, powered equipment, BuildingEntity, UsableObject, PlayerCamera.HandleThrowLine, Body.DropItem, Body.ThrowVelocity, arrow collisions, Body.Stand, Body.Ragdoll, Body.UseItem, Body.UseItemInHand, PlayerCamera.HandleDragging, PlayerCamera.ToggleWoundView, PlayerCamera.OpenCraftScreen and WorldGeneration.SetUnchipped",
	Description = "Build workbenches, craft bows and medical equipment, and discover a new surgical path.")]
public sealed class CasualtiesCraftMod : ICuoMod
{
	internal GameBindings? Game { get; private set; }
	internal BloodReserve Blood { get; } = new();
	internal BloodSession BloodSync { get; private set; } = null!;
	internal BlastSession Blasts { get; private set; } = null!;
	internal ArcherySession Bows { get; private set; } = null!;
	internal ArrowPins Pins { get; private set; } = null!;
	internal SurgeryJournal Journal { get; private set; } = null!;
	internal TableSession Tables { get; private set; } = null!;
	internal BuildingJournal Buildings { get; private set; } = null!;
	internal LimePod Pod { get; private set; } = null!;
	internal IModContext Context { get; private set; } = null!;
	internal IModSetting<bool> ReorderWearables { get; private set; } = null!;
	internal IModSetting<bool> ShowBelt { get; private set; } = null!;
	internal IModSetting<bool> UnrestrictedLoading { get; private set; } = null!;
	internal IModSetting<bool> ArrowSelfHarm { get; private set; } = null!;
	internal IModSetting<bool> ArrowPvp { get; private set; } = null!;
	internal bool SurgeryUnlocked { get; set; }

	public void Bind(IModContext context)
	{
		Context = context;
		foreach (var language in new[] { "en", "zh" })
		{
			if (!context.Localisation.RegisterCatalog(language, Catalog.Read(language + ".json")))
			{
				throw new InvalidDataException($"Cannot load CasualtiesCraft language {language}.");
			}
		}

		var config = context.Configuration;
		ReorderWearables = config.Toggle("ReorderWearables", true, () => Label("reorder"));
		ShowBelt = config.Toggle("BeltContents", true, () => Label("belt"), () => Label("belt.help"));
		UnrestrictedLoading = config.Toggle("UnrestrictedLoading", false, () => Label("closed"), scope: ModSettingScope.Rule);
		ArrowSelfHarm = config.Toggle("ArrowSelfHarm", false, () => Label("self"), scope: ModSettingScope.Rule);
		ArrowPvp = config.Toggle("ArrowPvp", false, () => Label("pvp"), scope: ModSettingScope.Rule);

		string Text(string key) => context.Localisation.Format(key);
		foreach (var liquid in Catalog.Liquids(Text, Blood))
		{
			Register(liquid);
		}
		LiquidEffects.Register(this);
		Blood.Bind(this);
		BloodSync = new BloodSession(context, Blood);
		Blasts = new BlastSession(this);
		Bows = new ArcherySession(this);
		Pins = new ArrowPins(context, Bows);
		Journal = new SurgeryJournal(this);
		Tables = new TableSession(this);
		Buildings = new BuildingJournal(context);
		Pod = new LimePod(this);
		_ = new CraftCommands(this);
		foreach (var item in Catalog.Rows<ItemSpec>("items.json"))
		{
			Register(item.Build(Text, ShowBelt.Value));
			VesselActions.Register(context.ItemActions, item.Id);
		}
		GearActions.Register(context.ItemActions);
		SurgeryActions.Register(context.ItemActions);
		ToolActions.Register(context.ItemActions);
		BowString.Register(context.ItemActions);
		foreach (var building in Catalog.Buildings(Text))
		{
			Register(building);
		}

		var rows = Catalog.Rows<RecipeSpec>("recipes.json");
		var categories = rows.GroupBy(row => row.Category)
			.ToDictionary(group => group.Key, group => new RecipeRules(this, group.Key, group.ToArray()));
		foreach (var row in rows)
		{
			Register(new CraftRecipe(row.Build(), row, categories[row.Category], this));
		}

		void Register(IModContentDefinition definition)
		{
			if (!context.Content.TryRegister(definition))
			{
				throw new InvalidOperationException($"Cannot register {definition.Kind} {Catalog.ModId}:{definition.Id}.");
			}
		}
	}

	internal string Translate(string group, string id, params object[] args) =>
		Context.Localisation.Format(Catalog.Key(group, id), args);

	internal string Label(string id, params object[] args) => Translate("settings", id, args);

	internal string Name(RecipeSpec row)
	{
		if (row.Result == Catalog.ModId + ":fuel")
		{
			return Label(row.ShortName);
		}
		ContentId.TryParse(row.Result, out var id);
		var name = id.IsBuiltIn
			? Game?.ItemName(id.Path, row.Liquid) ?? id.Path
			: Translate(row.Liquid ? "other" : "item", id.Path);
		return row.Repair ? Label("repair", name) : name;
	}

	public void Initialize()
	{
		// A session can load content without an installed game adapter. Only
		// the actual game host has the native body binding and a Harmony runtime.
		if (Context.NativeApi.CanInvoke(ModNativeApiOperations.LocalPlayerState))
		{
			Game = new GameBindings(BloodSync);
			Game.Activate(this);
		}
	}

	public void Start()
	{
	}

	public void Update()
	{
		if (Game == null || GameBindings.Playing)
		{
			BloodSync.Update(Environment.TickCount);
			Journal.Update(Environment.TickCount);
			Pins.Update();
		}
		if (Game != null)
		{
			Game.Update(this);
			Pod.Update(Environment.TickCount);
		}
	}

	public void Stop()
	{
		BloodSync?.Reset();
		Journal?.Reset();
		Buildings?.Clear();
		Game?.Deactivate(this);
	}

	public void Dispose() => Stop();
}
