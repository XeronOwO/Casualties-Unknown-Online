namespace CasualtiesUnknownOnline.Runtime.GameAdapter;

/// <summary>Confirmation belongs to a single session menu, not a saved identity or solo preference.</summary>
internal sealed class GuestCharacterChoice
{
	private int _confirmed = CharacterIndex.Unknown;

	internal bool IsConfirmed(int selected) => selected >= 0 && selected < CharacterIndex.Count && selected == _confirmed;

	internal bool Confirm(int selected, bool pickerVisible)
	{
		if (!pickerVisible || selected is < 0 or >= CharacterIndex.Count)
		{
			return false;
		}

		_confirmed = selected;
		return true;
	}

	internal bool NeedsPicker(int selected, bool tutorial, bool restoring)
	{
		if (!IsConfirmed(selected))
		{
			Reset();
		}

		return !tutorial && !restoring && !IsConfirmed(selected);
	}

	internal void OnEntry(bool loading)
	{
		if (loading)
		{
			Reset();
		}
	}

	internal void Reset() => _confirmed = CharacterIndex.Unknown;
}
