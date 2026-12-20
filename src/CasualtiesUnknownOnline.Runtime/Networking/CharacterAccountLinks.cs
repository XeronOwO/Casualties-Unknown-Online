using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using CasualtiesUnknownOnline.Runtime.Persistence;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Networking;

/// <summary>
/// Host-local evidence for character recovery, never for permissions. The last
/// key proved on Steam can stand in for that account in a direct session. Older
/// keys still identify old saves, but no longer speak for the account.
/// </summary>
internal sealed class CharacterAccountLinks(ILogger log)
{
	private readonly List<KeyValuePair<string, ulong>> _links = [];
	private string? _file;
	private bool _readFailed;

	internal void Load(string path)
	{
		_file = path;
		if (!File.Exists(path))
		{
			return;
		}

		try
		{
			var rows = JsonSerializer.Deserialize<List<KeyValuePair<string, ulong>>>(File.ReadAllText(path));
			if (rows is null || rows.Any(row => row.Value == 0 || !PlayerKey.IsValid(PlayerKey.ForDirect(row.Key)))
				|| rows.Select(row => row.Key).Distinct().Count() != rows.Count)
			{
				throw new InvalidDataException("Invalid character account links.");
			}

			_links.AddRange(rows);
		}
		catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException or InvalidDataException)
		{
			_readFailed = true;
			log.LogWarning(ex, "Character links could not be read. Cross-transport recovery is disabled; the file is unchanged.");
		}
	}

	internal static byte[] Proof(IpDirectIdentity identity, ulong lobby, ulong host, ulong account)
	{
		var proof = new byte[96];
		identity.PublicKey.CopyTo(proof, 0);
		identity.Sign(Statement(lobby, host, account)).CopyTo(proof, 32);
		return proof;
	}

	private static byte[] Statement(ulong lobby, ulong host, ulong account) => Encoding.ASCII.GetBytes(
		string.Format(CultureInfo.InvariantCulture, "CUO-SteamLink-1:{0}:{1}:{2}", lobby, host, account));

	internal bool Verify(byte[]? proof, ulong lobby, ulong host, ulong sender)
	{
		if (proof?.Length != 96 || lobby == 0 || host == 0 || sender == 0)
		{
			return false;
		}

		try
		{
			var key = proof.AsSpan(0, 32).ToArray();
			return IpDirectIdentity.Verify(key, Statement(lobby, host, sender), proof.AsSpan(32).ToArray())
				&& Link(IpDirectIdentity.Identify(key, out _), sender);
		}
		catch (Exception ex) when (ex is ArgumentException or InvalidDataException)
		{
			return false;
		}
	}

	internal bool Link(string fingerprint, ulong account)
	{
		if (_readFailed || account == 0 || !PlayerKey.IsValid(PlayerKey.ForDirect(fingerprint)))
		{
			return false;
		}

		var known = _links.FirstOrDefault(link => link.Key == fingerprint);
		if (known.Value != 0 && known.Value != account)
		{
			return false;
		}

		if (_links.LastOrDefault(link => link.Value == account).Key == fingerprint)
		{
			return true;
		}

		var next = _links.Where(link => link.Key != fingerprint).ToList();
		next.Add(new(fingerprint, account));
		if (_file is not null)
		{
			var temporary = _file + "." + Guid.NewGuid().ToString("N") + ".tmp";
			try
			{
				File.WriteAllText(temporary, JsonSerializer.Serialize(next));
				if (File.Exists(_file))
				{
					File.Replace(temporary, _file, null);
				}
				else
				{
					File.Move(temporary, _file);
				}
			}
			catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
			{
				log.LogWarning(ex, "Could not persist a Steam character link. Existing links are unchanged.");
				return false;
			}
			finally
			{
				if (File.Exists(temporary))
				{
					File.Delete(temporary);
				}
			}
		}

		_links.Clear();
		_links.AddRange(next);
		return true;
	}

	internal string[] ForSteam(ulong account) =>
		[PlayerKey.ForSteam(account), .. _links.Where(link => link.Value == account).Select(link => PlayerKey.ForDirect(link.Key))];

	internal string[] ForDirect(string fingerprint)
	{
		var account = _links.FirstOrDefault(link => link.Key == fingerprint).Value;
		return account != 0 && _links.Last(link => link.Value == account).Key == fingerprint
			? ForSteam(account)
			: [PlayerKey.ForDirect(fingerprint)];
	}
}
