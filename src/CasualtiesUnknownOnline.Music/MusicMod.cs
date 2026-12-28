using CasualtiesUnknownOnline.Abstractions;
using HarmonyLib;
using Microsoft.Extensions.Logging;
using UnityEngine;

namespace CasualtiesUnknownOnline.Music;

[CuoMod("cuo.music", "Music Share", "0.2.0", NetworkMode = NetworkMode.ClientOnly,
	Icon = "cuo.music.png", Url = "https://github.com/XeronOwO/Casualties-Unknown-Online/tree/master/src/CasualtiesUnknownOnline.Music",
	Permissions = ModPermission.SendNetworkMessage | ModPermission.ReadGameState,
	NativeBinding = "Body.UseItem, Body.UseItemInHand, MP3Menu and MusicManager",
	Description = "Play music from an MP3 player for nearby listeners.")]
public sealed class MusicMod : ICuoMod
{
	private static bool _patched;
	internal ulong LocalId { get; private set; }
	private MusicRoom? _room;
	private bool _available;
	internal IModContext Context { get; private set; } = null!;

	internal MusicRoom? Room
	{
		get
		{
			var session = Context.Session;
			if (!_available || !session.SessionActive)
			{
				return null;
			}
			if (_room == null || _room.Hosting != session.IsHost)
			{
				EndSession();
				LocalId = session.LocalSteamId;
				_room = new MusicRoom(session.IsHost, () => Time.realtimeSinceStartupAsDouble, Send,
					(device, track) => new MusicDevice(this, device, track), CanUse,
					() => Context.GameState.TryGetPlayerPosition(LocalId, out _, out _));
				if (session.IsHost)
				{
					foreach (var id in session.MemberSteamIds)
					{
						if (id != LocalId)
						{
							_room.Join(id);
						}
					}
				}
			}
			return _room;
		}
	}

	public void Bind(IModContext context)
	{
		Context = context;
		MusicGate.Mod = this;
		RegisterText(context.Localisation);
		_available = context.Packets.Register(new ModPacket(MusicWire.Upload, ModPacketSender.GuestOnly, ModPacketDelivery.HostOnly,
			new ModPacketHandler(ModPacketStage.Apply, packet => Room?.Receive(packet.SenderSteamId, packet.Value))))
			&& context.Packets.Register(new ModPacket(MusicWire.Download, ModPacketSender.HostOnly, ModPacketDelivery.EveryOtherMember,
				new ModPacketHandler(ModPacketStage.Apply, packet => Room?.Receive(packet.SenderSteamId, packet.Value))));
		context.SessionEnded += EndSession;
		context.PlayerJoined += Join;
		context.PlayerLeft += Leave;

		if (!_patched)
		{
			new Harmony(MyPluginInfo.PLUGIN_GUID).PatchAll(typeof(MusicMod).Assembly);
			_patched = true;
		}
		context.Logger.LogInformation("[Music] MP3 item bound. Streaming available: {Available}.", _available);
	}

	private bool CanUse(ulong sender, ulong id) =>
		Context.GameState.TryGetItem(id, out var item) && item.ItemId == "mp3player" && item.OwnerSteamId == sender
		&& item.Location is ModItemLocation.Carried or ModItemLocation.Contained;

	private static void RegisterText(IModLocalisation language)
	{
		language.RegisterCatalog("zh", """
            {
              "cuo.music.catalog.name": "随身听",
              "cuo.music.catalog.description": "用 MP3 播放器放音乐，附近的玩家也能听到。",
              "cuo.music.unavailable": "这台 MP3 播放器暂时无法播放，请稍后再试。",
              "cuo.music.unreadable": "无法读取这首曲目，请选择其他曲目。"
            }
            """);
		language.RegisterCatalog("en", """
            {
              "cuo.music.unavailable": "This MP3 player is unavailable. Try again shortly.",
              "cuo.music.unreadable": "Could not read this track. Choose another song."
            }
            """);
	}

	private void Join(ulong id)
	{
		if (Context.Session.LocalSteamId != id)
		{
			Room?.Join(id);
		}
	}

	private void Leave(ulong id) => _room?.Leave(id);

	private void Send(ulong peer, ModValue frame)
	{
		if (_room?.Hosting == true)
		{
			Context.Packets.SendToPeer(peer, MusicWire.Download, frame);
		}
		else
		{
			Context.Packets.SendToHost(MusicWire.Upload, frame);
		}
	}

	private void EndSession()
	{
		_room?.Clear();
		_room = null;
		MusicMenu.Reset();
	}

	public void Initialize()
	{
	}

	public void Start()
	{
	}

	public void Update()
	{
		if (_room == null)
		{
			return;
		}
		if (!Context.Session.SessionActive)
		{
			EndSession();
			return;
		}

		_room.Tick();
	}

	public void Stop() => EndSession();

	public void Dispose()
	{
		EndSession();
		if (Context != null)
		{
			Context.SessionEnded -= EndSession;
			Context.PlayerJoined -= Join;
			Context.PlayerLeft -= Leave;
		}
		if (MusicGate.Mod == this)
		{
			MusicGate.Mod = null;
		}
	}
}
