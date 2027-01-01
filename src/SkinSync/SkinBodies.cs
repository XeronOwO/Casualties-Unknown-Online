using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Abstractions;
using UnityEngine;

namespace SkinSyncMod;

/// <summary>Track bodies by instance, including a disabled medical display copy.
/// Terminal cleanup and stock restoration happen before releasing textures.</summary>
internal sealed class SkinBodies
{
	private sealed class Look(string key, SkinSyncSettings settings)
	{
		internal string Key { get; } = key;
		internal SkinSyncSettings Settings { get; } = settings;
	}

	private sealed class Applied
	{
		internal int Kind = -1;
		internal ulong Owner;
		internal Look? Look;
	}

	private static SkinBodies? _live;
	private readonly Dictionary<ulong, Look> _looks = [];
	private readonly Dictionary<Body, Applied> _tracked = [];
	private readonly List<Body> _dead = [];
	private bool _blood;
	internal bool Dirty { get; set; }

	internal void Start()
	{
		_live = this;
		foreach (var body in Resources.FindObjectsOfTypeAll<Body>())
		{
			if (body != null && body.gameObject.scene.IsValid())
			{
				Track(body);
			}
		}
	}

	internal static void Track(Body body)
	{
		if (body != null && _live != null && _live._tracked.TryAdd(body, new Applied()))
		{
			_live.Dirty = true;
		}
	}

	internal void Display(ulong owner, string? key, SkinSyncSettings? settings)
	{
		if (key != null && settings != null)
		{
			_looks[owner] = new Look(key, settings);
		}
		else
		{
			_looks.Remove(owner);
		}
		Dirty = true;
	}

	internal void Update(IModNativeApi api, bool active, ulong self, bool vanillaSelf, bool vanillaPeers, bool hideGear, bool blood)
	{
		if (!Dirty)
		{
			return;
		}
		Dirty = false;
		SkinAppearance.HideOwnGear = hideGear;
		BloodRenderConfig.Enabled = blood;
		foreach (var entry in _tracked)
		{
			var body = entry.Key;
			var state = entry.Value;
			if (body == null)
			{
				_dead.Add(body!);
				continue;
			}
			ulong id = 0;
			var known = active ? api.TryGetPlayerBodyOwner(body.GetInstanceID(), out id)
				: PlayerCamera.main != null && PlayerCamera.main.body == body;
			var local = known && (!active || id == self);
			var owner = local ? 0UL : id;
			var go = body.gameObject;
			if (local)
			{
				SkinAppearance.Local = go;
			}
			if (!known && state.Kind == -1)
			{
				continue;
			}
			var look = known && !(local ? vanillaSelf : vanillaPeers) && _looks.TryGetValue(owner, out var value) ? value : null;
			if (look != null && SkinApplier.GetSpriteDict(look.Key) is not { Count: > 0 })
			{
				look = null;
			}
			if (state.Kind == body.charType && state.Owner == owner && state.Look == look && _blood == blood)
			{
				continue;
			}
			if (state.Look != null && (state.Look.Key != look?.Key || state.Kind != body.charType || !known))
			{
				SkinApplier.Forget(go);
			}
			if (known && !local && (state.Kind < 0 || state.Owner != owner) && go.GetComponent<LimbDirWatcher>() != null)
			{
				SkinApplier.EnsureUnassignedRemoteVanilla(go, body.charType);
			}
			state.Kind = known ? body.charType : -1;
			state.Owner = owner;
			state.Look = look;
			if (look != null)
			{
				try
				{
					SkinAppearance.Set(go, look.Settings);
					SkinApplier.ApplySkinToPlayer(go, look.Key, body.charType);
					if (local && !go.TryGetComponent<EquipmentHider>(out _))
					{
						go.AddComponent<EquipmentHider>();
					}
				}
				catch (Exception)
				{
					SkinApplier.Forget(go);
					SkinDiagnostics.Warn("body rendering");
				}
			}
		}
		_blood = blood;
		foreach (var dead in _dead)
		{
			_tracked.Remove(dead);
		}
		if (_dead.Count != 0)
		{
			SkinApplier.PruneDeadObjects();
			AccessoryAttacher.PruneDeadBodies();
			_dead.Clear();
		}
		SkinAppearance.Prune();
	}

	internal void Unloaded()
	{
		SkinApplier.OnSceneChanged();
		Dirty = true;
	}

	internal void Reset()
	{
		foreach (var entry in _tracked)
		{
			if (entry.Key != null && entry.Value.Look != null)
			{
				SkinApplier.Forget(entry.Key.gameObject);
			}
			entry.Value.Kind = -1;
			entry.Value.Look = null;
		}
		SkinAppearance.Local = null;
		if (_looks.TryGetValue(0, out var local))
		{
			_looks.Clear();
			_looks[0] = local;
		}
		else
		{
			_looks.Clear();
		}
		Unloaded();
	}

	internal void Stop()
	{
		_live = null;
		_tracked.Clear();
		_looks.Clear();
	}
}
