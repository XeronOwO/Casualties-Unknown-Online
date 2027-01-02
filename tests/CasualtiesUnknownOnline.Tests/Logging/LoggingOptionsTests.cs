using System;
using System.IO;
using System.IO.Compression;
using CasualtiesUnknownOnline.Runtime;
using CasualtiesUnknownOnline.Runtime.Configuration;
using CasualtiesUnknownOnline.Runtime.Logging;
using ManualLogSource = BepInEx.Logging.ManualLogSource;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Logging;

/// <summary>
/// The configurable log minimum is enforced inside BOTH CUO providers (the
/// factory minimum stays Trace deliberately, so a live options change reaches
/// the sinks without rebuilding the container). Default Information means
/// Debug/Trace stay silent; a hot change to Debug re-enables them.
/// </summary>
[Trait("Category", "Integration")]
public class LoggingOptionsTests
{
	[Fact]
	public void RotationUsesBothSourceDatesAndPreservesOccupiedSuffixes()
	{
		var directory = NewLogDirectory();
		Directory.CreateDirectory(directory);
		var latest = Path.Combine(directory, "latest.log");
		var legacy = Path.Combine(directory, "legacy.log");
		var occupied = Path.Combine(directory, "2002-05-07-1.log.gz");
		File.WriteAllText(occupied, "existing archive");
		File.WriteAllText(legacy, "old session");
		File.SetLastWriteTime(legacy, new DateTime(2002, 5, 6, 23, 58, 0, DateTimeKind.Local));
		File.WriteAllText(latest, "before midnight\nafter midnight\n");
		File.SetLastWriteTime(latest, new DateTime(2002, 5, 7, 0, 3, 0, DateTimeKind.Local));

		StartSession(directory, legacy);

		Assert.Equal("existing archive", File.ReadAllText(occupied));
		Assert.Equal("old session", ReadArchive(Path.Combine(directory, "2002-05-06-1.log.gz")));
		Assert.Equal("before midnight\nafter midnight\n", ReadArchive(Path.Combine(directory, "2002-05-07-2.log.gz")));
		Assert.False(File.Exists(legacy));
		Assert.DoesNotContain("midnight", File.ReadAllText(latest));
		Assert.Contains("new session", File.ReadAllText(latest));
	}

	[Fact]
	public void EmptyLogStartsFreshWithoutAnArchive()
	{
		var directory = NewLogDirectory();
		Directory.CreateDirectory(directory);
		File.WriteAllText(Path.Combine(directory, "latest.log"), "");

		StartSession(directory);

		Assert.Empty(Directory.GetFiles(directory, "*.log.gz"));
		Assert.Contains("new session", File.ReadAllText(Path.Combine(directory, "latest.log")));
	}

	[Fact]
	public void FailedRotationAppendsToThePreviousLog()
	{
		var directory = NewLogDirectory();
		Directory.CreateDirectory(Path.Combine(directory, "2002-05-07-1.log.gz"));
		var latest = Path.Combine(directory, "latest.log");
		File.WriteAllText(latest, "crash tail\n");
		File.SetLastWriteTime(latest, new DateTime(2002, 5, 7, 7, 0, 0, DateTimeKind.Local));

		StartSession(directory);

		var contents = File.ReadAllText(latest);
		Assert.StartsWith("crash tail\n", contents);
		Assert.Contains("new session", contents);
	}

	private static void StartSession(string directory, string? legacy = null)
	{
		var options = new MutableOptionsMonitor<LoggingOptions>(new LoggingOptions());
		using var provider = new RollingFileLoggerProvider(directory, legacy, options);
		provider.CreateLogger("Test").LogInformation("new session");
	}

	private static string ReadArchive(string path)
	{
		using var input = File.OpenRead(path);
		using var gzip = new GZipStream(input, CompressionMode.Decompress);
		using var reader = new StreamReader(gzip);
		return reader.ReadToEnd();
	}

	[Theory]
	[InlineData("\r\n")]
	[InlineData("\n")]
	[InlineData("")]
	public void RollingFileProvider_SeparatesRecordsOnceAndPreservesStackFrames(string terminator)
	{
		var directory = NewLogDirectory();
		var options = new MutableOptionsMonitor<LoggingOptions>(new LoggingOptions());
		using (var provider = new RollingFileLoggerProvider(directory, legacyLogPath: null, options))
		{
			var logger = provider.CreateLogger("Test");
			logger.LogError("Unity error\nfirst\n\nlast{End}", terminator);
			logger.LogInformation("resumed");
		}

		var text = File.ReadAllText(Path.Combine(directory, "latest.log"));
		var end = terminator.Length == 0 ? Environment.NewLine : terminator;
		Assert.Contains("Unity error\nfirst\n\nlast" + end + "[", text);
		Assert.Contains("resumed", text);
	}

	[Fact]
	public void RollingFileProvider_DefaultInformation_SuppressesDebug_WritesInformation()
	{
		var directory = NewLogDirectory();
		var options = new MutableOptionsMonitor<LoggingOptions>(new LoggingOptions());
		using (var provider = new RollingFileLoggerProvider(directory, legacyLogPath: null, options))
		{
			var logger = provider.CreateLogger("Test");
			Assert.False(logger.IsEnabled(LogLevel.Debug), "Debug must be suppressed at the default Information minimum");
			logger.LogDebug("suppressed debug");
			logger.LogInformation("visible info");
		}

		var text = File.ReadAllText(Path.Combine(directory, "latest.log"));
		Assert.DoesNotContain("suppressed debug", text);
		Assert.Contains("visible info", text);
	}

	[Fact]
	public void RollingFileProvider_HotChangeToDebug_WritesDebug()
	{
		var directory = NewLogDirectory();
		var options = new MutableOptionsMonitor<LoggingOptions>(new LoggingOptions());
		using (var provider = new RollingFileLoggerProvider(directory, legacyLogPath: null, options))
		{
			var logger = provider.CreateLogger("Test");

			options.Set(new LoggingOptions { MinimumLevel = LogLevel.Debug });
			Assert.True(logger.IsEnabled(LogLevel.Debug), "the hot change must re-enable Debug without rebuilding the provider");
			logger.LogDebug("visible debug");
		}

		Assert.Contains("visible debug", File.ReadAllText(Path.Combine(directory, "latest.log")));
	}

	[Fact]
	public void BepInExProvider_UsesTheSameConfigurableMinimum()
	{
		var options = new MutableOptionsMonitor<LoggingOptions>(new LoggingOptions());
		using var provider = new BepInExLoggerProvider(new ManualLogSource("test"), options);
		var logger = provider.CreateLogger("Test");

		Assert.False(logger.IsEnabled(LogLevel.Debug));
		Assert.True(logger.IsEnabled(LogLevel.Information));

		options.Set(new LoggingOptions { MinimumLevel = LogLevel.Warning });
		Assert.False(logger.IsEnabled(LogLevel.Information));
		Assert.True(logger.IsEnabled(LogLevel.Warning));
	}

	private static string NewLogDirectory() =>
		Path.Combine(TestScratch.Root, "cuo-tests", $"logs-{Guid.NewGuid():N}");

	[Fact]
	public void Bootstrap_ExtraRegistrations_OptionsReplacementReachesTheProvider()
	{
		var directory = NewLogDirectory();
		var options = new MutableOptionsMonitor<LoggingOptions>(new LoggingOptions { MinimumLevel = LogLevel.Debug });
		using var services = CuoBootstrap.BuildServiceProvider(
			new ManualLogSource("test"),
			directory,
			extraRegistrations: s => s.Replace(
				ServiceDescriptor.Singleton<IOptionsMonitor<LoggingOptions>>(options)));

		var provider = services.GetRequiredService<BepInExLoggerProvider>();
		var logger = provider.CreateLogger("Test");

		Assert.True(logger.IsEnabled(LogLevel.Debug),
			"the plugin's config-backed monitor replacement must reach the DI-resolved log provider");
	}
}
