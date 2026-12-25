namespace CasualtiesUnknownOnline.Music;

/// <summary>Playback belongs to the native music manager. The room clock only observes readiness and lifetime.</summary>
internal interface IMusicOutput
{
	void Prepare(string format, byte[] bytes);
	bool Ready { get; }
	bool Failed { get; }
	double Duration { get; }
	double Position { get; }
	void Seek(double position);
	bool Play(double offset);
	bool Ended { get; }
	void Clear();
	void Notice(string key);
}
