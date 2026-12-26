using System.Collections.Generic;
using ProtoBuf;

namespace CasualtiesUnknownOnline.Runtime.Configuration;

/// <summary>One complete set of Management rules, without local options or member records.</summary>
[ProtoContract]
internal sealed class ConfigurationProfileDocument
{
	[ProtoMember(1)]
	public int Version { get; set; }

	[ProtoMember(2)]
	public List<ConfigurationProfileEntry> Entries { get; } = [];
}
