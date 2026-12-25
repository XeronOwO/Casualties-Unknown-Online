using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Session.Commands;
using CasualtiesUnknownOnline.Runtime.Session.Content;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Patching;

/// <summary>
/// The accept-vs-inject rule of the item content provider, exercised against the
/// real Game Adapter assembly: a mod definition whose id already exists in the
/// vanilla item table is accepted but NEVER injected, so the vanilla entry (and
/// its <c>casualties_unknown:&lt;id&gt;</c> resource id) stays authoritative. The pure table →
/// entry mapping is covered by <see cref="VanillaItemResourceLocationSourceContractTests"/>;
/// this test locks the wiring that decides which ids count as injected.
/// </summary>
[Collection(GameAssemblyCollection.Name)]
[Trait("Category", "Integration")]
public class GameAdapterItemInjectionContractTests : IDisposable
{
	private readonly FieldInfo _globalItems;
	private readonly object? _previousItems;
	private readonly IDictionary _table;
	private readonly Type _itemInfoType;
	private readonly IContentBindingProvider _provider;
	private readonly IInjectedItemQuery _injected;
	private readonly IResourceLocationSource _vanilla;

	public GameAdapterItemInjectionContractTests()
	{
		var itemType = GameAssemblyHost.ResolveType("Item")
			?? throw new InvalidOperationException("Item not found in game assembly.");
		_itemInfoType = GameAssemblyHost.ResolveType("ItemInfo")
			?? throw new InvalidOperationException("ItemInfo not found in game assembly.");
		var providerType = GameAssemblyHost.Adapter.GetType(
			"CasualtiesUnknownOnline.GameAdapter.Content.GameAdapterItemContentProvider", throwOnError: true)!;
		var sourceType = GameAssemblyHost.Adapter.GetType(
			"CasualtiesUnknownOnline.GameAdapter.Content.VanillaItemResourceLocationSource", throwOnError: true)!;

		_provider = (IContentBindingProvider)GameAdapterProviderFactory.Create(providerType, CreateLogger(providerType));
		_injected = (IInjectedItemQuery)_provider;
		_vanilla = (IResourceLocationSource)Activator.CreateInstance(sourceType, _provider, CreateLogger(sourceType))!;
		_table = (IDictionary)Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(typeof(string), _itemInfoType))!;
		_globalItems = itemType.GetField("GlobalItems", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)!;
		_previousItems = _globalItems.GetValue(null);
		_globalItems.SetValue(null, _table);
	}

	public void Dispose() => _globalItems.SetValue(null, _previousItems);

	[Fact]
	public void CollidingModItemId_IsAcceptedButNeverInjected_AndVanillaResourceIdSurvives()
	{
		SetVanillaBandage();
		var registration = Bandage("first");
		var source = ModSource(registration);
		Assert.True(_provider.TryBind(registration));
		((ICuoService)_provider).Update();

		Assert.False(_injected.IsInjected("bandage"));
		Assert.False(_injected.IsInjected(registration));
		Assert.Empty(source.Entries);
		Assert.False(ItemDefinitionId.TryResolve("first:bandage", source, out _));
		Assert.False(ItemDefinitionId.TryResolve("cu:bandage", source, out _));
		Assert.True(ItemDefinitionId.TryResolve("casualties_unknown:bandage", source, out var id));
		Assert.Equal("bandage", id);
		Assert.True(ItemDefinitionId.TryResolve("bandage", ModSource(registration, Bandage("second")), out _));
		var entry = Assert.Single(_vanilla.Entries);
		Assert.Equal("casualties_unknown:bandage", entry.Id.ToString());
		Assert.Equal("Vanilla Bandage", entry.DisplayName);
	}

	[Fact]
	public void ModAddress_OnlyResolvesWhileItsInjectedEntryIsInTheGameTable()
	{
		var registration = Bandage("first");
		var source = ModSource(registration);
		Assert.True(_provider.TryBind(registration));
		Assert.Empty(source.Entries);
		Assert.False(ItemDefinitionId.TryResolve("first:bandage", source, out _));

		((ICuoService)_provider).Update();
		Assert.True(_injected.IsInjected("bandage"));
		Assert.True(_injected.IsInjected(registration));
		Assert.Empty(_vanilla.Entries);
		Assert.Equal("first:bandage", Assert.Single(source.Entries).Id.ToString());
		Assert.True(ItemDefinitionId.TryResolve("first:bandage", source, out var id));
		Assert.Equal("bandage", id);
		Assert.True(ItemDefinitionId.TryResolve("bandage", source, out _));
		Assert.False(ItemDefinitionId.TryResolve("casualties_unknown:bandage", source, out _));

		SetVanillaBandage();
		Assert.False(_injected.IsInjected(registration));
		Assert.Empty(source.Entries);
		Assert.False(ItemDefinitionId.TryResolve("first:bandage", source, out _));
		Assert.True(ItemDefinitionId.TryResolve("casualties_unknown:bandage", source, out _));
		Assert.Equal("casualties_unknown:bandage", Assert.Single(_vanilla.Entries).Id.ToString());
	}

	[Fact]
	public void TwoRegistrationsForOneInjectedKey_NeverSelectTheFirstByBindOrder()
	{
		var first = Bandage("first");
		var second = Bandage("second");
		Assert.True(_provider.TryBind(first));
		Assert.False(_provider.TryBind(second));
		((ICuoService)_provider).Update();
		Assert.True(_injected.IsInjected(first));
		Assert.False(_injected.IsInjected(second));
		Assert.Empty(ModSource(second).Entries);
		Assert.False(ItemDefinitionId.TryResolve("second:bandage", ModSource(second), out _));

		var source = ModSource(first, second);
		Assert.Empty(source.Entries);
		Assert.Empty(_vanilla.Entries);
		foreach (var token in new[] { "bandage", "first:bandage", "second:bandage", "casualties_unknown:bandage" })
		{
			Assert.False(ItemDefinitionId.TryResolve(token, source, out _), token);
		}
	}

	private void SetVanillaBandage()
	{
		var info = Activator.CreateInstance(_itemInfoType)!;
		_itemInfoType.GetField("fullName")!.SetValue(info, "Vanilla Bandage");
		_table["bandage"] = info;
	}

	private static ModContentRegistration Bandage(string owner) =>
		new("mod." + owner, new ModItemDefinition { Id = "bandage", DisplayName = "Mod Bandage" }, owner);

	private ModContentResourceLocationSource ModSource(params ModContentRegistration[] entries) =>
		new(new ContentControl(entries), NullLogger<ModContentResourceLocationSource>.Instance, _injected);

	private sealed class ContentControl(IReadOnlyList<ModContentRegistration> entries) : IModContentControl
	{
		public IReadOnlyList<ModContentRegistration> Entries => entries;
	}

	private static ILogger CreateLogger(Type forType) =>
		(ILogger)Activator.CreateInstance(typeof(NullLogger<>).MakeGenericType(forType))!;
}
