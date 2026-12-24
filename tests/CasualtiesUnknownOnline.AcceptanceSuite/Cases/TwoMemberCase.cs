namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Limit the third client to its own scenario, even when entry or restoration fails.</summary>
internal abstract class TwoMemberCase : AcceptanceCase
{
	public sealed override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		var completed = false;
		try
		{
			await RunWithSecondMemberAsync(context, cancellationToken).ConfigureAwait(false);
			completed = true;
		}
		finally
		{
			try
			{
				using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(35));
				await RemoveSecondMemberAsync(context, cleanup.Token).ConfigureAwait(false);
			}
			catch (Exception exception) when (!completed)
			{
				// Preserve the original failure and identify any roster left for the next case.
				context.Note("second guest cleanup failed: " + exception.Message);
			}
		}
	}

	protected abstract Task RunWithSecondMemberAsync(CaseContext context, CancellationToken cancellationToken);

	private static async Task RemoveSecondMemberAsync(CaseContext context, CancellationToken token)
	{
		var session = context.Session;
		var state = await session.ActionAsync(session.AltUrl, "state", token).ConfigureAwait(false);
		var id = state.TryGetProperty("steamId", out var peer) ? peer.ToString() : "";
		var cleared = await session.ClearMemberSessionAsync(token, session.AltUrl).ConfigureAwait(false);
		if (SessionDriver.StateTrue(cleared, "active") || id.Length == 0 || id == "0")
		{
			throw new AssertionException("could not confirm the second guest left: " + cleared);
		}

		var members = await session.WaitForMemberRemovedAsync(id, token).ConfigureAwait(false);
		if (members == null || members.Contains(id, StringComparer.Ordinal))
		{
			throw new AssertionException("the host still lists the second guest " + id);
		}
		context.Note("the second guest is out of the room and the host roster");
	}
}
