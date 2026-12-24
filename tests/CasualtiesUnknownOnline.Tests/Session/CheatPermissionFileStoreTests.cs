using System;
using System.IO;
using CasualtiesUnknownOnline.Runtime.Session;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Session;

public class CheatPermissionFileStoreTests
{
	private static string NewPath() =>
		Path.Combine(TestScratch.Root, "cuo-tests", "cheat-permission-store", Guid.NewGuid().ToString("N"), "whitelist.bin");

	[Fact]
	public void Save_Load_RoundTripsAndLeavesNoTemp()
	{
		var path = NewPath();
		var store = new CheatPermissionFileStore(path, NullLogger<CheatPermissionFileStore>.Instance);

		Assert.True(store.Save([3001UL, 1001UL, 3001UL]));
		Assert.False(File.Exists(path + ".tmp"));
		Assert.True(store.TryLoad(out var loaded));
		Assert.Equal([1001UL, 3001UL], loaded);
	}

	[Fact]
	public void MissingFile_LoadsEmpty()
	{
		var store = new CheatPermissionFileStore(NewPath(), NullLogger<CheatPermissionFileStore>.Instance);
		Assert.True(store.TryLoad(out var loaded));
		Assert.Empty(loaded);
	}

	[Fact]
	public void CorruptFile_DegradesToEmpty()
	{
		var path = NewPath();
		Directory.CreateDirectory(Path.GetDirectoryName(path)!);
		File.WriteAllBytes(path, [1, 2, 3, 4, 5]);

		var store = new CheatPermissionFileStore(path, NullLogger<CheatPermissionFileStore>.Instance);
		Assert.False(store.TryLoad(out var loaded));
		Assert.Empty(loaded);
	}
}
