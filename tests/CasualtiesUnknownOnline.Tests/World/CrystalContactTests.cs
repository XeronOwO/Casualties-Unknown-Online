using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Application.Kernel;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.WorldEntities;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.CharacterData;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.World;
using CasualtiesUnknownOnline.Tests.Persistence;
using Microsoft.Extensions.DependencyInjection;
using ProtoBuf;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.World;

public sealed class CrystalContactTests
{
	private const EntityEventKind Healing = EntityEventKind.CrystalHealingUsed;
	private const EntityEventKind Shy = EntityEventKind.CrystalShySwapped;
	private static readonly EntityPosition Mount = EntityPosition.FromPlacement(6.125f, -2.25f);
	private static readonly EntityPosition Partner = EntityPosition.FromPlacement(6.875f, -2.25f);
	private static readonly CrystalExchange Swap = new(Partner, 6.8f, -2.2f, 175f, 6.1f, -2.3f, 21f);
	[Fact]
	public void HealingAdvancesOnlyTheWinningGuestsContinuousVitalsOnce()
	{
		using var w = EntityEventSimWorld.Create();
		var state = w.Host.Services.GetRequiredService<TrapStateRegistry>();
		var store = w.Host.Services.GetRequiredService<CharacterDataStore>();
		static CharacterDataMsg Injured() => new()
		{
			Health = new() { BloodVolume = 70f },
			Limbs = [new() { Index = 0, BleedAmount = 18f, SkinHealth = 50f }, new() { Index = 1, BleedAmount = 1f }]
		};
		var guest = w.G1.SteamId;
		store.SeedSavedCharacter(guest, Injured(), null);
		store.SeedSavedCharacter(w.G2.SteamId, Injured(), null);
		Assert.True(state.TryUseCrystal(guest, Healing, Mount, null));
		Assert.False(state.TryUseCrystal(guest, Healing, Mount, null));
		Assert.False(state.TryUseCrystal(w.G2.SteamId, Healing, Mount, null));
		Assert.True(state.TryUseCrystal(w.G2.SteamId, Shy, Mount, null));
		Assert.True(store.SaveReportedCharacterData(guest, Injured()));
		var after = store.GetSavedCharacter(guest)!;
		Assert.Equal(73f, after.Health!.BloodVolume);
		Assert.Equal(8f, after.Limbs[0].BleedAmount);
		Assert.Equal(0f, after.Limbs[1].BleedAmount);
		Assert.Equal(50f, after.Limbs[0].SkinHealth);
		Assert.Equal(70f, store.GetSavedCharacter(w.G2.SteamId)!.Health!.BloodVolume);
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void WinnerTravelsOnlyInLiveBatch_ContinueRestoresBothIndependentMounts(bool hostFirst)
	{
		using var w = EntityEventSimWorld.Create();
		var state = w.Host.Services.GetRequiredService<TrapStateRegistry>();
		var kernel = w.Host.Services.GetRequiredService<ItemKernelAuthority>();
		var batches = new List<CommittedBatch>();
		kernel.BatchCommitted += batches.Add;
		var first = hostFirst ? w.Host.SteamId : w.G1.SteamId;
		var second = hostFirst ? w.G1.SteamId : w.Host.SteamId;
		Assert.True(state.TryUseCrystal(first, Healing, Mount, null));
		Assert.False(state.TryUseCrystal(second, Healing, Mount, null));
		Assert.True(state.TryUseCrystal(second, Healing, Partner, null));
		Assert.True(state.TryUseCrystal(second, Shy, Mount, Swap));
		Assert.False(state.TryUseCrystal(first, Shy, Mount, null));
		Assert.Equal(3, batches.Count);
		var live = batches.Select(batch => KernelWireMapper.FromWireBatch(
			Serializer.DeepClone(KernelWireMapper.ToWireBatch(batch)), kernel.CurrentRunEpoch)).ToList();
		Assert.Equal(first, live[0].Actor.Value);
		Assert.Equal(second, live[1].Actor.Value);
		Assert.Equal(Swap, Assert.IsType<TrapConsumedEvent>(Assert.Single(live[2].Events)).Exchange);
		w.SendCheckpoint(w.G2);
		w.SendCheckpoint(w.G2);
		Assert.Equal(2, w.Snapshots(w.G2).Count);
		Assert.All(w.Snapshots(w.G2), rows =>
		{
			Assert.Equal(2, rows.Count(r => r.Kind == Healing && r.ExactPlacement));
			Assert.Equal(Swap, Assert.Single(rows.Where(r => r.Kind == Shy)).Exchange);
		});
		var saved = WorldArchiveRoundTrip.ThroughArchive(kernel.CreateCheckpoint());
		Assert.True(kernel.Restore(saved).Success);
		Assert.Equal(Swap, Assert.Single(kernel.QueryWorldEntities()!.Consumptions.Where(row => row.Kind == (int)Shy)).Exchange);
		Assert.False(state.TryUseCrystal(first, Healing, Partner, null));
		Assert.Equal(3, batches.Count);
	}

	[Fact]
	public void NoMatchAndSelfMatchAreDifferentConsumptions()
	{
		using var w = EntityEventSimWorld.Create();
		var state = w.Host.Services.GetRequiredService<TrapStateRegistry>();
		var guest = w.G1.Services.GetRequiredService<TrapStateRegistry>();
		Assert.False(guest.TryUseCrystal(w.G1.SteamId, Healing, Mount, null));
		Assert.False(state.TryUseCrystal(0, Shy, Mount, Swap));
		Assert.False(state.TryUseCrystal(w.Host.SteamId, Healing, Mount, Swap));
		Assert.False(state.TryUseCrystal(w.Host.SteamId, Shy, Mount, Swap with { Angle = float.NaN }));
		Assert.False(state.TryUseCrystal(w.Host.SteamId, Shy, Mount, Swap with { Other = new EntityPosition(6, -3) }));
		Assert.False(state.ReportBatch(Shy, 6.125f, -2.25f, 0));
		Assert.True(state.TryUseCrystal(w.G1.SteamId, Shy, Mount, null));
		var self = new CrystalExchange(Partner, 6.875f, -2.25f, 30f, 6.875f, -2.25f, 30f);
		Assert.True(state.TryUseCrystal(w.Host.SteamId, Shy, Partner, self));
		w.SendCheckpoint(w.G1);
		var rows = Assert.Single(w.Snapshots(w.G1));
		Assert.Contains(rows, row => row.Position.X == 6.125f && row.Exchange is null);
		Assert.Contains(rows, row => row.Position.X == 6.875f && row.Exchange == self);
	}

	[Fact]
	public void ContactContainsOnlyMountAndGeneration()
	{
		var msg = new EntityEventMsg { Kind = Shy, ExactPlacement = true, Position = new(6.125f, -2.25f), Generation = new() { RunEpoch = 3, LayerIndex = 7 } };
		Assert.True(EntityEventProfiles.ValidCrystalContact(msg));
		msg.Exchange = Swap;
		Assert.False(EntityEventProfiles.ValidCrystalContact(msg));
		Assert.Null(Serializer.DeepClone(msg).Exchange);
		msg.Exchange = null;
		msg.ExactPlacement = false;
		Assert.False(EntityEventProfiles.ValidCrystalContact(msg));
		msg.ExactPlacement = true;
		msg.Drops.Add(new());
		Assert.False(EntityEventProfiles.ValidCrystalContact(msg));
	}
}
