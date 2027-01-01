// Adapted from SkinSync v1.2.14. See ../LICENSE.
#nullable disable
using UnityEngine;

namespace SkinSyncMod;

/// <summary>使用 Verlet 物理链将角色尾巴渲染为动态摆动的带状网格。</summary>
public class TailFlowDeform : MonoBehaviour
{
	// Unity Destroy 延迟至帧末生效，同帧重挂时需允许新建实例并通过 IsDisposed 跳过待销毁旧组件。
	internal bool IsDisposed { get; private set; }

	private SpriteRenderer _sr;
	private Body _body;
	private GameObject _owner;
	private GameObject _meshGo;
	private MeshFilter _mf;
	private MeshRenderer _mr;
	private Mesh _mesh;
	private Material _mat;

	private Vector2[] _bonePos;
	private Vector2[] _bonePrev;
	private Vector2[] _smoothPos;
	private float _segLen;
	private bool _physicsInited;
	private float _windPhase;
	private float _smoothBaseAmp;

	private int _cachedSpriteId;
	private Vector3[] _verts;
	private Vector2[] _uvs;
	private int[] _tris;
	private float[] _segHalf;
	private float[] _segCenter;

	internal void BindOwner(GameObject owner)
	{
		if (owner != null)
		{
			_owner = owner;
		}
	}

	internal void MarkDisposed()
	{
		IsDisposed = true;
		if (_meshGo != null && _meshGo.activeSelf)
		{
			_meshGo.SetActive(false);
		}

		enabled = false;
	}

	private void Awake()
	{
		_sr = GetComponent<SpriteRenderer>();
		_body = GetComponentInParent<Body>();
		if (_owner == null && _body != null)
		{
			_owner = _body.transform.parent != null ? _body.transform.parent.gameObject : _body.gameObject;
		}
		BuildMeshChild();
	}

	private void EnsureMeshReady()
	{
		if (_meshGo != null && _mf != null && _mr != null && _mesh != null && _mat != null)
		{
			return;
		}

		if (_mesh != null)
		{
			Destroy(_mesh);
		}

		if (_mat != null)
		{
			Destroy(_mat);
		}

		if (_meshGo != null)
		{
			Destroy(_meshGo);
		}

		_mesh = null;
		_mat = null;
		_meshGo = null;
		_mf = null;
		_mr = null;

		BuildMeshChild();
		_cachedSpriteId = 0;
		_physicsInited = false;
	}

	private void BuildMeshChild()
	{
		_meshGo = new GameObject("TailDeformMesh") { hideFlags = HideFlags.HideAndDontSave };
		var parent = _body != null ? _body.transform : transform;
		_meshGo.transform.SetParent(parent, worldPositionStays: false);
		_meshGo.transform.localPosition = Vector3.zero;
		_meshGo.transform.localRotation = Quaternion.identity;
		_meshGo.transform.localScale = Vector3.one;
		_mf = _meshGo.AddComponent<MeshFilter>();
		_mr = _meshGo.AddComponent<MeshRenderer>();
		var refSr = FindLitMaterialSource();
		_mat = refSr != null && refSr.sharedMaterial != null
			? new Material(refSr.sharedMaterial)
			: new Material(Shader.Find("Sprites/Default"));
		_mat.hideFlags = HideFlags.HideAndDontSave;
		ResetTransientLimbUniforms(_mat);
		_mr.sharedMaterial = _mat;
		_mesh = new Mesh { name = "TailDeformMesh", hideFlags = HideFlags.HideAndDontSave };
		_mesh.MarkDynamic();
		_mf.sharedMesh = _mesh;
		if (!enabled || IsDisposed)
		{
			_meshGo.SetActive(false);
		}
	}

	internal static void ResetTransientLimbUniforms(Material mat)
	{
		if (mat == null)
		{
			return;
		}

		string[] keys = { "_BloodOverlay", "_SkinDamage", "_MuscleDamage", "_InfectionPercent", "_SnowAmount", "_Dirtyness", "_Wetness", "_Pain" };
		foreach (var k in keys)
		{
			if (mat.HasProperty(k))
			{
				mat.SetFloat(k, 0f);
			}
		}
	}

	private SpriteRenderer FindLitMaterialSource()
	{
		if (_body == null || _body.limbs == null)
		{
			return null;
		}

		for (var i = 0; i < _body.limbs.Length; i++)
		{
			var limb = _body.limbs[i];
			if (limb == null)
			{
				continue;
			}

			var sr = limb.GetComponent<SpriteRenderer>();
			if (sr != null && sr.sharedMaterial != null)
			{
				return sr;
			}
		}
		return null;
	}

	private void RebuildForSprite(Sprite sprite, int segments)
	{
		_cachedSpriteId = sprite.GetInstanceID();
		var bounds = sprite.bounds;
		var axisIsHorizontal = bounds.size.x >= bounds.size.y;
		var n = Mathf.Max(2, segments);
		var preserveBones = _physicsInited && _bonePos != null && _bonePos.Length == n + 1;

		var vCount = (n + 1) * 2;
		var tCount = n * 6;
		_verts = new Vector3[vCount];
		_uvs = new Vector2[vCount];
		_tris = new int[tCount];
		if (!preserveBones)
		{
			_bonePos = new Vector2[n + 1];
			_bonePrev = new Vector2[n + 1];
		}
		_segHalf = new float[n + 1];
		_segCenter = new float[n + 1];

		for (var i = 0; i < n; i++)
		{
			var v0 = i * 2;
			var v1 = i * 2 + 1;
			var v2 = (i + 1) * 2;
			var v3 = (i + 1) * 2 + 1;
			var ti = i * 6;
			_tris[ti + 0] = v0; _tris[ti + 1] = v2; _tris[ti + 2] = v1;
			_tris[ti + 3] = v1; _tris[ti + 4] = v2; _tris[ti + 5] = v3;
		}

		var tex = sprite.texture;
		var texRect = sprite.textureRect;
		var profile = new TailProfile(_uvs, _segHalf, _segCenter);
		if (!profile.BuildProfileFromPixels(sprite, axisIsHorizontal, n))
		{
			profile.BuildFallbackProfile(bounds, axisIsHorizontal, n, tex, texRect);
		}
		_segLen = profile.SegmentLength;

		if (_mesh != null)
		{
			_mesh.Clear();
			_mesh.vertices = _verts;
			_mesh.uv = _uvs;
			_mesh.triangles = _tris;
		}

		_mat.mainTexture = tex;
		_mr.sortingLayerID = _sr.sortingLayerID;
		_mr.sortingOrder = _sr.sortingOrder;
		_mat.color = _sr.color;
		if (!preserveBones)
		{
			_physicsInited = false;
		}
	}

	private void InitBonesAt(Vector2 root, Vector2 worldAxisDir)
	{
		var n = _bonePos.Length;
		for (var i = 0; i < n; i++)
		{
			_bonePos[i] = root + worldAxisDir * (_segLen * i);
			_bonePrev[i] = _bonePos[i];
		}
		_physicsInited = true;
	}

	private void LateUpdate()
	{
		if (IsDisposed)
		{
			return;
		}

		if (_sr == null || _sr.sprite == null)
		{
			return;
		}

		var cfg = TailDeformConfig.ResolveFor(_owner, _body);
		if (!cfg.Enabled)
		{
			if (!_sr.enabled)
			{
				_sr.enabled = true;
			}

			if (_mr != null && _mr.enabled)
			{
				_mr.enabled = false;
			}

			if (_meshGo != null && _meshGo.activeSelf)
			{
				_meshGo.SetActive(false);
			}

			return;
		}

		EnsureMeshReady();
		if (_meshGo == null || _mr == null || _mesh == null || _mat == null)
		{
			return;
		}

		if (!_meshGo.activeSelf)
		{
			_meshGo.SetActive(true);
		}

		if (!_mr.enabled)
		{
			_mr.enabled = true;
		}

		var wantSeg = Mathf.Max(2, cfg.Segments);
		if (_sr.sprite.GetInstanceID() != _cachedSpriteId || _bonePos == null || _bonePos.Length != wantSeg + 1)
		{
			RebuildForSprite(_sr.sprite, wantSeg);
		}

		if (_sr.enabled)
		{
			_sr.enabled = false;
		}

		_mat.color = _sr.color;
		_mr.sortingOrder = _sr.sortingOrder;

		var root = (Vector2)transform.position;
		var faceRight = _body != null ? _body.isRight : true;
		var worldAxis = faceRight ? Vector2.left : Vector2.right;

		if (!_physicsInited)
		{
			InitBonesAt(root, worldAxis);
		}

		var dt = Time.deltaTime;
		if (dt <= 0f)
		{
			return;
		}
		// 所有每帧衰减与子步扰动均以 60 FPS（1/60s）为标定基线换算，消除高刷与低帧下的摆幅偏差。
		var frameScale = dt * 60f;
		var n = _bonePos.Length;
		var playerSpeed = (_body != null && _body.rb != null) ? Mathf.Abs(_body.rb.velocity.x) : 0f;
		var gravity = new Vector2(cfg.GravityX, cfg.GravityY);
		var baseDamping = Mathf.Clamp01(cfg.Damping);
		var speedDamping = Mathf.Max(0f, cfg.SpeedDamping);
		var damping = Mathf.Clamp01(baseDamping + Mathf.Min(playerSpeed * speedDamping, 0.5f));
		var maxBendRad = Mathf.Max(0f, cfg.MaxBendDeg) * Mathf.Deg2Rad;
		var stiffness = Mathf.Clamp01(cfg.Stiffness);
		var iters = Mathf.Max(1, cfg.ConstraintIters);
		var maxStep = Mathf.Max(0.001f, cfg.MaxStep);
		var smooth = Mathf.Clamp(cfg.Smoothness, 0f, 0.99f);

		_bonePos[0] = root;
		_bonePrev[0] = root;
		var anchor1 = root + worldAxis * _segLen;
		var rawAnchorFollow = Mathf.Clamp01(cfg.AnchorFollow);
		var anchorBlend = rawAnchorFollow >= 1f ? 1f : 1f - Mathf.Pow(1f - rawAnchorFollow, frameScale);
		_bonePos[1] = Vector2.Lerp(_bonePos[1], anchor1, anchorBlend);
		_bonePrev[1] = Vector2.Lerp(_bonePrev[1], anchor1, anchorBlend);

		var perpWorld = Vector2.up;
		var windFreq = cfg.WindFreq + playerSpeed * 0.15f;
		var baseAmp = cfg.WindAmp + playerSpeed * cfg.SpeedDisturb;
		_windPhase += dt * windFreq;
		var ampBlend = 1f - Mathf.Pow(1f - 0.2f, frameScale);
		_smoothBaseAmp = Mathf.Lerp(_smoothBaseAmp, baseAmp, ampBlend);

		var maxFixedDt = Mathf.Max(0.005f, cfg.MaxFixedDt);
		var subSteps = Mathf.Clamp(Mathf.CeilToInt(dt / maxFixedDt), 1, 8);
		var subDt = dt / subSteps;
		var stepScale = subDt * 60f;
		var velKeep = Mathf.Pow(1f - damping, stepScale);
		for (var step = 0; step < subSteps; step++)
		{
			for (var i = 2; i < n; i++)
			{
				var vel = (_bonePos[i] - _bonePrev[i]) * velKeep;
				if (vel.magnitude > maxStep)
				{
					vel = vel.normalized * maxStep;
				}

				_bonePrev[i] = _bonePos[i];
				var next = _bonePos[i] + vel + gravity * (subDt * subDt);
				var t = (float)i / (n - 1);
				var waveAmp = _smoothBaseAmp * t * t;
				var wave = Mathf.Sin(_windPhase + t * Mathf.PI * 2f) * waveAmp * stepScale;
				next += perpWorld * wave;
				var disp = next - _bonePos[i];
				if (disp.magnitude > maxStep)
				{
					next = _bonePos[i] + disp.normalized * maxStep;
				}

				_bonePos[i] = next;
			}

			for (var it = 0; it < iters; it++)
			{
				for (var i = 1; i < n - 1; i++)
				{
					var prevDir = _bonePos[i] - _bonePos[i - 1];
					var nextDir = _bonePos[i + 1] - _bonePos[i];
					if (prevDir.sqrMagnitude < 1e-6f || nextDir.sqrMagnitude < 1e-6f)
					{
						continue;
					}

					var prevAng = Mathf.Atan2(prevDir.y, prevDir.x) * Mathf.Rad2Deg;
					var nextAng = Mathf.Atan2(nextDir.y, nextDir.x) * Mathf.Rad2Deg;
					var ang = Mathf.DeltaAngle(prevAng, nextAng) * Mathf.Deg2Rad;
					if (Mathf.Abs(ang) <= maxBendRad)
					{
						continue;
					}

					var clamped = Mathf.Clamp(ang, -maxBendRad, maxBendRad);
					var c = Mathf.Cos(clamped);
					var s = Mathf.Sin(clamped);
					var baseDir = prevDir.normalized;
					var rotated = new Vector2(baseDir.x * c - baseDir.y * s, baseDir.x * s + baseDir.y * c);
					_bonePos[i + 1] = _bonePos[i] + rotated * nextDir.magnitude;
				}
				for (var i = 1; i < n; i++)
				{
					var d = _bonePos[i] - _bonePos[i - 1];
					var len = d.magnitude;
					if (len < 1e-5f) { _bonePos[i] = _bonePos[i - 1] + worldAxis * _segLen; continue; }
					var diff = (len - _segLen) * stiffness;
					var fix = d * (diff / len);
					_bonePos[i] -= fix;
				}
			}
		}

		if (cfg.FrontGuard)
		{
			var margin = cfg.FrontGuardMargin;
			for (var i = 2; i < n; i++)
			{
				var rel = _bonePos[i] - root;
				var along = Vector2.Dot(rel, worldAxis);
				if (along < -margin)
				{
					var perpComp = rel - worldAxis * along;
					_bonePos[i] = root + worldAxis * (-margin) + perpComp;
				}
			}
		}

		if (_smoothPos == null || _smoothPos.Length != n)
		{
			_smoothPos = new Vector2[n];
			for (var i = 0; i < n; i++)
			{
				_smoothPos[i] = _bonePos[i];
			}
		}
		// 原参数顺序以 smooth 表示历史平滑位置的保留权重，按指数衰减保持跨帧率一致。
		var smoothKeep = smooth <= 0f ? 0f : Mathf.Pow(smooth, frameScale);
		for (var i = 0; i < n; i++)
		{
			_smoothPos[i] = Vector2.Lerp(_bonePos[i], _smoothPos[i], smoothKeep);
		}

		var axisPerp = new Vector2(-worldAxis.y, worldAxis.x);
		var perpSign = axisPerp.y >= 0f ? 1f : -1f;

		var meshTf = _meshGo.transform;
		for (var i = 0; i < n; i++)
		{
			Vector2 tangent;
			if (i == 0)
			{
				tangent = _smoothPos[1] - _smoothPos[0];
			}
			else if (i == n - 1)
			{
				tangent = _smoothPos[n - 1] - _smoothPos[n - 2];
			}
			else
			{
				tangent = (_smoothPos[i + 1] - _smoothPos[i]).normalized + (_smoothPos[i] - _smoothPos[i - 1]).normalized;
			}

			if (tangent.sqrMagnitude < 1e-6f)
			{
				tangent = worldAxis;
			}

			tangent.Normalize();
			var perp = new Vector2(-tangent.y, tangent.x) * perpSign;
			var center = _smoothPos[i] + perp * _segCenter[i];
			var left = center - perp * _segHalf[i];
			var right = center + perp * _segHalf[i];
			_verts[i * 2 + 0] = meshTf.InverseTransformPoint(left);
			_verts[i * 2 + 1] = meshTf.InverseTransformPoint(right);
		}

		_mesh.vertices = _verts;
		_mesh.RecalculateBounds();
	}

	private void OnDisable()
	{
		if (_mr != null)
		{
			_mr.enabled = false;
		}

		if (_meshGo != null && _meshGo.activeSelf)
		{
			_meshGo.SetActive(false);
		}

		if (_sr != null)
		{
			_sr.enabled = true;
		}
	}

	private void OnDestroy()
	{
		if (_mesh != null)
		{
			Destroy(_mesh);
		}

		if (_mat != null)
		{
			Destroy(_mat);
		}

		if (_meshGo != null)
		{
			Destroy(_meshGo);
		}

		if (_sr != null && (!IsDisposed || !HasActiveSiblingDeform()))
		{
			_sr.enabled = true;
		}
	}

	private bool HasActiveSiblingDeform()
	{
		foreach (var d in GetComponents<TailFlowDeform>())
		{
			if (d != null && d != this && !d.IsDisposed && d.enabled)
			{
				return true;
			}
		}
		return false;
	}
}
