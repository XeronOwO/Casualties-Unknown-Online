using System;

namespace CasualtiesUnknownOnline.Runtime.GameAdapter;

/// <summary>Keep a host's session and its world baseline alive through the menu-return save.</summary>
public interface IHostRoomClose
{
	/// <summary>True if the frame-end leave owns the disconnect. Otherwise the caller disconnects now.</summary>
	bool TryDeferRoomClose(Func<bool> disconnect);
}
