extern alias GameRef;

using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesCraft;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using GameObject = GameRef::UnityEngine.GameObject;
using Vector2 = GameRef::UnityEngine.Vector2;

namespace CasualtiesUnknownOnline.Tests.Mods;

public sealed class CasualtiesCraftMedicalTests
{
	private const string Nutrients = "concentratednutrientsolution";

	[Theory]
	[InlineData(2500f, 1f, 1f, 0.5f)]
	[InlineData(2500f, 2f, 1f, 0.25f)]
	[InlineData(5000f, 1f, 0.3f, 0.3f)]
	[InlineData(9000f, 1f, 2f, 1f)]
	[InlineData(100f, 0f, 1f, 0f)]
	[InlineData(100f, 1f, -1f, 0f)]
	[InlineData(float.NaN, 1f, 1f, 0f)]
	public void GaugeFitsThePatientsRemainingBlood(float ml, float scale, float total, float expected) =>
		Assert.Equal(expected, BloodReserve.Gauge(ml, scale, total));

	[Fact]
	public void StainsAndMedicalPanelFollowThePatientAcrossFocusChanges()
	{
		var native = new FakeModNativeApiProvider { Bodies = { [1] = 1001, [-2] = 2001, [-3] = 2001 } };
		native.RegisteredOperations.Remove(ModNativeApiOperations.LocalPlayerState);
		var (host, guest) = TestNode.CreatePair(1001, 2001, 9001, services =>
		{
			CasualtiesCraftTests.Install(services);
			services.AddSingleton<IModNativeApiProvider>(native);
		});
		using (host)
		using (guest)
		{
			var owner = Mod(host);
			var member = Mod(guest);
			host.Services.GetRequiredService<ModWorldStateStore>().SelectEmptyWorld("test");
			host.Session.ReportSceneState(SceneStateType.InWorld, "level1");
			guest.Session.ReportSceneState(SceneStateType.InWorld, "level1");
			WorldGenerationReports.CommitRun(host, 0);
			host.Update();
			guest.Update();
			owner.BloodSync.Update(1000, true);
			member.BloodSync.Update(1000, true);
			var style = Assert.Single(guest.Services.GetRequiredService<ModService>().Entries
				.Select(e => e.Definition).OfType<IModLiquidDefinition>(), l => l.BloodAppearance != null).BloodAppearance!;
			Assert.True(ModSprite.TryParseEmbedded(style.WallSprite, out var png, out _));
			Assert.NotNull(ModPngResource.Read(typeof(Catalog).Assembly, png));
			owner.BloodSync.Infuse(100);
			member.BloodSync.Infuse(2499);
			Assert.False(style.AppliesToLocalPlayer);
			Assert.False(owner.BloodSync.HasBlueBlood());
			member.BloodSync.Infuse(1);
			Assert.True(style.AppliesToLocalPlayer);
			Assert.True(owner.BloodSync.HasBlueBlood());
			Assert.False(owner.Blood.AppliesToLocalPlayer);
			Assert.Equal(2500, owner.BloodSync.DisplayVolume(-2));
			Assert.Equal(2500, owner.BloodSync.DisplayVolume(-3));
			native.Bodies.Remove(-3);
			Assert.Equal(0, owner.BloodSync.DisplayVolume(-3));
			Assert.Equal(100, owner.BloodSync.DisplayVolume(1));
			Assert.Equal(100, member.BloodSync.DisplayVolume(1));
			member.Blood.Advance(1, 2, false, 0, 0, out _, out _);
			member.BloodSync.Update(2000, true);
			Assert.False(owner.BloodSync.HasBlueBlood());
			Assert.False(style.AppliesToLocalPlayer);
			owner.BloodSync.Reset();
			Assert.Equal(0, owner.BloodSync.DisplayVolume(-2));
		}
	}

	[Fact]
	public void DrinksAndInjectionsStayDistinctAndApplyToTheRecipient()
	{
		var (host, guest) = TestNode.CreatePair(1001, 2001, 9001, CasualtiesCraftTests.Install);
		using (host)
		using (guest)
		{
			var liquids = guest.Services.GetRequiredService<ModService>().Entries
				.Select(entry => entry.Definition).OfType<IModLiquidDefinition>().ToArray();
			Assert.All(liquids, liquid => Assert.False(liquid.HealthUsable));
			Assert.Equal(new[] { "blueblood", Nutrients }, liquids.Where(liquid => liquid.Injectable).Select(liquid => liquid.Id));
			var effects = guest.Services.GetRequiredService<ModLiquidEffectStore>();
			Assert.Equal(5, effects.Count);
			Assert.Null(effects.FindLimbUse("fuel"));

			Patient Apply(string id, float ml, bool inject = false)
			{
				var handler = inject ? effects.FindLimbUse(id) : effects.FindDrink(id);
				Assert.NotNull(handler);
				Assert.Equal(Catalog.ModId, handler.ModId);
				var patient = new Patient(id, ml, guest.SteamId);
				handler.Effect(patient);
				return patient;
			}

			var fuel = Apply("fuel", 100);
			Assert.Equal(1, fuel.Water);
			Assert.Equal(2, fuel.Food);
			Assert.Equal(3, fuel.Weight);
			Assert.Equal(30, fuel.GetVital(ModBodyVital.Sickness));
			Assert.Equal(-3, fuel.GetVital(ModBodyVital.Happiness));

			var swallowed = Apply("blueblood", 375);
			Assert.Equal(10, swallowed.GetVital(ModBodyVital.Thirst));
			Assert.Equal(30, swallowed.GetVital(ModBodyVital.Sickness));
			Assert.Equal(-3.5f, swallowed.GetVital(ModBodyVital.Happiness));
			Assert.Equal(0, swallowed.GetVital(ModBodyVital.BloodVolume));
			var transfusion = Apply("blueblood", 375, true);
			Assert.Equal(15, transfusion.GetVital(ModBodyVital.BloodVolume));
			Assert.Equal(0, transfusion.GetVital(ModBodyVital.Sickness));

			var drink = Apply(Nutrients, 5);
			Assert.Equal(50, drink.Water);
			Assert.Equal(40, drink.Food);
			Assert.Equal(2, drink.Weight);
			Assert.Equal(25, drink.GetVital(ModBodyVital.Sickness));
			Assert.Equal(-5, drink.GetVital(ModBodyVital.Happiness));
			Assert.Equal(0, drink.Seconds);
			var injection = Apply(Nutrients, 5, true);
			Assert.Equal(40, injection.Water);
			Assert.Equal(40, injection.Food);
			Assert.Equal(0, injection.Weight);
			Assert.Equal(0, injection.GetVital(ModBodyVital.Sickness));
			Assert.Equal(15, injection.Seconds);
			Assert.Equal(2, injection.GetVital(ModBodyVital.BloodViscosity));
			injection.Tick!(injection);
			Assert.Equal(4, injection.GetVital(ModBodyVital.BloodViscosity));
		}
	}

	[Theory]
	[InlineData(2499, 1, 0)]
	[InlineData(2500, 1, 1)]
	[InlineData(3400, 1, 2)]
	[InlineData(4200, 1, 3)]
	[InlineData(5000, 1, 4)]
	[InlineData(5000, 2, 1)]
	public void OnlyALastingTransfusionStopsDecaying(float ml, float scale, int stage)
	{
		var reserve = new BloodReserve();
		reserve.Infuse(ml);
		Assert.Equal(stage, reserve.Stage(scale));
		var initial = reserve.StoredOxygen;
		reserve.Advance(1f, scale, true, 100f, 100f, out var boost, out var oxygen);
		Assert.Equal(0, oxygen);
		Assert.True(boost > 1f);
		Assert.Equal(stage == 0 ? ml - boost : ml, reserve.Volume);
		Assert.True(reserve.StoredOxygen > initial);
		reserve.Advance(1f, scale, false, 100f, 99.75f, out _, out var partial);
		Assert.Equal(0.25f, partial);
		reserve.Advance(1f, scale, false, 100f, 20f, out _, out var full);
		Assert.Equal(2, full);
	}

	[Fact]
	public void OxygenCannotOutliveItsSupplyOrExceedCapacity()
	{
		var reserve = new BloodReserve();
		reserve.Infuse(0.75f);
		reserve.Advance(1f, 1f, false, 0f, 10f, out var boost, out var transfer);
		Assert.Equal(0, boost);
		Assert.Equal(0.1f, transfer, 5);
		Assert.False(reserve.Active);
		reserve.Advance(1f, 1f, false, 0f, 10f, out _, out transfer);
		Assert.Equal(0, transfer);
		reserve.Infuse(2500f);
		reserve.Advance(1000f, 1f, true, 100f, 100f, out _, out _);
		Assert.Equal(1200, reserve.StoredOxygen);
		reserve.Advance(2400f, 1f, false, 100f, 0f, out _, out transfer);
		Assert.Equal(0, transfer);
		Assert.Equal(0, reserve.StoredOxygen);
		Assert.Equal(2500, reserve.Volume);
	}

	[Fact]
	public void TransfusionChangesOnlyTheRecipientsIndicatorsAndClearsOnLeave()
	{
		var (host, guest) = TestNode.CreatePair(1001, 2001, 9001, CasualtiesCraftTests.Install);
		using (host)
		using (guest)
		{
			var local = Mod(guest);
			var remote = Mod(host);
			var effects = guest.Services.GetRequiredService<ModLiquidEffectStore>();
			effects.FindLimbUse("blueblood")!.Effect(new Patient("blueblood", 3400, guest.SteamId));
			local.Blood.Advance(0.05f, 1f, true, 70f, 70f, out _, out _);
			Assert.False(remote.Blood.Active);
			const string transplant = "blueblood_transplantation";
			const string oxygen = "oxygen_supersaturation";
			var runtime = local.Context.StatusRuntime;
			Assert.True(runtime.TryGetBodyStatus(transplant, guest.SteamId, out var state));
			Assert.True(runtime.TryGetBodyStatus(oxygen, guest.SteamId, out _));
			Assert.False(runtime.TryGetBodyStatus(transplant, host.SteamId, out _));
			var statuses = guest.Services.GetRequiredService<ModStatusStore>();
			Assert.True(statuses.TryGetMoodleResolver(Catalog.ModId, transplant, out var lookup));
			Assert.Equal(transplant + "2", lookup!(new ModStatusMoodleRequest { Value = state }));
			Assert.All(guest.Services.GetRequiredService<ModService>().Entries
				.Select(entry => entry.Definition).OfType<IModMoodleDefinition>(), row =>
				{
					Assert.True(ModSprite.TryParseEmbedded(row.IconId, out var sprite, out _));
					Assert.Contains(sprite, typeof(Catalog).Assembly.GetManifestResourceNames());
					Assert.NotEmpty(row.DisplayName);
					Assert.NotEmpty(row.Description);
				});
			guest.Steam.FireLobbyLeft(9001);
			Assert.False(local.Blood.Active);
			Assert.False(runtime.TryGetBodyStatus(transplant, guest.SteamId, out _));
			Assert.False(runtime.TryGetBodyStatus(oxygen, guest.SteamId, out _));
		}
	}

	[Fact]
	public void HostStoresOnlyTheSendersReserveAndRestoresEachMemberOnce()
	{
		var (host, guest) = TestNode.CreatePair(1001, 2001, 9001, CasualtiesCraftTests.Install);
		using (host)
		using (guest)
		{
			var owner = Mod(host);
			var member = Mod(guest);
			var store = host.Services.GetRequiredService<ModWorldStateStore>();
			store.SelectEmptyWorld("first");
			host.Session.ReportSceneState(SceneStateType.InWorld, "level1");
			guest.Session.ReportSceneState(SceneStateType.InWorld, "level1");
			WorldGenerationReports.CommitRun(host, 0);
			host.Update();
			guest.Update();
			Assert.True(owner.Context.WorldState.CanWrite);
			Assert.True(member.Context.GameState.TryGetRun(out _));
			owner.BloodSync.Update(1000, true);
			member.BloodSync.Update(1000, true);
			owner.BloodSync.Infuse(750);
			member.BloodSync.Infuse(375);
			Assert.Equal(750, owner.Blood.Volume);
			Assert.Equal(375, member.Blood.Volume);
			Assert.Equal(375, owner.BloodSync.RemoteVolume(guest.SteamId));
			Assert.Equal(750, member.BloodSync.RemoteVolume(host.SteamId));
			Assert.Equal(2, owner.Context.WorldState.Count);
			var saved = store.Capture("first");
			member.Blood.Advance(1f, 1f, false, 100f, 90f, out _, out _);
			member.BloodSync.Update(1100, true);
			Assert.Equal(member.Blood.Volume, owner.BloodSync.RemoteVolume(guest.SteamId));
			Assert.Equal(2, saved.Count(row => row.Scope == "world"));

			var fake = ModValue.Map(("run", ModValue.Integer(1)), ("member", ModValue.Integer(1001)),
				("blood", ModValue.Map(("volume", ModValue.Number(9000)), ("oxygen", ModValue.Number(100)))));
			member.Context.Packets.SendToHost("blood.report", fake);
			Assert.Equal(member.Blood.Volume, owner.BloodSync.RemoteVolume(guest.SteamId));
			Assert.Equal(750, owner.BloodSync.RemoteVolume(host.SteamId));

			owner.BloodSync.Reset();
			member.BloodSync.Reset();
			store.ReplaceWorld("first", saved);
			owner.BloodSync.Update(2000);
			member.BloodSync.Update(2000);
			Assert.Equal(750, owner.Blood.Volume);
			Assert.Equal(100, owner.Blood.StoredOxygen);
			Assert.Equal(375, member.Blood.Volume);
			Assert.Equal(750, member.BloodSync.RemoteVolume(host.SteamId));
			Assert.Equal(50, member.Blood.StoredOxygen);
			member.BloodSync.Update(3000);
			Assert.Equal(375, member.Blood.Volume);

			// The guest can enter before the host finishes selecting the save.
			owner.BloodSync.Reset();
			member.BloodSync.Reset();
			store.Clear();
			member.BloodSync.Infuse(75);
			store.ReplaceWorld("first", saved);
			owner.BloodSync.Update(3500);
			member.BloodSync.Update(3500, true);
			member.BloodSync.Update(4100);
			Assert.Equal(450, member.Blood.Volume);
			Assert.Equal(60, member.Blood.StoredOxygen);
			Assert.Equal(450, owner.BloodSync.RemoteVolume(guest.SteamId));

			owner.BloodSync.Reset();
			member.BloodSync.Reset();
			store.SelectEmptyWorld("second");
			owner.BloodSync.Update(4000);
			member.BloodSync.Update(4000);
			Assert.False(owner.Blood.Active);
			Assert.False(member.Blood.Active);
			Assert.Equal(0, owner.Context.WorldState.Count);
		}
	}

	private static CasualtiesCraftMod Mod(TestNode node) =>
		Assert.IsType<CasualtiesCraftMod>(Assert.Single(node.Services.GetRequiredService<ModService>().LoadedMods));

	private sealed class Patient(string liquid, float ml, ulong owner) : IModLiquidEffectContext, IModEffectBody
	{
		private readonly Dictionary<ModBodyVital, float> _values = [];

		public string LiquidId => liquid;
		public float AmountMl => ml;
		public ulong OwnerSteamId => owner;
		public IModEffectBody Body => this;
		public IModEffectLimb? Limb => null;
		public GameObject? NativeObject => null;
		public bool Alive => true;
		public bool Standing => true;
		public bool InCardiacArrest => false;
		public IReadOnlyList<IModEffectLimb> Limbs => [];
		public float Water { get; private set; }
		public float Food { get; private set; }
		public float Weight { get; private set; }
		public float Seconds { get; private set; }
		public Action<IModEffectBody>? Tick { get; private set; }

		public void Drink(float ml) => Water += ml;

		public void Eat(float hunger, float weightGain)
		{
			Food += hunger;
			Weight += weightGain;
		}

		public void StartTimedEffect(string key, float seconds, Action<IModEffectBody> tick)
		{
			Seconds += seconds;
			Tick = tick;
			tick(this);
		}

		public float GetVital(ModBodyVital vital) => _values.GetValueOrDefault(vital);
		public void SetVital(ModBodyVital vital, float value) => _values[vital] = value;
		public void AddVital(ModBodyVital vital, float amount) => SetVital(vital, GetVital(vital) + amount);
		public float TimedEffectRemaining(string key) => Seconds;
		public float TimedEffectHighest(string key) => Seconds;
		public void Vomit() => throw new NotSupportedException();
		public void Burp() => throw new NotSupportedException();
		public void Ragdoll() => throw new NotSupportedException();
		public void StartFibrillation() => throw new NotSupportedException();
		public void StartMindWipe() => throw new NotSupportedException();
		public void AddLimbVelocity(Vector2 velocity) => throw new NotSupportedException();
		public void AddOpiate(float amount) => throw new NotSupportedException();
		public void AddOpiateAntagonist(float amount) => throw new NotSupportedException();
		public void AddOpiateTolerance(float amount) => throw new NotSupportedException();
		public void TakeAntidepressant(float amount) => throw new NotSupportedException();
		public void AddSleepingPill(float amount) => throw new NotSupportedException();
		public void PlaySound(string clipId) => throw new NotSupportedException();
	}
}
