namespace CasualtiesUnknownOnline.Music;

/// <summary>One physical device. Only the selecting side has the original clip.</summary>
internal interface IMusicOutput
{
	void Tick(MusicBuffer buffer, double position);
	bool Failed { get; }
	double BufferedUntil { get; }
	double Position { get; }
	void Schedule(double offset, double delay);
	void Correct(double position);
	void Pause();
	void Clear();
}
