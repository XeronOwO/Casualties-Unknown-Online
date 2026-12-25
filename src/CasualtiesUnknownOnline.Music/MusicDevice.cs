using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using UnityEngine;
using UnityEngine.Networking;
using UnityObject = UnityEngine.Object;

namespace CasualtiesUnknownOnline.Music;

/// <summary>Decode verified data with the same loader as MP3Menu. Only the game's music source may play it.</summary>
internal sealed class MusicDevice : IMusicOutput
{
	private AudioClip? _clip;
	private AudioSource? _source;
	private UnityWebRequest? _request;
	private string? _path;
	private Task? _write;
	private AudioType _type;
	private bool _ownsClip;
	private AudioClip? _selected;

	public bool Failed { get; private set; }
	public bool Ready => _clip != null && _clip.loadState == AudioDataLoadState.Loaded && MusicManager.main != null
		&& WorldGeneration.world != null && WorldGeneration.world.worldExists && PlayerCamera.main != null && PlayerCamera.main.body != null;
	public double Duration => _clip == null ? 0 : _clip.length;
	public double Position => _source == null ? 0 : _source.time;

	public void Seek(double position)
	{
		if (_source != null && _source.clip == _clip && _clip != null && position >= 0 && position < _clip.length)
		{
			_source.timeSamples = (int)(position * _clip.frequency);
		}
	}

	public bool Ended => _source == null || _source.clip != _clip || !_source.isPlaying;

	internal void Select(AudioClip? clip) => _selected = clip;

	public void Prepare(string format, byte[] bytes)
	{
		if (_selected != null)
		{
			_clip = _selected;
			_selected = null;
			return;
		}

		_type = format switch
		{
			".mp3" => AudioType.MPEG,
			".ogg" => AudioType.OGGVORBIS,
			".wav" => AudioType.WAV,
			_ => throw new ArgumentOutOfRangeException(nameof(format)),
		};
		_path = Path.Combine(Application.temporaryCachePath, $"cuo-mp3-{Guid.NewGuid():N}{format}");
		_write = StageAsync(_path, bytes);
	}

	private static async Task StageAsync(string path, byte[] bytes)
	{
		using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65536, useAsync: true);
		await stream.WriteAsync(bytes, 0, bytes.Length).ConfigureAwait(false);
	}

	internal void Tick()
	{
		if (_path == null)
		{
			return;
		}

		try
		{
			if (_write is { IsCompleted: true } staged)
			{
				_write = null;
				staged.GetAwaiter().GetResult();
				_request = UnityWebRequestMultimedia.GetAudioClip(new Uri(_path).AbsoluteUri, _type);
				_request.SendWebRequest();
			}
			if (_request is not { isDone: true } done)
			{
				return;
			}

			if (done.result == UnityWebRequest.Result.Success)
			{
				_clip = DownloadHandlerAudioClip.GetContent(done);
				_ownsClip = _clip != null;
			}
			Failed = _clip == null || _clip.length <= 0 || _clip.loadState == AudioDataLoadState.Failed;
		}
		catch (Exception exception)
		{
			MusicGate.Log?.LogWarning("[Music] Local decode failed ({Reason}).", exception.GetType().Name);
			Failed = true;
		}
		finally
		{
			if (Failed || _clip != null)
			{
				ReleaseFile();
			}
		}
	}

	public bool Play(double offset)
	{
		var manager = MusicManager.main;
		if (!Ready || manager == null || _clip == null || manager.GetComponent<AudioSource>() is not { } source)
		{
			return false;
		}

		manager.PlaySong(_clip);
		_source = source;
		if (offset > 0.01d)
		{
			Seek(offset);
		}
		return true;
	}

	public void Clear()
	{
		ReleaseFile();
		if (_source != null && _clip != null && _source.clip == _clip)
		{
			_source.Stop();
			_source.clip = null;
		}
		if (_ownsClip && _clip != null)
		{
			UnityObject.Destroy(_clip);
		}

		_source = null;
		_clip = null;
		_ownsClip = false;
		Failed = false;
	}

	private void ReleaseFile()
	{
		_request?.Dispose();
		_request = null;
		if (_path is { } path)
		{
			_ = RemoveAfterWriteAsync(_write, path);
		}
		_path = null;
		_write = null;
	}

	private static async Task RemoveAfterWriteAsync(Task? write, string path)
	{
		try
		{
			if (write != null)
			{
				await write.ConfigureAwait(false);
			}
		}
		catch (IOException)
		{
			// A cancelled transfer can still leave a partial staging file.
		}
		finally
		{
			try
			{
				File.Delete(path);
			}
			catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
			{
				MusicGate.Log?.LogWarning("[Music] Could not clear a temporary audio file ({Reason}).", exception.GetType().Name);
			}
		}
	}

	public void Notice(string key)
	{
		MusicGate.Log?.LogInformation("[Music] MP3 {Event}.", key);
		if (PlayerCamera.main != null)
		{
			PlayerCamera.main.DoAlert(MusicGate.Text(key));
		}
	}
}
