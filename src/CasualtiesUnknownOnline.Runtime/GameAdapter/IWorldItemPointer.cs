namespace CasualtiesUnknownOnline.Runtime.GameAdapter;

/// <summary>Routes the native item layer and its labels before CUO world gestures.</summary>
public interface IWorldItemPointer
{
	/// <summary>A right press on an item belongs to the game's drag, not the member menu. GUI origin is top left.</summary>
	bool IsWorldItemUnderPointer(float guiX, float guiY);

	/// <summary>Try one pickup, or consume an unavailable item or blocked UI press. False allows a ping. Screen origin is bottom left.</summary>
	bool ClaimMiddlePress(float screenX, float screenY);
}
