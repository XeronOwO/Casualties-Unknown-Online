using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using System.Threading;
using System.Threading.Tasks;
using CasualtiesUnknownOnline.Protocol.Wire;
using CasualtiesUnknownOnline.Runtime.Persistence;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Persistence;

public sealed class SaveContractPreparationTests
{
	[Fact]
	public void PreparingTheArchiveUsesAnIndependentInMemoryManifest()
	{
		using var buffer = new MemoryStream();
		SaveArchiveZip.PrepareCodec(buffer);

		buffer.Position = 0;
		using var archive = new ZipArchive(buffer, ZipArchiveMode.Read);
		var entry = Assert.Single(archive.Entries);
		Assert.Equal(SaveArchiveFormat.ManifestFileName, entry.FullName);
		using var stream = entry.Open();
		using var manifest = new MemoryStream();
		stream.CopyTo(manifest);
		Assert.Equal(SaveArchiveJson.Serialize(new SaveManifest()), manifest.ToArray());
	}

	[Theory]
	[InlineData(null)]
	[InlineData(" ")]
	[InlineData("A\n\"B\"")]
	public async Task PreparingTheCodecsKeepsCharacterBytesAndOwnershipIntact(string? name)
	{
		var character = new SavedCharacter("test", new CharacterDataMsg { HandSlot = 1, Deaths = 3 }, name)
		{
			OwnerPeerId = 42,
		};
		var expected = JsonSerializer.SerializeToNode(character.Character, SaveArchiveJson.Options)!.AsObject();
		expected[SaveArchiveFormat.CharacterOwnerProperty] = character.OwnerPeerId;
		if (!string.IsNullOrWhiteSpace(name))
		{
			expected[SaveArchiveFormat.CharacterDisplayNameProperty] = name;
		}
		var bytes = SaveArchiveJson.Serialize(new[] { expected });

		var preparing = Task.Run(SaveArchivePreparation.Prepare);
		Assert.Equal(bytes, SaveArchiveJson.SerializeCharacter(character));
		await preparing;
		Assert.Equal(bytes, SaveArchiveJson.SerializeCharacter(character));
	}

	[Fact]
	public void PreparationResolvesTheNestedContractsUsedByTheFirstSave()
	{
		var resolved = new HashSet<Type>();
		var resolver = new DefaultJsonTypeInfoResolver();
		resolver.Modifiers.Add(info => resolved.Add(info.Type));
		var options = new JsonSerializerOptions(SaveArchiveJson.Options) { TypeInfoResolver = resolver };
		options.MakeReadOnly();

		SaveArchiveJson.PrepareContracts(options);

		Type[] rows = [typeof(SaveRunRow), typeof(WirePlayerState), typeof(WireItem), typeof(SaveWorldEntityRow),
			typeof(SaveEnemyRow), typeof(WireFluidRegionState), typeof(SaveWorldBlockRow), typeof(SaveWorldTransientRow),
			typeof(SaveModWorldStateRow), typeof(SaveCheatPermissionsRow), typeof(CharacterDataMsg), typeof(SaveManifest)];
		foreach (var row in rows)
		{
			Assert.Contains(row, resolved);
		}
	}

	[Fact]
	public async Task AConcurrentSaveUsesTheSameBytesWithoutWaitingForUnrelatedContracts()
	{
		using var reached = new ManualResetEventSlim();
		using var release = new ManualResetEventSlim();
		var resolver = new DefaultJsonTypeInfoResolver();
		resolver.Modifiers.Add(info =>
		{
			if (info.Type == typeof(SaveManifest))
			{
				reached.Set();
				Assert.True(release.Wait(TimeSpan.FromSeconds(10)));
			}
		});
		var options = new JsonSerializerOptions(SaveArchiveJson.Options) { TypeInfoResolver = resolver };
		options.MakeReadOnly();
		var value = new List<WireItem> { new() };
		var expected = JsonSerializer.SerializeToUtf8Bytes(value, SaveArchiveJson.Options);

		var preparing = Task.Run(() => SaveArchiveJson.PrepareContracts(options));
		try
		{
			Assert.True(reached.Wait(TimeSpan.FromSeconds(10)));
			Assert.Equal(expected, JsonSerializer.SerializeToUtf8Bytes(value, options));
		}
		finally
		{
			release.Set();
			await preparing;
		}
	}
}
