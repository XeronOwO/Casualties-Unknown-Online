using System;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.Runtime.OnlineUi;

/// <summary>Canvas-independent marker state. Labels are text; the symbol is geometry.</summary>
public readonly record struct OnlineUiWorldMarker(
	OnlineUiWorldMarkerKind Kind,
	float X,
	float Y,
	string OnScreenText,
	string OffScreenText,
	bool Urgent,
	float Pulse,
	OnlineUiNativeRgba Color,
	float? BodyTopFraction = null)
{
	public static OnlineUiWorldMarker Nameplate(
		float x,
		float y,
		string name,
		string distanceText,
		OnlineUiNativeRgba color,
		float? bodyTopFraction = null) =>
		new(OnlineUiWorldMarkerKind.Nameplate, x, y, name, string.Concat(name, "  ", distanceText), false, 0f, color, bodyTopFraction);

	public static OnlineUiWorldMarker Ping(
		float x,
		float y,
		string name,
		LocationPingKind kind,
		long ageMs,
		OnlineUiNativeRgba color)
	{
		var urgent = kind == LocationPingKind.Exclamation;
		var period = urgent ? 700 : 1100;
		var phase = (Math.Max(0, ageMs) % period) / (float)period;
		return new(OnlineUiWorldMarkerKind.LocationPing, x, y, name, name, urgent, phase, color);
	}
}
