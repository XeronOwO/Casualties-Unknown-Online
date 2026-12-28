using System.Collections.Generic;
using ProtoBuf;

namespace CasualtiesUnknownOnline.Runtime.Protocol.Messages;

/// <summary>The host sends one recipient's facts. Only the reader sends pending operations.</summary>
[ProtoContract]
public sealed class RecipeUnlockSnapshotMsg
{
	[ProtoMember(1)]
	public List<int> RecipeIndexes { get; set; } = [];

	[ProtoMember(2)]
	public ulong RunEpoch { get; set; }

	[ProtoMember(3)]
	public List<int> PrivateRecipeIndexes { get; set; } = [];

	[ProtoMember(4)]
	public List<int> MadeBeforeIndexes { get; set; } = [];

	[ProtoMember(5)]
	public List<RecipeUnlockMsg> Pending { get; set; } = [];
}
