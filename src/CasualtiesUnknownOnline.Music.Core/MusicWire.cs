using System;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.BulkTransfer.Core;

namespace CasualtiesUnknownOnline.Music;

internal static class MusicWire
{
	internal const string Upload = "music.request", Download = "music.room";
	internal const string Offer = "offer", Chunk = "chunk", Status = "status", Sync = "sync", Stop = "stop";

	internal static ModValue Announce(ulong device, string id, MusicTrack track) =>
		ModValue.Map(("device", ModValue.Integer(unchecked((long)device))), ("id", ModValue.Text(id)), ("kind", ModValue.Text(Offer)),
			("samples", ModValue.Integer(track.Samples)), ("channels", ModValue.Integer(track.Channels)),
			("skip", ModValue.Integer(track.Skip)), ("resource", ModValue.Text(track.Resource)));

	internal static ModValue Signal(string kind, string id, int want = -1, long stamp = 0, long start = -1, long echo = -1) =>
		ModValue.Map(("id", ModValue.Text(id)), ("kind", ModValue.Text(kind)), ("want", ModValue.Integer(want)),
			("stamp", ModValue.Integer(stamp)), ("start", ModValue.Integer(start)), ("echo", ModValue.Integer(echo)));

	internal static ModValue Slice(string id, int index, byte[] bytes) =>
		ModValue.Map(("id", ModValue.Text(id)), ("kind", ModValue.Text(Chunk)), ("index", ModValue.Integer(index)),
			("digest", ModValue.Text(BulkSender.Hash(bytes))), ("data", ModValue.Binary(bytes)));

	internal static string Text(ModValue frame, string key) =>
		frame.TryGetField(key, out var entry) && entry.TryGetText(out var text) ? text : string.Empty;

	internal static long Number(ModValue frame, string key) =>
		frame.TryGetField(key, out var entry) && entry.TryGetInteger(out var number) ? number : long.MinValue;

	internal static MusicTrack? ReadOffer(ModValue frame)
	{
		var samples = Number(frame, "samples");
		var channels = Number(frame, "channels");
		var skip = Number(frame, "skip");
		var resource = Text(frame, "resource");
		if (!Guid.TryParseExact(Text(frame, "id"), "N", out _) || samples is <= 0 or > (MusicTrack.MaximumPages - 1) * MusicTrack.Rate
			|| channels is < 1 or > 2 || skip is < 0 or > MusicTrack.Rate / 10 || resource.Length > 256
			|| (resource.Length != 0 && (skip != 0 || resource.IndexOfAny(['/', '\\', '\0']) >= 0)))
		{
			return null;
		}
		return new MusicTrack((int)samples, (int)channels, (int)skip, resource);
	}
}
