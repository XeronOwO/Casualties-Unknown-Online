namespace CasualtiesUnknownOnline.Abstractions;

/// <summary>Optional power behavior for equipment simulated by its carrier.</summary>
public interface IModItemPower
{
	/// <summary>Condition represents a refillable fuel supply. Does not apply to liquid stacks or sockets.</summary>
	bool UsesFuel { get; }

	/// <summary>The container recharges loose cells and devices with an installed battery in its direct contents.</summary>
	bool ChargesBatteries { get; }
}
