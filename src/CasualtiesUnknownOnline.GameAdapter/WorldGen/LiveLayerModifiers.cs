using System;
using System.Collections.Generic;
using System.Globalization;
using CasualtiesUnknownOnline.GameAdapter.World;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.World;
using CasualtiesUnknownOnline.Runtime.Localization;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.World;
using Microsoft.Extensions.Logging;
using UnityEngine;
using Random = UnityEngine.Random;

namespace CasualtiesUnknownOnline.GameAdapter.WorldGen;

/// <summary>Replay the current layer's operator choices after native generation, then consume each live change once.</summary>
internal sealed class LiveLayerModifiers(ISessionControl session, RunDecisionService decisions,
	ILocalizationService localization, ILogger<LiveLayerModifiers> log)
{
	private readonly Queue<LayerModifierChange> _pending = new();
	private ulong _revision;
	private bool _ready;
	private float _baseFog;

	internal void Reset()
	{
		_pending.Clear();
		_revision = 0;
		_ready = false;
	}

	internal void OnBatch(CommittedBatch batch)
	{
		for (var i = 0; i < batch.Events.Count; i++)
		{
			if (batch.Events[i] is LayerModifierDecidedEvent { Run: var run } && run.ModifierRevision > _revision
				&& (_ready || (session.LocalInWorld && LocalTravel.Ready)))
			{
				_pending.Enqueue(run.ModifierChanges[^1]);
			}
		}
	}

	internal void Update()
	{
		if (!session.SessionActive || !session.LocalInWorld || decisions.Run is not { } run
			|| (_ready && run.ModifierRevision <= _revision && _pending.Count == 0)
			|| !LocalTravel.Ready || WorldGeneration.world.generatingWorld)
		{
			return;
		}
		var world = WorldGeneration.world;
		if (!_ready)
		{
			_baseFog = world.biomeDepth == 5 ? world.fogAmount : 0f;
			_ready = true;
		}

		// Two commands in the same frame may share a slot. Do not collapse a live one-shot effect.
		while (_pending.Count != 0)
		{
			Apply(world, _pending.Dequeue(), live: true);
		}
		if (_revision < run.ModifierRevision)
		{
			foreach (var change in run.ModifierChanges)
			{
				Apply(world, change, live: false);
			}
		}
	}

	private void Apply(WorldGeneration world, LayerModifierChange change, bool live)
	{
		if (change.Revision <= _revision)
		{
			return;
		}
		_revision = change.Revision;
		try
		{
			var index = change.Index;
			var group = LayerModifierChange.Group(index);
			var all = LayerModifier.availableModifiers;
			foreach (var other in all)
			{
				if (other.active && LayerModifierChange.Group(other.modifierIndex) == group
					&& (!change.Enabled || other.modifierIndex != index))
				{
					other.Disable(world);
					other.active = false;
				}
			}

			var modifier = all[index];
			if (change.Enabled && (!modifier.active || index is 5 or 6 or 11 or 18))
			{
				Enable(world, modifier, change, live);
				modifier.active = true;
			}
			if (index is 0 or 7)
			{
				world.SetFog(all[0].active ? 1f : all[7].active ? 0.8f : _baseFog);
			}
			if (index == 12 && WWMRLight.inst != null)
			{
				WWMRLight.inst.light.enabled = world.biomeDepth == 9 || world.specialLightEnable;
			}
			if (live)
			{
				Notify(change);
			}
		}
		catch (Exception ex)
		{
			log.LogError(ex, "Could not apply layer modifier {Index} at revision {Revision}.", change.Index, change.Revision);
		}
	}

	private void Enable(WorldGeneration world, LayerModifier modifier, LayerModifierChange change, bool live)
	{
		switch (change.Index)
		{
			case 5:
				var placed = change.Water!.Apply(FluidManager.main.fluid, HarmonyTraverse.ReadWorldBlocks(world)!, out var existing, out var skipped);
				log.LogInformation("[LayerMod] Flood revision {Revision} added {Cells} water cells, found {Existing} already wet and protected {Skipped} other cells.",
					change.Revision, placed, existing, skipped);
				break;
			case LayerModifierDraw.Dry:
				LayerModifierApplyPatch.ApplyDry(FluidManager.main.fluid, preserve: false);
				break;
			case 8 or 9:
				// Spawn once. The ordinary enemy, trap and item streams own the resulting objects.
				if (live && session.Role == SessionRole.Host)
				{
					modifier.Initialize(world);
				}
				break;
			case 11 or 18:
				var state = Random.state;
				try
				{
					Random.InitState(change.Seed);
					modifier.Initialize(world);
				}
				finally
				{
					Random.state = state;
				}
				break;
			case 16 or 17 when !live:
				// A character restore already includes happiness earned or lost on previous activations.
				PlayerCamera.main.body.layerModifierHappiness = change.Index == 16 ? 10f : -10f;
				break;
			default:
				modifier.Initialize(world);
				break;
		}
	}

	private void Notify(LayerModifierChange change)
	{
		var key = "layermodifier" + change.Index.ToString(CultureInfo.InvariantCulture);
		var text = change.Enabled ? Locale.GetOther(key + "dsc") : localization.Format("native.modifier_disabled", Locale.GetOther(key));
		var camera = PlayerCamera.main;
		camera.DoAlert("<color=\"orange\">" + text + "</color>", false);
		var panel = camera.alertBack.rectTransform;
		if (panel.parent is RectTransform parent)
		{
			// Native places ordinary alerts at -400. Keep the whole notice inside shorter UI canvases.
			var offset = Mathf.Min(400f, parent.rect.height * 0.36f);
			panel.anchoredPosition = new Vector2(0f, -offset);
		}
	}
}
