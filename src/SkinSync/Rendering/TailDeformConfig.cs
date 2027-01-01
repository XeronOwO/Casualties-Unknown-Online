// Adapted from SkinSync v1.2.14. See ../LICENSE.
#nullable disable
using UnityEngine;

namespace SkinSyncMod;

/// <summary>管理本机尾巴物理形变参数及按角色隔离的远端玩家尾巴配置。</summary>
public static class TailDeformConfig
{
	public static TailDeformParams Defaults => new TailDeformParams
	{
		Enabled = true,
		FrontGuard = true,
		Segments = 10,
		ConstraintIters = 6,
		Damping = 0.45f,
		SpeedDamping = 0.05f,
		Stiffness = 1.0f,
		GravityX = 0f,
		GravityY = -1.2f,
		WindFreq = 1.2f,
		WindAmp = 0.012f,
		SpeedDisturb = 0.005f,
		MaxBendDeg = 18f,
		AnchorFollow = 1.0f,
		Smoothness = 0.55f,
		FrontGuardMargin = 0.05f,
		MaxStep = 0.15f,
		MaxFixedDt = 0.02f,
	};

	internal static TailDeformParams ResolveFor(GameObject owner, Body body = null)
		=> SkinAppearance.For(owner)?.Tail ?? Defaults;
}
