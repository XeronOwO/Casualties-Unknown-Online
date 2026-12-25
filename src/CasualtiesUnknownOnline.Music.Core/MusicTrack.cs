using System;

namespace CasualtiesUnknownOnline.Music;

/// <summary>One second per page. The original sample count excludes encoder delay and tail padding.</summary>
internal sealed class MusicTrack(int samples, int channels, int skip, string resource = "")
{
	internal const int Rate = 48000;
	internal const int Frame = 960;
	internal const int Frames = Rate / Frame;
	internal const int MaximumPages = 2400;
	internal int Samples => samples;
	internal int Channels => channels;
	internal int Skip => skip;
	internal string Resource => resource;
	internal bool Installed => resource.Length != 0;
	internal double Duration => samples / (double)Rate;
	internal int FrameBytes => channels == 1 ? 240 : 400;
	internal int PageBytes => FrameBytes * Frames;
	internal int Pages => Installed ? 0 : (samples + skip + Rate - 1) / Rate;
	internal int PageAt(double seconds) => Math.Max(0, (int)(seconds + skip / (double)Rate));
}
