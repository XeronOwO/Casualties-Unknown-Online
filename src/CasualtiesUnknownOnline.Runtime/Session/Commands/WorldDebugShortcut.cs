namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>Defer a toggle until key-up so a copy chord never blinks or opens the readout.</summary>
internal sealed class WorldDebugShortcut
{
	private bool _armed;
	private bool _copied;

	internal bool Visible { get; private set; }

	internal bool Step(bool active, bool canRead, bool pressed, bool held, bool released, bool copy)
	{
		if (!active || !canRead)
		{
			_armed = false;
			if (!active)
			{
				Visible = false;
			}

			return false;
		}

		if (pressed)
		{
			_armed = true;
			_copied = false;
		}

		if (held && _armed && copy)
		{
			_copied = true;
			return true;
		}

		if (released)
		{
			if (_armed && !_copied)
			{
				Visible = !Visible;
			}

			_armed = false;
		}

		return false;
	}
}
