using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Tests.Patching;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Items;

/// <summary>
/// The standing-item plan: one owner's carried rows (the fact table's recursive snapshot) read as the set
/// of local objects the data asks for (ticket <c>mod-cross-player-solid-food-semantics</c>, §6 step 2).
/// The plan is the pure half of the materializer — what the DATA says should exist — and this pins the
/// rules that decide it, because the scene half only ever creates what this hands over.
///
/// <para>
/// Reach: the plan's decisions over a given carried tree. Whether a real session then creates, updates and
/// retires the objects is the acceptance batch's row (§7), and the switch recipe is pinned as source shape
/// by <c>StandingItemGateTests</c>.
/// </para>
/// </summary>
[Trait("Category", "Integration")]
public class StandingItemPlanTests
{
	private static readonly Type Plan = GameAssemblyHost.Adapter
		.GetType("CasualtiesUnknownOnline.GameAdapter.Items.StandingItemPlan", throwOnError: true)!;

	private static readonly MethodInfo Build = Plan
		.GetMethod("Build", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
		?? throw new InvalidOperationException("StandingItemPlan.Build not found.");

	private static readonly MethodInfo ContainsMethod = Method("Contains");
	private static readonly MethodInfo RowMethod = Method("Row");
	private static readonly MethodInfo ParentOfMethod = Method("ParentOf");

	private static readonly MethodInfo BuildFromRows = Plan
		.GetMethod("BuildFromRows", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
		?? throw new InvalidOperationException("StandingItemPlan.BuildFromRows not found.");

	[Fact]
	public void ThePlan_ListsEveryCarriedRowParentsFirst()
	{
		var plan = PlanOf(11, Row(101, "trashbag", Row(102, "waterbottle", Row(103, "bandage")), Row(104, "bread")));

		// Parents before children: the materializer creates objects in this order, so an object's data
		// parent always exists as a row by the time its child is built.
		Assert.Equal(new ulong[] { 101, 102, 103, 104 }, Ids(plan));
		Assert.Equal(4, Count(plan));
		Assert.Equal(11UL, Owner(plan));
		Assert.Equal(0UL, ParentOf(plan, 101)); // a top-level row: a slot or a limb home
		Assert.Equal(101UL, ParentOf(plan, 102));
		Assert.Equal(102UL, ParentOf(plan, 103));
		Assert.Equal(101UL, ParentOf(plan, 104));
		Assert.True(Contains(plan, 103), "a nested row is a row of its own");
		Assert.Equal("bandage", RowOf(plan, 103).ItemId);
	}

	[Fact]
	public void ThePlan_SkipsAnUnboundRowButKeepsItsBoundContents()
	{
		// The starting-supply window: a container with no id yet whose content already has one. The
		// container cannot be addressed, so it is not incarnated — its content can, so it is, and it keeps
		// the nearest id-bearing row above it as its data parent.
		var plan = PlanOf(11, Row(0, "trashbag", Row(102, "waterbottle")));

		Assert.Equal(new ulong[] { 102 }, Ids(plan));
		Assert.False(Contains(plan, 0), "an id-less row is not addressable, so the data does not ask for an object");
		Assert.Equal(0UL, ParentOf(plan, 102));
	}

	[Fact]
	public void ThePlan_LeavesAWorldRowAndItsWholeSubtreeToTheWorldPath()
	{
		// The id moved into the world: the category ends, and the world path materializes that container
		// AND restores its contents as real children. Planning them here would put two objects on one id.
		var plan = PlanOf(11, id => id == 101, [Row(101, "trashbag", Row(102, "waterbottle"))]);

		Assert.Empty(Ids(plan));
		Assert.False(Contains(plan, 101));
		Assert.False(Contains(plan, 102));
	}

	[Fact]
	public void ThePlan_KeepsTheFirstPositionOfADuplicateIdAndNeverWalksItTwice()
	{
		// The captured tree has one row per item; a repeat is a corrupt capture, and recursing into it is
		// the one answer that cannot terminate.
		var plan = PlanOf(11, Row(101, "trashbag", Row(102, "bread")), Row(101, "trashbag", Row(103, "bandage")));

		Assert.Equal(new ulong[] { 101, 102 }, Ids(plan));
	}

	[Fact]
	public void ThePlan_WantsNothingFromAnEmptyTree()
	{
		var plan = PlanOf(11);

		Assert.Empty(Ids(plan));
		Assert.Equal(0, Count(plan));
		Assert.False(Contains(plan, 0));
	}

	[Fact]
	public void TheSwitchedPlan_TakesItsSetFromTheAuthority()
	{
		// The snapshot still lists a row the kernel does not carry (a stale fact-table entry) and omits one it does; the plan follows the
		// kernel.
		var snapshot = new[] { Row(201, "trashbag"), Row(202, "waterbottle") };
		var plan = PlanOfRows(11, snapshot, (201, 0UL), (203, 0UL));

		Assert.Equal(new ulong[] { 201 }, Ids(plan));
	}

	[Fact]
	public void TheSwitchedPlan_SkipsARowItCannotDescribe()
	{
		// 203 is carried by the kernel but absent from the snapshot: without a payload there is no object to build, and the fact table's next
		// fire brings it.
		var snapshot = new[] { Row(201, "trashbag") };
		var plan = PlanOfRows(11, snapshot, (201, 0UL), (203, 0UL));

		Assert.Equal(new ulong[] { 201 }, Ids(plan));
		Assert.False(Contains(plan, 203));
	}

	[Fact]
	public void AFullPackReadsItsSnapshotOnceAndKeepsTheFirstPayload()
	{
		var shells = Enumerable.Range(1, 60).Select(i => Row((ulong)i, "shell")).ToArray();
		var pack = Row(61, "belt", shells);
		var snapshot = new CountingSnapshot([pack, Row(1, "duplicate"), Row(62, "stale")]);
		var rows = shells.Select(s => (s.InstanceId, 61UL)).Append((61UL, 0UL)).ToArray();
		var plan = PlanOfRows(11, snapshot, rows);

		Assert.Equal(61, Count(plan));
		Assert.Equal(61UL, Ids(plan)[0]);
		Assert.Same(shells[0], RowOf(plan, 1));
		Assert.Same(shells[59], RowOf(plan, 60));
		Assert.False(Contains(plan, 62));
		Assert.Equal(1, snapshot.Walks);
	}

	private sealed class CountingSnapshot(CharacterItemMsg[] source) : IReadOnlyList<CharacterItemMsg>
	{
		internal int Walks { get; private set; }
		public int Count => source.Length;
		public CharacterItemMsg this[int index] => source[index];
		public IEnumerator<CharacterItemMsg> GetEnumerator()
		{
			Walks++;
			return ((IEnumerable<CharacterItemMsg>)source).GetEnumerator();
		}
		IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
	}

	[Fact]
	public void TheSwitchedPlan_FallsBackToTheSnapshotWhenTheKernelHasNoRow()
	{
		var snapshot = new[] { Row(301, "trashbag", Row(302, "waterbottle")) };
		var plan = PlanOfRows(11, snapshot);

		Assert.Equal(new ulong[] { 301, 302 }, Ids(plan));
		Assert.Equal(301UL, ParentOf(plan, 302));
	}

	private static CharacterItemMsg Row(ulong instanceId, string definitionId, params CharacterItemMsg[] contents) => new()
	{
		InstanceId = instanceId,
		ItemId = definitionId,
		Condition = 1f,
		Contents = [.. contents],
	};

	/// <summary>
	/// The switched path: the kernel's rows decide WHICH ids the owner has, the snapshot supplies the payload. These three cases are the
	/// whole contract of the switch — the authority wins, a row it names but the snapshot cannot describe is skipped, and an owner the
	/// kernel has no row for falls back to the snapshot walk (the frames a restore renders before the rows arrive).
	/// </summary>
	private static object PlanOfRows(ulong owner, IReadOnlyList<CharacterItemMsg> items, params (ulong Id, ulong Parent)[] rows)
	{
		var map = new Dictionary<ulong, ItemState>();
		foreach (var (id, parent) in rows)
		{
			var location = parent == 0
				? ItemLocation.Carried(new ActorId(owner))
				: ItemLocation.Contained(new ActorId(owner), parent);
			map[id] = new ItemState(new ItemIdentity(id, "casualties_unknown:widget"), 1, location);
		}

		return BuildFromRows.Invoke(null, [owner, items, (Func<ulong, bool>)(_ => false), map])!;
	}

	private static object PlanOf(ulong owner, params CharacterItemMsg[] items) => PlanOf(owner, null, items);

	private static object PlanOf(ulong owner, Func<ulong, bool>? isWorldRow, CharacterItemMsg[] items) =>
		Build.Invoke(null, [owner, items.ToList(), isWorldRow ?? (_ => false)])!;

	private static List<ulong> Ids(object plan) => ((IEnumerable)Property(plan, "Ids")).Cast<ulong>().ToList();

	private static int Count(object plan) => (int)Property(plan, "Count");

	private static ulong Owner(object plan) => (ulong)Property(plan, "Owner");

	private static ulong ParentOf(object plan, ulong instanceId) => (ulong)ParentOfMethod.Invoke(plan, [instanceId])!;

	private static CharacterItemMsg RowOf(object plan, ulong instanceId) =>
		(CharacterItemMsg)RowMethod.Invoke(plan, [instanceId])!;

	private static bool Contains(object plan, ulong instanceId) => (bool)ContainsMethod.Invoke(plan, [instanceId])!;

	private static object Property(object plan, string name) =>
		Plan.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(plan)
		?? throw new InvalidOperationException($"StandingItemPlan.{name} not found.");

	private static MethodInfo Method(string name) =>
		Plan.GetMethod(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
		?? throw new InvalidOperationException($"StandingItemPlan.{name} not found.");
}
