using System;
using System.Globalization;
using System.IO;
using System.Threading;
using BepInEx;
using BepInEx.Configuration;
using CasualtiesUnknownOnline.Runtime.Diagnostics;
using CasualtiesUnknownOnline.Runtime.Localization;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.Commands;
using Microsoft.Extensions.Logging;
using QualitySettings = UnityEngine.QualitySettings;
using UnityApp = UnityEngine.Application;

namespace CasualtiesUnknownOnline;

/// <summary>Keep configuration, translated text and the local console on the game thread.</summary>
internal sealed class ProfileSettings : IDisposable
{
	internal const int Minimum = 100;
	internal const int Maximum = 10000;
	internal const int MaximumFps = 240;
	internal const int MaximumDrop = 99;
	private readonly ConfigFile _file;
	private readonly ConfigEntry<bool> _automatic;
	private readonly ConfigEntry<int> _threshold;
	private readonly ConfigEntry<int> _minimumFps;
	private readonly ConfigEntry<int> _dropPercent;
	private readonly ILocalizationService _text;
	private bool _firstUpdate = true;
	private ProfileFrameContext _context;
	private int _lastMinimum;
	private int _lastDrop;
	private int _changed = 1;
	private int _shellFailed;

	internal ProfileSettings(ConfigFile file, ILocalizationService text, ProfileStackWindow stacks)
	{
		_file = file;
		_text = text;
		_automatic = file.Bind("Diagnostics", "AutoProfile", ProfileTrigger.EnabledByDefault,
			"Record freezes and sustained frame rate drops locally. Captures may reduce frame rate.");
		_threshold = file.Bind("Diagnostics", "ProfileThresholdMs", ProfileTrigger.DefaultThresholdMs, new ConfigDescription(
			"Milliseconds without an Update before automatic recording starts.", new AcceptableValueRange<int>(Minimum, Maximum)));
		_minimumFps = file.Bind("Diagnostics", "ProfileMinimumFps", ProfileFrameRate.DefaultMinimum, new ConfigDescription(
			"Record when updates stay below this FPS for about three seconds. Zero disables this test.",
			new AcceptableValueRange<int>(0, MaximumFps)));
		_dropPercent = file.Bind("Diagnostics", "ProfileDropPercent", ProfileFrameRate.DefaultDrop, new ConfigDescription(
			"Record a sustained drop of at least this percentage from the recent median FPS. Zero disables this test.",
			new AcceptableValueRange<int>(0, MaximumDrop)));
		Recorder = new PlayProfiler(Path.Combine(Paths.BepInExRootPath, "logs", "profiles"), BuildIdentity.Of(typeof(Plugin).Assembly),
			window: stacks);
		_automatic.SettingChanged += Changed;
		_threshold.SettingChanged += Changed;
		_minimumFps.SettingChanged += Changed;
		_dropPercent.SettingChanged += Changed;
		_text.LanguageChanged += LanguageChanged;
	}

	internal PlayProfiler Recorder { get; }

	internal bool Automatic
	{
		get => _automatic.Value;
		set => Save(_automatic, value);
	}

	internal int Threshold
	{
		get => _threshold.Value;
		set => Save(_threshold, value);
	}

	internal int MinimumFps
	{
		get => _minimumFps.Value;
		set => Save(_minimumFps, value);
	}

	internal int DropPercent
	{
		get => _dropPercent.Value;
		set => Save(_dropPercent, value);
	}

	private void Save<T>(ConfigEntry<T> entry, T value)
	{
		entry.Value = value;
		_file.Save();
	}

	private void Changed(object sender, EventArgs args) => Volatile.Write(ref _changed, 1);
	private void LanguageChanged(string language) => Volatile.Write(ref _changed, 1);

	internal void Heartbeat(SessionRole role, bool generating, bool inWorld)
	{
		Recorder.Heartbeat(role);
		var loading = _firstUpdate || generating;
		_firstUpdate = false;
		var context = new ProfileFrameContext(UnityApp.isFocused, loading, inWorld,
			QualitySettings.vSyncCount, UnityApp.targetFrameRate);
		if (context == _context && Volatile.Read(ref _changed) == 0)
		{
			return;
		}

		Interlocked.Exchange(ref _changed, 0);
		var minimum = Automatic ? MinimumFps : 0;
		var drop = Automatic ? DropPercent : 0;
		if (context != _context || minimum != _lastMinimum || drop != _lastDrop)
		{
			_context = context;
			_lastMinimum = minimum;
			_lastDrop = drop;
			Recorder.WatchFrames(context, minimum, drop);
		}
		var effective = ProfileTrigger.Threshold(Automatic, Threshold, loading);
		var title = _text.Format("profile.shell_auto", effective);
		var body = _text.T("profile.shell_auto_body");
		var manualTitle = _text.T("profile.shell_manual");
		var manualBody = _text.T("profile.shell_manual_body");
		var stop = _text.T("profile.stop_short");
		Recorder.OnStall = segment => ProfileStopNotification.Show(Recorder, segment,
			segment.Manual ? manualTitle : title, segment.Manual ? manualBody : body, stop,
			() => Interlocked.Exchange(ref _shellFailed, 1));
		Recorder.Arm(effective);
	}

	internal void Publish(IConsoleLineSink console, ILogger log)
	{
		if (Volatile.Read(ref _shellFailed) != 0 && Interlocked.Exchange(ref _shellFailed, 0) != 0)
		{
			log.LogWarning("[Profile] Windows stop notification unavailable.");
			console.AddKeyedHistoryLine("profile.shell_failed", "The Windows stop shortcut is unavailable. Recording continues.");
		}
		while (Recorder.TryRead(out var notice))
		{
			var segment = notice.Segment;
			if (notice.Reason.StartsWith("failed-", StringComparison.Ordinal) || segment == null)
			{
				log.LogWarning("[Profile] {Failure}, file {File}, samples {Count}.", notice.Reason, segment?.Name, segment?.Samples);
				console.AddKeyedLine("profile.failed", "Recording failed · See CUO console", ConsoleLineKind.Error);
				console.AddKeyedHistoryLine("profile.error", "Recording and monitoring stopped ({0}). Check free space and write access before retrying. Earlier samples stay on disk.", notice.Reason);
				if (segment is { Samples: > 0 })
				{
					console.AddKeyedHistoryLine("profile.partial", "Partial recording in BepInEx/logs/profiles/{0}", segment.Name);
				}
				if (Automatic)
				{
					Automatic = false;
				}
				continue;
			}

			log.LogInformation("[Profile] {Event}, file {File}, freeze threshold {Threshold} ms, samples {Count}, peak stack capture {Peak:F2} ms.",
				notice.Reason, segment.Name, segment.Threshold, segment.Samples, segment.PeakCostMs);
			if (notice.Reason == "start")
			{
				if (segment.Manual)
				{
					console.AddKeyedHistoryLine("profile.manual", "Manual recording started. Use Stop & save below the Online button or in Preferences.");
				}
				else if (segment.Slowdown is { } drop)
				{
					log.LogInformation("[Profile] {Trigger}.", drop.Description);
					if (drop.BelowFloor)
					{
						console.AddKeyedHistoryLine("profile.low_fps", "Sustained low frame rate ({0} FPS, below {1} FPS).",
							drop.Fps.ToString(CultureInfo.InvariantCulture), drop.Floor.ToString(CultureInfo.InvariantCulture));
					}
					else
					{
						console.AddKeyedHistoryLine("profile.fps_drop", "Frame rate fell from {0} to {1} FPS (drop threshold {2}%).",
							drop.Typical.ToString(CultureInfo.InvariantCulture), drop.Fps.ToString(CultureInfo.InvariantCulture),
							drop.DropPercent.ToString(CultureInfo.InvariantCulture));
					}
					console.AddKeyedHistoryLine("profile.fps_stop", "Recording ends after two stable seconds or {0} seconds of slow play. Use Stop & save to finish sooner.",
						ProfileFrameRate.MaximumSeconds.ToString(CultureInfo.InvariantCulture));
				}
				else
				{
					console.AddKeyedHistoryLine("profile.stall", "No game update for {0} ms (threshold {1} ms). Recording stops on recovery.",
						segment.InitialGapMs.ToString("F0", CultureInfo.InvariantCulture), segment.Threshold.ToString(CultureInfo.InvariantCulture));
				}
				console.AddKeyedHistoryLine("profile.impact", "Recording CPU, memory and managed stacks at least {0} ms apart. Stack sampling pauses during loading. Recording may reduce frame rate.",
					PlayProfiler.SampleIntervalMs.ToString(CultureInfo.InvariantCulture));
				if (!segment.Manual || Automatic)
				{
					console.AddKeyedHistoryLine("profile.disable", "To stop future captures, turn off Record stalls automatically in Online → Preferences → Performance recording.");
				}
				continue;
			}
			if (notice.Reason == "limit")
			{
				console.AddKeyedLine("profile.limit", "Slow frame sample saved · Monitoring continues", ConsoleLineKind.Success);
			}
			else if (notice.Reason == "recovered")
			{
				console.AddKeyedLine("profile.recovered", "Game resumed · Profile saved", ConsoleLineKind.Success);
			}
			else
			{
				console.AddKeyedLine("profile.saved", "Profile saved · Details in CUO console", ConsoleLineKind.Success);
			}
			console.AddKeyedHistoryLine("profile.cost", "{0} stack samples. Capture time averaged {1} ms and peaked at {2} ms per sample. This measures stack capture only.",
				segment.Samples.ToString(CultureInfo.InvariantCulture), (segment.TotalCostMs / segment.Samples).ToString("F2", CultureInfo.InvariantCulture),
				segment.PeakCostMs.ToString("F2", CultureInfo.InvariantCulture));
			console.AddKeyedHistoryLine("profile.file", "Attach this local file to a report if needed. It includes mod and method names. BepInEx/logs/profiles/{0}", segment.Name);
		}
	}

	public void Dispose()
	{
		_automatic.SettingChanged -= Changed;
		_threshold.SettingChanged -= Changed;
		_minimumFps.SettingChanged -= Changed;
		_dropPercent.SettingChanged -= Changed;
		_text.LanguageChanged -= LanguageChanged;
		Recorder.Dispose();
	}
}
