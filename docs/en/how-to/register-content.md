# Register content

[Documentation](../README.md) > [How-to](README.md) > Register content

---

**After this page** your mod registers content of its own — an item, a recipe, a tile, a status — and
the framework treats it as part of the world. Read [Your first mod](../start/your-first-mod.md) and
[Declare permissions and host commands](declare-permissions-and-commands.md) first.

## Content travels with the mod, not over the wire

The definition you register is part of your mod assembly; the registry is process-local and nothing about
it is sent to anyone. The consistency boundary is the mod handshake — mod id, version, permissions
and network mode — so every player who can receive an instance of your content must run the same mod
version. That is why the runtime binder only routes content from modes that guarantee a matching copy
on every receiver, `Synchronized`, `Authoritative` and `RequiresAllPlayers`, and never binds
`HostOnly`, `ClientOnly` or `Cosmetic` content into shared world state.

## Declare your namespace first

A content id is canonical `namespace:path`, and the namespace comes from the mod declaration:

```csharp
[CuoMod("cuo.example", "CUO Example", "0.1.0", NetworkMode = NetworkMode.Synchronized,
	Namespace = "example",
	Permissions = ModPermission.RegisterContent)]
public sealed class ExampleMod : ICuoMod
```

With `Namespace = "example"`, your item is addressed as `example:wooden.sword`.
The game reserves `casualties_unknown` for built-in content such as `casualties_unknown:fentanyl`. The namespace grammar is
`[a-z][a-z0-9_]{0,31}` and the path-segment grammar is `[a-z0-9][a-z0-9_.-]{0,94}` — a leading
character and up to 94 more, 95 in all. `ContentId` parses and formats both, and normalises case for
external input; registration itself requires the canonical lower-case form. A mod without a declared
namespace keeps the bare id and stays mod-scoped; the bare id is also the key the game tables are
filled under, so two mods registering the same bare id for the same kind are a conflict even in
different namespaces — the canonical addresses both resolve, but only one game entry can exist, and
the console's resource-id completion skips such an ambiguous bare id entirely rather than offer an
address the game cannot honour.

Give a recipe its own local `Id`, such as `recipe.dressing`. Always spell out the owner when
referring to another definition, even inside the same mod. Set `ResultItemId` to a full address
such as `example:field.dressing`. Each ingredient needs exactly one of `ItemId` or `Quality`, for
example `casualties_unknown:rippeddressing` or `casualties_unknown:cutting`. Mark liquids with
`ResultIsLiquid` or `IsLiquid`. CUO rejects incomplete addresses and skips recipes that would
use a different owner's entry or the wrong kind of content.

## Declare it next to the mod

The shortest path is a class of your own carrying `[ModContent]`: the attribute holds no data, the class
carries the id, the kind and the schema version, and no registration call is written at all.

```csharp
[CuoMod("cuo.example", "CUO Example", "0.1.0", NetworkMode = NetworkMode.Synchronized,
	Namespace = "example",
	Permissions = ModPermission.RegisterContent)]
public sealed class ExampleMod : ICuoMod
{
	public void Bind(IModContext context)
	{
		// nothing to register: the nested class below is content already
	}

	public void Initialize() { }
	public void Start() { }
	public void Update() { }
	public void Stop() { }
	public void Dispose() { }

	/// <summary>One kind contract decides what this is: a recipe, and the recipe provider reads it.</summary>
	[ModContent]
	public sealed class HealingRecipe : IModRecipeDefinition
	{
		public string Id => "healing.recipe";
		public string Kind => ModContentKind.Recipe;
		public int SchemaVersion => 2;
		public string ResultItemId => "casualties_unknown:bandage";
		public bool ResultIsLiquid => false;
		public int ResultAmount => 1;
		public float ResultCondition => 1f;
		public bool DontDrainResultLiquid => false;
		public int Intelligence => 0;
		public string Category => ModRecipeCategory.Medicine;
		public bool IsRepair => false;
		public List<IModRecipeIngredient> Ingredients => [new ModRecipeIngredient { ItemId = "casualties_unknown:rippeddressing" }];
	}
}
```

The KIND is the contract the class implements — here `IModRecipeDefinition`, so the recipe provider is what
reads it — never the class name and never a tag. At load time the framework reads every mod's assembly,
instantiates each `[ModContent]` class and hands it to the same `TryRegister` the code path uses, BEFORE
`Bind` runs: your own bind already sees what you declared.

Three things the scan insists on, and each refusal is a log line naming the class:

- A public, concrete class with a public parameterless constructor.
- Exactly ONE kind contract. Two of them, none of them, or a `Kind` member that disagrees with the contract
  are all refused — the kind is never guessed. A class that carries `[CuoMod]` and `[ModContent]` together
  is refused too: a mod is not its own content.
- Members that can be read: the scan reads every member of the contract, so a getter that THROWS refuses
  that one declaration and its siblings still bind.

Where a declaration belongs is decided by NESTING, and never guessed either. A declaration nested inside a
mod class is that mod's. A declaration that is not nested in a mod belongs to the mod its assembly
declares, so that assembly has to declare exactly one: an assembly with two mods refuses its top-level
declarations by name (the mods themselves still load), and an assembly that declares `[ModContent]` classes
but no `[CuoMod]` mod registers nothing and says so at load time.

## Or register it in `Bind`

Generated or bulk content — twenty recipe variants from one table — is code's job, and an assembly that
declares no mod has only this path:

```csharp
if (context.Content.CanRegister)
{
	context.Content.TryRegister(new ModItemDefinition
	{
		Id = "wooden.sword",
		DisplayName = "Wooden Sword",
		Description = "A simple wooden sword.",
		Weight = 1f,
		Value = 5,
		Usable = true,
		Tags = "weapon",
		TemplateId = "stone"
	});

	context.Content.TryRegister(new ModRecipeDefinition
	{
		Id = "healing.recipe",
		SchemaVersion = 2,
		ResultItemId = "casualties_unknown:bandage",
		Ingredients = [new ModRecipeIngredient { ItemId = "casualties_unknown:rippeddressing" }]
	});
}
```

`TryRegister` takes the definition object. It carries its own id, its own kind — fixed by its type, so
what you register cannot be filed under a kind that does not belong to it — and its own schema version.
`Definitions` returns the definitions you registered (the same instances, not copies), `IsRegistered`
answers for one id, and `TryUnregister` removes a definition. Registration belongs in `Bind`: the registry
is loaded once before discovery and `Bind`, so a definition registered later is a race you own.

## Ship an item sprite

Place the image in the project that declares the mod. In its project file, add
`<EmbeddedResource Include="Art/dressing.png" LogicalName="kit.dressing.png" />`
inside an `ItemGroup`. The logical name is case sensitive. Use it in `Bind`
or in a declaration's `Visual` property.

```csharp
context.Content.TryRegister(new ModItemDefinition
{
	Id = "field.dressing",
	DisplayName = "Field dressing",
	TemplateId = "bandage",
	Visual = new ModItemVisual
	{
		BaseSpritePath = ModSprite.Embedded("kit.dressing.png", pixelsPerUnit: 16)
	}
});
```

Make a recipe that produces `field.dressing` and compare its icon with the
item in hand on each peer. The template supplies the original art if the
image is missing. To replace a frame, pass the same kind of reference in
`FramePaths`. Keep the logical name and scale identical in every installation.

## The kinds with a typed definition

For the kinds the framework binds into the game today, `CasualtiesUnknownOnline.Abstractions` ships a KIND INTERFACE and a
ready-made data class that implements it. Fill the class in and register it when every value is a
constant; implement the interface when a value is computed — the provider reads the interface, so both
register the same way:

| Kind | Contract (ready-made class) | What the adapter does with it |
|---|---|---|
| `item` | `IModItemDefinition` (`ModItemDefinition`) | registers the item and builds a runtime template from `TemplateId` |
| `recipe` | `IModRecipeDefinition` (`ModRecipeDefinition`) | injects the recipe into the recipe table |
| `liquid`, `liquidtile` | `IModLiquidDefinition`, `IModLiquidTileDefinition` (`ModLiquidDefinition`, `ModLiquidTileDefinition`) | fills the liquid registry and the world fluid grid |
| `building` | `IModBuildingDefinition` (`ModBuildingDefinition`) | builds the building template and can feed world generation |
| `tile`, `structure` | `IModTileDefinition`, `IModStructureDefinition` (`ModTileDefinition`, `ModStructureDefinition`) | allocates a block index and can feed world generation |
| `status`, `moodle` | `IModStatusDefinition`, `IModMoodleDefinition` (`ModStatusDefinition`, `ModMoodleDefinition`) | stores the static descriptor the projection reads |

Most of these contracts also carry a `CustomData` dictionary for the fields a well-known kind does not name
yet — `IModRecipeDefinition` and `IModLiquidDefinition` do not — and the framework keeps the object you
registered rather than a copy of it, and never writes to it: register a definition you do not mutate
afterwards.

One level down the contracts repeat, so the nested values a declaration carries can be computed too. The
behaviour slices (`Tool`, `Gun`, `Container`, `Battery`, `Light`, `Visual` and the frame animations inside
it) are interfaces, and so are the entries of a collection (`Qualities`, `Ingredients`, `DropOnDestroy`,
`AlwaysDrop`, `Drops`, `MultiWornSprites`, `LimbMoodles`); each ships its ready-made data class:

```csharp
/// <summary>A tool whose numbers come from this mod's own tuning, not from a filled-in default.</summary>
private sealed class TunedTool(float damageScale) : IModItemTool
{
	public float Damage => 25f * damageScale;
	public float StructuralDamage => 25f * damageScale;
	public float AttackCooldownMultiplier => 0.66f;
	public float Distance => 2.5f;
	public float KnockBack => 270f;
	public float Cooldown => 0.35f;
	public string AttackAnimation => "SwingAnim";
	public float StaminaUse => 0.5f;
	public bool Piercing => false;
	public List<string> SwingSounds => ["BSSwing1"];
	public float Volume => 0.5f;
	public float RotateAmount => 15.5f;
	public bool PhysicalSwing => true;
	public bool DoAttackAnimation => true;
	public bool MetalMoreDamage => false;
	public float ConditionLossOnHit => 0.02f;
}

[ModContent]
public sealed class TunedHammer : IModItemDefinition
{
	public IModItemTool? Tool { get; } = new TunedTool(1.4f);

	// ...the rest of the item's members
}
```

The provider reads `Tool` as `IModItemTool`, so nothing about the binding depends on which shape you hand
over — and the same is true for every member of every nested contract.

That table is the whole list. The nine kinds in it are the ones `ModContentKind` names and a CUO
provider materializes; a kind outside it is still a legal registration — implement `IModContentDefinition`
yourself, declare your own kind tag and its own data — because the framework checks the kind's shape and
never its membership, but nothing binds it: it stays in the registry, the console lists it under its
canonical id, and it never appears in the world. The binder says so once at load
time, at warning level, naming the kind and your definition — that line is what separates "registered"
from "will exist", and it is the one to read when your content stays invisible.

A hand-written definition that claims one of the nine kinds is the other case, and the line to look for is
the provider's: `{ModId}/{Id} claims kind {Kind} but is a {Type}, not an IModItemDefinition — refused`.
The provider reads the kind's contract, so a definition that does not implement it never binds, however
well its kind tag matches.

## Asking who owns a definition

```csharp
if (context.ContentOwners.TryGetOwner(ModContentKind.Item, "example:wooden.sword", out var owner))
{
	context.Logger.LogInformation("[Example] {Id} belongs to {Owner}", "example:wooden.sword", owner);
}
```

The query is read-only, needs no permission, and follows the same duplicate policy as the runtime
catalog: an ambiguous kind + id answers `false` rather than guessing.

## What is refused

- The `RegisterContent` flag missing: `CanRegister` is false and every call returns false with a log.
- A null definition, a duplicate id inside the same mod, an empty id, or an empty or over-long kind.
- A non-positive schema version, or more than 1024 definitions per mod.
- An id that is not a canonical lower-case path segment: upper case, whitespace, an embedded `:`, or
  a path over 95 characters.
- Two mods registering the same kind and the same bare id.
- A `[ModContent]` class the scan cannot discover: not public, abstract, an open generic, no public
  parameterless constructor, no kind contract or more than one, a `Kind` member that disagrees with the
  contract it implements, or a member getter that throws. Each one is refused by name and only that
  declaration is lost — the class next to it still binds.

A refusal is a `false` plus a log line; nothing is silently truncated, and nothing throws.

## Traps

- **Do not register while you play.** Registration is content, not runtime state; the registry
  belongs in `Bind` and there is no per-frame path into it.
- **You own the schema version.** The framework stores your `schemaVersion` verbatim and never converts
  between versions; the shape of what you registered is the C# type you filled in.
- **The game table not being ready is not your problem.** The adapter providers wait for the table
  they fill; your definition is read from the registry when it is.
- **Registering content is not synchronizing it.** A registered item appears nowhere by itself;
  placing one is a spawn, which is a separate permission and a separate page.

## Check that it worked

Load the mod and log `context.Content.IsRegistered("wooden.sword")` — `true` means the registry took
the definition, and the log carries no refusal for it. A declaration that came in by attribute gets the
same line as a code registration, with the class the scan built in it (`registered content healing.recipe
(recipe, schema 2, HealingRecipe)`), and a mod's own `Bind` can already ask `IsRegistered` for it. The
console's resource-id completion (the
`ResourceLocation` vocabulary) then offers your content under its canonical id — a legacy
registration with no namespace has no canonical id and is deliberately skipped — and an item
registered with a `TemplateId` can be spawned through the item spawn surface. A mod that declared the
wrong `NetworkMode` shows up as content that exists locally and never binds into a shared world. A kind
no provider claims shows up as a load-time warning naming the kind and the definition: the registry took
it and nothing will materialize it.

## Related reading

- [Declare permissions and host commands](declare-permissions-and-commands.md) — the flag and the declaration
- [Save mod data across sessions](save-mod-data-across-sessions.md) — the other half of what a mod persists
- [Read game state](read-game-state.md) — what you can read back about a player
- [Your first mod](../start/your-first-mod.md) — the `Bind` lifecycle
- [The life of a mod](../internals/mod-loading-lifecycle.md) — discovery, and what another player has to have
- [Glossary](../reference/glossary.md) — mod, adapter, handshake

---

[Documentation](../README.md) > [How-to](README.md) > Register content
