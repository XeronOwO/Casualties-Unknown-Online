using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.Runtime.GameAdapter;

public interface ILocalTravel
{
	bool Apply(TravelInstructionMsg instruction);
	bool TryAdvance(int? target, out int layer);
}
