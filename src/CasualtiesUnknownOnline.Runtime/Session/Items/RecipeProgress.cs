using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.Persistence;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.Runtime.Session.Items;

/// <summary>Host-owned recipe history for a world. Disconnected owners remain in the next cut.</summary>
internal sealed class RecipeProgress
{
	private readonly Dictionary<string, PersonalRecipes> _players = new(StringComparer.Ordinal);
	internal HashSet<int> Shared { get; } = [];

	internal PersonalRecipes? Personal(string[] keys, bool create)
	{
		// A verified link can change the preferred save key. Never merge two different profiles.
		string? owner = null;
		foreach (var key in keys)
		{
			if (PlayerKey.IsValid(key) && _players.ContainsKey(key))
			{
				if (owner is not null && owner != key)
				{
					return null;
				}

				owner = key;
			}
		}

		if (owner is not null)
		{
			return _players[owner];
		}

		if (!create || keys.FirstOrDefault() is not { } preferred || !PlayerKey.IsValid(preferred))
		{
			return null;
		}

		return _players[preferred] = new PersonalRecipes();
	}

	internal RecipeUnlockSnapshotMsg ForRecipient(ulong epoch, string[] keys)
	{
		var personal = Personal(keys, false);
		return new RecipeUnlockSnapshotMsg
		{
			RunEpoch = epoch,
			RecipeIndexes = [.. Shared.OrderBy(index => index)],
			PrivateRecipeIndexes = personal is null ? [] : [.. personal.Blueprints.OrderBy(index => index)],
			MadeBeforeIndexes = personal is null ? [] : [.. personal.MadeBefore.OrderBy(index => index)],
		};
	}

	internal SaveRecipeProgress Capture(string[]? localOwners = null) => new()
	{
		NativeOwner = localOwners?.FirstOrDefault(PlayerKey.IsValid),
		Shared = [.. Shared.OrderBy(index => index)],
		Players = _players.ToDictionary(pair => pair.Key, pair => Copy(pair.Value)),
	};

	internal void Restore(SaveRecipeProgress? saved)
	{
		Shared.Clear();
		_players.Clear();
		if (saved is null)
		{
			return;
		}

		Shared.UnionWith(saved.Shared.Where(index => index >= 0));
		foreach (var pair in saved.Players)
		{
			if (PlayerKey.IsValid(pair.Key) && pair.Value is not null)
			{
				_players.Add(pair.Key, Copy(pair.Value));
			}
		}
	}

	// The raw table is the saving host's local view. When another verified player opens
	// this world, project that player's history before handing the rows to the game.
	internal void BindNativeTable(SaveNativeRunFields fields, string[] keys)
	{
		var previous = fields.RecipeProgress.NativeOwner;
		if (previous is not null && keys.Contains(previous))
		{
			return;
		}

		var personal = Personal(keys, false);
		var original = previous is null ? null : Personal([previous], false);
		for (var i = 0; i < fields.Recipes.Count; i++)
		{
			var row = fields.Recipes[i];
			var learned = Shared.Contains(row.Index) || personal?.Blueprints.Contains(row.Index) == true;
			var wasPrivate = original?.Blueprints.Contains(row.Index) == true;
			fields.Recipes[i] = new SaveRecipeUnlockRow
			{
				Index = row.Index,
				MadeBefore = personal?.MadeBefore.Contains(row.Index) == true,
				IntValue = learned ? 0 : wasPrivate ? null : row.IntValue,
				SpecialKnown = row.SpecialKnown,
			};
		}
	}

	private static PersonalRecipes Copy(PersonalRecipes row) => new()
	{
		Blueprints = [.. row.Blueprints.Where(index => index >= 0)],
		MadeBefore = [.. row.MadeBefore.Where(index => index >= 0)],
	};
}
