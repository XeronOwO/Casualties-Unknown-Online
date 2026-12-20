using System;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.World;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.World;

/// <summary>
/// The entity-event kind profiles (EntityEventProfiles): which events are
/// ONE-SHOT consumptions (recorded for the late-joiner snapshot, duplicate-
/// guarded per entity) vs repeatable (each side's copy re-arms naturally).
/// The table is explicit and fully covered — a new kind must be classified
/// here deliberately, or the coverage test fails.
/// </summary>
public class EntityEventProfilesTests
{
	/// <summary>The explicit classification of every kind — the shared archive
	/// (EntityEventArchives), the single source for the profile tests AND the
	/// combinatorial behavior tests (a new kind automatically runs everything).</summary>
	private static readonly (EntityEventKind Kind, bool OneShot)[] Declared = EntityEventArchives.Declared;

	[Fact]
	public void DeclaredTable_CoversEveryEnumValue()
	{
		var kinds = (EntityEventKind[])Enum.GetValues(typeof(EntityEventKind));
		Assert.Equal(kinds.Length, Declared.Length);

		foreach (var kind in kinds)
		{
			Assert.Contains(Declared, row => row.Kind == kind);
		}
	}

	[Fact]
	public void IsOneShotConsumption_MatchesTheDeclaredTable()
	{
		foreach (var (kind, oneShot) in Declared)
		{
			Assert.Equal(oneShot, EntityEventProfiles.IsOneShotConsumption(kind));
		}
	}

	[Fact]
	public void UnknownKind_NotOneShot() =>
		Assert.False(EntityEventProfiles.IsOneShotConsumption((EntityEventKind)200), "an unclassified kind must not consume a snapshot slot");

	[Fact]
	public void OneShotCount_Matches() =>
		// The count is an audit line: a classification change must be deliberate.
		Assert.Equal(19, Declared.Count(row => row.OneShot));

	[Fact]
	public void IsTransientTrapState_MatchesTheDeclaredTable()
	{
		foreach (var kind in (EntityEventKind[])Enum.GetValues(typeof(EntityEventKind)))
		{
			Assert.Equal(EntityEventArchives.IsTransientTrapState(kind), EntityEventProfiles.IsTransientTrapState(kind));
		}
	}

	[Fact]
	public void TransientTrapStates_NeverBecomePermanentPlayback()
	{
		Assert.True(EntityEventProfiles.IsTransientTrapState(EntityEventKind.SoundCannonCharging));
		Assert.False(EntityEventProfiles.IsOneShotConsumption(EntityEventKind.SoundCannonCharging));
		Assert.True(EntityEventProfiles.IsOneShotConsumption(EntityEventKind.SoundCannonFired));
		Assert.True(EntityEventProfiles.IsTransientTrapState(EntityEventKind.GeyserActivated));
		Assert.True(EntityEventProfiles.IsTransientTrapState(EntityEventKind.TurretFired));

		// Durable repeatable state stays snapshotted/projected.
		Assert.False(EntityEventProfiles.IsTransientTrapState(EntityEventKind.BearTrapClamped));
		Assert.False(EntityEventProfiles.IsTransientTrapState(EntityEventKind.LifepodHeatChanged));

		// Transient entries must not be one-shot consumptions as well.
		Assert.False(EntityEventProfiles.IsOneShotConsumption(EntityEventKind.GeyserActivated));
		Assert.False(EntityEventProfiles.IsOneShotConsumption(EntityEventKind.TurretFired));
	}

	[Fact]
	public void UnknownKind_NotTransient() =>
		Assert.False(EntityEventProfiles.IsTransientTrapState((EntityEventKind)200), "an unclassified kind must not be treated as transient");
	[Theory]
	[InlineData(0, true)]
	[InlineData(9, true)]
	[InlineData(10, false)]
	[InlineData(255, false)]
	public void KeypadTonesCarryOnlyNativeBeeps(byte tone, bool valid)
	{
		var msg = new EntityEventMsg { Kind = EntityEventKind.KeypadPressed, Extra = tone };
		Assert.Equal(valid, EntityEventProfiles.ValidLaunch(msg, host: true));
		Assert.Equal(valid, EntityEventProfiles.ValidLaunch(msg, host: false));
		Assert.True(EntityEventProfiles.IsTransientTrapState(msg.Kind));
		Assert.Null(TrapStateProfiles.Map(msg.Kind));
		msg.Drops.Add(new());
		Assert.False(EntityEventProfiles.ValidLaunch(msg, host: false));
	}
}
