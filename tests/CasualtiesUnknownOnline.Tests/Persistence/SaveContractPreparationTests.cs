using System;
using System.Collections.Generic;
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
