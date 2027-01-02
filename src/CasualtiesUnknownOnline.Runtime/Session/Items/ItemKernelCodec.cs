using System.Linq;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.Runtime.Session.Items;

/// <summary>
/// Pure conversions between kernel item state and the wire/save-shaped
/// character-item message. Kept separate from <see cref="ItemKernelAuthority"/>
/// so the authority stays under the architecture line gate.
/// </summary>
public static class ItemKernelCodec
{
	public static CharacterItemMsg ToCharacterItem(ItemState state) =>
		ToCharacterItem(state.Identity, state.Data);

	internal static CharacterItemMsg ToCharacterItem(ItemIdentity identity, ItemData data) =>
		new()
		{
			InstanceId = identity.InstanceId,
			ItemId = identity.DefinitionId,
			Condition = data.Condition,
			SlotIndex = data.SlotIndex,
			Favourited = data.Favourited,
			Label = string.IsNullOrEmpty(data.Label) ? null : data.Label,
			ColorSwatch = data.ColorSwatch,
			Liquids = [.. data.Liquids.Select(l => new LiquidStackMsg { LiquidId = l.LiquidId, Amount = l.Amount })],
			Components = [.. data.Components.Select(ToWireComponent)],
		};

	public static ItemData ToKernelData(CharacterItemMsg item) =>
		new(
			item.Condition,
			item.Favourited,
			item.SlotIndex,
			[.. item.Liquids.Select(l => new ItemLiquidStack(l.LiquidId, l.Amount))],
			[.. item.Components.Select(ToKernelComponent)],
			item.Label ?? "",
			item.ColorSwatch);

	internal static ComponentStateMsg ToWireComponent(ItemComponentState state) =>
		new()
		{
			TypeName = state.TypeName,
			Fields = [.. state.Fields.Select(f => new ComponentFieldMsg
			{
				Name = f.Name,
				Kind = (int)f.Kind,
				FloatValue = f.FloatValue,
				IntValue = f.IntValue,
				BoolValue = f.BoolValue,
				StringValue = f.StringValue,
				StringList = [.. f.StringList],
				FloatList = [.. f.FloatList],
			})],
		};

	internal static ItemComponentState ToKernelComponent(ComponentStateMsg state) =>
		new(
			state.TypeName,
			[.. state.Fields.Select(f => new ItemComponentField(
				f.Name,
				(ItemComponentFieldKind)f.Kind,
				f.FloatValue,
				f.IntValue,
				f.BoolValue,
				f.StringValue,
				[.. f.StringList])
			{
				FloatList = [.. f.FloatList],
			})]);
}
