using System;
using System.Threading;
using CasualtiesUnknownOnline.Runtime.Session.Handlers;
using HarmonyLib;

namespace CasualtiesUnknownOnline.Acceptance;

/// <summary>A one-shot loss of the member's native run invitation in an isolated acceptance game.</summary>
public static class WorldInvitationFixture
{
	private static bool _installed;
	private static int _remaining;

	public static int Apply(string mode)
	{
		switch (mode)
		{
			case "arm":
				if (!_installed)
				{
					var target = AccessTools.DeclaredMethod(typeof(WorldJoinHandler), "Handle");
					var harmony = new Harmony("CasualtiesUnknownOnline.Acceptance.WorldInvitation");
					harmony.Patch(target, prefix: new HarmonyMethod(typeof(WorldInvitationFixture), nameof(BeforeInvitation)));
					_installed = true;
				}

				Interlocked.Exchange(ref _remaining, 1);
				break;
			case "clear":
				Interlocked.Exchange(ref _remaining, 0);
				break;
			case "read":
				break;
			default:
				throw new ArgumentException("Expected arm, clear or read.", nameof(mode));
		}

		return Volatile.Read(ref _remaining);
	}

	private static bool BeforeInvitation()
	{
		return Interlocked.Exchange(ref _remaining, 0) == 0;
	}
}
