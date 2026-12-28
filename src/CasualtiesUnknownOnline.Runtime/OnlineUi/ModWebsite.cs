using System;
using System.Linq;

namespace CasualtiesUnknownOnline.Runtime.OnlineUi;

/// <summary>Only a local declaration can supply a destination. The browser receives the same
/// canonical absolute URI that was checked and shown in the prompt.</summary>
internal sealed class ModWebsite
{
	private ModWebsite(Uri uri)
	{
		Address = uri.AbsoluteUri;
		var host = uri.IdnHost.ToLowerInvariant();
		Site = $"{host}:{uri.Port}";
		IsDefault = uri.Scheme == Uri.UriSchemeHttps && uri.IsDefaultPort
			&& host is "github.com" or "www.github.com" or "nexusmods.com" or "www.nexusmods.com";
	}

	internal string Address { get; }
	internal string Site { get; }
	private bool IsDefault { get; }

	internal static ModWebsite? Parse(string? value)
	{
		if (string.IsNullOrWhiteSpace(value) || value.Length > 4096 || value.Contains('\\')
			|| value.Any(char.IsControl) || !Uri.TryCreate(value, UriKind.Absolute, out var uri)
			|| (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
			|| uri.UserInfo.Length != 0 || uri.HostNameType is UriHostNameType.Unknown or UriHostNameType.Basic)
		{
			return null;
		}
		try
		{
			return new ModWebsite(new UriBuilder(uri) { Host = uri.IdnHost }.Uri);
		}
		catch (UriFormatException)
		{
			return null;
		}
	}

	internal bool IsTrusted(string sites) => IsDefault
		|| sites.Split(',').Contains(Site, StringComparer.OrdinalIgnoreCase);

	internal string AddTrust(string sites) => IsTrusted(sites) ? sites
		: string.IsNullOrEmpty(sites) ? Site : sites + "," + Site;
}
