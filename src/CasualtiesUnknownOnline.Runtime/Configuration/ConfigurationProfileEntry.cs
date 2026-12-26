using ProtoBuf;

namespace CasualtiesUnknownOnline.Runtime.Configuration;

/// <summary>One rule in the same spelling and value grammar as /gamerule.</summary>
[ProtoContract]
internal sealed class ConfigurationProfileEntry
{
	[ProtoMember(1)]
	public string Name { get; set; } = "";

	[ProtoMember(2)]
	public string Value { get; set; } = "";
}
