namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>
/// Shares IME key ownership between Update and every OnGUI pass in a frame.
/// </summary>
public sealed class ConsoleImeState
{
	private int? _endedFrame;
	private int? _enterFrame;

	/// <summary>The current composition string, or empty when no IME composition is active.</summary>
	public string Composition { get; private set; } = "";

	/// <summary>True while an IME composition is in progress.</summary>
	public bool IsComposing => Composition.Length > 0;

	public void Update(string? composition, int frame)
	{
		if (IsComposing && string.IsNullOrEmpty(composition))
		{
			_endedFrame = frame;
		}

		Composition = composition ?? "";
	}

	// The confirmation or cancellation key can arrive after the composition has cleared.
	// Committed text still has to reach the editor in that same frame.
	public bool ConsumesKey(int frame, bool enterOrEscape) => IsComposing || (enterOrEscape && _endedFrame == frame);

	// IMGUI can deliver Return before Update polls it. The claim survives a close or open in Clear().
	public bool TryClaimEnter(int frame)
	{
		if (_enterFrame == frame || ConsumesKey(frame, enterOrEscape: true))
		{
			return false;
		}

		_enterFrame = frame;
		return true;
	}

	public bool ShouldCloseOnEnter(int frame, string line) => string.IsNullOrWhiteSpace(line) && TryClaimEnter(frame);

	public void Clear()
	{
		Composition = "";
		_endedFrame = null;
	}
}
