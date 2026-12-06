using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.CharacterData;
using CasualtiesUnknownOnline.Runtime.Session.World;

namespace CasualtiesUnknownOnline.GameAdapter.World;

/// <summary>Reads cargo from the current native host body and accepted reports for this member entry.
/// The character store still owns the saved body; an old archive alone cannot authorize departure.</summary>
internal sealed class CargoTeamReadiness(
	ISessionControl session, Func<WorldGenerationMsg?> currentGeneration, ICharacterDataControl characters, Func<bool> localCargoReady)
{
	private readonly Dictionary<ulong, WorldGenerationMsg> _reported = [];

	internal void Bind()
	{
		characters.CharacterDataReceived += OnAcceptedReport;
		session.RemoteSceneChanged += OnSceneChanged;
		session.MemberRemoved += Forget;
		characters.SavedCharactersCleared += Reset;
	}

	internal void Unbind()
	{
		characters.CharacterDataReceived -= OnAcceptedReport;
		session.RemoteSceneChanged -= OnSceneChanged;
		session.MemberRemoved -= Forget;
		characters.SavedCharactersCleared -= Reset;
		Reset();
	}

	internal void Reset() => _reported.Clear();

	internal string? WaitingFor(IReadOnlyList<PodMember> members)
	{
		var names = members.Where(member => member.InWorld && member.Alive && !HasCargo(member.SteamId))
			.Select(member => member.Name).ToArray();
		return names.Length > 0 ? string.Join(", ", names) : null;
	}

	private bool HasCargo(ulong member)
	{
		if (member == session.LocalSteamId)
		{
			return localCargoReady() && characters.GetHostCharacterData() is { HasCargo: true } host
				&& IsCurrent(host.Generation, currentGeneration());
		}

		return _reported.TryGetValue(member, out var report) && IsCurrent(report, currentGeneration())
			&& characters.GetSavedCharacter(member) is { HasCargo: true } saved && IsCurrent(saved.Generation, report);
	}

	private void OnAcceptedReport(ulong member, CharacterDataMsg data)
	{
		if (session.Role != SessionRole.Host || !session.TryGetMember(member, out var entry)
			|| !entry.Handshaken || !entry.InWorld || !IsCurrent(data.Generation, currentGeneration()))
		{
			return;
		}

		if (data is { HasCargo: true, Generation: { } stamp })
		{
			_reported[member] = stamp;
		}
		else
		{
			Forget(member);
		}
	}

	private void OnSceneChanged(ulong member, bool inWorld) => Forget(member);

	private void Forget(ulong member) => _reported.Remove(member);

	private static bool IsCurrent(WorldGenerationMsg? report, WorldGenerationMsg? current) =>
		report is not null && current is not null && report.RunEpoch == current.RunEpoch && report.LayerIndex == current.LayerIndex;
}
