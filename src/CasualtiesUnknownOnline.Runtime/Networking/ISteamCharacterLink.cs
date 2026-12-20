namespace CasualtiesUnknownOnline.Runtime.Networking;

internal interface ISteamCharacterLink
{
	byte[]? CreateProof();
	void Confirm(ulong sender, byte[]? proof);
}
