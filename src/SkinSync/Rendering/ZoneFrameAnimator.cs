// Adapted from SkinSync v1.2.14. See ../LICENSE.
#nullable disable
using System.Collections.Generic;
using UnityEngine;

namespace SkinSyncMod;

/// <summary>按固定帧率轮播区块覆盖层的序列帧贴图。</summary>
public class ZoneFrameAnimator : MonoBehaviour
{
	public string CharacterName;
	public string[] FrameNames;
	public float Fps;
	public bool Loop;

	private SpriteRenderer _sr;
	private Sprite[] _frames;
	private float _accum;
	private int _index;

	private void Start()
	{
		_sr = GetComponent<SpriteRenderer>();
		ResolveFrames();
		if (_frames != null && _frames.Length > 0 && _sr != null)
		{
			_sr.sprite = _frames[0];
		}
	}

	private void ResolveFrames()
	{
		if (FrameNames == null)
		{
			return;
		}

		var dict = SkinApplier.GetSpriteDict(CharacterName);
		if (dict == null)
		{
			return;
		}

		var list = new List<Sprite>();
		foreach (var n in FrameNames)
		{
			if (dict.TryGetValue(n, out var sp) && sp != null)
			{
				list.Add(sp);
			}
		}
		_frames = list.ToArray();
	}

	private void Update()
	{
		if (_sr == null || _frames == null || _frames.Length == 0 || Fps <= 0f)
		{
			return;
		}

		_accum += Time.deltaTime;
		var frameLen = 1f / Fps;
		while (_accum >= frameLen)
		{
			_accum -= frameLen;
			_index++;
			if (Loop)
			{
				if (_index >= _frames.Length)
				{
					_index = 0;
				}
			}
			else if (_index >= _frames.Length)
			{
				_index = _frames.Length - 1;
				_sr.sprite = _frames[_index];
				enabled = false;
				break;
			}
			_sr.sprite = _frames[_index];
		}
	}
}
