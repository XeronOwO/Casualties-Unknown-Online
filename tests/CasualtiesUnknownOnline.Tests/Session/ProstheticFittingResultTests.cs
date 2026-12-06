using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.GameState.Domains.Players;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.CharacterData;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Session;

public class ProstheticFittingResultTests
{
	[Fact]
	public void FitsExactlyTheFirstMissingArmAndPreservesOtherWounds()
	{
		var current = BodyWithMissingArms();
		var upper = Fitted(3);
		upper.ProstheticArmorChange = 12f; // Only the stock definition sets armour and appearance.
		upper.ProstheticAppearancePath = "not-the-stock-overlay";

		var fitted = ProstheticFittingResult.Merge(current, 1, "peo", [upper, Fitted(4), Fitted(5)]);

		Assert.NotNull(fitted);
		Assert.All(fitted.Limbs.GetRange(3, 3), row =>
		{
			Assert.False(row.Dismembered);
			Assert.True(row.HasProsthetic);
			Assert.Equal("peo", row.ProstheticItemId);
			Assert.Equal(0.6f, row.ProstheticArmorChange);
			Assert.Equal("Sprites/peooverlay", row.ProstheticAppearancePath);
			Assert.Equal(100f, row.MuscleHealth);
			Assert.Equal(0f, row.BleedAmount);
		});
		Assert.True(current.Limbs[3].Dismembered);
		Assert.True(fitted.Limbs[6].Dismembered);
		Assert.Equal(66f, fitted.Limbs[1].SkinHealth);
		Assert.Equal(30f, fitted.Limbs[1].BleedAmount);
		Assert.Equal(78f, fitted.Health!.BloodVolume);
	}

	[Fact]
	public void RejectsWrongBranchPartialRowsWrongMaterialAndAlreadyPresentSegments()
	{
		var current = BodyWithMissingArms();
		var exact = new[] { Fitted(3), Fitted(4), Fitted(5) };

		Assert.Null(ProstheticFittingResult.Merge(current, 1, "peo", [Fitted(6), Fitted(7), Fitted(8)]));
		Assert.Null(ProstheticFittingResult.Merge(current, 1, "peo", [Fitted(3), Fitted(4), Fitted(4)]));
		Assert.Null(ProstheticFittingResult.Merge(current, 1, "peo", [Fitted(3), Fitted(4)]));
		Assert.Null(ProstheticFittingResult.Merge(current, 2, "peo", exact));
		Assert.Null(ProstheticFittingResult.Merge(current, 1, "peglimb", exact));
		exact[1].BleedAmount = float.NaN;
		Assert.Null(ProstheticFittingResult.Merge(current, 1, "peo", exact));
		exact[1].BleedAmount = 0f;
		current.Limbs[4].Dismembered = false;
		Assert.Null(ProstheticFittingResult.Merge(current, 1, "peo", exact));
	}

	[Fact]
	public void PaidFit_UsesCurrentCustodyAndOnlyRelaysCommittedAnatomy()
	{
		using var world = ItemSimWorld.Create();
		WorldGenerationReports.CommitRun(world.Host, 0);
		PlayerInteractionTestSession.MarkInWorld(world.Host);
		PlayerInteractionTestSession.MarkInWorld(world.G1);
		PlayerInteractionTestSession.MarkInWorld(world.G2);
		var kernel = world.Host.Services.GetRequiredService<ItemKernelAuthority>();
		var host = world.Host.Services.GetRequiredService<CharacterDataStore>();
		var guest = world.G1.Services.GetRequiredService<CharacterDataStore>();
		var other = world.G2.Services.GetRequiredService<CharacterDataStore>();
		const ulong ownedId = 70, otherId = 71;
		var paid = new CharacterItemMsg { InstanceId = ownedId, ItemId = "peo", Condition = 1f };
		Assert.True(kernel.TrySpawnCarried(world.G1.SteamId, ownedId, "peo", paid, out _, out _));
		Assert.True(kernel.TrySpawnCarried(world.G2.SteamId, otherId, "peo", new() { ItemId = "peo", Condition = 1f }, out _, out _));
		var body = BodyWithMissingArms();
		body.Generation = WorldGenerationReports.StampOf(world.Host);
		body.Items.Add(paid);
		Assert.True(host.SaveCharacterData(world.G1.SteamId, body));
		var periodic = BodyWithMissingArms();
		periodic.Generation = body.Generation;
		periodic.Limbs[3] = Fitted(3);
		periodic.Limbs[4] = Fitted(4);
		periodic.Limbs[5] = Fitted(5);
		guest.ReportCharacterData(periodic);
		world.Driver.Tick(33);
		Assert.True(host.GetSavedCharacter(world.G1.SteamId)!.Limbs[3].Dismembered);
		var paidBatches = 0;
		kernel.BatchCommitted += batch =>
		{
			if (!batch.Events.OfType<ItemDestroyedEvent>().Any(row => row.Identity.InstanceId == ownedId))
			{
				return;
			}

			Assert.Single(batch.Events.OfType<PlayerStatusUpdatedEvent>());
			Assert.True(host.GetSavedCharacter(world.G1.SteamId)!.Limbs[3].HasProsthetic);
			paidBatches++;
		};
		var relayCount = 0;
		other.LimbStateEventReceived += (_, relay) =>
		{
			Assert.Equal(0UL, relay.FittedItemId);
			Assert.Null(relay.FitGeneration);
			Assert.True(relay.Limbs[3].HasProsthetic);
			Assert.Equal(ItemLocationKind.Terminal, kernel.FindItem(ownedId)!.Value.Location.Kind);
			relayCount++;
		};

		var decisions = new List<LimbStateEventMsg>();
		guest.LimbStateEventReceived += (_, answer) => decisions.Add(answer);
		Submit(otherId, 0, 1);
		Submit(ownedId, 1, 2);
		Assert.Collection(decisions,
			answer => { Assert.Equal(2, answer.FitDecision); Assert.Null(answer.RefusedFitItem); },
			answer => { Assert.Equal(3, answer.FitDecision); Assert.Equal(ownedId, answer.RefusedFitItem!.InstanceId); });
		Assert.True(host.GetSavedCharacter(world.G1.SteamId)!.Limbs[3].Dismembered);
		Assert.Equal(ItemLocationKind.Carried, kernel.FindItem(ownedId)!.Value.Location.Kind);
		Assert.Equal(0, relayCount);

		Submit(ownedId, 0, 3);
		Submit(ownedId, 0, 3);
		Assert.Equal([2, 3, 1, 1], decisions.Select(answer => answer.FitDecision));
		var saved = host.GetSavedCharacter(world.G1.SteamId)!;
		Assert.All(saved.Limbs.GetRange(3, 3), row => Assert.True(row.HasProsthetic && !row.Dismembered));
		Assert.Empty(saved.Items);
		Assert.Equal(1, relayCount);
		Assert.Equal(1, paidBatches);
		Assert.Equal(ItemLocationKind.Carried, kernel.FindItem(otherId)!.Value.Location.Kind);

		void Submit(ulong itemId, int layer, ulong attempt)
		{
			Assert.True(guest.TrySendProstheticFit(new LimbStateEventMsg
			{
				OwnerSteamId = world.G1.SteamId,
				FittedItemId = itemId,
				FittedAtLimb = 1,
				FitAttempt = attempt,
				FitGeneration = WorldGenerationReports.StampOf(world.Host, layer),
				Limbs = [Fitted(3), Fitted(4), Fitted(5)],
			}));
			world.Driver.Tick(33);
		}
	}

	private static CharacterDataMsg BodyWithMissingArms()
	{
		var data = new CharacterDataMsg { Health = new CharacterHealthMsg { Alive = true, BloodVolume = 78f } };
		for (var index = 0; index < 15; index++)
		{
			data.Limbs.Add(new CharacterLimbMsg { Index = index, Dismembered = index is >= 3 and <= 8 });
		}

		data.Limbs[1].IsVital = true;
		data.Limbs[1].SkinHealth = 66f;
		data.Limbs[1].BleedAmount = 30f;
		data.Limbs[1].ConnectedLimbIndices = [0, 3, 6, 2];
		data.Limbs[3].ConnectedLimbIndices = [1, 4];
		data.Limbs[4].ConnectedLimbIndices = [3, 5];
		data.Limbs[5].ConnectedLimbIndices = [4];
		data.Limbs[3].DistanceToHeart = 1;
		data.Limbs[4].DistanceToHeart = 2;
		data.Limbs[5].DistanceToHeart = 3;
		return data;
	}

	private static CharacterLimbMsg Fitted(int index) => new()
	{
		Index = index,
		HasProsthetic = true,
		ProstheticItemId = "peo",
		MuscleHealth = 100f,
		SkinHealth = 100f,
	};
}
