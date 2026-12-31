namespace CasualtiesUnknownOnline.Runtime.Diagnostics;

internal readonly record struct ProfileNotice(ProfileSegment? Segment, string Reason);
