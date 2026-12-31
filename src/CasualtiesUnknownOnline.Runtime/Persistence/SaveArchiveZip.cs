using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace CasualtiesUnknownOnline.Runtime.Persistence;

/// <summary>One cut's exact file set, including the manifest that gates recovery.</summary>
internal sealed class SaveArchiveZip
{
	private const int EntryBufferSize = 81920;
	private readonly SaveManifest _manifest;
	private readonly SaveManifest.SaveManifestFile _manifestEntry;

	internal SaveArchiveZip(SaveManifest manifest)
	{
		_manifest = manifest;
		ManifestBytes = SaveArchiveJson.Serialize(manifest);
		_manifestEntry = new SaveManifest.SaveManifestFile(SaveArchiveFormat.ManifestFileName, SaveArchiveChecksum.OfBytes(ManifestBytes), ManifestBytes.Length);
	}

	internal byte[] ManifestBytes { get; }

	internal IEnumerable<SaveManifest.SaveManifestFile> Files => _manifest.Files.Append(_manifestEntry);

	/// <summary>Verify every entry, then fingerprint the exact ZIP bytes on the same read handle.</summary>
	internal string WriteVerified(string snapshotRoot, string archivePath)
	{
		using (var output = new FileStream(archivePath, FileMode.CreateNew, FileAccess.Write, FileShare.None, EntryBufferSize))
		{
			using (var archive = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
			{
				WriteEntries(snapshotRoot, archive);
			}

			// ZIP seeks back to update entry headers. Flush the completed central directory
			// and all data to disk together before either archive can be published.
			output.Flush(flushToDisk: true);
		}

		using var input = File.OpenRead(archivePath);
		return Verify(input);
	}

	/// <summary>Run the same compression, decompression and integrity checks on a manifest alone.</summary>
	internal static void PrepareCodec(MemoryStream buffer)
	{
		var zip = new SaveArchiveZip(new SaveManifest());
		using (var archive = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
		{
			zip.WriteManifest(archive, DateTime.Now);
		}

		buffer.Position = 0;
		zip.Verify(buffer);
	}

	private string Verify(Stream input)
	{
		using (var archive = new ZipArchive(input, ZipArchiveMode.Read, leaveOpen: true))
		{
			foreach (var file in Files)
			{
				var entry = archive.GetEntry(file.Path) ?? throw new InvalidDataException($"The archive has no entry '{file.Path}'.");
				if (entry.Length != file.Bytes)
				{
					throw new InvalidDataException($"Archive entry '{file.Path}' is {entry.Length} bytes but the manifest says {file.Bytes}.");
				}

				using var stream = entry.Open();
				if (!string.Equals(SaveArchiveChecksum.OfStream(stream), file.Sha256, StringComparison.Ordinal))
				{
					throw new InvalidDataException($"Archive entry '{file.Path}' does not match its expected checksum.");
				}
			}
		}

		input.Position = 0;
		return SaveArchiveChecksum.OfStream(input);
	}

	/// <summary>The live file must survive damage to its backup and match the entire verified archive.</summary>
	internal static void CopyVerified(string backupPath, string temporaryPath, string verifiedDigest)
	{
		using (var source = File.OpenRead(backupPath))
		using (var destination = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, EntryBufferSize))
		{
			source.CopyTo(destination, EntryBufferSize);
			destination.Flush(flushToDisk: true);
		}

		if (!string.Equals(SaveArchiveChecksum.OfFile(temporaryPath), verifiedDigest, StringComparison.Ordinal))
		{
			throw new InvalidDataException("The live archive differs from the verified backup.");
		}
	}

	private void WriteEntries(string snapshotRoot, ZipArchive archive)
	{
		var directories = new SortedSet<string>(StringComparer.Ordinal);
		foreach (var file in _manifest.Files)
		{
			var separator = file.Path.LastIndexOf('/');
			if (separator > 0)
			{
				directories.Add(file.Path.Substring(0, separator));
			}
		}

		foreach (var directory in directories)
		{
			archive.CreateEntry(directory + "/", CompressionLevel.NoCompression);
		}

		foreach (var file in _manifest.Files)
		{
			var sourcePath = ArchivePathPolicy.CombineWithin(snapshotRoot, file.Path);
			var entry = archive.CreateEntry(file.Path, CompressionLevel.Optimal);
			entry.LastWriteTime = File.GetLastWriteTime(sourcePath);
			using var entryStream = entry.Open();
			using var source = File.OpenRead(sourcePath);
			source.CopyTo(entryStream, EntryBufferSize);
		}

		// A pre-restore copy carries revised provenance. Always use the caller's
		// manifest, even when the snapshot folder still holds the original.
		var manifestPath = ArchivePathPolicy.CombineWithin(snapshotRoot, SaveArchiveFormat.ManifestFileName);
		WriteManifest(archive, File.Exists(manifestPath) ? File.GetLastWriteTime(manifestPath) : DateTime.Now);
	}

	private void WriteManifest(ZipArchive archive, DateTime modified)
	{
		var manifestEntry = archive.CreateEntry(SaveArchiveFormat.ManifestFileName, CompressionLevel.Optimal);
		manifestEntry.LastWriteTime = modified;
		using var manifestStream = manifestEntry.Open();
		manifestStream.Write(ManifestBytes, 0, ManifestBytes.Length);
	}
}
