using ProtoBuf;

namespace CasualtiesUnknownOnline.Runtime.Protocol.Messages;

[ProtoContract]
public sealed class GuardSpawnSettingsMsg
{
	[ProtoMember(1)]
	public bool NoMelee { get; set; }

	/// <summary>Null leaves the native random start. A value preserves the door's configured delay.</summary>
	[ProtoMember(2)]
	public float? FirstShotDelay { get; set; }
}
