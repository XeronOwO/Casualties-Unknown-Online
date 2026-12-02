namespace CasualtiesUnknownOnline.Runtime.GameAdapter;

/// <summary>
/// The consumer-facing half of the Game Adapter's integration lifecycle: the
/// plugin's synchronous service pump and the game's quit broadcast before scene
/// unload. The patch lifecycle itself — probe, install,
/// uninstall — is driven by <c>ICuoService</c> on the same adapter instance and
/// is deliberately NOT part of a port: no consumer resolves it, and a port
/// nobody resolves only forces an implementation on a build that lacks the
/// capability.
/// </summary>
public interface IGameIntegrationLifecycle
{
	/// <summary>Bound synchronous adapter scratch data to one service pump; no work survives the pump.</summary>
	void BeginServiceUpdate();

	/// <summary>Release the scratch data even when a service fails.</summary>
	void EndServiceUpdate();

	/// <summary>
	/// The game is quitting (Unity's OnApplicationQuit — broadcast before the
	/// scene unloads). The teardown must engage BEFORE the unload: the world
	/// items' OnDestroy then fires while the session still reads as alive, and
	/// reporting each as a player-operation destroy wiped the host's world
	/// copies (#191).
	/// </summary>
	void OnApplicationQuit();
}
