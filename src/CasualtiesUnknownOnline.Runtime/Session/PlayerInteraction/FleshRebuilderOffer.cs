using System.Collections.Generic;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.Runtime.Session.World;

namespace CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

/// <summary>A host-owned offer. None of the payment rows are supplied by the patient.</summary>
internal sealed record FleshRebuilderOffer(
	ulong Operator,
	ulong Patient,
	int HeadIndex,
	int PatientDeaths,
	WorldReportGeneration Generation,
	ExpectedRevision Tool,
	IReadOnlyList<ExpectedRevision> Load,
	ulong Rescuer = 0);
