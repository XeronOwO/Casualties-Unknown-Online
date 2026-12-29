using CasualtiesUnknownOnline.Abstractions;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.Mods;

internal sealed class ModTreatmentsAdapter(ModManifest manifest, SessionService session, IModTreatments effects, ILogger log)
	: IModTreatments
{
	public bool TryReduceBleeding(int limbInstanceId, float fraction) =>
		ModPermissionGate.Try(log, manifest, ModPermission.AuthorEffects)
		&& manifest.NetworkMode is NetworkMode.Synchronized or NetworkMode.Authoritative or NetworkMode.RequiresAllPlayers
		&& session.SessionActive && session.LocalInWorld && limbInstanceId != 0 && fraction is > 0f and <= 1f
		&& effects.TryReduceBleeding(limbInstanceId, fraction);
}
