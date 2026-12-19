using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using Xunit;
using Xunit.Abstractions;
using Xunit.Sdk;

[assembly: TestFramework("CasualtiesUnknownOnline.Tests.ScratchTestFramework", "CasualtiesUnknownOnline.Tests")]

namespace CasualtiesUnknownOnline.Tests;

/// <summary>Scratch space owned only by this test host, including fixtures shared by multiple test nodes.</summary>
internal static class TestScratch
{
	private static readonly Lazy<DirectoryInfo> DirectoryRoot = new(() => Directory.CreateTempSubdirectory("cuo-test-host-"));

	internal static string Root => DirectoryRoot.Value.FullName;

	internal static void Clean()
	{
		if (!DirectoryRoot.IsValueCreated)
		{
			return;
		}

		var root = DirectoryRoot.Value;
		root.Refresh();
		if (root.Attributes.HasFlag(FileAttributes.ReparsePoint))
		{
			throw new IOException($"Test directory was replaced: {root.FullName}");
		}

		root.Delete(recursive: true);
	}
}

// VSTest can terminate the host during ProcessExit. Finish cleanup before xUnit reports completion.
public sealed class ScratchTestFramework(IMessageSink sink) : XunitTestFramework(sink)
{
	protected override ITestFrameworkExecutor CreateExecutor(AssemblyName assemblyName) =>
		new Executor(assemblyName, SourceInformationProvider, DiagnosticMessageSink);

	private sealed class Executor(AssemblyName name, ISourceInformationProvider source, IMessageSink diagnostics)
		: XunitTestFrameworkExecutor(name, source, diagnostics)
	{
		protected override async void RunTestCases(IEnumerable<IXunitTestCase> cases, IMessageSink messages, ITestFrameworkExecutionOptions options)
		{
			using var runner = new Runner(TestAssembly, cases, DiagnosticMessageSink, messages, options);
			await runner.RunAsync();
		}
	}

	private sealed class Runner(ITestAssembly assembly, IEnumerable<IXunitTestCase> cases, IMessageSink diagnostics,
		IMessageSink messages, ITestFrameworkExecutionOptions options)
		: XunitTestAssemblyRunner(assembly, cases, diagnostics, messages, options)
	{
		protected override async Task BeforeTestAssemblyFinishedAsync()
		{
			await base.BeforeTestAssemblyFinishedAsync();
			Aggregator.Run(TestScratch.Clean);
		}
	}
}
