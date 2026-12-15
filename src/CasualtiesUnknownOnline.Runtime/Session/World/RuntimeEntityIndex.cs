using System.Collections.Generic;

namespace CasualtiesUnknownOnline.Runtime.Session.World;

/// <summary>One local copy per creation in the current scene. An old copy's death cannot retire its replacement.</summary>
internal sealed class RuntimeEntityIndex<T> where T : class
{
	private readonly Dictionary<RuntimeEntityKey, T> _copies = [];

	internal int Count => _copies.Count;
	internal Dictionary<RuntimeEntityKey, T>.ValueCollection Copies => _copies.Values;

	internal T? Find(RuntimeEntityKey key) => _copies.TryGetValue(key, out var copy) ? copy : null;

	internal void Track(RuntimeEntityKey key, T copy) => _copies[key] = copy;

	internal bool Retire(RuntimeEntityKey key, T copy)
	{
		if (!_copies.TryGetValue(key, out var current))
		{
			// A trap or enemy can be materialized by another domain before the creation snapshot.
			return true;
		}

		return ReferenceEquals(current, copy) && _copies.Remove(key);
	}

	internal void Clear() => _copies.Clear();
}
