using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.Runtime.Session.Mods;

/// <summary>
/// The narrow surface the session needs from the mod domain: the currently
/// discovered mods as wire infos, to fill the handshake (HandshakeMsg.Mods —
/// Phase 4 Mod API consistency check). Implemented by
/// <see cref="ModHandshakeListProvider"/>, which composes the discovery registry
/// with the content fingerprints, so each entry also says what its mod's
/// declaration MATERIALIZED. The session depends on this interface, never on the
/// registry itself — the same abstract-extraction pattern as the other control
/// surfaces (the dependency graph stays one-way).
/// </summary>
public interface IModListProvider
{
	/// <summary>Whether the first-frame discovery and content registration have finished.</summary>
	bool IsReady { get; }

	/// <summary>
	/// The discovered mods as handshake infos — id, version, network mode,
	/// permissions, the declared native binding, and the content fingerprint of the
	/// entries the mod registered (null = it registered none).
	/// </summary>
	List<ModInfoMsg> CurrentModInfos();
}
