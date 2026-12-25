using CasualtiesUnknownOnline.Abstractions;
using HarmonyLib;
using Microsoft.Extensions.Logging;
using UnityEngine;

namespace CasualtiesUnknownOnline.Music;

[CuoMod("cuo.music", "Music Share", "0.2.0", NetworkMode = NetworkMode.ClientOnly,
	Permissions = ModPermission.SendNetworkMessage,
	NativeBinding = "Body.UseItem, Body.UseItemInHand, MP3Menu and MusicManager",
	Description = "Play a personal track for the room from the game's MP3 player.")]
public sealed class MusicMod : ICuoMod
{
	private static bool _patched;
	private readonly MusicDevice _device = new();
	private MusicShareService? _room;
	private bool _available;
	internal IModContext Context { get; private set; } = null!;

	internal MusicShareService? Room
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
				_room = new MusicShareService(session.IsHost, _device, () => Time.realtimeSinceStartupAsDouble, Send);
				if (session.IsHost)
				{
					foreach (var id in session.MemberSteamIds)
					{
						_room.Join(id);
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
		context.Logger.LogInformation("[Music] MP3 item bound. Room sharing available: {Available}.", _available);
	}

	private static void RegisterText(IModLocalisation language)
	{
		language.RegisterCatalog("zh", """
			{
			  "cuo.music.share": "与房间共享播放",
			  "cuo.music.pick": "选择个人曲目后可共享",
			  "cuo.music.loading": "正在加载曲目…",
			  "cuo.music.progress": "同步中 {0}% · 取消",
			  "cuo.music.stop": "停止共享播放",
			  "cuo.music.leave": "停止收听",
			  "cuo.music.sending": "MP3 正在同步给房间，准备好后将一起播放。",
			  "cuo.music.receiving": "正在接收房间的 MP3 曲目。",
			  "cuo.music.playing": "MP3 正在与房间同步播放。",
			  "cuo.music.skipped": "有成员未能及时接收，其他人继续播放。",
			  "cuo.music.failed": "MP3 同步中断，可重新选曲。",
			  "cuo.music.unreadable": "无法读取曲目。请检查文件是否仍在，大小需在 48 MiB 以内。"
			}
			""");
		language.RegisterCatalog("en", """
			{
			  "cuo.music.share": "Play for everyone",
			  "cuo.music.pick": "Select a custom track to share",
			  "cuo.music.loading": "Loading tracks…",
			  "cuo.music.progress": "Syncing {0}% · Cancel",
			  "cuo.music.stop": "Stop sharing",
			  "cuo.music.leave": "Stop listening",
			  "cuo.music.sending": "Sharing your MP3 selection. Playback starts when the room is ready.",
			  "cuo.music.receiving": "Receiving a track from the room’s MP3 player.",
			  "cuo.music.playing": "Playing the MP3 selection together.",
			  "cuo.music.skipped": "One listener timed out. Playback continues for everyone else.",
			  "cuo.music.failed": "MP3 sync interrupted. Choose a track to retry.",
			  "cuo.music.unreadable": "Check that the track still exists and is no larger than 48 MiB."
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
		_room?.Cancel(notify: false);
		_room = null;
		MusicGate.Reset();
	}

	public void Initialize()
	{
	}

	public void Start()
	{
	}

	public void Update()
	{
		MusicMenu.Refresh();
		if (_room == null)
		{
			return;
		}
		if (!Context.Session.SessionActive)
		{
			EndSession();
			return;
		}
		MusicGate.Tick(_room, _device);
		_device.Tick();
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
