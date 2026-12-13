using System.Collections.Generic;
using System.Linq;

namespace CasualtiesUnknownOnline.Runtime.Data;

/// <summary>
/// The item state language's tree operations: resolve, replace, merge, insert and remove,
/// over immutable values. Every edit returns the new root and leaves the old tree alone,
/// which is what lets a command apply several changes and bind them once.
///
/// <para>
/// The path must EXIST for every operation, as it does in Minecraft: <c>set</c> replaces
/// a value, it does not create a key (a merge is how keys are added), and <c>remove</c>
/// deletes a node. The only path that may be empty is the document root — <c>get</c>
/// prints it and <c>merge</c> merges into it. The console refuses root replacement,
/// while the tree accepts it to support a root merge.
/// </para>
/// </summary>
public static class SnbtTree
{
	/// <summary>Resolves one path to the value it addresses.</summary>
	public static bool TryResolve(SnbtValue root, NbtPath path, out SnbtValue value, out string? error)
	{
		var resolved = TryResolveDetailed(root, path, out value, out var issue);
		error = issue?.Text;
		return resolved;
	}

	internal static bool TryResolveDetailed(SnbtValue root, NbtPath path, out SnbtValue value, out SnbtTreeIssue? error)
	{
		value = SnbtCompound.Empty;
		error = null;
		var node = root;
		for (var at = 0; at < path.Segments.Count; at++)
		{
			if (!TryStep(node, path, at, setting: false, out node, out _, out error))
			{
				return false;
			}
		}

		value = node;
		return true;
	}

	/// <summary>Replaces the value at an existing path.</summary>
	public static bool TrySet(SnbtValue root, NbtPath path, SnbtValue replacement, out SnbtValue updated, out string? error)
	{
		var applied = TrySetDetailed(root, path, replacement, out updated, out var issue);
		error = issue?.Text;
		return applied;
	}

	internal static bool TrySetDetailed(SnbtValue root, NbtPath path, SnbtValue replacement, out SnbtValue updated, out SnbtTreeIssue? error)
	{
		if (path.IsRoot)
		{
			updated = replacement;
			error = null;
			return true;
		}

		return TryEdit(root, path, 0, replacement, out updated, out _, out error);
	}

	/// <summary>
	/// Merges a compound into the compound at an existing path. The merge is SHALLOW, as
	/// Minecraft's is: a key it names is replaced whole, and a nested field is changed
	/// with <c>modify — merge</c> at that field's own path.
	/// </summary>
	public static bool TryMerge(SnbtValue root, NbtPath path, SnbtCompound merge, out SnbtValue updated, out string? error)
	{
		var applied = TryMergeDetailed(root, path, merge, out updated, out var issue);
		error = issue?.Text;
		return applied;
	}

	internal static bool TryMergeDetailed(SnbtValue root, NbtPath path, SnbtCompound merge, out SnbtValue updated, out SnbtTreeIssue? error)
	{
		updated = root;
		if (!TryResolveDetailed(root, path, out var target, out error))
		{
			return false;
		}

		if (target is not SnbtCompound compound)
		{
			error = new SnbtTreeIssue.MergeTarget(path.Text, target);
			return false;
		}

		var merged = compound;
		foreach (var entry in merge.Entries)
		{
			merged = merged.With(entry.Key, entry.Value);
		}

		return TrySetDetailed(root, path, merged, out updated, out error);
	}

	/// <summary>
	/// Inserts <paramref name="item"/> into the list at an existing path, at
	/// <paramref name="index"/> (0..count). Append and prepend are this operation with the
	/// index the verb chose, so one rule decides what an insert means.
	/// </summary>
	public static bool TryInsert(SnbtValue root, NbtPath path, int index, SnbtValue item, out SnbtValue updated, out string? error)
	{
		var applied = TryInsertDetailed(root, path, index, item, out updated, out var issue);
		error = issue?.Text;
		return applied;
	}

	internal static bool TryInsertDetailed(SnbtValue root, NbtPath path, int index, SnbtValue item, out SnbtValue updated, out SnbtTreeIssue? error)
	{
		updated = root;
		if (!TryResolveDetailed(root, path, out var target, out error))
		{
			return false;
		}

		if (target is not SnbtList list)
		{
			error = new SnbtTreeIssue.InsertTarget(path.Text, target);
			return false;
		}

		if (index < 0 || index > list.Items.Count)
		{
			error = new SnbtTreeIssue.InvalidInsert(path.Text, list.Items.Count, index);
			return false;
		}

		var items = new List<SnbtValue>(list.Items.Count + 1);
		for (var i = 0; i < list.Items.Count; i++)
		{
			if (i == index)
			{
				items.Add(item);
			}

			items.Add(list.Items[i]);
		}

		if (index == list.Items.Count)
		{
			items.Add(item);
		}

		return TrySetDetailed(root, path, new SnbtList(items), out updated, out error);
	}

	/// <summary>Removes the node at an existing path and reports it, so an answer can print what went.</summary>
	public static bool TryRemove(SnbtValue root, NbtPath path, out SnbtValue updated, out SnbtValue removed, out string? error)
	{
		var applied = TryRemoveDetailed(root, path, out updated, out removed, out var issue);
		error = issue?.Text;
		return applied;
	}

	internal static bool TryRemoveDetailed(SnbtValue root, NbtPath path, out SnbtValue updated, out SnbtValue removed, out SnbtTreeIssue? error)
	{
		updated = root;
		removed = SnbtCompound.Empty;
		if (path.IsRoot)
		{
			error = new SnbtTreeIssue.RemoveRoot();
			return false;
		}

		return TryEdit(root, path, 0, null, out updated, out removed, out error);
	}

	/// <summary>
	/// The give verb's state overlay: compounds overlay recursively, everything else
	/// replaces. Different from <see cref="TryMerge"/> on purpose — a give has no document
	/// to start from, so the operator names only what should differ from the prefab's
	/// capture, while a merge edits a document they just read.
	/// </summary>
	public static SnbtValue Overlay(SnbtValue target, SnbtValue overlay)
	{
		if (target is not SnbtCompound compound || overlay is not SnbtCompound patch)
		{
			return overlay;
		}

		var result = compound;
		foreach (var entry in patch.Entries)
		{
			result = result.TryGet(entry.Key, out var existing)
				? result.With(entry.Key, Overlay(existing, entry.Value))
				: result.With(entry.Key, entry.Value);
		}

		return result;
	}

	private static bool TryStep(SnbtValue node, NbtPath path, int at, bool setting, out SnbtValue child, out int resolvedIndex, out SnbtTreeIssue? error)
	{
		child = SnbtCompound.Empty;
		resolvedIndex = -1;
		error = null;
		switch (path.Segments[at])
		{
			case NbtPathKey key:
				if (node is not SnbtCompound compound)
				{
					error = new SnbtTreeIssue.NeedsCompound(Parent(path, at), key.Key, node);
					return false;
				}

				if (!compound.TryGet(key.Key, out child))
				{
					var keys = string.Join(", ", compound.Entries.Select(entry => entry.Key));
					error = new SnbtTreeIssue.MissingKey(Parent(path, at), key.Key, keys, setting);
					return false;
				}

				return true;

			case NbtPathIndex index:
				if (node is not SnbtList list)
				{
					error = new SnbtTreeIssue.NeedsList(Parent(path, at), index.Index, node);
					return false;
				}

				resolvedIndex = index.Index < 0 ? list.Items.Count + index.Index : index.Index;
				if (resolvedIndex < 0 || resolvedIndex >= list.Items.Count)
				{
					error = new SnbtTreeIssue.InvalidIndex(Parent(path, at), list.Items.Count, index.Index);
					return false;
				}

				child = list.Items[resolvedIndex];
				return true;

			default:
				error = new SnbtTreeIssue.Unsupported();
				return false;
		}
	}

	/// <summary>Resolve once per segment, then rebuild only the edited branch. A null replacement removes the leaf.</summary>
	private static bool TryEdit(SnbtValue node, NbtPath path, int at, SnbtValue? replacement, out SnbtValue updated, out SnbtValue previous, out SnbtTreeIssue? error)
	{
		updated = node;
		previous = SnbtCompound.Empty;
		if (!TryStep(node, path, at, replacement is not null, out var child, out var index, out error))
		{
			return false;
		}

		if (at == path.Segments.Count - 1)
		{
			previous = child;
		}
		else if (!TryEdit(child, path, at + 1, replacement, out replacement, out previous, out error))
		{
			return false;
		}

		if (path.Segments[at] is NbtPathKey key)
		{
			var compound = (SnbtCompound)node;
			updated = replacement is null ? compound.Without(key.Key) : compound.With(key.Key, replacement);
			return true;
		}

		List<SnbtValue> items = [.. ((SnbtList)node).Items];
		if (replacement is null)
		{
			items.RemoveAt(index);
		}
		else
		{
			items[index] = replacement;
		}

		updated = new SnbtList(items);
		return true;
	}

	private static string Parent(NbtPath path, int at) => at == 0 ? "" : new NbtPath([.. path.Segments.Take(at)]).Text;
}
