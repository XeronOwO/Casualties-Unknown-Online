using System;

namespace CasualtiesUnknownOnline;

/// <summary>
/// One interaction button of a member card: its stable id, its caption, its width hint and what it does
/// (ticket online-ui-art-and-controls-overhaul, S2b).
/// </summary>
internal readonly record struct OnlineUiMemberAction(string Id, string Label, float Width, Action Invoke, string? HoverText = null);
