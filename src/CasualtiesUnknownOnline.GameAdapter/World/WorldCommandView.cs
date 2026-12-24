using CasualtiesUnknownOnline.GameAdapter.Patches;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Session.Commands;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.World;

internal sealed class WorldCommandView : IWorldCommandView
{
	public int LayerIndex => HarmonyTraverse.ReadBiomeDepth();
	public bool DebugKeyAvailable => IsDebugKeyAvailable();

	internal static bool IsDebugKeyAvailable()
	{
		if (SettingsKeybindCapturePatch.IsWaiting || Settings.settings is null)
		{
			return false;
		}

		foreach (var setting in Settings.settings)
		{
			if (setting is SettingKeybind bind && bind.value == KeyCode.F3)
			{
				return false;
			}
		}

		return true;
	}

	public bool TryRead(out WorldCoordinates grid, out NetVector2 player, out NetVector2? cursor)
	{
		grid = default;
		player = default;
		cursor = null;
		if (!LocalTravel.Ready)
		{
			return false;
		}

		var world = WorldGeneration.world;
		grid = new WorldCoordinates((int)world.width, (int)world.height);
		var body = PlayerCamera.main.body.transform.position;
		player = new NetVector2(body.x, body.y);
		var camera = Camera.main;
		var screen = Input.mousePosition;
		if (camera != null && camera.pixelRect.Contains(screen))
		{
			var position = camera.ScreenToWorldPoint(screen);
			var pointer = new NetVector2(position.x, position.y);
			if (grid.TryCell(pointer, out _))
			{
				cursor = pointer;
			}
		}

		return true;
	}
}
