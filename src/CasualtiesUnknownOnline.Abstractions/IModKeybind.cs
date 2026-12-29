namespace CasualtiesUnknownOnline.Abstractions;

/// <summary>A local action in the game's Input tab. Read these values in the mod's Update callback.</summary>
[ApiStability(ApiStabilityLevel.Experimental)]
public interface IModKeybind
{
	/// <summary>Current Unity KeyCode name, including changes made in the controls menu.</summary>
	string KeyName { get; }

	/// <summary>True for the first frame of an accepted press.</summary>
	bool Pressed { get; }

	/// <summary>True from an accepted press until release or loss of keyboard ownership.</summary>
	bool Held { get; }
}
