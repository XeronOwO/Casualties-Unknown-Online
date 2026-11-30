using System.Text.Json;
using System.Text.Json.Nodes;
using CasualtiesUnknownOnline.Runtime.Persistence;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Persistence;

public sealed class TraderSnapshotRowTests
{
	[Fact]
	public void Decode_TraderWithMissingCreditRefusesTheRow()
	{
		var row = EncodeTrader();
		Assert.True(row["trader"]!.AsObject().Remove("valueGiven"));

		Assert.Throws<JsonException>(() => row.Deserialize<SaveWorldTransientRow>(SaveArchiveJson.Options));
	}

	[Theory]
	[InlineData("moveTarget")]
	[InlineData("items")]
	[InlineData("bought")]
	public void Decode_IncompleteTraderPayloadIsUnusable(string property)
	{
		var row = EncodeTrader();
		using var complete = JsonDocument.Parse(row.ToJsonString());
		Assert.True(SaveTraderState.HasPayload(complete.RootElement));

		var trader = row["trader"]!.AsObject();
		Assert.True(property == "bought"
			? trader["items"]![0]!.AsObject().Remove(property)
			: trader.Remove(property));

		using var incomplete = JsonDocument.Parse(row.ToJsonString());
		Assert.False(SaveTraderState.HasPayload(incomplete.RootElement));
	}

	private static JsonNode EncodeTrader() => JsonNode.Parse(SaveArchiveJson.Serialize(
		SaveWorldTransientRow.OfTrader(new SaveTraderState
		{
			ValueGiven = 30,
			Items = [new() { Id = "trowel", Value = 10 }],
		})))!;
}
