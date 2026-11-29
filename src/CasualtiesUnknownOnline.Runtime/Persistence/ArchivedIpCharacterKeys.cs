using System.Collections.Generic;

namespace CasualtiesUnknownOnline.Runtime.Persistence;

/// <summary>IP-direct names the archive disambiguated, including rows already handed over.</summary>
internal sealed class ArchivedIpCharacterKeys
{
	private readonly Dictionary<string, string> _baseByKey = [];
	private readonly HashSet<string> _qualifiedNames = [];

	internal ArchivedIpCharacterKeys(IReadOnlyList<SavedCharacter> characters)
	{
		foreach (var character in characters)
		{
			if (!PlayerKey.TryGetClientBaseKey(character.PlayerKey, out var baseKey))
			{
				continue;
			}

			// An ordinary display name can end in the same pattern as a client digest.
			// Prefer the recorded name when the archive has one.
			var recordedBase = string.IsNullOrWhiteSpace(character.DisplayName)
				? baseKey : PlayerKey.ForDisplayName(character.DisplayName);
			_baseByKey[character.PlayerKey] = recordedBase;
			if (recordedBase == baseKey)
			{
				_qualifiedNames.Add(baseKey);
			}
		}
	}

	internal bool RequiresClientKey(string baseKey) => _qualifiedNames.Contains(baseKey);

	internal bool MatchesBaseKey(string storedKey, string baseKey) =>
		!_baseByKey.TryGetValue(storedKey, out var storedBase) || storedBase == baseKey;
}
