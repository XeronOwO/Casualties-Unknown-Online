using CasualtiesUnknownOnline.GameAdapter.Character;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.GameAdapter;

/// <summary>Requests the ordinary host-owned carry stop when the carrier is no longer safe to carry.</summary>
internal sealed class CarrySafetyReleaseRequestor(GameAdapterDomains domains)
{
	private ulong _requestedFor;

	/// <summary>
	/// A carrier that falls, dies or loses consciousness cannot keep a piggyback/carry
	/// relation. Unknown remote health is deliberately not a release signal.
	/// </summary>
	internal void TryRequest(Body localBody)
	{
		var localSteamId = domains.Session.LocalSteamId;
		ulong carriedSteamId = 0;
		var unsafeCarry = false;

		if (domains.PlayerInteraction.TryGetCarried(localSteamId, out var carried))
		{
			carriedSteamId = carried;
			unsafeCarry = CarriedBodyReleasePolicy.ShouldReleaseLocal(localBody.alive, localBody.conscious, localBody.standing);
		}
		else if (domains.PlayerInteraction.TryGetCarrier(localSteamId, out var carrier)
			&& domains.CharacterDataSync.CloneData.TryGetValue(carrier, out var carrierData)
			&& carrierData.Health is { } carrierHealth)
		{
			carriedSteamId = localSteamId;
			unsafeCarry = CarriedBodyReleasePolicy.ShouldRelease(carrierHealth.Alive, carrierHealth.Conscious);
		}

		if (!unsafeCarry)
		{
			_requestedFor = 0;
			return;
		}

		if (_requestedFor == carriedSteamId || carriedSteamId == 0)
		{
			return;
		}

		_requestedFor = carriedSteamId;
		domains.Log.LogInformation("[Carry] requesting automatic release of {Carried}: carrier fell or lost consciousness.", carriedSteamId);
		domains.PlayerInteraction.SendCarryStopRequest(carriedSteamId);
	}
}
