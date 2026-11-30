using System;
using System.Reflection;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Patching;

/// <summary>
/// A surviving descent body keeps its live character through every ordinary handback.
/// An explicit respawn still applies. The tests call the game adapter through reflection.
/// </summary>
[Trait("Category", "Integration")]
[Collection(GameAssemblyCollection.Name)]
public class DescentBodyPreservationTests
{
	private static readonly Type Preservation = GameAssemblyHost.Adapter.GetType(
		"CasualtiesUnknownOnline.GameAdapter.Run.DescentBodyPreservation",
		throwOnError: true)!;

	private static object Create() => Activator.CreateInstance(Preservation)!;

	private static void Note(object preservation, int bodyId) =>
		Preservation.GetMethod("Note", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
			.Invoke(preservation, [bodyId]);

	private static void Clear(object preservation) =>
		Preservation.GetMethod("Clear", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
			.Invoke(preservation, null);

	private static bool ShouldIgnoreHandback(object preservation, int bodyId, CharacterDataMsg handback) =>
		(bool)Preservation.GetMethod("ShouldIgnoreHandback", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
			.Invoke(preservation, [bodyId, handback])!;

	private static CharacterDataMsg WithPosition() =>
		new() { Position = new NetVector2Msg { X = 4f, Y = 5f } };

	private static CharacterDataMsg Respawn() =>
		new() { Position = null, Respawn = true };

	[Fact]
	public void ThePreservedBody_RefusesHandbacksFromBothTheInviteAndTheEntryReport()
	{
		var preservation = Create();
		Note(preservation, bodyId: 77);

		Assert.True(ShouldIgnoreHandback(preservation, 77, WithPosition()));
		Assert.True(ShouldIgnoreHandback(preservation, 77, WithPosition()));
	}

	[Fact]
	public void TheDescentHandbackWithoutAPosition_IsStillTheDescents()
	{
		// A handback can arrive positionless for other reasons (an older snapshot, a receiver-side layer
		// refusal). It is still the handback this body must NOT take: the body came through the
		// regeneration with its items, and the snapshot's item set is the old one.
		var preservation = Create();
		Note(preservation, bodyId: 77);

		Assert.True(ShouldIgnoreHandback(preservation, 77, new CharacterDataMsg { Position = null }));
	}

	[Fact]
	public void AHandbackForAnotherBody_IsNeverRefused()
	{
		var preservation = Create();
		Note(preservation, bodyId: 77);

		Assert.False(ShouldIgnoreHandback(preservation, 78, WithPosition()));
	}

	[Fact]
	public void AnExplicitRespawn_IsAppliedAndOrdinaryHandbacksAreStillIgnored()
	{

		var preservation = Create();
		Note(preservation, bodyId: 77);

		Assert.False(ShouldIgnoreHandback(preservation, 77, Respawn()));
		Assert.True(ShouldIgnoreHandback(preservation, 77, WithPosition()));
	}

	[Fact]
	public void AfterTheFollowClears_NoHandbackIsRefused()
	{
		var preservation = Create();
		Note(preservation, bodyId: 77);
		Clear(preservation);

		Assert.False(ShouldIgnoreHandback(preservation, 77, WithPosition()));
	}

	[Fact]
	public void WithNoFollow_NothingIsRefused()
	{
		var preservation = Create();

		Assert.False(ShouldIgnoreHandback(preservation, 77, WithPosition()));
	}
}
