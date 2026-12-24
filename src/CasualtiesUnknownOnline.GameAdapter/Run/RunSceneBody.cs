using CasualtiesUnknownOnline.GameAdapter.Character;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Session;
using Microsoft.Extensions.Logging;
using UnityEngine.SceneManagement;

namespace CasualtiesUnknownOnline.GameAdapter.Run;

/// <summary>Tracks the native body across world changes and publishes its restored spawn position.</summary>
internal sealed class RunSceneBody(ISessionControl session, CharacterDataSync characters, ILogger<RunCoordinator> log)
{
	private bool _fingerprintLogged;

	internal Body? Current { get; private set; }

	internal void ResetFingerprint()
	{
		_fingerprintLogged = false;
	}

	internal void RefreshIfMissing(bool inWorld)
	{
		// Unity's null check also catches the old body destroyed by a scene reload.
		if (inWorld && Current == null)
		{
			Current = PlayerCamera.main!.body;
		}
	}

	internal void Transition(bool inWorld)
	{
		if (inWorld && !_fingerprintLogged)
		{
			_fingerprintLogged = true;
			WorldFingerprintLog.Log(log);
		}

		var previous = Current;
		Current = inWorld ? PlayerCamera.main!.body : null;
		if (!inWorld && previous != null)
		{
			characters.NotifyBodyLeft(previous);
		}

		if (inWorld && Current != null)
		{
			// The host builds its clone from the first reported position. Restore before that report.
			characters.ApplyPendingPositionOnly(Current);
		}
	}

	internal void Report(bool inWorld)
	{
		var position = inWorld && Current != null
			? new NetVector2(Current.transform.position.x, Current.transform.position.y)
			: (NetVector2?)null;
		session.ReportSceneState(inWorld ? SceneStateType.InWorld : SceneStateType.InMenu,
			SceneManager.GetActiveScene().name, position);
	}
}
