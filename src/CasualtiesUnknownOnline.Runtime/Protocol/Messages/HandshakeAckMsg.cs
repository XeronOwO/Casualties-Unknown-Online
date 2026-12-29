using ProtoBuf;

namespace CasualtiesUnknownOnline.Runtime.Protocol.Messages;

/// <summary>Host → guest: handshake completion (acknowledges every handshake, even repeats).</summary>
[ProtoContract]
public sealed class HandshakeAckMsg
{
	[ProtoMember(1)]
	public int Protocol { get; set; }

	[ProtoMember(2)]
	public SceneStateMsg Scene { get; set; } = new();

	[ProtoMember(3)]
	public bool HasWorldParams { get; set; }

	/// <summary>IP-direct: the logical peer id the host assigned/observed for this
	/// guest. 0 in Steam mode. The guest adopts this as its local peer id so the
	/// entity self-activation matches the host's roster view.</summary>
	[ProtoMember(4)]
	public ulong AssignedPeerId { get; set; }

	/// <summary>The host's display name (custom in IP-direct mode, Steam persona otherwise).</summary>
	[ProtoMember(5)]
	public string DisplayName { get; set; } = "";

	/// <summary>True when <see cref="Color"/> carries the host's manually
	/// selected presentation color. False = the host uses the automatic palette.</summary>
	[ProtoMember(6)]
	public bool HasColor { get; set; }

	/// <summary>The host's selected RGBA marker color (only meaningful when
	/// <see cref="HasColor"/> is true).</summary>
	[ProtoMember(7)]
	public NetColorRgbaMsg Color { get; set; } = new();

	/// <summary>The host's game build (`UnityApplication.version`). With CuoBuild and
	/// SaveSchema this makes the pair's identity visible on BOTH sides, not only to
	/// the host that judged it (ticket `handshake-identity-and-refusal-report.md`).</summary>
	[ProtoMember(8)]
	public string GameBuild { get; set; } = "";

	/// <summary>The host's CUO build identity (`BuildIdentity.Of` the plugin assembly).</summary>
	[ProtoMember(9)]
	public string CuoBuild { get; set; } = "";

	/// <summary>The host's save/kernel archive schema (`SaveManifest.CurrentSchemaVersion`).</summary>
	[ProtoMember(10)]
	public int SaveSchema { get; set; }

	/// <summary>Connection generation for discarding late speech after rejoining.</summary>
	[ProtoMember(11)]
	public ulong VoiceLink { get; set; }
}
