using CasualtiesUnknownOnline.GameAdapter.Character;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Commands;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.World;

internal sealed class LocalTravel : ILocalTravel
{
	internal static bool Ready => HarmonyTraverse.HasLiveWorld && WorldGeneration.world.worldExists
		&& !HarmonyTraverse.IsRegenerating() && !WorldGeneration.world.cutsceneActive && PlayerCamera.main.body != null;

	public bool TryAdvance(int? target, out int layer)
	{
		layer = target ?? HarmonyTraverse.ReadBiomeDepth() + 1;
		return Ready && HarmonyTraverse.ReadBiomeDepth() != 11
			&& WorldGeneration.world.biomeOverride != WorldGeneration.OverrideSceneType.Tutorial
			&& DirectedLayerChange.Start(WorldGeneration.world, layer);
	}

	public bool Apply(TravelInstructionMsg instruction)
	{
		if (!Ready || !instruction.IsValid)
		{
			return false;
		}

		var world = WorldGeneration.world;
		var camera = PlayerCamera.main;
		var body = camera.body;
		switch (instruction.Action)
		{
			case TravelAction.Teleport:
				var point = instruction.Position!;
				var grid = new WorldCoordinates((int)world.width, (int)world.height);
				if (!grid.TryCell(new NetVector2(point.X, point.Y), out _))
				{
					return false;
				}

				var position = new Vector2(point.X, point.Y);
				body.rb.velocity = Vector2.zero;
				body.lastTimeStepVelocity = Vector2.zero;
				body.rb.position = position;
				body.transform.position = position;
				var view = camera.transform;
				view.position = new Vector3(point.X, point.Y, view.position.z);
				if (ConsoleScript.instance != null)
				{
					ConsoleScript.instance.noClipPos = position;
				}
				return true;
			case TravelAction.NoClip:
				ConsoleScript.CheckForConsole();
				var console = ConsoleScript.instance;
				if (console == null)
				{
					return false;
				}

				console.noClip = instruction.Enabled ?? !console.noClip;
				console.noClipPos = body.transform.position;
				body.rb.velocity = Vector2.zero;
				body.lastTimeStepVelocity = Vector2.zero;
				// Leaving flight mid-ride must not re-enable gravity before the rider is released.
				body.rb.simulated = !console.noClip && !CarriedBodyDriver.IsCarrying(body);
				return true;
			case TravelAction.Unchipped:
				world.SetUnchipped(instruction.Enabled!.Value);
				return true;
			default:
				return false;
		}
	}
}
