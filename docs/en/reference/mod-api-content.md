# Mod content registration

[Documentation](../README.md) > [Reference](README.md) > Mod content registration

---

Look up content identifiers, definition types, registration rules and binding behavior.

## Content registration

```csharp
// Declared next to the mod: the class IS the declaration, and the kind is the
// contract it implements — nothing registers it, discovery does.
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

// Or registered by code, which is what generated or bulk content does.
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
        TemplateId = "stone",
        SpawnComponents = ["Example.WoodenSwordBehaviour, ExampleMod"]
    });

    context.Content.TryRegister(new ModRecipeDefinition
    {
        Id = "healing.recipe",
        SchemaVersion = 2,
        ResultItemId = "casualties_unknown:bandage",
        Ingredients = [new ModRecipeIngredient { ItemId = "casualties_unknown:rippeddressing" }]
    });
}
var itemDefs = context.Content.Definitions; // the registered instances, not copies
context.Content.TryUnregister("wooden.sword");
```

- **Declarations by attribute**: a class next to the mod carries a bare `[ModContent]` — no data, not even
  the id — and the framework registers it, so a declaration lives where the code that owns it lives and no
  registration call is written. At discovery the scan reads every assembly that references this surface,
  takes each declaration's KIND from the kind CONTRACT the class implements (`ModContentContract` is the
  one place that maps `IModItemDefinition` to `ModContentKind.Item`), instantiates the class and hands it to
  the same `IModContent.TryRegister` the code path uses — one registry, one permission rail, one binder,
  whichever way content arrives. The scan runs BEFORE `ICuoMod.Bind`, so a mod's own bind already sees what
  it declared.
- **What the scan requires, and what it refuses by name**: a public concrete class with a public
  parameterless constructor; exactly ONE kind contract — a class that reaches two of them, none of them, or
  one whose `Kind` member disagrees with the contract it implements is refused with a log naming the class,
  because a kind is never guessed; and members that can be read — the scan reads every member of the
  contract, so a getter that THROWS refuses that ONE declaration and leaves its siblings binding. A class
  that carries `[CuoMod]` and `[ModContent]` together is refused as well: a mod is not its own content.
- **Ownership is nesting**: a declaration NESTED inside a mod class belongs to that mod; a declaration that
  is not nested in a mod belongs to the mod its assembly declares, so that assembly has to declare exactly
  one — a top-level declaration in an assembly that declares several mods has no owner and is refused with
  a log naming it, while the mods themselves still load. This repository's own example assembly declares
  two mods and nests its declarations for exactly that reason. An assembly that declares `[ModContent]`
  classes but no `[CuoMod]` mod registers nothing and says so at load time.
- **A definition is code, not data**: registering one executes the mod's code, so a member may compute its
  value from the mod's own state, and the number the game carries is the one that was read when the table
  was built — a rebuilt world re-reads it, and a fresh world can carry different numbers under the same id
  and the same mod version. Nothing serializes a definition (see *Process-local*), and the scan adds no id
  rule of its own: an id declared twice inside one mod, or by two mods, is refused exactly as the code path
  refuses it.
- **Scope**: `IModContent` is a per-mod registry of typed content definitions. A mod either fills in one of
  the ready-made data classes below or implements that kind's interface itself when a member is computed,
  gives it its id and an optional positive `schemaVersion` (default 1), and registers the object itself in
  `Bind`. The definition carries its own kind — fixed by its type in the data classes — so the kind cannot
  disagree with the data, and the framework never interprets the mod's members: the provider registered for
  that kind is what reads them. The registry keeps the instance the mod handed over and never writes to it,
  so a mod registers a definition it does not mutate afterwards.
- **The kind vocabulary names exactly what binds**: `ModContentKind` lists the nine kinds a CUO content
  provider materializes — `item`, `recipe`, `liquid`, `liquidtile`, `tile`, `building`, `structure`,
  `status`, `moodle` — and each of them is the kind of one typed DTO below. A kind is still a
  mod-defined tag and the policy checks its shape rather than its membership, so a mod may register a
  kind of its own; but nothing materializes a kind no provider claims. Such a registration is accepted
  and stays enumerable — the runtime catalog, the ownership query and the console's resource-id
  completion all list it — while the runtime binder reports it at load time at warning level, naming
  the kind and the definition, so an Information-level "registered content" line is not the last word
  on it. There is deliberately no `entity`, `setting` or `locale` kind: settings and localization are
  mod-local concerns and a mod entity type is a parked capability, so the vocabulary leaves each of
  them out until the provider that binds it exists.
- **Namespaced [content ids](glossary.md)**: every CUO content id is a canonical `namespace:path`.
  Declare your [namespace](glossary.md) in the manifest (`[CuoMod(..., Namespace = "mymod")]`)
  to address an item as `mymod:wooden.sword`. The game reserves `ContentId.BuiltInNamespace`
  (`casualties_unknown`) for built-ins. Examples include the item `casualties_unknown:fentanyl`,
  the block `casualties_unknown:glass` and the selector `@a[type=casualties_unknown:player]`.
  The namespace matches `[a-z][a-z0-9_]{0,31}` and the path matches `[a-z0-9][a-z0-9_.-]{0,94}`.
  `ContentId` in Abstractions parses, formats and lowercases input. A mod without a declared namespace keeps the bare id (mod-scoped; cross-mod
  duplicates are still reported as conflicts). The bare id is also the game-table key that content
  providers materialise, so two mods in different namespaces registering the same bare id for the same
  kind are still a conflict — the canonical addresses resolve, but only one game entry can exist. The
  console's `ResourceLocation` completion matches ID prefixes and fragments of the path or localized
  display name. An explicit namespace limits the results. Completion always inserts the canonical ID.
- **Permission**: registration requires `ModPermission.RegisterContent`. `CanRegister` reflects
  whether this mod copy declared the flag; every `TryRegister` call also enforces it. The permission
  policy already refuses that flag on `ClientOnly`/`Cosmetic`, so only state-bearing mods may register
  content.
- **Process-local**: a content definition does not travel over the wire. Content is part of the mod
  assembly, so the handshake (mod id / SemVer / permissions / network mode) is the consistency boundary; a
  mod that needs client-specific dynamic content coordinates through `IModNetwork` / `IModCommands`
  instead.
- **Rules**: a null definition, an empty id or kind, a kind over 64 characters, a non-positive schema
  version, or a duplicate id within the same mod is refused; `TryUnregister` removes a definition. A
  content id must already be a canonical lower-case path segment (`ContentId.IsValidPath`): upper case,
  whitespace, the `:` separator and ids longer than 95 characters are refused. Rails: kind ≤64
  characters, schema version positive, ≤1024 definitions per mod. Errors are refused with a log, never
  silently truncated.
- **Framework read view**: `IModContentControl.Entries` exposes every mod's registered definitions to
  other CUO layers (the plugin, future native-content consumers) as a read-only snapshot. The runtime
  content catalog (`IModContentCatalog`) adds kind filtering, unique kind+id resolution and cross-mod
  duplicate/schema-version conflict diagnostics without reading a definition's typed members; it is the
  intended base for a future native-content binder.
- **Content ownership query**: `context.ContentOwners.TryGetOwner(kind, id, out owner)` resolves the
  owning mod id for any framework-wide content registration. It is the migration replacement for
  CUCoreLib's per-kind `TryGetOwnerModGuid`; the query is read-only, needs no permission, and follows
  the same ordinal matching and ambiguity policy as the runtime catalog — a duplicate kind+id returns
  false.
- **Shared-content binding boundary**: the runtime content binder only routes content from mods whose
  network mode guarantees a matching copy on every player that can receive the content instances
  (`Synchronized`, `Authoritative`, `RequiresAllPlayers`). `HostOnly`, `ClientOnly` and `Cosmetic`
  content is never bound into shared world state: a guest without the same mod cannot safely
  materialise a host-only item. This is the first concrete implementation of the local-only versus
  public/shared mod-data distinction for static content.

**Typed definitions.** Abstractions ships one KIND INTERFACE per well-known kind — `IModItemDefinition` and
its eight siblings — plus the framework's ready-made implementation of it (`ModItemDefinition`, …). A mod
registers either shape and the framework treats them alike: fill in the data class when every value is a
constant, implement the interface when one is computed. The provider reads the INTERFACE, so nothing about
the binding depends on the framework's class; the data classes fix `Kind` to their kind's constant, so
exactly the provider that reads them is the one that binds them, and a mod that wants a kind of its own
implements `IModContentDefinition` directly. A class that implements a contract declares EVERY member of
it — interface implementation requires an exact return type, so a collection member is the same
`List<T>`/`Dictionary<K,V>` type the data class uses — and partial customisation is COMPOSITION: hand back
a filled default for the members you do not touch, never inherit from a data class, which stays `sealed`.
The table below describes each kind through its ready-made implementation; the interface carries the same
members.

**Nested members are contracts too.** The values a kind's behaviour slices carry — `Tool`, `Gun`,
`Container`, `Battery`, `Light`, `Visual` and the frame animations inside it, the `Qualities` and
`Ingredients` entries, a building's `DropOnDestroy`/`AlwaysDrop`, a tile's `Drops`, a moodle's
`IconAnimation`, a limb binding — are interfaces as well, each with its own ready-made data class
(`IModItemTool`/`ModItemTool`, `IModCraftingQuality`/`ModCraftingQuality`, `IModRecipeIngredient`/
`ModRecipeIngredient`, `IModItemSpriteAnimation`/`ModItemSpriteAnimation`, `IModItemLimbWornSprite`/
`ModItemLimbWornSprite`, `IModBuildingDrop`/`ModBuildingDrop`, `IModTileDrop`/`ModTileDrop`,
`IModMoodleAnimation`/`ModMoodleAnimation`, `IModLimbMoodleBinding`/`ModLimbMoodleBinding`,
`IModItemGun`/`ModItemGun`, `IModItemContainer`/`ModItemContainer`, `IModItemBattery`/`ModItemBattery`,
`IModItemLight`/`ModItemLight`, `IModItemVisual`/`ModItemVisual`). A computed nested value therefore
travels the same way a computed declaration does — implement the nested interface and return it from the
member — while the collection members are typed as lists of those interfaces, so an ingredient, a quality
label or a drop entry can be the mod's own implementation too. With no second behaviour layered on a nested
value, the framework's own answers for it stay where they are: a drop's condition roll clamps into the
authored range inside the provider, not through a member a definition could override.

`Tags` is a comma-separated string and may be left empty, which declares that the item carries no tag: the
game's derived tag array still exists, so its own `HasTag` answers `false` for every tag a caller asks for
rather than throwing on a missing array, and a declaration never has to invent a tag to be safe.

| DTO (kind) | What it carries, and how the adapter binds it |
|---|---|
| `ModItemDefinition` (`Item`, first) | display name, description, category, weight, value, usability/destruction flags, the recognition gate (`RecognitionMinimum`), the item's own behaviour flags (`OnlyHoldInHands`, `Combineable`, `IgnoreDepression`, `ScaleWeightWithCondition`, `AutoAttack`), its two authored numbers (`JumpHeightMultiplierChange`, `SlotRotation`), tags, optional `Qualities` (the crafting-quality labels the item carries, so a quality-based recipe can match it), spawn frequency, an optional vanilla `TemplateId` (the runtime prefab base), optional `SpawnComponents` (component type names attached at template build time), optional `WorldSpawnPerChunk` (loose world-gen distribution), optional `DropSources` (explicit fixed corpse/crate/trader loot pools), optional `DecayMinutes` with the game's own `DecayConditions` flags, optional `Container` / `Battery` / `Light` / `Tool` / `Gun` / `Wearable` behaviour DTOs, optional `Visual` (worn sprite, liquid-mask resource paths, frame animations for the base, worn and liquid-fill sprites) and an extensible `CustomData` dictionary. The provider registers the item into `Item.GlobalItems` and, when `TemplateId` is set, builds an inactive runtime template from that prefab, renames it to the custom id, attaches the requested components and serves it through CUO's item prefab resolution seam — so CUO's restore/spawn paths, a narrow `Utils.Create` prefix and targeted transpilers for `BuildingEntity.Update` and `SaveSystem.TryLoadGame` resource loads can materialise it. `DropSources` opts the item into explicit vanilla loot containers instead of (or beside) the generic category pool, registered under stable synthetic `ItemLootPool` categories for corpse, built-in medical/food/container crates, drop capsules, capsule containers and trader 1-3 stock; narrow `CorpseScript.Start`, `BuildingEntity.Start` and host-side `TraderScript.GenerateSingleItemList` patches add those categories to the vanilla loot flow, and the item is removed from its generic pool — "fixed source" means the authored sources are authoritative. `Container` / `Battery` / `Light` / `Tool` / `Gun` / `Visual` author the minimal vanilla behaviour and visual slice: numeric values are validated, tool/gun static use defaults and battery decay flags are applied to `ItemInfo`, components are configured on the runtime template, `Light` uses the GameAdapter reflection convention for the URP `Light2D` type (URP is not in the reference graph), and `Visual` resolves sprites into a per-instance visual state component whose worn-sprite hooks apply and restore the sprite on wear/drop and on remote clone/restore paths while liquid-mask hooks reapply the fill sprite after `WaterContainerItem.Start`. `Visual.MultiWornSprites` authors additive sprites on named vanilla limbs through `Wearable.CreateSprites`, with missing limbs filtered at wear time and per-limb offsets/sorting applied after creation; `Visual.BaseSpriteAnimation`, `WornSpriteAnimation` and `LiquidMaskAnimation` accept ordered frame paths plus frames-per-second and loop settings into a local sprite animator. `Wearable` authors where the garment hangs — `Limb` is the vanilla limb name the game's own `Body.WearWearable` resolves with `Body.LimbByName`, `SlotId` is what its occupancy check compares — and the wearable flag is installed only together with that placement. |
| `ModRecipeDefinition` (`Recipe`, second) | result item/liquid, result amount and condition, intelligence requirement, recipe category, repair flag and an ordered list of `IModRecipeIngredient` entries (specific item id or crafting quality, liquid flag, minimum condition, destroy flag). The provider waits for `Recipes.recipes`, deduplicates against the existing table and injects each accepted recipe with its game-category mapping; a quality ingredient whose label no provider in its own direction can reach at the asked amount is refused with a warning rather than injected as a recipe that can never be crafted. |
| `ModLiquidDefinition` (`Liquid`, third) | display and description text, RGBA tint, value per liter, health/injection flags, injection sickness, locale-from-item flag, crafting qualities. The provider waits for `Liquids.Registry`, refuses to overwrite a known liquid, and applies the static fields plus local locale entries. Registered liquids remain available for explicit fills and recipes. Mini barrels and unlabelled cans exclude them from random draws. |
| `ModLiquidTileDefinition` (`LiquidTile`) | Sets `LiquidId`, fill liquid, buoyancy, drag, touch effects, tint, spawn amount, layers and flood-fill cap. `VisualLiquidByte` selects a native particle style from 1 to 7 (red sludge). `ConsumeOnDrink=false` applies the drink effect and leaves the cell intact on every client. The provider assigns free world bytes from 8 in ordinal ID order and registers them with `FluidManager.WorldFluidToLiquidID`. `LiquidTileWorldGenDistribution` runs after `GenerateOres` in CUO's isolated generation stream. The host owns placement and flood fill through `IModLiquidPlacement`. `FluidRegion` and `FluidInteraction` synchronize the grid. |
| `ModBuildingDefinition` (`Building`, fourth) | display and description text, either a native `TemplateId` or an embedded `SpritePath`, optional `BuildingEntity` field overrides, optional `SpawnComponents`, authored `DropOnDestroy`/`AlwaysDrop`/`ItemCategoriesToAdd` drop rules, optional worldgen density (`SpawnMinPerChunk`, `SpawnMaxPerChunk`, `SpawnLayers`, `GenerationStyle`, `Placement`, `SpawnInGround`, `SurfaceOffset`, `RandomFlip`) and an extensible `CustomData` dictionary. The provider builds an inactive runtime template from the base prefab, applies the drop tables to the `BuildingEntity` and serves it through the existing `Utils.Create` / `EntitySpawned` materialisation path; enabled worldgen definitions are distributed deterministically from the `PlaceCrystals` generation stream, with generation-time starts suppressed so no wire message is needed. |
| `ModTileDefinition` (`Tile`, fifth) | display and description text, an optional sprite resource path, an optional vanilla tile index used as the visual base, `BlockInfo`-style static fields (health, hit/step sounds, sleep quality, metallic/toxicity/slippery flags, variation flag, RGBA tint, collider type) and an extensible `CustomData` dictionary. The provider allocates a deterministic custom block index starting at 36, injects a Unity `Tile` into the current `WorldGeneration.tiles` palette and supplies the matching `BlockInfo` through a narrow `GetBlockInfo` prefix. `SpawnAmount`, `SpawnLayers` and `GenerationStyle` are consumed by `TileWorldGenDistribution` from the vanilla `GenerateOres` postfix inside the isolated generation stream, so both peers generate the same custom ore deposits; `Drops` are spawned when a local custom tile breaks and ride the existing block-break/drop report. Mods choose where static tiles appear — no random world generation and no wire message are involved. |
| `ModStructureDefinition` (`Structure`, sixth) | display and description text, a width/height grid of rows, marker maps from single-character markers to vanilla block indices or custom tile content ids, per-depth spawn counts and an extensible `CustomData` dictionary. The provider validates and compiles the grid; non-empty per-depth spawn counts are consumed during world generation by `StructureWorldGenDistribution`, which runs inside `WorldGenRandomIsolation`, writes through the vanilla `SetBlock` path while `generatingWorld` is true (so the existing block relay treats it as baseline) and refuses tutorial worlds. Multi-block runtime placement is `IModStructurePlacement`. |
| `ModStatusDefinition` (`Status`, seventh) | display and description text, a body/limb scope, save-enabled metadata, an optional moodle id, optional per-limb moodle routing (`ShowPerLimbMoodles` plus `LimbMoodles`) and an extensible `CustomData` dictionary. The provider validates the scope/id/save fields and stores the static descriptor as migration base; it does not create a per-player or per-limb status bag — dynamic runtime values belong to the status runtime seam. |
| `ModMoodleDefinition` (`Moodle`, eighth) | display and description text, a vanilla moodle intensity, a stable icon/resource id key, critical/chipped/important presentation flags, hold seconds, an optional `ModMoodleAnimation` frame-path icon animation, optional per-limb display/description templates (`LimbDisplayNameFormat` / `LimbDescriptionFormat`) and an extensible `CustomData` dictionary. The provider stores the static descriptor; `ModStatusMoodleProjection` feeds active status-linked moodles into the vanilla moodle manager, and a `Moodle.Start` patch drives the vanilla moodle UI image from the authored frames. Moodle content is still never a wire feature. |

**Null means empty.** Every collection member of every declaration above — a list or a dictionary — means
"none" when it is null, and the read seam answers for that: a mod that assigns null to a data-class member
builds a declaration whose list reads empty, and a class that implements a kind interface and returns null
for a member it does not carry is read as "none" as well (`ModDeclarationCollections` is where a consumer
asks, so neither shape can throw inside a provider). That is the whole rule, and it has one half now: the
registry keeps the typed object and nothing serializes a declaration, so there is no decode step for a
payload to repair and no second place the rule could be decided. A member that is genuinely required is not
an exception: an empty collection flows into that provider's own validation, which refuses the definition
with a reason it names — an item's sprite animation with no frame paths, a recipe with no ingredients, a
structure whose grid has no rows. The same rule covers the collections a mod builds in code
(`CuoModAttribute.Dependencies`, `ModConsoleCommand.ArgumentKinds`, `ModManifest.Dependencies`,
`ModPacket.Handlers`), and the `ModNullCollectionRuleTests` census discovers every collection member of the
assembly's public classes — the declarations a mod fills in plus the four it can only build through a
constructor with arguments — driving a null write for each of them, so a new member cannot be added without
the rule. A declaration's own value model member is not a collection: a `ModValue` carries its items and
fields as read-only views, which the census names rather than counts.

**Blood stains.** A liquid can supply an experimental `IModBloodAppearance` through
`BloodAppearance`. Leave it null for ordinary liquids. Provide a mod namespace and
set `WallSprite` with `ModSprite.Embedded`. When the local player's blood hits a
surface, CUO checks `AppliesToLocalPlayer` in canonical liquid ID order. Keep this
getter cheap and free of side effects. The first matching liquid still present
in the game registry supplies the ground tint and wall sprite. CUO sends its
ID with the stain. Each peer uses its own registered art, preserves the game's
opacity and keeps the native appearance when the liquid or art is unavailable.
Changing the patient's condition affects new stains only. This hook controls
neither the health gauge nor the airborne droplets.

**Recipe access.** Implement `IModRecipeAccess` alongside `IModRecipeDefinition` when a rule or character
unlock controls an entry. Register the same rows in the same order on every peer. Keep the getters fast.
CUO checks access on the game thread. Disabling a row hides it and blocks crafting without changing its
index or learned state. Use `AlwaysVisible` only for a separate unlock that overrides intelligence.
`ExcludeFromRandomBlueprints` removes an entry from random rolls. `StartsCrafted` sets the initial
craft history once per table and does not grant experience.

**Recipe references.** The recipe's `Id` is a local path. Its `ResultItemId` and each ingredient's
`ItemId` or `Quality` must be canonical lowercase `namespace:path` addresses. Registration requires
at least one ingredient and exactly one reference per ingredient. Use `ResultIsLiquid` for a liquid
output and `IsLiquid` for a liquid input. CUO populates liquids, then items, then recipes. The adapter
checks the actual owner in the requested table before giving the game its local key. A collision,
missing entry or wrong kind cannot redirect a reference to another owner's content. A mod must
declare a namespace for its items and liquids to be addressable by recipes.

**Crafting qualities.** Use the same fully qualified name on an item or liquid and in recipes
that use its quality. Examples include `casualties_unknown:cutting` and `mymod:material`.
The adapter translates the built-in address to the native label and keeps a custom label intact.
An item has to provide at least the requested amount. Liquid strength scales with volume, so CUO
checks that the label exists on a liquid. A rejected or shadowed declaration cannot supply a label.

**Ongoing wear.** Set `ReportsWear` on `ModItemDefinition` or implement `IModItemFlags` for tools whose
durability drops during a longer action. The host accepts decreases from the current carrier, including
fractions of a percent. Repairs still require a separate action.

**Carried equipment.** On `ModItemDefinition` or your own `IModItemPower`, set `UsesFuel` when condition
tracks a refillable tank. Set `ChargesBatteries` for a container that recharges its direct contents. The
carrier simulates fuel use and charging. CUO records the measured condition with the host, including
small changes. Only loose cells and devices with an installed cell can gain charge this way. Installed
cells can discharge outside a charger. Use the normal socket actions to insert and remove them. These
flags alone do not consume fuel, move liquid or supply power.

**Liquid vessels.** Set `LiquidCapacity` in millilitres on `ModItemDefinition`, or implement
`IModLiquidVessel` on your item. Zero capacity denotes an ordinary item. `AutoFill` lets immersion
fill a vessel. For a fresh, prefilled vessel set `InitialLiquidId` to a full liquid address and
`InitialLiquidAmount` to a positive volume up to capacity. Leave both at their defaults for an
empty vessel. Saved contents take precedence when restored.

For cross-player use, set `VesselActions` to match the delegates you register.
Choose at most one inventory action (`Drink` or `DrawBlood`, with `Usable`)
and one limb action (`Inject` or `ApplyToLimb`, with `UsableOnLimb`). Combine
them with `|`, for example `ModVesselActions.DrawBlood | ModVesselActions.Inject`.
The delegates determine the dose. These flags tell the host which action to
admit. Leave the default `None` for a local action such as refilling a tool.

**A declared behaviour with no function.** Two declarations reach a game delegate, and the framework
answers for both of them instead of letting the game call a null one. `IModItemDefinition.Usable` /
`UsableWithLmb` reach `ItemInfo.useAction`, which the game's own `Body.UseItem` and `Body.UseItemInHand`
run behind the item's `usable` flag (`usableWithLMB` too, for the hand): a definition that declares
usability without a `Tool` or `Gun` behaviour is registered with a use action that names the content and
changes nothing, and the declaration is reported at load. `IModLiquidDefinition.HealthUsable` /
`Injectable` reach the liquid's `onHealthUse` (`WaterContainerItem.ApplyToLimb` and `Inject`), and EVERY
mod liquid's `onDrink` is reachable through `WaterContainerItem.Drink`, which no flag gates at all: every
liquid the provider builds carries both delegates. So a mod liquid is drunk, applied and injected normally
and consumes what it would have consumed — and what its delegates RUN is either the function the liquid's
owner registered in code ([Mod-authored liquid effects](mod-api-behavior.md#mod-authored-liquid-effects)) or, when none is
registered, a no-op that names the content and changes nothing. A declared effect flag with no registered
function is reported when the liquid is injected into the game's registry, and an effect always runs on the
client that owns the state.

**Authoring that function** is a capability of its own with its own permission, its own contract and its
own operation surface — the next section.

**A wearable needs a placement.** `IModItemDefinition.Wearable` is the whole declaration, not a flag:
`Limb` is the vanilla limb NAME the game's own `Body.WearWearable` resolves with `Body.LimbByName`, and
`SlotId` is what its occupancy check compares (`Body.GetWearableBySlotID`). Those are the two fields the
native flow reads with no null check, and it dereferences the resolved limb on the very next line, so the
item provider installs the wearable flag and both fields TOGETHER: a declaration naming no limb or no slot
is registered without the flag and reported at load, instead of handing the game a call that would throw.
The rest of the slice maps onto the same `ItemInfo` fields the wear flow reads — `wearableArmor`,
`wearableIsolation`, `wearableHitDurabilityLossMultiplier`, `wearableCanBeHeld` (the inventory drag) and
`wearableVisualOffset` (the worn sprite's sorting offset, whose vanilla default is 5) — and negative
numbers are refused with the rest of the item's numeric validation. The one state the provider cannot see
is a limb name the BODY does not carry, because it needs a live body: CUO's own wear guard answers at the
moment the game asks, refuses that wear with a log line instead of letting the native call throw, and asks
the same rule the cross-player wear chain places with — so a mod garment is carried between players with
no id table, exactly like a vanilla one.

**Every field the game's own item type carries is declarable.** `ItemInfo` is what the game reads — the
inventory hover and the held-item HUD (`PlayerCamera.ItemHoverDescription`), the slot pickup and the
combine rule (`Body`), the medical cutoff, the framework's own encumbrance calculation, the held-button
loop, the decay tick (`Item.HandleDecay`) — and every one of its public fields has a declaration behind
it, so a mod item is a vanilla item rather than a second-class one. `ItemDeclarationParityTests` drives the
build site with a definition that declares each member and fails if any public field of the game's own type
is left undeclarable, so a game update that adds one is answered rather than inherited. Three of them
refuse instead of installing: a negative `RecognitionMinimum`; a `SlotRotation` that is not finite; and a
`JumpHeightMultiplierChange` at or below `-1`, which the game's `height *= value + 1` turns into a factor
of zero or less. The decay vocabulary deliberately carries no battery bit — declaring `Battery` is what
sets it, because the game's decay tick drains that component — and a value with any bit outside the
vocabulary is refused, while conditions declared with no positive `DecayMinutes` are registered and
reported as gating nothing.

`RecognitionMinimum` defaults to **0**. The game's own data class leaves 2 behind (`public Recognition rec
= new Recognition(2)`); 201 of its 218 locally built item definitions overwrite that and 24 inherit it — the
bags and the clothing set among them — and a mod author had no member either way, so what a mod item kept
was the initialiser. The consequence was player-visible: the hover and the HUD read `unknownobject`, and the
tooltip printed an INT requirement of 2 that the declaration never chose and no member could change, for any
player below INT 2 — which a mindwipe reaches. Declaring a positive value opts into the game's own mechanic,
and the number the tooltip prints is the declared one.

**Static buildings with custom art.** To place a fixed object without inheriting a native
prefab's behavior, set `ModBuildingDefinition.SpritePath` to `ModSprite.Embedded("sign.png", 16)`,
leave `TemplateId` empty and give it finite `Health` of at least 0.5. The PNG must belong to
the registering assembly. At 16 pixels per unit a 32 × 16 image gets a centered 2 × 1 box.
The default `Solid = true` blocks movement. Set it to `false` for a sign or a note that
players can point at and walk through. Add interaction through `SpawnComponents` or the
hooks below. Custom declarations can implement `IModBuildingVisual`.

**Building runtime hooks.** `context.BuildingRuntime` lets a mod register one prefab hook and/or one
instance hook per custom building id. A prefab hook receives a plain `ModBuildingPrefabRequest`
(building/template id) and returns component type names; the Game Adapter attaches them to the inactive
runtime template before it is cached. An instance hook receives a `ModBuildingInstanceRequest`
(building/template id plus world X/Y/rotation) and returns component type names; the Game Adapter
attaches them to each custom building clone before it becomes active. Only the owning mod's hooks are
consulted. No live `GameObject`, game type or Unity type crosses Abstractions, no wire message is added,
and a mod-authored component owns its own initialization.

No content bytes and no new `NetMsg` travel for any of these: the Game Adapter binds them locally on
every side that has the mod.

## Embedded PNG sprites

`ModSprite.Embedded(resourceName, pixelsPerUnit = 16)` returns a path for
`IModItemVisual.BaseSpritePath`, worn sprites (including multi-limb entries),
liquid masks, animation frames, `IModTileDefinition.SpritePath` and moodle
icons or frames. Native resource paths and native moodle icon keys still work.
A supplied static base sprite takes precedence for previews. Otherwise the
first valid base frame supplies the preview. A missing frame is skipped.
Keep a native moodle icon key as a fallback when using an optional animation.
An unresolved static icon with no usable animation omits that status row.

Use one logical name of 1–240 characters without control characters, slashes
or colons, and an integer scale from 1 through 1024. Invalid arguments throw
`ArgumentException` or `ArgumentOutOfRangeException`. `ModSprite.TryParseEmbedded`
reads a reference without loading it. The declaring mod's assembly must embed
the PNG directly. Each dimension is at most 512 pixels and each file at most
1 MiB. Sprites use a centered pivot and point filtering. For a tile, set
`TemplateTileIndex` to a native tile (1–35) and choose `Grid` or `None` as the
collider. The provider rejects image-dependent collision for embedded tiles.

The content provider caches images by assembly and name, and sprites by scale,
until disposal. Every peer, including a late joiner, reads its installed copy.
The content fingerprint covers identity and schema, so bump the mod version
when shipping changed art. Image bytes stay out of packets and saves.

## Related reading

- [The mod API contract](mod-api.md)
- [The modification policy](modification-policy.md)
- [Glossary](glossary.md)
- [Register content in a mod](../how-to/register-content.md)
- [Mod-authored gameplay behavior](mod-api-behavior.md)

---

[Documentation](../README.md) > [Reference](README.md) > Mod content registration
