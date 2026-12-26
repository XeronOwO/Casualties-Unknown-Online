using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Session.Content;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Content;

/// <summary>
/// The mod-content half of the resource vocabulary: only registrations whose
/// owning mod declared a namespace are addressable, the canonical id is
/// <c>namespace:registration-id</c>, and the display name comes from the typed
/// DTO when the kind has one (otherwise the registered id). A bare id that
/// several mods registered for the same kind is not advertised at all.
/// </summary>
public class ModContentResourceLocationSourceTests
{
	private static ModContentResourceLocationSource CreateSource(params ModContentRegistration[] entries) =>
		new(new FakeContentControl(entries), NullLogger<ModContentResourceLocationSource>.Instance);

	[Fact]
	public void BuildingsRequireAnUnambiguousOwnerAndALiveTemplate()
	{
		var definitions = new FakeContentControl([
			new("mod.a", new StubContentDefinition("snare", ModContentKind.Building), "moda"),
			new("mod.a", new StubContentDefinition("beartrap", ModContentKind.Building), "moda"),
			new("mod.a", new StubContentDefinition("crate", ModContentKind.Building), "moda"),
			new("mod.b", new StubContentDefinition("crate", ModContentKind.Building), "modb")]);
		var source = new ModContentResourceLocationSource(definitions, NullLogger<ModContentResourceLocationSource>.Instance,
			entities: new BuildingQuery());

		Assert.Equal("moda:snare", Assert.Single(source.Entries).Id.ToString());
		Assert.True(source.TryResolveEntity("moda:snare", out var prefab));
		Assert.Equal("snare", prefab);
		Assert.True(source.TryResolveEntity("snare", out _));
		Assert.True(source.TryResolveEntity("casualties_unknown:beartrap", out _));
		foreach (var name in new[] { "moda:beartrap", "modb:snare", "casualties_unknown:snare", "crate", "moda:crate", "modb:crate" })
		{
			Assert.False(source.TryResolveEntity(name, out _), name);
		}
	}

	private sealed class BuildingQuery : IEntityPrefabQuery
	{
		public IReadOnlyList<ResourceLocationEntry> NativeEntries => [];
		public bool IsInjected(string bareId) => bareId is "snare" or "crate";
		public bool IsInjected(ModContentRegistration registration) =>
			registration.ModId == "mod.a" && IsInjected(registration.Definition.Id);
	}

	[Fact]
	public void Entries_SkipBareIdRegisteredBySeveralMods()
	{
		var source = CreateSource(
			new ModContentRegistration("mod.a", new StubContentDefinition("sword", ModContentKind.Item), "moda"),
			new ModContentRegistration("mod.b", new StubContentDefinition("sword", ModContentKind.Item), "modb"),
			new ModContentRegistration("mod.c", new StubContentDefinition("axe", ModContentKind.Item), "modc"));

		var entry = Assert.Single(source.Entries);

		Assert.Equal("modc:axe", entry.Id.ToString());
	}

	[Fact]
	public void Entries_UseCanonicalIdAndTypedDisplayName()
	{
		var item = new ModItemDefinition { Id = "sword", DisplayName = "Wooden Sword" };
		var source = CreateSource(
			new ModContentRegistration("mod.a", item, "mymod"));

		var entry = Assert.Single(source.Entries);

		Assert.Equal("mymod:sword", entry.Id.ToString());
		Assert.Equal(ModContentKind.Item, entry.Kind);
		Assert.Equal("Wooden Sword", entry.DisplayName);
	}

	[Fact]
	public void Entries_FallBackToRegisteredIdWhenKindHasNoTypedDisplayName()
	{
		var source = CreateSource(
			new ModContentRegistration("mod.a", new StubContentDefinition("healing.recipe", ModContentKind.Recipe), "mymod"));

		var entry = Assert.Single(source.Entries);

		Assert.Equal("mymod:healing.recipe", entry.Id.ToString());
		Assert.Equal("healing.recipe", entry.DisplayName);
	}

	[Fact]
	public void Entries_SkipLegacyRegistrationsWithoutNamespace()
	{
		var source = CreateSource(
			new ModContentRegistration("mod.a", new StubContentDefinition("sword", ModContentKind.Item)),
			new ModContentRegistration("mod.b", new StubContentDefinition("axe", ModContentKind.Item), "mymod"));

		var entry = Assert.Single(source.Entries);

		Assert.Equal("mymod:axe", entry.Id.ToString());
	}

	[Fact]
	public void Entries_SkipRegistrationWhoseIdCannotFormACanonicalPath()
	{
		// Registration validation refuses this today; the source stays defensive
		// so a future registry change cannot emit a non-addressable entry.
		var source = CreateSource(
			new ModContentRegistration("mod.a", new StubContentDefinition("Bad Id", ModContentKind.Item), "mymod"));

		Assert.Empty(source.Entries);
	}

	[Fact]
	public void Entries_AreStableAcrossCalls()
	{
		var source = CreateSource(
			new ModContentRegistration("mod.a", new StubContentDefinition("sword", ModContentKind.Item), "mymod"));

		Assert.Equal(
			source.Entries.Select(e => e.Id.ToString()),
			source.Entries.Select(e => e.Id.ToString()));
	}

	private sealed class FakeContentControl(IReadOnlyList<ModContentRegistration> entries) : IModContentControl
	{
		public IReadOnlyList<ModContentRegistration> Entries => entries;
	}
}
