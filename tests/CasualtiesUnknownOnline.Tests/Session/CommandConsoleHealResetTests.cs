using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.Configuration;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Localization;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.CharacterData;
using CasualtiesUnknownOnline.Runtime.Session.Commands;
using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Xunit;
using static CasualtiesUnknownOnline.Tests.Session.CommandConsoleTestSession;

namespace CasualtiesUnknownOnline.Tests.Session;

/// <summary>
/// The <c>/heal</c> cheat verb's HOST half through the real console, the real composition root and
/// the real wire handlers: the selector verdict, the body reset on the client that owns the body,
/// the answer that names what happened, and the refusals. The member half (the two-sided cheat
/// check and the request/answer path) is <see cref="CommandConsoleMemberHealResetTests"/>'s.
///
/// <para>
/// The body seam is the suite's own fixture (<see cref="FakeLocalBodyReset"/>): a test host has no
/// game scene, and the game's live <c>Body</c> —the fields, the limb GameObjects, the components —
/// is exactly what the adapter's implementation proves at acceptance. What these cases pin is the
/// control plane: whose body each target's reset runs on, the sentence the operator reads, and that
/// a refusal is answered instead of a "Sent" that hides a drop.
/// </para>
/// </summary>
[Trait("Category", "Integration")]
public class CommandConsoleHealResetTests
{
	[Theory]
	[InlineData("heal true", true)]
	[InlineData("heal @s false", false)]
	[InlineData("heal @a true", true)]
	public void NativeLimbChoiceReachesTheBodyOwner(string line, bool keepMissing)
	{
		var (host, _, reset) = CreateHealSession();
		SeedMember(host, conscious: true);
		var native = new NativeConsoleInput();
		native.Bind(host.Services.GetRequiredService<ICommandControl>());
		Assert.True(native.Execute(line.Split(' ')));
		Assert.Equal(keepMissing, reset.KeepMissingLimbs);
		Assert.Equal(line.Contains("@a") ? 2 : 1, reset.Resets);
	}

	[Fact]
	public void QuotedBooleanIsAPlayerAndABadTrailingFlagCannotApplyAReset()
	{
		var (host, _, reset) = CreateHealSession();
		SeedMember(host, conscious: true);
		((ISessionControl)host.Session).GetOrCreateMember(GuestId).DisplayName = "true";
		var console = host.Services.GetRequiredService<ICommandControl>();
		Assert.True(console.TryExecute("/heal @s nonsense"));
		Assert.Equal(0, reset.Resets);
		Assert.True(console.TryExecute("/heal \"true\""));
		Assert.Equal(1, reset.Resets);
		Assert.False(reset.KeepMissingLimbs);
		Assert.DoesNotContain(console.Lines, line => line.Kind == ConsoleLineKind.Success);
	}

	[Fact]
	public void HealAll_NamesBothPlayersAndTheOperatorOnTheReceivingClient()
	{
		var (host, guest, reset) = CreateHealSession();
		SeedMember(host, conscious: true);
		host.Steam.Personas[HostId] = "小满";
		((ISessionControl)host.Session).GetOrCreateMember(GuestId).DisplayName = "安 {1}";
		((ISessionControl)guest.Session).GetOrCreateMember(HostId).DisplayName = "小满";
		var console = host.Services.GetRequiredService<ICommandControl>();
		Assert.True(console.TryExecute("/heal @a"));
		Assert.Equal(2, reset.Resets);
		var applied = Assert.Single(console.Lines, line => line.Key == "heal.answer.reset_applied");
		SendApplied(guest, host, reset.LastInstructionId!.Value);
		var second = console.Lines[^1];
		var observed = guest.Services.GetRequiredService<ICommandControl>().Lines.Where(line => line.Kind == ConsoleLineKind.Observed).ToArray();
		Assert.Equal(2, observed.Length);
		host.Steam.Personas[HostId] = "Later";
		((ISessionControl)host.Session).GetOrCreateMember(GuestId).DisplayName = "Other";
		static string Chinese(string key) => LocalizationCatalog.Chinese[key];
		Assert.Equal("已为 小满 完成治疗。", applied.Render(Chinese(applied.Key!), Chinese));
		Assert.Equal("已为 安 {1} 完成治疗。", second.Render(Chinese(second.Key!), Chinese));
		Assert.Equal("小满：已为 小满 完成治疗。", observed[0].Render(Chinese(observed[0].Key!), Chinese));
		Assert.Equal("小满：已为 player-2001 完成治疗。", observed[1].Render(Chinese(observed[1].Key!), Chinese));
	}

	[Fact]
	public void Host_HealsItself_ResetsItsOwnBodyAndNamesTheRevive()
	{
		var (host, _, reset) = CreateHealSession();
		reset.Outcome = LocalBodyResetOutcome.AppliedNow(wasDead: true, restoredLimbs: 2, hollowCleared: true);

		var answer = Run(host, "/heal @s");

		// The answer is one line PER PART now (each rendered by the reader's catalogue), so the console prints the sentence and then each clause
		// as its own line. The intent of this test is that the operator still learns the body was revived, which is the clause part.
		var lines = host.Services.GetRequiredService<ICommandControl>().Lines;
		Assert.Contains(lines, line => line.Text.Contains("Fully healed player-1001."));
		Assert.Contains(lines, line => line.Text.Contains("The player was revived."));
		Assert.Equal(1, reset.Resets);
	}

	[Fact]
	public void Host_HealsAMember_InstructsThatClientsOwnBody()
	{
		var (host, guest, reset) = CreateHealSession();
		SeedMember(host, conscious: true);

		var answer = Run(host, "/heal @p[distance=1..]");

		Assert.DoesNotContain("heal command", answer);
		Assert.Equal(1, reset.Resets);
		SendApplied(guest, host, reset.LastInstructionId!.Value);
		var notice = Assert.Single(guest.Services.GetRequiredService<ICommandControl>().Lines, line => line.Kind == ConsoleLineKind.Observed);
		Assert.Equal("player-1001: Fully healed player-2001.", notice.Text);
		var reader = new LocalizationService(new MutableOptionsMonitor<LocalizationOptions>(new() { Language = "zh" }));
		Assert.Equal("player-1001：已为 player-2001 完成治疗。", notice.Render(reader.T(notice.Key!), reader.T));
	}

	[Fact]
	public void Host_HealsADeadMember_NamesTheReviveInTheAnswer()
	{
		var (host, guest, reset) = CreateHealSession();
		var dead = Snapshot(GuestId, conscious: false);
		dead.Health!.Alive = false;
		Characters(host).SaveCharacterData(GuestId, dead);

		var answer = Run(host, "/heal @p[distance=1..]");

		Assert.DoesNotContain("revive", answer);
		var state = HealState();
		state.Revived = true;
		state.RestoredLimbs = 2;
		state.HollowCleared = true;
		SendApplied(guest, host, reset.LastInstructionId!.Value, state);
		var result = Assert.Single(host.Services.GetRequiredService<ICommandControl>().Lines, l => l.Kind == ConsoleLineKind.Success);
		Assert.Equal("Fully healed player-2001. The player was revived. 2 severed limb(s) restored. The hollow is cleared.", result.Text);
	}

	[Fact]
	public void Host_HealsWhileTheMemberSwitchIsClosed_StillWorks()
	{
		var (host, _, reset) = CreateHealSession(memberCheatSwitch: false);
		SeedMember(host, conscious: true);

		var answer = Run(host, "/heal @p[distance=1..]");

		Assert.DoesNotContain("Sent", answer);
		Assert.Equal(1, reset.Resets);
	}

	/// <summary>
	/// The target list the console's selector expands is never empty here; the direct surface is
	/// what pins the guard a hand-built request also reaches, and the sentence names the target.
	/// </summary>
	[Fact]
	public void Host_HealsATargetOutsideTheWorld_IsRefusedByName()
	{
		var (host, _, reset) = CreateHealSession();

		var answer = host.Services.GetRequiredService<IHealResetControl>().Apply([9999], BodyOperation.Heal).Text;

		Assert.Equal("Refused for 9999: not in this world (left, or no snapshot yet).", answer);
		Assert.Equal(0, reset.Resets);
	}

	[Fact]
	public void Host_HealsNoTarget_IsRefusedByName()
	{
		var (host, _, reset) = CreateHealSession();

		var answer = host.Services.GetRequiredService<IHealResetControl>().Apply([], BodyOperation.Heal).Text;

		Assert.Equal("Refused: the request names no player.", answer);
		Assert.Equal(0, reset.Resets);
	}

	/// <summary>
	/// The dedupe and the aggregate sentence: a request that names the host and a member resets the
	/// host locally and instructs the member, and each target keeps its own clause. A repeated id is
	/// one reset, not two.
	/// </summary>
	[Fact]
	public void Host_HealsItsOwnBodyAndAMember_AnswersEachTargetOnce()
	{
		var (host, _, reset) = CreateHealSession();
		SeedMember(host, conscious: true);

		var answer = host.Services.GetRequiredService<IHealResetControl>().Apply([HostId, GuestId, GuestId], BodyOperation.Heal).Text;

		Assert.Contains("Reset 1001: full heal applied.", answer);
		Assert.DoesNotContain("2001", answer);
		Assert.Equal(2, reset.Resets);
	}

	[Theory]
	[InlineData(LocalBodyResetOutcome.RefusalReason.NoBody, "玩家尚未进入世界或仍在加载中。")]
	[InlineData(LocalBodyResetOutcome.RefusalReason.RestorePending, "角色数据正在恢复，请在读档完成后重试。")]
	[InlineData(LocalBodyResetOutcome.RefusalReason.NoScene, "当前没有可执行治疗的游戏场景。")]
	public void OnlyTheIssuerReadsWhyTheTargetCouldNotApplyTheHeal(
		LocalBodyResetOutcome.RefusalReason reason, string expected)
	{
		var (host, guest, reset) = CreateHealSession();
		SeedMember(host, conscious: true);
		reset.Outcome = LocalBodyResetOutcome.Refused(reason);

		var answer = Run(host, "/heal @p[distance=1..]");

		Assert.DoesNotContain("Sent", answer);
		Assert.DoesNotContain(guest.Services.GetRequiredService<ICommandControl>().Lines, line => line.Kind == ConsoleLineKind.Observed);
		static string Chinese(string key) => LocalizationCatalog.Chinese[key];
		var notice = host.Services.GetRequiredService<ICommandControl>().Lines[^1];
		Assert.Equal(ConsoleLineKind.Error, notice.Kind);
		Assert.Equal(expected, notice.Render(Chinese(notice.Key!), Chinese));

		Run(host, "/heal @s");
		Assert.Contains(host.Services.GetRequiredService<ICommandControl>().Lines,
			line => line.Key != null && line.Render(Chinese(line.Key), Chinese) == expected);
	}

	/// <summary>The old wiring's silence is the regression this case guards: a self target is reset, never a no-op behind a "Sent" line.</summary>
	[Fact]
	public void Host_HealSelf_IsNotTheOldItemRequestWire()
	{
		var (host, guest, reset) = CreateHealSession();
		SeedMember(host, conscious: true);
		var requests = new List<NetMsg>();
		host.Transport.MessageReceived += (_, frame) => requests.Add((NetMsg)frame[0]);

		var answer = Run(host, "/heal @s");

		Assert.DoesNotContain("Sent heal request", answer);
		Assert.DoesNotContain(NetMsg.PlayerHealRequest, requests);
		Assert.Equal(1, reset.Resets);
		Assert.DoesNotContain(guest.Services.GetRequiredService<ICommandControl>().Lines,
			line => line.Text.Contains("reset"));
	}

	[Fact]
	public void Host_HealsAnUnknownSelector_AddsNoMatchLine()
	{
		var (host, _, _) = CreateHealSession();

		var answer = Run(host, "/heal @z");

		Assert.Equal("No players match selector '@z'.", answer);
	}

	[Fact]
	public void Host_HealsItselfWhenSelectorIsOmitted()
	{
		var (host, _, reset) = CreateHealSession();

		var answer = Run(host, "/heal");

		Assert.Equal("Fully healed player-1001.", answer);
		Assert.Equal(1, reset.Resets);
	}

	/// <summary>The host's own reset needs no authority event: its own snapshot is written authoritatively already.</summary>
	[Fact]
	public void Host_SelfReset_AsksTheBodyWithNoInstructionId()
	{
		var (host, _, reset) = CreateHealSession();

		Run(host, "/heal @s");

		Assert.Null(reset.LastInstructionId);
	}

	/// <summary>
	/// The second operation of the family: <c>/kill</c> puts the host's own body at zero brain health through the adapter
	/// seam, exactly as the game's own console verb does, and the answer names the value it held. The reset seam is not
	/// touched - the operation is a parameter, not a second protocol.
	/// </summary>
	[Fact]
	public void Host_KillsItself_WritesZeroBrainHealthAndNamesTheValueItHeld()
	{
		var kill = new FakeLocalBodyKill { Outcome = LocalBodyKillOutcome.Killed(83.5f) };
		var (host, _, reset) = CreateHealSession(kill: kill);

		var answer = Run(host, "/kill @s");

		Assert.Equal(1, kill.Kills);
		Assert.Equal(0, reset.Resets);
		Assert.Equal("Killed player-1001.", answer);
	}

	/// <summary>
	/// A member target is never written by the host: it receives the instruction carrying the operation, and that
	/// client's own seam applies it. The shared fixture counting one kill is the target applying its own body, and the
	/// member's console prints no reset line for a kill.
	/// </summary>
	[Fact]
	public void Host_KillsAMember_InstructsThatClientsOwnBody()
	{
		var kill = new FakeLocalBodyKill();
		var (host, guest, reset) = CreateHealSession(kill: kill);
		SeedMember(host, conscious: true);

		var answer = Run(host, "/kill @p[distance=1..]");

		Assert.Equal("Killed player-2001.", answer);
		Assert.Equal(1, kill.Kills);
		Assert.Equal(0, reset.Resets);
		Assert.DoesNotContain(guest.Services.GetRequiredService<ICommandControl>().Lines,
			line => line.Text.Contains("reset"));
		Assert.Equal(0, host.Services.GetRequiredService<PlayerHealResetService>().PendingInstructionCount);
	}

	[Fact]
	public void AConfirmedResetGoesToTheOtherGuestOnceWithItsInventoryIntact()
	{
		var reset = new FakeLocalBodyReset();
		using var world = ItemSimWorld.Create(services => services.Replace(ServiceDescriptor.Singleton<ILocalBodyReset>(reset)));
		MarkInWorld(world.Host);
		world.SetInWorld(world.G1, true);
		world.SetInWorld(world.G2, true);
		var watcher = world.G2.Services.GetRequiredService<ICommandControl>();
		SeedMember(world.Host, conscious: true);
		var view = world.G2.Services.GetRequiredService<RemoteCharacterPresentationStore>();
		var before = Snapshot(GuestId, true, new CharacterItemMsg { ItemId = "cloth", InstanceId = 81 });
		before.Health!.BloodVolume = 53;
		Characters(world.G2).FireCharacterDataReceived(HostId, before);
		Assert.True(view.TryGet(GuestId, out var previous));
		world.Host.Services.GetRequiredService<IHealResetControl>().Apply([GuestId], BodyOperation.Heal);
		world.Driver.Tick(33);
		Assert.NotNull(reset.LastInstructionId);
		SendApplied(world.G1, world.Host, reset.LastInstructionId!.Value);
		world.Driver.Tick(33);
		Assert.Equal(0, world.ReceivedCount(world.G1, NetMsg.LimbStateEvent));
		Assert.Equal(1, world.ReceivedCount(world.G2, NetMsg.LimbStateEvent));
		Assert.Equal(1, world.ReceivedCount(world.G2, NetMsg.CommandFeedback));
		var result = Assert.Single(watcher.Lines, line => line.Kind == ConsoleLineKind.Observed);
		Assert.Equal("heal.answer.reset_applied", result.Key);
		Assert.True(view.TryGet(GuestId, out var shown));
		Assert.Equal(100f, shown.Health!.BloodVolume);
		Assert.Equal(53f, previous.Health!.BloodVolume);
		Assert.Equal(81UL, Assert.Single(shown.Items).InstanceId);
	}

	[Fact]
	public void OnlyAnAcceptedResetPublishesTheBodyAndItDoesNotAliasTheArchive()
	{
		var (host, guest, reset) = CreateHealSession();
		SeedMember(host, conscious: true);
		var events = new List<LimbStateEventMsg>();
		var vitals = host.Services.GetRequiredService<RemoteVitalsService>();
		Characters(host).LimbStateEventReceived += (_, body) => events.Add(body);
		Run(host, "/heal @p[distance=1..]");
		var id = reset.LastInstructionId!.Value;
		SendApplied(guest, host, id + 1);
		Assert.Empty(events);
		Assert.True(((ISessionControl)host.Session).TryGetMember(GuestId, out var member));
		Assert.Equal(0UL, member.HealInstructionId);
		SendApplied(guest, host, id);
		SendApplied(guest, host, id);
		Assert.Equal(id, member.HealInstructionId);
		var shown = Assert.Single(events);
		Assert.Equal(GuestId, shown.OwnerSteamId);
		Assert.True(vitals.TryGetMedical(GuestId, out var medical));
		Assert.Equal(100f, medical.BloodVolume);
		shown.Health!.BloodVolume = 5;
		shown.Limbs[0].BleedAmount = 12;
		var saved = Characters(host).GetSavedCharacter(GuestId)!;
		Assert.Equal(100f, saved.Health!.BloodVolume);
		Assert.Equal(0f, saved.Limbs[0].BleedAmount);
	}

	/// <summary>
	/// The bug of batch <c>20261018-x</c>: the reset's blood volume/bleeds cannot ride the ordinary
	/// character report (the store preserves the host's three continuous values), so the target's
	/// client sends them as the applied event and the host stores them through the authority path.
	/// The member's host-model blood starts negative exactly as the batch found it.
	/// </summary>
	[Fact]
	public void Host_HealsAMember_StoresTheAppliedResultThroughTheAuthorityPath()
	{
		var (host, guest, reset) = CreateHealSession();
		SeedMember(host, conscious: true);
		var before = Characters(host).GetSavedCharacter(GuestId)!;
		before.Health!.BloodVolume = -99.7f;
		before.Health.TotalBleedSpeed = 3.2f;
		before.Limbs.Add(new CharacterLimbMsg { Index = 0, BleedAmount = 0.7f });
		var revisionBefore = before.LocalRevision;

		Assert.DoesNotContain("Sent", Run(host, "/heal @p[distance=1..]"));
		Assert.NotNull(reset.LastInstructionId);
		SendApplied(guest, host, reset.LastInstructionId!.Value);

		var saved = Characters(host).GetSavedCharacter(GuestId)!;
		Assert.Equal(100f, saved.Health!.BloodVolume);
		Assert.Equal(0f, saved.Health.TotalBleedSpeed);
		Assert.All(saved.Limbs, limb => Assert.Equal(0f, limb.BleedAmount));
		Assert.True(saved.LocalRevision > revisionBefore, "the event's in-place merge must bump the clone's revision");
	}

	/// <summary>
	/// The plain report that follows a reset is unchanged: it still may not state the three owned
	/// values, so a report built before the reset (or one hostile to it) cannot lower the healed
	/// snapshot the event just wrote.
	/// </summary>
	[Fact]
	public void AnAppliedReset_IsNotRevertedByThePlainReportThatFollows()
	{
		var (host, guest, reset) = CreateHealSession();
		SeedMember(host, conscious: true);
		Characters(host).GetSavedCharacter(GuestId)!.Health!.BloodVolume = -99.7f;

		Run(host, "/heal @p[distance=1..]");
		SendApplied(guest, host, reset.LastInstructionId!.Value);
		SendPlainReport(guest, host, bloodVolume: -99.7f);

		Assert.Equal(100f, Characters(host).GetSavedCharacter(GuestId)!.Health!.BloodVolume);
	}

	[Fact]
	public void A_NonFiniteAppliedResult_IsRefusedWholeByNameAndTheSnapshotStays()
	{
		var storeLog = new RecordingLogger<CharacterDataStore>();
		var (host, guest, reset) = CreateHealSession(storeLog: storeLog);
		SeedMember(host, conscious: true);
		Characters(host).GetSavedCharacter(GuestId)!.Health!.BloodVolume = 42f;
		Run(host, "/heal @p[distance=1..]");

		var state = HealState();
		state.Health!.BloodVolume = float.NaN;
		SendApplied(guest, host, reset.LastInstructionId!.Value, state);

		Assert.Equal(42f, Characters(host).GetSavedCharacter(GuestId)!.Health!.BloodVolume);
		Assert.True(storeLog.HasError("health.BloodVolume"), "the refusal names the field");
		Assert.True(storeLog.HasError("previous snapshot stays"), "the refusal says the previous snapshot stands");
	}

	/// <summary>
	/// The authority anchor: a result writes only while the host has an instruction outstanding for
	/// that member. Without this, any member could heal itself on demand without the cheat switch or
	/// roster ever seeing it.
	/// </summary>
	[Fact]
	public void AnAppliedResultWithNoOutstandingInstruction_WritesNothing()
	{
		var serviceLog = new RecordingLogger<PlayerHealResetService>();
		var (host, guest, _) = CreateHealSession(serviceLog: serviceLog);
		SeedMember(host, conscious: true);
		Characters(host).GetSavedCharacter(GuestId)!.Health!.BloodVolume = 42f;

		SendApplied(guest, host, instructionId: 7);

		Assert.Equal(42f, Characters(host).GetSavedCharacter(GuestId)!.Health!.BloodVolume);
		Assert.Contains(serviceLog.Entries, entry => entry.Message.Contains("no outstanding instruction", StringComparison.Ordinal));
	}

	[Fact]
	public void AnAppliedResultNamingAnotherOwner_IsDropped()
	{
		var serviceLog = new RecordingLogger<PlayerHealResetService>();
		var (host, guest, reset) = CreateHealSession(serviceLog: serviceLog);
		SeedMember(host, conscious: true);
		Characters(host).GetSavedCharacter(GuestId)!.Health!.BloodVolume = 42f;
		Run(host, "/heal @p[distance=1..]");

		SendApplied(guest, host, reset.LastInstructionId!.Value, owner: HostId);

		Assert.Equal(42f, Characters(host).GetSavedCharacter(GuestId)!.Health!.BloodVolume);
		Assert.Contains(serviceLog.Entries, entry => entry.Message.Contains("claiming owner", StringComparison.Ordinal));
	}

	/// <summary>A result answering an older instruction (two heals landed before it arrived) is not the outstanding one and writes nothing.</summary>
	[Fact]
	public void AnAppliedResultForASupersededInstruction_WritesNothing()
	{
		var serviceLog = new RecordingLogger<PlayerHealResetService>();
		var (host, guest, reset) = CreateHealSession(serviceLog: serviceLog);
		SeedMember(host, conscious: true);
		Characters(host).GetSavedCharacter(GuestId)!.Health!.BloodVolume = 42f;

		Run(host, "/heal @p[distance=1..]");
		var first = reset.LastInstructionId!.Value;
		Run(host, "/heal @p[distance=1..]");
		var second = reset.LastInstructionId!.Value;
		Assert.NotEqual(first, second);

		SendApplied(guest, host, first);
		Assert.Equal(42f, Characters(host).GetSavedCharacter(GuestId)!.Health!.BloodVolume);

		SendApplied(guest, host, second);
		Assert.Equal(100f, Characters(host).GetSavedCharacter(GuestId)!.Health!.BloodVolume);
	}

	[Fact]
	public void AnAppliedResultPastTheInstructionLivenessBound_IsRefused()
	{
		var (host, guest, reset) = CreateHealSession();
		SeedMember(host, conscious: true);
		Characters(host).GetSavedCharacter(GuestId)!.Health!.BloodVolume = 42f;
		Run(host, "/heal @p[distance=1..]");

		host.Clock.Advance(60_000);
		SendApplied(guest, host, reset.LastInstructionId!.Value);

		Assert.Equal(42f, Characters(host).GetSavedCharacter(GuestId)!.Health!.BloodVolume);
	}

	/// <summary>
	/// The three values the host owns are bounded by the reset TABLE the host itself ordered, not by
	/// the member's word: a result claiming any other blood volume, total bleeding speed or limb bleed
	/// is refused whole by name. A refused result does not resolve the instruction (the target's next
	/// retry could still carry a usable one), so the healthy result is accepted afterwards.
	/// </summary>
	[Fact]
	public void AnAppliedResultClaimingValuesTheResetTableDoesNotWrite_IsRefusedWhole()
	{
		var storeLog = new RecordingLogger<CharacterDataStore>();
		var (host, guest, reset) = CreateHealSession(storeLog: storeLog);
		SeedMember(host, conscious: true);
		Characters(host).GetSavedCharacter(GuestId)!.Health!.BloodVolume = 42f;
		Run(host, "/heal @p[distance=1..]");
		var instructionId = reset.LastInstructionId!.Value;

		var tooMuchBlood = HealState();
		tooMuchBlood.Health!.BloodVolume = 200f;
		SendApplied(guest, host, instructionId, tooMuchBlood);
		Assert.Equal(42f, Characters(host).GetSavedCharacter(GuestId)!.Health!.BloodVolume);

		var bleeding = HealState();
		bleeding.Health!.TotalBleedSpeed = 2f;
		SendApplied(guest, host, instructionId, bleeding);
		Assert.Equal(42f, Characters(host).GetSavedCharacter(GuestId)!.Health!.BloodVolume);

		var limbBleed = HealState();
		limbBleed.Limbs[0].BleedAmount = 0.5f;
		SendApplied(guest, host, instructionId, limbBleed);
		Assert.Equal(42f, Characters(host).GetSavedCharacter(GuestId)!.Health!.BloodVolume);

		SendApplied(guest, host, instructionId);
		Assert.Equal(100f, Characters(host).GetSavedCharacter(GuestId)!.Health!.BloodVolume);
		Assert.True(storeLog.HasError("health.BloodVolume"), "the blood mismatch is named");
		Assert.True(storeLog.HasError("health.TotalBleedSpeed"), "the total-bleed mismatch is named");
		Assert.True(storeLog.HasError("limb 0.BleedAmount"), "the limb-bleed mismatch is named");
	}

	/// <summary>
	/// The host answers for a locally suppressed instruction instead of claiming it was sent, and
	/// records no outstanding instruction — so a later result cannot be accepted against a send that
	/// never happened.
	/// </summary>
	[Fact]
	public void AnInstructionTheTransportRefuses_IsAnsweredAndLeavesNoPendingReset()
	{
		var serviceLog = new RecordingLogger<PlayerHealResetService>();
		var (host, guest, reset) = CreateHealSession(serviceLog: serviceLog);
		SeedMember(host, conscious: true);
		Characters(host).GetSavedCharacter(GuestId)!.Health!.BloodVolume = 42f;
		host.Transport.Network.SetFaults(HostId, GuestId, new LinkFaults { Down = true });

		var answer = Run(host, "/heal @p[distance=1..]");

		host.Transport.Network.ClearFaults(HostId, GuestId);
		Assert.Contains("transport did not accept the reset instruction", answer);
		Assert.Equal(0, reset.Resets);
		Assert.Equal(0, host.Services.GetRequiredService<PlayerHealResetService>().PendingInstructionCount);
		SendApplied(guest, host, instructionId: 1);
		Assert.Equal(42f, Characters(host).GetSavedCharacter(GuestId)!.Health!.BloodVolume);
		Assert.Contains(serviceLog.Entries, entry => entry.Message.Contains("no outstanding instruction", StringComparison.Ordinal));
	}

	/// <summary>Every host case runs over the production root, the shared body fixture and the host-rules monitor the switch case varies.</summary>
	private static (TestNode Host, TestNode Guest, FakeLocalBodyReset Reset) CreateHealSession(
		bool memberCheatSwitch = false, bool announceRoster = true,
		RecordingLogger<CharacterDataStore>? storeLog = null,
		RecordingLogger<PlayerHealResetService>? serviceLog = null,
		FakeLocalBodyKill? kill = null)
	{
		var reset = new FakeLocalBodyReset();
		var rules = new MutableOptionsMonitor<HostRulesOptions>(
			new HostRulesOptions { AllowMemberCheatVerbs = memberCheatSwitch });
		var (host, guest) = CreateSession(
			services =>
			{
				services.Replace(ServiceDescriptor.Singleton<ILocalBodyReset>(reset));
				services.Replace(ServiceDescriptor.Singleton<ILocalBodyKill>(kill ?? new FakeLocalBodyKill()));
				services.Replace(ServiceDescriptor.Singleton<IOptionsMonitor<HostRulesOptions>>(rules));
				if (storeLog is not null)
				{
					services.Replace(ServiceDescriptor.Singleton<ILogger<CharacterDataStore>>(storeLog));
				}

				if (serviceLog is not null)
				{
					services.Replace(ServiceDescriptor.Singleton<ILogger<PlayerHealResetService>>(serviceLog));
				}
			},
			swallowHostToGuest: announceRoster ? null : NetMsg.CheatPermissions);
		// Production builds the console at startup; a test must too, before a wire instruction can
		// arrive, or the target's own notice has no subscriber to print it.
		_ = guest.Services.GetRequiredService<ICommandControl>();
		SeedHostEntities(host, GuestId, 5f);
		return (host, guest, reset);
	}

	/// <summary>The applied event the target's adapter sends after a succeeded version of the reset: full healthy body/limb state, stamped by its owner.</summary>
	private static HealResetAppliedMsg HealState() => new()
	{
		Health = new CharacterHealthMsg
		{
			Alive = true,
			Conscious = true,
			BrainHealth = 100f,
			BloodVolume = 100f,
			TotalBleedSpeed = 0f,
			Consciousness = 100f,
		},
		Limbs =
		[
			new CharacterLimbMsg { Index = 0, SkinHealth = 100f, MuscleHealth = 100f },
			new CharacterLimbMsg { Index = 1, SkinHealth = 100f, MuscleHealth = 100f },
			new CharacterLimbMsg { Index = 2, SkinHealth = 100f, MuscleHealth = 100f },
		],
	};

	internal static void SendApplied(TestNode guest, TestNode host, ulong instructionId, HealResetAppliedMsg? state = null, ulong? owner = null)
	{
		state ??= HealState();
		state.OwnerSteamId = owner ?? GuestId;
		state.InstructionId = instructionId;
		guest.Services.GetRequiredService<PacketSender>().Send(HostId, NetMsg.HealResetApplied, state);
		host.Update();
	}

	private static void SendPlainReport(TestNode guest, TestNode host, float bloodVolume)
	{
		var report = SnapshotWithLimbs(GuestId, conscious: true);
		report.Health!.BloodVolume = bloodVolume;
		guest.Services.GetRequiredService<PacketSender>().Send(HostId, NetMsg.CharacterData, report);
		host.Update();
	}

	private static void SeedMember(TestNode host, bool conscious)
	{
		Characters(host).SaveHostCharacterData(Snapshot(HostId, conscious: true));
		Characters(host).SaveCharacterData(GuestId, Snapshot(GuestId, conscious));
	}

	private static ICharacterDataControl Characters(TestNode node) =>
		node.Services.GetRequiredService<ICharacterDataControl>();

	/// <summary>Runs one console line and answers with the line it printed.</summary>
	private static string Run(TestNode node, string line)
	{
		var console = node.Services.GetRequiredService<ICommandControl>();
		Assert.True(console.TryExecute(line), $"'{line}' was not accepted by the console");
		return console.Lines[console.Lines.Count - 1].Text;
	}
}
