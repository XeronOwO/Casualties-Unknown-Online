using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Session.World;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CasualtiesUnknownOnline.GameAdapter.World;

/// <summary>Marks a structure child so peers and Continue can recreate the exact authored child.</summary>
internal sealed class NativeStructureChildReplay : MonoBehaviour
{
	internal string ResourcePath { get; private set; } = string.Empty;
	internal int ChildIndex { get; private set; }

	internal string ReplayId => NativeStructureReplayAddressCodec.Format(ResourcePath, ChildIndex);

	internal void Initialize(string resourcePath, int childIndex)
	{
		ResourcePath = resourcePath;
		ChildIndex = childIndex;
	}

	internal RuntimeEntityKey StableCreationKey(ulong creatorSteamId, Vector2 worldPosition) =>
		new(ReplayId, Mathf.FloorToInt(worldPosition.x), Mathf.FloorToInt(worldPosition.y), creatorSteamId, checked((uint)ChildIndex + 1));

	internal static bool IsReplayId(string value) => NativeStructureReplayAddressCodec.TryParse(value, out _);

	internal static GameObject? Instantiate(string replayId, Vector2 position)
	{
		if (!NativeStructureReplayAddressCodec.TryParse(replayId, out var address))
		{
			return null;
		}

		var prefab = Resources.Load<GameObject>(address.ResourcePath);
		if (prefab == null || address.ChildIndex >= prefab.transform.childCount)
		{
			return null;
		}

		var source = prefab.transform.GetChild(address.ChildIndex);
		return Object.Instantiate(source.gameObject, position, Quaternion.identity);
	}
}
