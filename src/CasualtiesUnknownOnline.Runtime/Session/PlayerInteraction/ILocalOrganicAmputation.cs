using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

/// <summary>A live proof pins one organic limb; it is never reconstructed from a saved body.</summary>
public interface ILocalOrganicAmputation
{
	Func<float, float?, IReadOnlyList<CharacterLimbMsg>?>? CheckOrganicAmputation(int limbIndex);
}
