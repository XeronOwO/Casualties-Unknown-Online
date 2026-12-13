using System;
using System.Collections.Generic;

namespace CasualtiesUnknownOnline.Runtime.Session.Chat;

/// <summary>
/// The chat domain surface used by the Online UI and (through the world
/// channel) by packet handlers. It owns a bounded recent-message buffer and
/// the send path; it does not touch Unity or Steam internals.
/// </summary>
public interface IChatControl
{
	/// <summary>Read-only recent chat lines, oldest first (bounded).</summary>
	IReadOnlyList<ChatLine> Recent { get; }

	/// <summary>Raised when a new chat line enters the local buffer (own send or a received line).</summary>
	event Action<ChatLine>? MessageReceived;

	/// <summary>
	/// Echo only after the local transport accepts the message, or in a solo host session.
	/// </summary>
	bool TrySend(string text);

	/// <summary>Reports the host's immediate fan-out failures, not end-to-end delivery.</summary>
	bool TrySend(string text, out int failedRecipients);

	/// <summary>Send only to the named member through the host. Guest echo follows relay acceptance.</summary>
	bool TrySendPrivate(ulong recipient, string text);

	/// <summary>The host could not relay to this recipient. No private content is returned.</summary>
	event Action<ulong>? PrivateSendFailed;
}
