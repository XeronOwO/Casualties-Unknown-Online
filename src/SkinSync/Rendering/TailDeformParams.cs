// Adapted from SkinSync v1.2.14. See ../LICENSE.
#nullable disable
namespace SkinSyncMod;

/// <summary>单套尾巴物理形变参数快照。</summary>
public struct TailDeformParams
{
	public bool Enabled;
	public bool FrontGuard;
	public int Segments;
	public int ConstraintIters;
	public float Damping;
	public float SpeedDamping;
	public float Stiffness;
	public float GravityX;
	public float GravityY;
	public float WindFreq;
	public float WindAmp;
	public float SpeedDisturb;
	public float MaxBendDeg;
	public float AnchorFollow;
	public float Smoothness;
	public float FrontGuardMargin;
	public float MaxStep;
	public float MaxFixedDt;
}
