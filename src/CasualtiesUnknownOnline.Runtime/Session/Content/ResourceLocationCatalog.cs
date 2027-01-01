using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.Content;

/// <summary>
/// The default resource-location catalog: merges every registered
/// <see cref="IResourceLocationSource"/> (built-in CUO ids, mod content, and
/// the Game Adapter's vanilla-content source) into one canonical-id-keyed view
/// and answers completion queries.
///
/// The merge is intentionally computed per call: sources are cheap
/// enumerations of already-loaded tables, the console only asks while a
/// resource argument is being typed, and a cached snapshot would need
/// invalidation for both late mod registration and the game's own late item
/// table. Duplicate canonical ids keep the first source's entry and are logged
/// at debug level (a real ownership conflict, not a crash).
///
/// The built-in ranks are this class's contract; every
/// <see cref="IResourceLocationMatchStage"/> is an optional extra rule ranked
/// after them, so the ranking can grow (pinyin today, a mod's own stage
/// tomorrow) without the catalog knowing what the extra rule is. The stages
/// given to the constructor are the framework's own (DI); the stages a mod
/// registers through <c>IModContext.ResourceCompletion</c> join the same
/// ranking behind them, in registration order.
///
/// A stage runs on the console's typing path, so a stage that throws is
/// isolated: the entry it was answering for counts as "no match" and the
/// remaining stages still run (logged at debug — this runs per keystroke).
/// </summary>
public sealed class ResourceLocationCatalog(
	IEnumerable<IResourceLocationSource> sources,
	IEnumerable<IResourceLocationMatchStage> matchStages,
	ModResourceCompletionStore modStages,
	ILogger<ResourceLocationCatalog> log) : IResourceLocationCatalog
{
	/// <summary>An extra stage ranks after the built-in 0-5, at this offset plus its registration index.</summary>
	private const int ExtraStageRankOffset = 6;

	private readonly IReadOnlyList<IResourceLocationSource> _sources = [.. sources];
	private readonly IReadOnlyList<IResourceLocationMatchStage> _matchStages = [.. matchStages];
	private readonly ModResourceCompletionStore _modStages = modStages;
	private readonly ILogger<ResourceLocationCatalog> _log = log;

	public IReadOnlyList<ResourceLocationEntry> Entries => Merge(null);

	// Some commands have a typed argument. Select its kind before merging
	// addresses so a registration of another kind cannot mask a valid name.
	internal IEnumerable<ResourceLocationEntry> Candidates(Func<ResourceLocationEntry, bool>? eligible)
	{
		foreach (var source in _sources)
		{
			foreach (var entry in source.Entries)
			{
				if (entry.Id == default)
				{
					_log.LogWarning(
						"[ContentId] {Source} contributed an entry with an uninitialised id — skipped.",
						source.GetType().Name);
					continue;
				}

				if (eligible is null || eligible(entry))
				{
					yield return entry;
				}
			}
		}
	}

	private IReadOnlyList<ResourceLocationEntry> Merge(Func<ResourceLocationEntry, bool>? eligible)
	{
		var merged = new Dictionary<ContentId, ResourceLocationEntry>();
		foreach (var entry in Candidates(eligible))
		{
			if (!merged.TryAdd(entry.Id, entry))
			{
				_log.LogDebug("[ContentId] duplicate resource entry {Id} — the first source wins.", entry.Id);
			}
		}

		return [.. merged.Values.OrderBy(entry => entry.Id)];
	}

	public IReadOnlyList<ResourceLocationEntry> Suggest(string prefix) => Suggest(prefix, null);

	/// <summary>Rank every eligible match. Only the menu limits the number of visible rows.</summary>
	internal IReadOnlyList<ResourceLocationEntry> Suggest(string prefix, Func<ResourceLocationEntry, bool>? eligible)
	{
		return SuggestFrom(prefix, Merge(eligible));
	}

	internal IReadOnlyList<ResourceLocationEntry> SuggestFrom(string prefix, IEnumerable<ResourceLocationEntry> entries)
	{
		var normalized = (prefix ?? string.Empty).Trim().ToLowerInvariant();
		if (normalized.Length == 0)
		{
			return [.. entries];
		}

		// One snapshot per query: a stage is third-party code and may register or
		// unregister while it is being asked, so the running query ranks the table
		// as it was when the query started.
		var modStages = _modStages.Stages;
		var separator = normalized.IndexOf(ContentId.Separator);
		var scope = separator < 0 ? null : normalized.Substring(0, separator);
		var fragment = normalized.Substring(separator + 1);
		var ranked = new List<(int Rank, ResourceLocationEntry Entry)>();
		foreach (var entry in entries)
		{
			if (scope is not null && scope != entry.Id.Namespace)
			{
				continue;
			}

			var rank = MatchRank(entry, normalized, fragment);
			if (rank < 0)
			{
				rank = MatchStageRank(entry, normalized, modStages);
			}

			if (rank >= 0)
			{
				ranked.Add((rank, entry));
			}
		}

		return
		[
			.. ranked
				.OrderBy(candidate => candidate.Rank)
				.ThenBy(candidate => candidate.Entry.Id)
				.Select(candidate => candidate.Entry)
		];
	}

	/// <summary>
	/// Prefer exact IDs, then prefixes. A fragment in the path outranks one in the localized name.
	/// The caller already restricted an explicitly qualified search to its namespace.
	/// </summary>
	private static int MatchRank(ResourceLocationEntry entry, string query, string fragment)
	{
		var canonical = entry.Id.ToString();
		if (string.Equals(canonical, query, StringComparison.Ordinal))
		{
			return 0;
		}

		if (canonical.StartsWith(query, StringComparison.Ordinal))
		{
			return 1;
		}

		var path = entry.Id.Path.IndexOf(fragment, StringComparison.Ordinal);
		if (path == 0)
		{
			return 2;
		}

		var label = (entry.DisplayName ?? string.Empty).IndexOf(fragment, StringComparison.OrdinalIgnoreCase);
		if (label == 0)
		{
			return 3;
		}

		if (path > 0)
		{
			return 4;
		}

		return label > 0 ? 5 : -1;
	}

	/// <summary>
	/// The extra stages, ranked after every built-in rank: the framework's own
	/// (constructor) stages first, then the mod stages, each group in
	/// registration order. A stage is consulted only for an entry the built-in
	/// ranks did not match, which is equivalent to ranking the stages after (a
	/// built-in match is always the better rank) and keeps a switched-off stage
	/// off the path of everything the catalog already matches.
	///
	/// The mod stages arrive as the snapshot the query took when it started, so a
	/// stage that registers or unregisters during the query cannot break it.
	/// </summary>
	private int MatchStageRank(
		ResourceLocationEntry entry,
		string normalizedPrefix,
		IReadOnlyList<IResourceLocationMatchStage> modStages)
	{
		var rank = ExtraStageRankOffset;
		foreach (var stage in _matchStages)
		{
			if (StageMatches(stage, entry, normalizedPrefix))
			{
				return rank;
			}

			rank++;
		}

		foreach (var stage in modStages)
		{
			if (StageMatches(stage, entry, normalizedPrefix))
			{
				return rank;
			}

			rank++;
		}

		return -1;
	}

	/// <summary>
	/// One stage's answer, isolated. A mod stage is third-party code running on
	/// the console's typing path, so a stage that throws counts as "no match"
	/// for this entry and the remaining stages still run; the failure is logged
	/// at debug because this is per keystroke per entry, where a warning would
	/// flood the log instead of informing anyone.
	/// </summary>
	private bool StageMatches(IResourceLocationMatchStage stage, ResourceLocationEntry entry, string normalizedPrefix)
	{
		try
		{
			return stage.Matches(entry, normalizedPrefix);
		}
		catch (Exception e)
		{
			_log.LogDebug(e, "[ContentId] match stage {Stage} threw for {Id} — treated as no match.",
				stage.GetType().Name, entry.Id);
			return false;
		}
	}
}
