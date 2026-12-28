using ProtoBuf;

namespace CasualtiesUnknownOnline.Runtime.Protocol.Messages;

/// <summary>A mod rule in the host's absolute announcement. Local configuration is never included.</summary>
[ProtoContract]
internal sealed class ModRuleValueMsg
{
	internal const int MaxCount = 96;
	internal const int MaxName = 96;
	internal const int MaxValue = 512;

	[ProtoMember(1)]
	public string ModId { get; set; } = "";

	[ProtoMember(2)]
	public string Key { get; set; } = "";

	[ProtoMember(3)]
	public string Value { get; set; } = "";
}
