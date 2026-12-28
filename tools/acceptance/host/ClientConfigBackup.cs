#if !WINDOWS
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
#endif
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Security;

namespace CasualtiesUnknownOnline.AcceptanceHost;

/// <summary>Protect the actual BepInEx files throughout one client's managed lifetime, including a host restart.</summary>
internal sealed class ClientConfigBackup(string directory, Guid id)
{
	private const string Marker = ".cuo-acceptance-config.json";
	private const string IdentityFile = "CasualtiesUnknownOnline.direct.key";
	private const string Profiles = "CasualtiesUnknownOnline.Profiles";
	private const string Mods = "CasualtiesUnknownOnline.Mods";
	private static readonly string[] Subdirectories = [Profiles, Mods];
	private static readonly string[] State =
	[
		IdentityFile, "CasualtiesUnknownOnline.character-links.json",
		"CasualtiesUnknownOnline.command-history.txt", "CasualtiesUnknownOnline.mod-state.bin",
		"CasualtiesUnknownOnline.host-bans.bin", "CasualtiesUnknownOnline.cheat-whitelist.bin"
	];

	private sealed record FileCopy(string Name, byte[] Bytes, DateTime Modified);
	private sealed record Snapshot(string[] ExistingFolders, FileCopy[] Files)
	{
		internal string Digest() => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(this)));
	}

	private sealed record Receipt(Guid Id, Identity Owner, Identity? Game, Snapshot Original, string Digest);
	private sealed record Identity(int Pid, long Started)
	{
		internal static Identity Of(Process process) => new(process.Id, process.StartTime.ToFileTimeUtc());

		internal Process? Open()
		{
			Process? process = null;
			try
			{
				process = Process.GetProcessById(Pid);
				_ = process.SafeHandle;
				if (!process.HasExited && Of(process) == this)
				{
					return process;
				}
			}
			catch (Exception error) when (error is ArgumentException or InvalidOperationException)
			{
				// The original process has exited.
			}
			process?.Dispose();
			return null;
		}
	}

	internal string Journal => Path.Combine(directory, Marker);
	internal Guid Id => id;

	internal static ClientConfigBackup Begin(string root)
	{
		var config = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
		var backup = new ClientConfigBackup(config, Guid.NewGuid());
		Locked(() =>
		{
			backup.CheckPaths();
			Directory.CreateDirectory(config);
			if (backup.Read() is { } prior)
			{
				using var owner = prior.Owner.Open();
				if (owner != null)
				{
					throw new InvalidOperationException("A live acceptance launcher owns this configuration.");
				}
				backup.Recover(prior);
			}

			using var launcher = Process.GetCurrentProcess();
			var original = new Snapshot(
				[.. Subdirectories.Where(name => Directory.Exists(Path.Combine(config, name)))],
				[.. backup.Files().Select(path => new FileCopy(Path.GetRelativePath(config, path),
					File.ReadAllBytes(path), File.GetLastWriteTimeUtc(path)))]);
			var receipt = new Receipt(backup.Id, Identity.Of(launcher), null, original, original.Digest());
			Write(backup.Journal, JsonSerializer.SerializeToUtf8Bytes(receipt), replace: false);
			backup.Verify(receipt);
			// Test runs need fresh identities and an empty template picker. Keep ordinary settings.
			try
			{
				foreach (var copy in original.Files.Where(file =>
					State.Contains(file.Name, StringComparer.OrdinalIgnoreCase) || Path.GetDirectoryName(file.Name) == Profiles))
				{
					File.Delete(Path.Combine(config, copy.Name));
				}
				// A missing file inside a sandbox can resolve to the desktop host's key.
				// Materialize a separate, disposable identity before either side connects.
				CreateIdentity(Path.Combine(config, IdentityFile));
			}
			catch
			{
				backup.Recover(receipt);
				throw;
			}
		});
		return backup;
	}

	private static void CreateIdentity(string path)
	{
		var privateKey = new Ed25519PrivateKeyParameters(new SecureRandom());
		var seed = privateKey.GetEncoded();
		try
		{
			using var output = File.Open(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
			output.Write(seed);
			output.Write(privateKey.GeneratePublicKey().GetEncoded());
		}
		finally
		{
			CryptographicOperations.ZeroMemory(seed);
		}
	}

	internal void Attach(Process game, bool detached = false) => Locked(() =>
	{
		var receipt = Read();
		if (receipt == null || receipt.Id != Id)
		{
			throw new InvalidDataException("Missing or replaced configuration backup.");
		}
		var client = Identity.Of(game);
		var next = receipt with { Game = client, Owner = detached ? client : receipt.Owner };
		Write(Journal, JsonSerializer.SerializeToUtf8Bytes(next), replace: true);
	});

	// A detached observer also covers launcher termination. Check the token again after
	// the wait because the launcher may already have restored or replaced the client.
	internal void Watch()
	{
		var receipt = Current();
		if (receipt == null)
		{
			return;
		}
		using var owner = receipt.Owner.Open();
		owner?.WaitForExit();
		var latest = Current();
		if (latest == null || latest.Id != Id)
		{
			return;
		}
		using var game = latest.Game?.Open();
		game?.WaitForExit();
		Restore();
	}

	private Receipt? Current()
	{
		Receipt? result = null;
		Locked(() => result = Read());
		return result?.Id == Id ? result : null;
	}

	internal void Restore() => Locked(() =>
	{
		if (Read() is { } receipt && receipt.Id == Id)
		{
			Recover(receipt);
		}
	});

	private void Recover(Receipt receipt)
	{
		using var process = receipt.Game?.Open();
		if (process != null)
		{
			throw new InvalidOperationException("A game still owns this configuration.");
		}

		CheckPaths();
		var originals = receipt.Original.Files.ToDictionary(copy => copy.Name, StringComparer.OrdinalIgnoreCase);
		if (receipt.Id == Guid.Empty || receipt.Original.ExistingFolders.Except(Subdirectories).Any()
			|| originals.Keys.Any(name => !Allowed(name)))
		{
			throw new InvalidDataException("Invalid configuration backup. No files were restored.");
		}

		var current = Files().ToArray();
		foreach (var folder in receipt.Original.ExistingFolders)
		{
			Directory.CreateDirectory(Path.Combine(directory, folder));
		}
		foreach (var copy in receipt.Original.Files)
		{
			var path = Path.Combine(directory, copy.Name);
			if (!File.Exists(path) || !File.ReadAllBytes(path).AsSpan().SequenceEqual(copy.Bytes))
			{
				Write(path, copy.Bytes, replace: true);
			}
			if (File.GetLastWriteTimeUtc(path) != copy.Modified)
			{
				File.SetLastWriteTimeUtc(path, copy.Modified);
			}
		}
		foreach (var path in current)
		{
			var name = Path.GetRelativePath(directory, path);
			if (!originals.ContainsKey(name) && IsCuoFile(name))
			{
				File.Delete(path);
			}
		}
		foreach (var name in Subdirectories.Except(receipt.Original.ExistingFolders))
		{
			var path = Path.Combine(directory, name);
			if (Directory.Exists(path) && !Directory.EnumerateFileSystemEntries(path).Any())
			{
				Directory.Delete(path);
			}
		}
		Verify(receipt);
		File.Delete(Journal);
	}

	private void Verify(Receipt receipt)
	{
		if (!File.ReadAllBytes(Journal).AsSpan().SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(receipt))
			|| receipt.Original.Files.Any(copy => !File.ReadAllBytes(Path.Combine(directory, copy.Name)).AsSpan().SequenceEqual(copy.Bytes)))
		{
			throw new IOException("Could not verify the configuration backup.");
		}
	}

	private Receipt? Read()
	{
		CheckPath(Journal);
		if (!File.Exists(Journal))
		{
			return null;
		}
		var receipt = JsonSerializer.Deserialize<Receipt>(File.ReadAllBytes(Journal));
		if (receipt?.Original?.Files == null || receipt.Original.ExistingFolders == null
			|| receipt.Original.Digest() != receipt.Digest)
		{
			throw new InvalidDataException("Incomplete or damaged configuration backup.");
		}
		return receipt;
	}

	private static bool IsCuoFile(string name) => State.Contains(name, StringComparer.OrdinalIgnoreCase)
		|| name.StartsWith("CasualtiesUnknownOnline.", StringComparison.OrdinalIgnoreCase);

	private static bool Allowed(string name)
	{
		var leaf = Path.GetFileName(name);
		if (leaf.Length == 0 || leaf.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
		{
			return false;
		}
		var cfg = leaf.EndsWith(".cfg", StringComparison.OrdinalIgnoreCase);
		return Path.GetDirectoryName(name) switch
		{
			"" => cfg || State.Contains(name, StringComparer.OrdinalIgnoreCase),
			Profiles => cfg,
			Mods => cfg && leaf.StartsWith("mod.", StringComparison.OrdinalIgnoreCase),
			_ => false
		};
	}

	private IEnumerable<string> Files()
	{
		foreach (var folder in Subdirectories.Prepend(""))
		{
			var path = Path.Combine(directory, folder);
			if (Directory.Exists(path))
			{
				foreach (var file in Directory.EnumerateFiles(path).Where(file => Allowed(Path.GetRelativePath(directory, file))))
				{
					CheckPath(file);
					yield return file;
				}
			}
		}
	}

	private void CheckPaths()
	{
		CheckPath(Path.GetDirectoryName(directory)!);
		CheckPath(directory);
		foreach (var folder in Subdirectories)
		{
			CheckPath(Path.Combine(directory, folder));
		}
	}

	private static void CheckPath(string path)
	{
		if ((File.Exists(path) || Directory.Exists(path)) && File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
		{
			throw new IOException("Configuration backup cannot follow a linked file or directory.");
		}
	}

	private static void Write(string path, byte[] bytes, bool replace)
	{
		var temporary = path + "." + Guid.NewGuid().ToString("N") + ".pending";
		try
		{
			using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
			{
				output.Write(bytes);
				output.Flush(flushToDisk: true);
			}
			File.Move(temporary, path, replace);
		}
		finally
		{
			File.Delete(temporary);
		}
	}

	private static void Locked(Action action)
	{
		using var mutex = new Mutex(false, "CasualtiesUnknownOnline.Acceptance.Config");
		try
		{
			if (!mutex.WaitOne(TimeSpan.FromSeconds(10)))
			{
				throw new TimeoutException("The configuration backup is busy.");
			}
		}
		catch (AbandonedMutexException)
		{
			// The caller now owns the lock and can inspect the interrupted journal.
		}
		try
		{
			action();
		}
		finally
		{
			mutex.ReleaseMutex();
		}
	}
}
