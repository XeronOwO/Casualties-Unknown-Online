using System;
using System.Reflection;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Patching;

/// <summary>
/// The call-identity composition contract behind ticket
/// <c>backlog/todo/unhooked-damage-block-callers.md</c> row 4. CallContext states
/// WHO mutates the scene through a scope stack, and the guards that keep a remote
/// application from being reported as the local player's action read it. The
/// stack nests (a remote apply runs the game's damage roll and the roll pushes
/// <c>DamageBlockOrigin</c>, an inventory load pushes <c>InternalReorder</c>, a
/// craft pushes <c>Craft</c>), and <c>Current</c> answers the INNERMOST origin —
/// so attribution must use the chain query: an outer RemoteApply has to stay
/// visible under any classification sub-scope. That masking is what leaked the
/// receiving side's presentation write back to the host (batch `20261002-c`,
/// row 4), and <c>Current</c> keeps its innermost answer for the classification
/// guards. The class invokes production code that mutates a process-global
/// static (the scope stack), so it joins the non-parallel GameAssembly
/// collection — the suite's own rule for that blind spot.
///
/// <para>
/// The second distinction it pins is the item-fact carriers' guard: a REPLAY of a
/// peer's fact stays silent, a peer's INTENT this client executes on its own
/// objects reports (ticket <c>backlog/todo/container-move-snapshot-only-sync.md</c>).
/// </para>
/// </summary>
[Collection(GameAssemblyCollection.Name)]
[Trait("Category", "Integration")]
public class CallContextCompositionTests
{
	private static readonly Type CallContext = GameAssemblyHost.Adapter.GetType(
		"CasualtiesUnknownOnline.GameAdapter.CallContext",
		throwOnError: true)!;

	private static readonly Type Origin = CallContext.GetNestedType("Origin", BindingFlags.NonPublic | BindingFlags.Public)
		?? throw new InvalidOperationException("CallContext.Origin not found.");

	private static readonly MethodInfo Enter = CallContext.GetMethod("Enter", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
		?? throw new InvalidOperationException("CallContext.Enter not found.");

	private static readonly PropertyInfo Current = CallContext.GetProperty("Current", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
		?? throw new InvalidOperationException("CallContext.Current not found.");

	/// <summary>Resolved per test so the missing contract fails the test with its own message rather than a type-initializer trace.</summary>
	private static MethodInfo RequireIsWithin() =>
		CallContext.GetMethod("IsWithin", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
		?? throw new InvalidOperationException(
			"CallContext must declare the compositional attribution query `internal static bool IsWithin(Origin origin)`: "
			+ "a nested classification sub-scope hides the caller's RemoteApply from Current (batch 20261002-c, row 4).");

	/// <summary>Resolved per test for the same reason: the replay/execution distinction is the item-fact carriers' whole guard.</summary>
	private static PropertyInfo RequireReplayQuery() =>
		CallContext.GetProperty("IsReplayedRemoteFact", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
		?? throw new InvalidOperationException(
			"CallContext must declare `internal static bool IsReplayedRemoteFact`: without it the item-fact carriers cannot tell a replayed fact "
			+ "from a peer's intent this client executes on its own items, and every remote-driven move travels on the character snapshot alone "
			+ "(ticket container-move-snapshot-only-sync).");

	[Fact]
	public void WorldSnapshot_IsAReplayOnlyForTheDurationOfTheWrite()
	{
		var replay = RequireReplayQuery();
		var within = RequireIsWithin();
		using (EnterScope("RemoteApply"))
		{
			using (EnterScope("WorldSnapshot"))
			{
				Assert.True((bool)replay.GetValue(null)!);
				Assert.True((bool)within.Invoke(null, [OriginValue("WorldSnapshot")])!);
			}
			Assert.False((bool)within.Invoke(null, [OriginValue("WorldSnapshot")])!);
			Assert.True((bool)replay.GetValue(null)!);
		}
		Assert.False((bool)replay.GetValue(null)!);
	}

	[Fact]
	public void Current_StillAnswersTheInnermostOrigin()
	{
		using (EnterScope("RemoteApply"))
		using (EnterScope("DamageBlockOrigin"))
		{
			Assert.Equal("DamageBlockOrigin", CurrentOriginName());
		}
	}

	[Fact]
	public void TheRemoteApplyAttribution_SurvivesANestedClassificationScope()
	{
		var isWithin = RequireIsWithin();

		using (EnterScope("RemoteApply"))
		using (EnterScope("DamageBlockOrigin"))
		{
			Assert.Equal("DamageBlockOrigin", CurrentOriginName());
			Assert.True(
				(bool)isWithin.Invoke(null, [OriginValue("RemoteApply")])!,
				"an outer RemoteApply must stay visible under a nested classification sub-scope");
			Assert.False(
				(bool)isWithin.Invoke(null, [OriginValue("Craft")])!,
				"an origin that is not in the chain must answer false");
		}
	}

	[Fact]
	public void TheAttributionQuery_IsFalseOutsideRemoteApply()
	{
		var isWithin = RequireIsWithin();

		using (EnterScope("DamageBlockOrigin"))
		{
			Assert.False(
				(bool)isWithin.Invoke(null, [OriginValue("RemoteApply")])!,
				"a local damage roll is not a remote application");
		}

		Assert.True(
			(bool)isWithin.Invoke(null, [OriginValue("LocalAction")])!,
			"with no scope open the implicit origin is LocalAction");
	}

	[Fact]
	public void Dispose_RestoresTheEnclosingScope()
	{
		var isWithin = RequireIsWithin();

		using (EnterScope("RemoteApply"))
		{
			using (EnterScope("DamageBlockOrigin"))
			{
			}

			Assert.Equal("RemoteApply", CurrentOriginName());
			Assert.True((bool)isWithin.Invoke(null, [OriginValue("RemoteApply")])!);
		}

		Assert.Equal("LocalAction", CurrentOriginName());
		Assert.False((bool)isWithin.Invoke(null, [OriginValue("RemoteApply")])!);
	}

	/// <summary>
	/// The replay/execution distinction (ticket <c>backlog/todo/container-move-snapshot-only-sync.md</c>):
	/// a replayed fact keeps the item-fact carriers silent, while a peer's intent executed on this
	/// client's own objects must report. The distinction is read the same way through a nested
	/// classification scope, and the intent execution stays visible as a remote application, so the
	/// presentation guards keep their answer.
	/// </summary>
	[Fact]
	public void TheReplayQuery_ExcludesAPeerIntentExecution()
	{
		var isReplayed = RequireReplayQuery();
		var isWithin = RequireIsWithin();

		Assert.False(Replayed(isReplayed), "no scope is a plain local action, never a replay");

		using (EnterScope("RemoteApply"))
		{
			Assert.True(Replayed(isReplayed), "a remote message being applied is a replayed fact");

			using (EnterScope("RemoteIntentApply"))
			{
				Assert.False(
					Replayed(isReplayed),
					"a peer's intent this client executes on its own items is this client's own fact — its carriers must report it");
				Assert.True(
					(bool)isWithin.Invoke(null, [OriginValue("RemoteApply")])!,
					"the intent execution stays a remote application: the presentation and echo guards keep their answer");

				using (EnterScope("InternalReorder"))
				{
					Assert.False(
						Replayed(isReplayed),
						"a nested classification scope must not hide the intent execution — the game's own container load pushes one");
				}
			}

			Assert.True(Replayed(isReplayed), "leaving the intent scope restores the replayed-fact answer");
		}

		Assert.False(Replayed(isReplayed));
	}

	[Fact]
	public void NestedDamageScopes_RetainTheOriginalCellOnlyWhileInnermost()
	{
		const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
		var enter = CallContext.GetMethod("EnterBlockDamage", flags)!;
		var property = CallContext.GetProperty("BlockDamageCell", flags)!;
		var cell = GameAssemblyHost.ResolveType("UnityEngine.Vector2Int")!;
		var first = Activator.CreateInstance(cell, 0, 0);
		var second = Activator.CreateInstance(cell, 7, 8);
		using ((IDisposable)enter.Invoke(null, [first])!)
		{
			using ((IDisposable)enter.Invoke(null, [second])!)
			{
				Assert.Equal(second, property.GetValue(null));
			}
			using (EnterScope("DamageBlockOrigin"))
			{
				Assert.Null(property.GetValue(null));
			}
			Assert.Equal(first, property.GetValue(null));
		}
		Assert.Null(property.GetValue(null));
	}

	/// <summary>
	/// The building-death scope's payload: the cell the dying building stood on, which is what pairs
	/// its drops with a break. A drop carries no identity of its own and the host judges a report's
	/// building drops against the buildings that lost support at the REPORT's cell, so the cell has
	/// to travel; the query answers only while that scope is the INNERMOST one (the same predicate
	/// <c>Current</c> answers), and a building that does not depend on its ground publishes NO cell —
	/// a default <c>Vector2Int</c> is the real cell (0,0), so an absent key is never guessed.
	/// </summary>
	[Fact]
	public void TheBuildingDeathScope_PublishesTheSupportCell()
	{
		var enter = CallContext.GetMethod("EnterBuildingDeathDrop", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
			?? throw new InvalidOperationException(
				"CallContext must declare `internal static IDisposable EnterBuildingDeathDrop(Vector2Int?)`: Item.Awake is the only place "
				+ "that can stamp the dying building's cell on its drop, and it is not in scope by the time the drop reports.");
		var query = CallContext.GetMethod("TryGetBuildingDeathSupportCell", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
			?? throw new InvalidOperationException(
				"CallContext must declare `internal static bool TryGetBuildingDeathSupportCell(out Vector2Int?)` — the published cell as the "
				+ "building-death scope carries it.");
		var cellType = GameAssemblyHost.ResolveType("UnityEngine.Vector2Int")
			?? throw new InvalidOperationException("UnityEngine.Vector2Int not found.");
		var cell = Activator.CreateInstance(cellType, 5, -3);

		Assert.False(PublishedCell(query, out _), "no scope publishes no cell");

		using ((IDisposable)enter.Invoke(null, [cell])!)
		{
			Assert.True(PublishedCell(query, out var published), "the dying building's own cell travels with the drops it spawns");
			Assert.Equal(cell, published);

			using (EnterScope("DamageBlockOrigin"))
			{
				Assert.False(
					PublishedCell(query, out _),
					"a nested classification scope is not the building-death scope — the marker is stamped only where the provenance was decided");
			}

			Assert.True(PublishedCell(query, out _), "leaving the nested scope restores the published cell");
		}

		Assert.False(PublishedCell(query, out _), "leaving the scope drops the cell with it");

		using ((IDisposable)enter.Invoke(null, [null])!)
		{
			Assert.True(PublishedCell(query, out var published), "the scope is open, so the drop still carries building-death provenance");
			Assert.Null(published); // a building that does not depend on its ground — no break can own its drops
		}
	}

	[Fact]
	public void OnlyTheReceivingBodyReportsCommittedPairSounds()
	{
		var patch = GameAssemblyHost.Adapter.GetType("CasualtiesUnknownOnline.GameAdapter.Patches.SoundPlayPatch", throwOnError: true)!;
		var capture = patch.GetMethod("IsOwnerPairSound", BindingFlags.NonPublic | BindingFlags.Static)!.CreateDelegate<Func<string, bool>>();
		Assert.False(capture("waterpour"));
		using (EnterScope("RemoteApply"))
		{
			Assert.False(capture("waterpour"));
			Assert.False(capture("batteryinsert"));
			using (EnterScope("RemoteIntentApply"))
			{
				Assert.True(capture("waterpour"));
				Assert.True(capture("combine"));
				Assert.True(capture("batteryinsert"));
				Assert.False(capture("switch"));
				Assert.False(capture("drop"));
				using (EnterScope("InternalReorder"))
				{
					Assert.False(capture("combine"));
				}
				using (EnterScope("RemoteApply"))
				{
					Assert.False(capture("waterpour"));
					Assert.False(capture("batteryinsert"));
				}
			}
			Assert.False(capture("combine"));
		}
	}

	private static bool PublishedCell(MethodInfo query, out object? cell)
	{
		var arguments = new object?[] { null };
		var answered = (bool)query.Invoke(null, arguments)!;
		cell = arguments[0];
		return answered;
	}

	private static IDisposable EnterScope(string origin) =>
		(IDisposable)Enter.Invoke(null, [OriginValue(origin)])!;

	private static object OriginValue(string origin) => Enum.Parse(Origin, origin);

	private static bool Replayed(PropertyInfo query) => (bool)query.GetValue(null)!;

	private static string CurrentOriginName() => Current.GetValue(null)!.ToString()!;
}
