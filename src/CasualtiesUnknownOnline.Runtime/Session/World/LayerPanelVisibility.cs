using CasualtiesUnknownOnline.Runtime.Session.CharacterData;
using CasualtiesUnknownOnline.Runtime.Session.EntitySync;

namespace CasualtiesUnknownOnline.Runtime.Session.World;

/// <summary>
/// Whether the HOST's end-of-layer panel should be on screen, decided from the share of LIVING players that has
/// finished the layer (the user's 2026-10-24 ruling). The native panel's own trigger is the LOCAL body's position,
/// which cannot answer the question when the host's body is dead or when the host is not the one at the bottom, so
/// the host decides from the group's state instead and this rule is what it decides with.
/// </summary>
public static class LayerPanelVisibility
{
	internal readonly record struct Arrivals(int AtFloor, int Living, int Unknown)
	{
		// Unknown members can increase the required count, but cannot open a zero-share panel by themselves.
		internal bool Meets(float requiredShare) => Living > 0 && ShouldShow(Living + Unknown, AtFloor, requiredShare);
	}

	internal static Arrivals CountArrivals(float floorY, bool hostAlive, float hostY,
		ISessionControl session, IEntitySyncControl entities, RemoteVitalsService vitals)
	{
		var living = hostAlive ? 1 : 0;
		var atFloor = hostAlive && hostY < floorY ? 1 : 0;
		var unknown = 0;
		foreach (var id in session.InWorldRemoteSteamIds())
		{
			// Read position and life together. The slower character report can still describe a previous life.
			if (entities.GetRemotePlayer(id) is { StateReceivedMs: not int.MinValue } remote)
			{
				if (remote.Alive)
				{
					living++;
					if (remote.Position.Y < floorY)
					{
						atFloor++;
					}
				}
			}
			else if (!vitals.TryGet(id, out var snapshot))
			{
				unknown++;
			}
			else if (snapshot.Alive)
			{
				living++; // The spawn anchor is no evidence of arrival. Wait for the first position report.
			}
		}

		return new Arrivals(atFloor, living, unknown);
	}

	/// <summary>
	/// True when at least one living body exists and the finished share has reached
	/// <paramref name="requiredShare"/> (0..1; 1 = every living body). A share of 0 shows the panel as soon as
	/// anybody is alive, which is the "no threshold" setting.
	/// </summary>
	public static bool ShouldShow(int livingBodies, int bodiesAtTheFloor, float requiredShare)
	{
		if (livingBodies <= 0)
		{
			return false;
		}

		if (requiredShare <= 0f)
		{
			return true;
		}

		return bodiesAtTheFloor / (float)livingBodies >= requiredShare;
	}
}
