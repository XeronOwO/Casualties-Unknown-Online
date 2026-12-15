using System;
using System.IO;
using System.Linq;
using System.Runtime.Loader;
using System.Text.Json;
using System.Text.Json.Serialization;
using BepInEx.Logging;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.Runtime;
using CasualtiesUnknownOnline.Runtime.Networking;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using CasualtiesUnknownOnline.Runtime.Steam;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.ModTool;

internal static class OfflineHost
{
	internal static bool Check(string[] files, string? custody = null)
	{
		var diagnostics = new Diagnostics();
		var lobby = new LocalLobby();
		var assemblies = files.Select(PluginFile.Read).ToArray();
		foreach (var file in assemblies)
		{
			AssemblyLoadContext.Default.LoadFromAssemblyPath(file.Path);
		}
		using var services = CuoBootstrap.BuildServiceProvider(new ManualLogSource("ModTool"), Path.GetTempPath(), extraRegistrations: collection =>
		{
			collection.RemoveAll<ILoggerProvider>();
			collection.AddSingleton<ILoggerProvider>(diagnostics);
			collection.Replace(ServiceDescriptor.Singleton<ISteamService>(lobby));
			collection.Replace(ServiceDescriptor.Singleton<INetworkTransport>(lobby));
			collection.Replace(ServiceDescriptor.Singleton<ITransportIdentity>(lobby));
		});
		ICuoService session = services.GetRequiredService<SessionService>();
		var mods = services.GetRequiredService<ModService>();
		session.Initialize();
		ModManifest[] loaded;
		string[] entries;
		string fingerprint;
		try
		{
			mods.Initialize();
			mods.Start();
			mods.Update();
			loaded = [.. mods.CurrentModManifests];
			entries = [.. mods.Entries.Select(e => $"{e.ModId}/{e.Definition.Kind}/{e.Definition.Id}@{e.Definition.SchemaVersion}")];
			fingerprint = services.GetRequiredService<ModContentStore>().Fingerprint;
			foreach (var file in assemblies)
			{
				if (file.Mods.Count == 0)
				{
					diagnostics.Messages.Add($"{file.Name}: missing [CuoMod] on a public ICuoMod class.");
				}
				foreach (var declaration in file.Mods.Where(m => !loaded.Any(mod => mod.Id == m.Id)))
				{
					diagnostics.Messages.Add($"{file.Name}: {declaration.Type} ({declaration.Id}) did not load. Check its dependencies and public, concrete ICuoMod implementation.");
				}
			}
			if (custody != null && diagnostics.Messages.Count == 0)
			{
				Exercise(mods.CommandsFor(custody) ?? throw new ArgumentException($"No loaded mod named {custody}."),
					lobby, services.GetRequiredService<ItemKernelAuthority>());
			}
		}
		finally
		{
			mods.Stop();
			session.Stop();
			mods.Dispose();
		}
		var ok = diagnostics.Messages.Count == 0;
		Console.WriteLine(JsonSerializer.Serialize(new
		{
			ok,
			assemblies = assemblies.Select(a => new { a.Name, a.Sha256 }),
			loaded,
			entries,
			fingerprint,
			custody,
			diagnostics = diagnostics.Messages,
		}, new JsonSerializerOptions { WriteIndented = true, Converters = { new JsonStringEnumConverter() } }));
		return ok;
	}

	private static void Exercise(IModCommands commands, LocalLobby lobby, ItemKernelAuthority kernel)
	{
		var owner = lobby.LocalSteamId;
		if (commands.TryExecute("holder", ["62"], _ => throw new InvalidOperationException("Host callback outside a session.")))
		{
			throw new InvalidOperationException("Host action accepted outside a session.");
		}
		lobby.Open();
		try
		{
			Require(kernel.TrySpawnCarried(owner, 61, "backpack", Item(61, "backpack"), out _, out _), "create the pack");
			Require(kernel.TrySpawn(owner, new ItemIdentity(62, "bandage"), ItemLocation.Contained(new ActorId(owner), 61), Item(62, "bandage"), out _, out _), "fill the pack");
			Expect("62", "1001");
			Require(kernel.TryTransfer(owner, 61, new ActorId(2001), null, out _, out _), "transfer the pack");
			Expect("62", "2001");
			Require(kernel.TryDrop(2001, 61, ItemLocation.World(1, 1), null, out _, out _), "drop the pack");
			Expect("62", "0");
			Expect("999", "unknown");
		}
		finally
		{
			lobby.LeaveLobby();
		}

		void Expect(string id, string expected)
		{
			IModCommandResult? reply = null;
			Require(commands.TryExecute("holder", [id], result => reply = result), "execute the registered holder command");
			if (reply is not { Success: true } || reply.Output != expected || reply.RequesterSteamId != owner)
			{
				throw new InvalidOperationException($"holder {id} expected {expected}, got {reply?.Error ?? reply?.Output ?? "no result"}.");
			}
		}
		static CharacterItemMsg Item(ulong id, string name) => new() { InstanceId = id, ItemId = name, Condition = 1 };
		static void Require(bool success, string action)
		{
			if (!success)
			{
				throw new InvalidOperationException($"Could not {action}.");
			}
		}
	}
}
