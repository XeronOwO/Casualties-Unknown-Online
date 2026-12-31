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

namespace CasualtiesUnknownOnline;

/// <summary>Keep configuration, translated text and the local console on the game thread.</summary>
internal sealed class ProfileSettings : IDisposable
{
	internal const int Minimum = 100;
	internal const int Maximum = 10000;
	private readonly ConfigFile _file;
	private readonly ConfigEntry<bool> _automatic;
	private readonly ConfigEntry<int> _threshold;
	private readonly ILocalizationService _text;
	private bool _firstUpdate = true;
	private bool _loading;
	private int _changed = 1;
	private int _shellFailed;

	internal ProfileSettings(ConfigFile file, ILocalizationService text)
	{
		_file = file;
		_text = text;
		_automatic = file.Bind("Diagnostics", "AutoProfile", ProfileTrigger.EnabledByDefault,
			"Record stalls locally until the game responds. Captures may reduce frame rate.");
		_threshold = file.Bind("Diagnostics", "ProfileThresholdMs", ProfileTrigger.DefaultThresholdMs, new ConfigDescription(
			"Milliseconds without an Update before automatic recording starts.", new AcceptableValueRange<int>(Minimum, Maximum)));
		Recorder = new PlayProfiler(Path.Combine(Paths.BepInExRootPath, "logs", "profiles"), BuildIdentity.Of(typeof(Plugin).Assembly));
		_automatic.SettingChanged += Changed;
		_threshold.SettingChanged += Changed;
		_text.LanguageChanged += LanguageChanged;
	}

	internal PlayProfiler Recorder { get; }

	internal bool Automatic
	{
		get => _automatic.Value;
		set
		{
			_automatic.Value = value;
			_file.Save();
		}
	}

	internal int Threshold
	{
		get => _threshold.Value;
		set
		{
			_threshold.Value = value;
			_file.Save();
		}
	}

	private void Changed(object sender, EventArgs args) => Volatile.Write(ref _changed, 1);
	private void LanguageChanged(string language) => Volatile.Write(ref _changed, 1);

	internal void Heartbeat(SessionRole role, bool generating)
	{
		Recorder.Heartbeat(role);
		var loading = _firstUpdate || generating;
		_firstUpdate = false;
		if (loading == _loading && Volatile.Read(ref _changed) == 0)
		{
			return;
		}

		_loading = loading;
		Interlocked.Exchange(ref _changed, 0);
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

			log.LogInformation("[Profile] {Event}, file {File}, threshold {Threshold} ms, samples {Count}, peak stack capture {Peak:F2} ms.",
				notice.Reason, segment.Name, segment.Threshold, segment.Samples, segment.PeakCostMs);
			if (notice.Reason == "start")
			{
				if (segment.Manual)
				{
					console.AddKeyedHistoryLine("profile.manual", "Manual recording started. Use Stop & save below the Online button or in Preferences.");
				}
				else
				{
					console.AddKeyedHistoryLine("profile.stall", "No game update for {0} ms (threshold {1} ms). Recording stops on recovery.",
						segment.InitialGapMs.ToString("F0", CultureInfo.InvariantCulture), segment.Threshold.ToString(CultureInfo.InvariantCulture));
				}
				console.AddKeyedHistoryLine("profile.impact", "Sampling managed stacks, CPU and memory every {0} ms or more. Sampling and disk writes can lower frame rate.",
					PlayProfiler.SampleIntervalMs.ToString(CultureInfo.InvariantCulture));
				if (!segment.Manual || Automatic)
				{
					console.AddKeyedHistoryLine("profile.disable", "To stop future captures, turn off Record stalls automatically in Online → Preferences → Performance recording.");
				}
				continue;
			}
			if (notice.Reason == "recovered")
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
		_text.LanguageChanged -= LanguageChanged;
		Recorder.Dispose();
	}
}
