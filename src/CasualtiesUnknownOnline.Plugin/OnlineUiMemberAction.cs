using System;

namespace CasualtiesUnknownOnline;

/// <summary>
/// One interaction button of a member card: its stable id, its caption, its width hint and what it does
/// (ticket online-ui-art-and-controls-overhaul, S2b).
///
/// <para>
/// It carries an interaction selected from <see cref="OnlineUiMemberProjection"/> to an action-owning
/// surface. The Players page has its own read-only roster and does not render these actions. The quick
/// panel draws the selected member's cooperative actions through <see cref="OnlineUiMemberListDrawer.Build"/>,
/// while the Admin page consumes moderation and permission actions from <see cref="OnlineUiMemberListDrawer.AdminActions"/>.
/// </para>
/// </summary>
internal readonly record struct OnlineUiMemberAction(string Id, string Label, float Width, Action Invoke, string? HoverText = null);
