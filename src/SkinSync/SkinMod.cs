using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CasualtiesUnknownOnline.Abstractions;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SkinSyncMod;

[CuoModText("zh", "皮肤同步", "预览并穿上本地皮肤。房间中安装此模组的人可以看到彼此的外观。")]
[CuoMod("skin_sync", "Skin Sync", "1.2.14", NetworkMode = NetworkMode.Cosmetic,
	Permissions = ModPermission.SendNetworkMessage | ModPermission.AccessNativeApi,
	NativeBinding = "Body.Awake, Body.DoFurTuft, Limb.Awake, FacialExpression.Start, WoundView, BleedParticle.Update",
	Icon = "skin.png", Url = "https://github.com/XeronOwO/Casualties-Unknown-Online/tree/master/src/SkinSync",
	Description = "Preview local skins and see other participants' appearances in your room.")]
public sealed class SkinMod : ICuoMod
{
	private SkinWardrobe _wardrobe = null!;
	private readonly Harmony _patches = new("cuo.skin_sync");
	private readonly SkinBodies _bodies = new();
	private readonly HashSet<string> _installed = new(StringComparer.Ordinal);
	private readonly Dictionary<string, Task<Dictionary<string, byte[]>>> _decodes = [];
	private readonly HashSet<ulong> _members = [];
	private IModContext _context = null!;
	private SkinRoom _room = null!;
	private bool _stopped;
	private float _refreshAt;
	private bool _active;
	private ulong _self;

	public void Bind(IModContext context)
	{
		_context = context;
		SkinDiagnostics.Log = context.Logger;
		_room = new SkinRoom((peer, data) => context.Network.SendCosmetic(peer, ModValue.Binary(data)),
			_installed.Contains, _bodies.Display, (key, bytes) => _decodes[key] = Task.Run(() => SkinBundle.Decode(bytes)));
		_wardrobe = new SkinWardrobe(context, _room, _bodies, Install);
		_wardrobe.BindPage();
		context.Network.CosmeticReceived += Receive;
		context.SessionEnded += ClearRoom;
		context.PlayerJoined += Join;
		context.PlayerLeft += Leave;
	}

	public void Initialize()
	{
		_patches.PatchAll(typeof(SkinMod).Assembly);
		SceneManager.sceneUnloaded += Unloaded;
	}

	public void Start()
	{
		_bodies.Start();
		_wardrobe.Scan(true);
	}

	public void Update()
	{
		if (_stopped)
		{
			return;
		}
		var now = Time.realtimeSinceStartup;
		if (now >= _refreshAt)
		{
			_refreshAt = now + 0.25f;
			var session = _context.Session;
			_active = session.SessionActive;
			_self = session.LocalSteamId;
			if (_active)
			{
				foreach (var id in session.MemberSteamIds)
				{
					Join(id);
				}
				foreach (var id in _members.Where(id => !session.MemberSteamIds.Contains(id)).ToArray())
				{
					Leave(id);
				}
			}
			else if (_members.Count > 0)
			{
				ClearRoom();
			}
			AccessoryEnforcer.Active = _wardrobe.MatchGear;
			AccessoryAttacher.EnforceWearableSlots(AccessoryEnforcer.Active);
			_bodies.Dirty = true;
		}

		_wardrobe.PumpLibrary(now);
		if (_active)
		{
			_room.Tick(now);
		}
		foreach (var pair in _decodes)
		{
			if (!pair.Value.IsCompleted)
			{
				continue;
			}
			_decodes.Remove(pair.Key);
			var success = pair.Value.Status == TaskStatus.RanToCompletion;
			if (success && _room.Uses(pair.Key))
			{
				Install(pair.Key, pair.Value.Result);
			}
			if (!success)
			{
				_ = pair.Value.Exception;
				SkinDiagnostics.Warn("skin data");
			}
			_room.Decoded(pair.Key, success);
			break;
		}
		_bodies.Dirty |= SkinSprites.Pump();
		_bodies.Update(_context.NativeApi, _active, _self, _wardrobe.OriginalSelf, _wardrobe.OriginalPeers, _wardrobe.HideGear, _wardrobe.UseBlood);
		if (_installed.Count != 0 && !_bodies.Dirty)
		{
			_installed.RemoveWhere(Unused);
		}
	}

	private void Install(string hash, Dictionary<string, byte[]> pack)
	{
		if (_installed.Add(hash))
		{
			SkinAssets.Install(hash, pack);
			SkinSprites.Queue(hash);
		}
	}

	private bool Unused(string hash)
	{
		if (hash == _wardrobe.ActiveHash || _room.Uses(hash))
		{
			return false;
		}
		SkinAssets.Remove(hash);
		return true;
	}

	private void Join(ulong id)
	{
		if (id != 0 && id != (_self != 0 ? _self : _context.Session.LocalSteamId) && _members.Add(id))
		{
			_room.Join(id);
		}
	}

	private void Leave(ulong id)
	{
		_members.Remove(id);
		_room.Leave(id);
	}

	private void Receive(ulong id, ModValue value)
	{
		if (value.TryGetBinary(out var data))
		{
			if (!_members.Contains(id) && _context.Session.MemberSteamIds.Contains(id))
			{
				Join(id);
			}
			_room.Receive(id, data);
		}
	}

	private void Unloaded(Scene scene) => _bodies.Unloaded();

	private void ClearRoom()
	{
		_active = false;
		_self = 0;
		_members.Clear();
		_room.Clear();
		_decodes.Clear();
		_bodies.Reset();
		AccessoryAttacher.PruneDeadBodies();
		BloodAttacher.ClearCaches();
		_installed.RemoveWhere(Unused);
		_refreshAt = 0;
	}

	public void Stop()
	{
		if (_stopped)
		{
			return;
		}
		_stopped = true;
		_context.Network.CosmeticReceived -= Receive;
		_context.SessionEnded -= ClearRoom;
		_context.PlayerJoined -= Join;
		_context.PlayerLeft -= Leave;
		_wardrobe.Stop();
		SceneManager.sceneUnloaded -= Unloaded;
		_room.Publish([], []);
		SkinPreviewRenderer.ClearPreview();
		ClearRoom();
		_bodies.Stop();
		_patches.UnpatchSelf();
		SkinDiagnostics.Log = null;
	}

	public void Dispose() => Stop();
}
