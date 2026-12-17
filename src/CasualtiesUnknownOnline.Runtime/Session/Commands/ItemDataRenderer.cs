using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.Runtime.Data;
using CasualtiesUnknownOnline.Runtime.Localization;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>
/// The item-data verb's text form: the item's own state as the one data language, with the
/// location and the direct contents around it.
///
/// <para>
/// Pure — the command handler owns the session, the kernel and the document, this owns
/// what the player reads — so the wording of every line is pinned by unit tests instead of
/// by a live console. The state itself is written by <see cref="SnbtWriter"/>, never by a
/// second per-property formatter, so `/data get` prints exactly what `/data merge` and
/// `/data modify` accept.
/// </para>
/// </summary>
internal sealed class ItemDataRenderer(ILocalizationService localization, Func<ulong, string> playerName)
{
	private readonly ILocalizationService _localization = localization;

	/// <summary>One line per held item, in slot order. Only labels are translated; the document stays canonical.</summary>
	internal string List(string header, IReadOnlyList<ItemState> items, IReadOnlyList<SnbtValue> documents)
	{
		var builder = new StringBuilder(header);
		for (var i = 0; i < items.Count; i++)
		{
			builder.Append('\n').Append(ListLine(items[i], documents[i]));
		}

		return builder.ToString();
	}

	/// <summary>One item's line in a listing: its identity, where it sits, and its state in the canonical form.</summary>
	private string ListLine(ItemState item, SnbtValue document) =>
		$"#{item.Identity.InstanceId} {item.Identity.DefinitionId} [{Slot(item)}] {SnbtWriter.Write(document)}";

	/// <summary>
	/// The state of one item: where it is, the revision, the state document, and its
	/// direct contents by id (a nested item is read by its own id — contents are their own
	/// rows, not part of this document).
	/// </summary>
	internal string One(ItemState item, SnbtValue document, IReadOnlyList<ItemState> all)
	{
		var builder = new StringBuilder();
		builder.Append('#').Append(item.Identity.InstanceId)
			.Append(' ').Append(item.Identity.DefinitionId)
			.Append(" [").Append(LocationOf(item)).Append(']')
			.Append(' ').Append(_localization.Format("data.item.revision", item.Revision))
			.Append('\n').Append(SnbtWriter.Write(document));

		var contents = Children(item, all);
		if (contents.Count > 0)
		{
			builder.Append('\n').Append(_localization.Format("data.item.contents", contents.Count));
			foreach (var child in contents)
			{
				builder.Append(" #").Append(child.Identity.InstanceId).Append(' ').Append(child.Identity.DefinitionId);
			}
		}

		return builder.ToString();
	}

	/// <summary>One item and one resolved path: the value in the canonical form.</summary>
	internal static string PathLine(ItemState item, NbtPath path, SnbtValue value) =>
		$"#{item.Identity.InstanceId} {item.Identity.DefinitionId}: {path.Text} = {SnbtWriter.Write(value)}";

	/// <summary>One item whose path did not resolve: the item, the path and the resolver's reason.</summary>
	internal static string PathFailure(ItemState item, NbtPath path, string reason) =>
		$"#{item.Identity.InstanceId} {item.Identity.DefinitionId}: {path.Text} — {reason}";

	internal string PathError(SnbtTreeIssue issue) => issue switch
	{
		SnbtTreeIssue.MissingKey e => _localization.Format("data.tree.missing_key", Parent(e.Parent), e.Key,
			e.Keys.Length == 0 ? _localization.T("data.tree.no_keys") : e.Keys)
			+ (e.Setting ? _localization.T("data.tree.set_hint") : ""),
		SnbtTreeIssue.NeedsCompound e => _localization.Format("data.tree.needs_compound", Parent(e.Parent), Kind(e.Actual), e.Key),
		SnbtTreeIssue.NeedsList e => _localization.Format("data.tree.needs_list", Parent(e.Parent), Kind(e.Actual), e.Index),
		SnbtTreeIssue.InvalidIndex e => _localization.Format("data.tree.invalid_index", Parent(e.Parent), e.Count, e.Index),
		SnbtTreeIssue.InvalidInsert e => _localization.Format("data.tree.invalid_insert", Parent(e.Path), e.Count, e.Index),
		SnbtTreeIssue.MergeTarget e => _localization.Format("data.tree.merge_target", Parent(e.Path), Kind(e.Actual)),
		SnbtTreeIssue.InsertTarget e => _localization.Format("data.tree.insert_target", Parent(e.Path), Kind(e.Actual)),
		SnbtTreeIssue.RemoveRoot => _localization.T("data.tree.remove_root"),
		_ => _localization.T("data.tree.unsupported"),
	};

	private string Parent(string path) => path.Length == 0 ? _localization.T("data.tree.root") : $"'{path}'";

	internal string Kind(SnbtValue value) => value switch
	{
		SnbtBool => _localization.T("data.kind.bool"),
		SnbtCompound => _localization.T("data.kind.compound"),
		SnbtFloat => _localization.T("data.kind.number"),
		SnbtInteger => _localization.T("data.kind.integer"),
		SnbtList => _localization.T("data.kind.list"),
		SnbtString => _localization.T("data.kind.string"),
		_ => value.Kind,
	};

	/// <summary>
	/// One write command's answer: the item, one "path before -> after" clause per change,
	/// and the one consequence a condition at 0 carries. Kept here rather than built in the
	/// command so the exact wording is unit-pinned.
	/// </summary>
	internal string Wrote(CharacterItemMsg item, IReadOnlyList<string> changes, bool awaitingHost, string? note)
	{
		var builder = new StringBuilder();
		builder.Append('#').Append(item.InstanceId).Append(' ').Append(item.ItemId).Append(": ");
		for (var i = 0; i < changes.Count; i++)
		{
			if (i > 0)
			{
				builder.Append("; ");
			}

			builder.Append(changes[i]);
		}

		builder.Append(" — ").Append(awaitingHost
			? _localization.T("data.write.awaiting_host")
			: _localization.T("data.write.applied"));

		if (note is not null)
		{
			builder.Append(' ').Append(note);
		}

		return builder.ToString();
	}

	/// <summary>The item's own state as one line, for a log or an answer that already names the item.</summary>
	internal static string Document(SnbtValue document) => SnbtWriter.Write(document);

	/// <summary>The short form for a listing: which slot or limb of its owner the item sits in.</summary>
	private string Slot(ItemState item) => item.Location.Kind switch
	{
		ItemLocationKind.Carried when item.Data.SlotIndex >= 0 => _localization.Format("data.item.slot", item.Data.SlotIndex),
		ItemLocationKind.Carried => _localization.T("data.item.carried"),
		ItemLocationKind.Applied => _localization.Format("data.item.limb", item.Location.LimbIndex),
		_ => LocationOf(item),
	};

	/// <summary>The full form for one item: where it is, and whose it is when somebody owns it.</summary>
	internal string LocationOf(ItemState item) => item.Location.Kind switch
	{
		ItemLocationKind.Carried when item.Data.SlotIndex >= 0 =>
			_localization.Format("data.item.carried_slot", playerName(item.Location.Owner.Value), item.Data.SlotIndex),
		ItemLocationKind.Carried => _localization.Format("data.item.carried_by", playerName(item.Location.Owner.Value)),
		ItemLocationKind.Contained => _localization.Format("data.item.contained", item.Location.ParentItemId),
		ItemLocationKind.Applied => _localization.Format("data.item.applied", playerName(item.Location.Owner.Value), item.Location.LimbIndex),
		ItemLocationKind.World => _localization.Format("data.item.world", Number(item.Location.X), Number(item.Location.Y)),
		ItemLocationKind.Terminal => _localization.T("data.item.terminal"),
		_ => item.Location.Kind.ToString(),
	};

	/// <summary>The items the kernel records INSIDE this one, by the parent linkage.</summary>
	private static List<ItemState> Children(ItemState item, IReadOnlyList<ItemState> all)
	{
		var children = new List<ItemState>();
		foreach (var row in all)
		{
			if (row.Location.Kind == ItemLocationKind.Contained
				&& row.Location.ParentItemId == item.Identity.InstanceId)
			{
				children.Add(row);
			}
		}

		return children;
	}

	private static string Number(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);
}
