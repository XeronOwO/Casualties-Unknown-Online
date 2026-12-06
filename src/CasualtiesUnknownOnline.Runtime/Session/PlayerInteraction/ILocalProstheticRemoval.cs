using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

/// <summary>Optional native port implemented by the local body reader. A non-null action pins that
/// body and its fitted prosthesis until the host grants the already-checked action. Merely checking
/// never mutates the body. Invoking the action may refuse if the same local target is no longer valid.
/// </summary>
public interface ILocalProstheticRemoval
{
	Func<IReadOnlyList<CharacterLimbMsg>?>? CheckProstheticRemoval(int limbIndex);
}
