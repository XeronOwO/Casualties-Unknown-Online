namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>
/// Every selected player receives Count copies with the same starting state.
/// <para>
/// <see cref="StateText"/> is the CANONICAL form of the state — the text a member sends and the
/// host re-parses against its own capture of the definition, so the parse that judges the values
/// happens on the side that creates the item, not on the side that asked. An empty text means
/// "the definition's own captured state"; the local client parses it too
/// (<see cref="ItemGiveParser.TryParseState"/>), so a malformed line is refused before it is
/// sent rather than after a round trip.
/// </para>
/// </summary>
internal sealed record ItemGiveRequest(
	string Selector,
	string DefinitionId,
	int Count,
	string StateText);
