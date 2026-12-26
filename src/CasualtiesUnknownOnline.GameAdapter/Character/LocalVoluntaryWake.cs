using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.GameAdapter.Run;
using CasualtiesUnknownOnline.Runtime.Localization;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.HostRules;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.GameAdapter.Character;

/// <summary>
/// Shared nap and early-wake permissions for the local player. The owner
/// records both voluntary nap variants and trader rest. Medication still
/// prevents early waking even when the player requested the nap.
/// </summary>
internal sealed class LocalVoluntaryWake(
	ISessionControl session,
	RunCoordinator run,
	IHostRules hostRules,
	AnnouncedHostRules announced,
	ILocalizationService localization,
	ILogger<LocalVoluntaryWake> log) : ILocalVoluntaryWake
{
	private readonly ISessionControl _session = session;
	private readonly RunCoordinator _run = run;
	private readonly IHostRules _hostRules = hostRules;
	private readonly AnnouncedHostRules _announced = announced;
	private readonly ILocalizationService _localization = localization;
	private readonly ILogger<LocalVoluntaryWake> _log = log;

	internal bool AllowsRiderNap(Body body) =>
		!_session.SessionActive || body != _run.LocalBody
		|| (_session.Role == SessionRole.Host
			? _hostRules.AllowSleepWhileRiding
			: _announced.Current?.AllowSleepWhileRiding == true);

	public LocalVoluntaryWakeResult Readiness()
	{
		if (!_session.SessionActive || !_session.LocalInWorld)
		{
			return LocalVoluntaryWakeResult.SessionInactive;
		}

		var body = _run.LocalBody;
		if (body == null) // Unity object — ==
		{
			return LocalVoluntaryWakeResult.NoBody;
		}

		var permission = _session.Role == SessionRole.Host
			? _hostRules.AllowVoluntaryWake
			: _announced.Current?.AllowVoluntaryWake == true;
		var voluntaryNap = body.GetComponent<LocalNapTracker>()?.VoluntaryNap == true;
		return LocalVoluntaryWakePolicy.Decide(
			hasBody: true,
			sleeping: body.sleeping,
			voluntaryNap: voluntaryNap,
			medicationSleep: body.GetComponent<SleepingPills>() != null,
			allowVoluntaryWake: permission);
	}

	public LocalVoluntaryWakeResult TryWake()
	{
		var result = Readiness();
		if (result != LocalVoluntaryWakeResult.Available)
		{
			if (result is LocalVoluntaryWakeResult.HostDisabled or LocalVoluntaryWakeResult.ForcedSleep)
			{
				PlayerCamera.main?.DoAlert(_localization.T(result == LocalVoluntaryWakeResult.HostDisabled
					? "sleep.wake_refused_host"
					: "sleep.wake_refused_forced"), false);
			}

			return result;
		}

		var body = _run.LocalBody;
		if (body == null || !body.sleeping) // Unity object — ==; recheck immediately before the native action
		{
			return body == null ? LocalVoluntaryWakeResult.NoBody : LocalVoluntaryWakeResult.NotSleeping;
		}

		body.WakeUp();
		_log.LogInformation("[Sleep] local player ended a voluntary nap early.");
		return LocalVoluntaryWakeResult.Woke;
	}
}
