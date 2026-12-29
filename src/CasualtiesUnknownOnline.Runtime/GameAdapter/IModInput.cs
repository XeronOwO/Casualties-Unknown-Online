namespace CasualtiesUnknownOnline.Runtime.GameAdapter;

/// <summary>Sample native controls before the current frame's mod callbacks.</summary>
internal interface IModInput
{
	void Sample(bool editing);
}
