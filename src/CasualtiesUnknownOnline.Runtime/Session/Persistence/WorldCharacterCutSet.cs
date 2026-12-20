using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.Persistence;

namespace CasualtiesUnknownOnline.Runtime.Session.Persistence;

/// <summary>Verified character files, their live inventory owners, and any refused claims.</summary>
/// <param name="Characters">The character files this cut writes, one per distinct claimant key.</param>
/// <param name="Owners">The transport peer id each written file belongs to, keyed by the file's player key.</param>
/// <param name="NotCarried">One line per key the cut could not carry, with the players who share it.</param>
internal readonly record struct WorldCharacterCutSet(
	IReadOnlyList<SavedCharacter> Characters,
	IReadOnlyDictionary<string, ulong> Owners,
	IReadOnlyList<string> NotCarried);
