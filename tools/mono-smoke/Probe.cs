using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Configuration;
using CasualtiesUnknownOnline.Runtime.Logging;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using Mapster;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Reflection.Emit;
using System.Text;
using System.Text.Json;

namespace CasualtiesUnknownOnline.Tools.MonoSmoke;

public sealed class MappedMessage
{
	public ulong SenderSteamId { get; set; }
	public string Text { get; set; }
}

public sealed class Consumer(ChatMsg message)
{
	public ChatMsg Message { get; } = message;
}

internal static class Probe
{
	private const string Archive = "Persistence.SaveArchiveJson";
	private const string Codec = "Session.Mods.ModValueCodec";
	private static int _failures;

	private static int Main()
	{
		if (!File.Exists("CasualtiesUnknownOnline.Runtime.dll"))
		{
			// Install the resolver before Mono compiles any method that uses the embedded dependencies.
			var resolver = Assembly.Load("CasualtiesUnknownOnline").GetType("CasualtiesUnknownOnline.PackedAssemblyResolver", true);
			resolver.GetMethod("Install", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
		}

		return RunChecks();
	}

	private static int RunChecks()
	{
		Run("CUO exception source location", ExceptionLocation);
		Run("NetPacket.Encode/DecodePayload", Packet);
		Run("System.Text.Json", Json);
		Run("SaveArchiveJson.Serialize", () => Serialize());
		Run("SaveArchiveJson.Deserialize", () => CheckMessage(Deserialize<ChatMsg>(Serialize())));
		Run("SaveArchiveJson.HasProperties", Properties);
		Run("SaveArchiveJson finite Single", FiniteSingle);
		Run("ModValueCodec.TryEncode/TryDecode", ModCodec);
		if (File.Exists("CasualtiesUnknownOnline.Runtime.dll"))
		{
			Run("Bundled mod discovery and icons", BundledMods);
			Run("MP3 streaming codec", MusicCodec);
		}
		Run("Mapster", Adapt);
		Run("CharacterDataMapper.Configure/Compile", CharacterMapping);
		Run("Dependency injection", ResolveServices);
		Run("Reflection.Emit", Emit);
		Run("Vector<int>", Vectors);
		Run("Profile blocked and busy callers", ProfileProbe.Run);
		Run("Plugin types", () => Assembly.Load("CasualtiesUnknownOnline").GetTypes());
		Run("Runtime types", () => Assembly.Load("CasualtiesUnknownOnline.Runtime").GetTypes());
		Run("Game adapter types", () => Assembly.Load("CasualtiesUnknownOnline.GameAdapter").GetTypes());
		if (_failures > 0)
		{
			foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
			{
				if (!assembly.IsDynamic)
				{
					Console.WriteLine($"Loaded: {assembly.GetName().Name} {assembly.GetName().Version} {assembly.Location}");
				}
			}
		}

		Console.WriteLine("Failures: " + _failures);
		return _failures;
	}

	private static void ExceptionLocation()
	{
		try
		{
			ModValue.Map(("", ModValue.Boolean(false)));
		}
		catch (ArgumentException ex) when (ex.ParamName == "fields")
		{
			var options = new MutableOptionsMonitor<LoggingOptions>(new LoggingOptions());
			using (var provider = new RollingFileLoggerProvider(Environment.CurrentDirectory, null, options))
			{
				provider.CreateLogger("Probe").LogError(ex, "Expected invalid field");
			}

			var log = File.ReadAllText("latest.log");
			Console.WriteLine(log);
			Check(log.Contains(ex.ToString()) && ex.ToString().Contains("ModValue.cs:") && !log.Contains("ModValue.cs:0"));
			return;
		}

		throw new InvalidOperationException("An empty field name was accepted.");
	}

	private static void Run(string name, Action check)
	{
		try
		{
			check();
			Console.WriteLine("PASS " + name);
		}
		catch (Exception ex)
		{
			_failures++;
			Console.Error.WriteLine($"FAIL {name}: {ex}");
		}
	}

	private static void Check(bool valid)
	{
		if (!valid)
		{
			throw new InvalidOperationException("Unexpected result.");
		}
	}

	private static ChatMsg Sample() => new() { SenderSteamId = ulong.MaxValue, Text = "CUO \u8054\u673a " + new string('a', 800) };

	private static void CheckMessage(ChatMsg value) => Check(value.SenderSteamId == ulong.MaxValue && value.Text == Sample().Text);

	private static void Packet()
	{
		var message = Sample();
		for (var i = 0; i < 6; i++)
		{
			var bytes = NetPacket.Encode(NetMsg.Chat, message);
			Check(bytes[0] == (byte)NetMsg.Chat);
			CheckMessage(NetPacket.DecodePayload<ChatMsg>(bytes));
		}
	}

	private static void Json() => CheckMessage(JsonSerializer.Deserialize<ChatMsg>(JsonSerializer.Serialize(Sample())));

	// Exercise the shipped internal implementations without granting the probe friend access.
	private static MethodInfo RuntimeMethod(string type, string name)
	{
		var owner = Assembly.Load("CasualtiesUnknownOnline.Runtime").GetType("CasualtiesUnknownOnline.Runtime." + type, true);
		return owner.GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static) ?? throw new MissingMethodException(owner.FullName, name);
	}

	private static byte[] Serialize()
	{
		var bytes = (byte[])RuntimeMethod(Archive, "Serialize").MakeGenericMethod(typeof(ChatMsg)).Invoke(null, [Sample()]);
		Check(bytes[^1] == '\n');
		return bytes;
	}

	private static T Deserialize<T>(byte[] bytes) => (T)RuntimeMethod(Archive, "Deserialize").MakeGenericMethod(typeof(T)).Invoke(null, [bytes]);

	private static void Properties()
	{
		string[] names = ["senderSteamId", "text"];
		Check((bool)RuntimeMethod(Archive, "HasProperties").Invoke(null, [Serialize(), names]));
	}

	private static void FiniteSingle()
	{
		Check(Deserialize<float>(Encoding.UTF8.GetBytes("1.5")) == 1.5f);
		try
		{
			Deserialize<float>(Encoding.UTF8.GetBytes("1e100"));
		}
		catch (TargetInvocationException ex) when (ex.InnerException is JsonException)
		{
			return;
		}

		throw new InvalidOperationException("An overflowing Single was accepted.");
	}

	private static void ModCodec()
	{
		var binary = new byte[32 * 1024];
		for (var i = 0; i < binary.Length; i++)
		{
			binary[i] = unchecked((byte)i);
		}

		var sample = ModValue.Map(("text", ModValue.Text(Sample().Text)), ("binary", ModValue.Binary(binary)),
			("list", ModValue.List(ModValue.Integer(-42), ModValue.Number(1.5), ModValue.Boolean(true))));
		object[] encode = [sample, 65536, null, null];
		Check((bool)RuntimeMethod(Codec, "TryEncode").Invoke(null, encode) && encode[3] is null);
		object[] decode = [encode[2], 65536, null, null];
		Check((bool)RuntimeMethod(Codec, "TryDecode").Invoke(null, decode) && decode[3] is null && sample.Equals(decode[2]));
	}

	private static void BundledMods()
	{
		string[] projects = ["PinyinSearch", "PinyinSearch.Core", "RecursiveCrafting", "RecursiveCrafting.Core",
			"MusicShare", "MusicShare.Core", "CasualtiesCraft", "SkinSync"];
		var assemblies = projects.Select(Assembly.Load).ToArray();
		var mods = new ModRegistry(NullLogger<ModRegistry>.Instance).Discover(assemblies);
		string[] ids = ["cuo.pinyinsearch", "cuo.recursivecrafting", "cuo.music", "casualties_craft", "skin_sync"];
		Check(mods.Count == ids.Length);
		foreach (var id in ids)
		{
			var mod = mods.Single(entry => entry.Manifest.Id == id);
			var assembly = mod.Type.Assembly;
			Check(mod.Manifest.Url.EndsWith("/src/" + assembly.GetName().Name, StringComparison.Ordinal));
			using var icon = assembly.GetManifestResourceStream(mod.Manifest.Icon);
			Check(icon != null && icon.Length > 0);
			Console.WriteLine($"Discovered {id} in {assembly.GetName().Name}");
		}
	}

	private static void MusicCodec()
	{
		const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
		var music = Assembly.Load("MusicShare.Core");
		var encoder = music.GetType("MusicShare.Core.MusicEncoder", true);
		var decoder = music.GetType("MusicShare.Core.MusicDecoder", true);
		using var sender = (IDisposable)Activator.CreateInstance(encoder, flags, null, [32000, 1, 32000], null);
		var track = encoder.GetProperty("Track", flags).GetValue(sender);
		var page = encoder.GetMethod("Encode", flags).Invoke(sender, [new float[32000]]);
		using var receiver = (IDisposable)Activator.CreateInstance(decoder, flags | BindingFlags.Public, null, [track], null);
		var samples = (float[])decoder.GetMethod("Decode", flags).Invoke(receiver, [page]);
		Check(samples.Length == 48000);
	}

	private static void Adapt()
	{
		var message = Sample();
		var mapped = message.Adapt<MappedMessage>();
		Check(mapped.Text == message.Text && mapped.SenderSteamId == message.SenderSteamId);
	}

	private static void CharacterMapping()
	{
		var adapter = Assembly.Load("CasualtiesUnknownOnline.GameAdapter");
		adapter.GetType("CasualtiesUnknownOnline.GameAdapter.Character.CharacterDataMapper", true).GetMethod("Configure").Invoke(null, null);
		TypeAdapterConfig.GlobalSettings.Compile();
	}

	private static void ResolveServices()
	{
		var message = Sample();
		using var provider = new ServiceCollection().AddSingleton(message).AddTransient<Consumer>().BuildServiceProvider();
		for (var i = 0; i < 10; i++)
		{
			Check(provider.GetRequiredService<Consumer>().Message == message);
		}
	}

	private static void Emit()
	{
		var method = new DynamicMethod("CuoDynamic", typeof(int), Type.EmptyTypes);
		var il = method.GetILGenerator();
		il.Emit(OpCodes.Ldc_I4, 42);
		il.Emit(OpCodes.Ret);
		Check(((Func<int>)method.CreateDelegate(typeof(Func<int>)))() == 42);
	}

	private static void Vectors()
	{
		var vector = new Vector<int>(9);
		Check((vector + vector)[0] == 18);
	}
}
