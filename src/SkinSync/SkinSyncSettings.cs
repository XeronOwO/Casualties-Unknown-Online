using System.Collections.Generic;

namespace SkinSyncMod;

internal sealed class SkinSyncSettings
{
	public TailDeformParams Tail = TailDeformConfig.Defaults;
	public Dictionary<string, AccessoryOverride> Accessories = new();

	internal sealed class AccessoryOverride
	{
		public bool? Enabled;
		public int? OffX;
		public int? OffY;
		public float? Rotation;
		public int? ZOrder;
	}

	internal AccessoryOverride? GetAccessoryOverride(string skinId, string id) =>
		!string.IsNullOrEmpty(id) && Accessories.TryGetValue(id, out var value) ? value : null;
}
