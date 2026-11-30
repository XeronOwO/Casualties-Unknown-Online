using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.GameAdapter.Run;

/// <summary>
/// Preserves the native body across a followed descent. Multiple host invites and
/// entry reports may each carry a saved character. Applying those snapshots to the
/// surviving body would overwrite the new spawn and the inventory it already holds.
/// A true exit clears the saved identity. An explicit respawn still applies to it.
/// </summary>
internal sealed class DescentBodyPreservation
{
	/// <summary>The instance id of the local body that stood in the world when the descent was accepted; 0 = no follow.</summary>
	private int _bodyId;

	/// <summary>A descent was accepted on this body; it keeps its own live state.</summary>
	public void Note(int bodyId) => _bodyId = bodyId;

	/// <summary>The body is gone or the session ended — a later handback is an ordinary one.</summary>
	public void Clear() => _bodyId = 0;

	public bool ShouldIgnoreHandback(int localBodyId, CharacterDataMsg handback) =>
		_bodyId != 0 && localBodyId == _bodyId && !handback.Respawn;
}
