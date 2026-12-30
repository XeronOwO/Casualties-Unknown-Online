using System;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Tooling.NormativeGates;

/// <summary>
/// CharacterReportCadenceTests checks the clock and both holds. Check the Unity wiring separately.
/// A drop gets a frame to acquire its final throw velocity. If a caller skips the publisher
/// during that frame, a second change such as a hand swap would also miss the retry.
/// </summary>
public class RemoteIntentReportOrderGateTests
{
	private const string Root = "src/CasualtiesUnknownOnline.GameAdapter/";
	private const string Sync = "Character/CharacterDataSync.cs";

	[Fact]
	public void PeriodicCharacterCaptureFollowsRegistrationAndTheDropFlush()
	{
		var calls = Method("FrameTick.cs", "TickRunAndWorld").DescendantNodes().OfType<InvocationExpressionSyntax>()
			.Select(call => call.Expression.ToString()).ToList();
		var registration = calls.IndexOf("domains.CarriedInventoryReporter.Update");
		var drop = calls.IndexOf("domains.ItemWorldSync.FlushPendingDrop");
		var report = calls.IndexOf("domains.CharacterDataSync.PublishPeriodic");
		Assert.True(registration >= 0 && drop >= 0 && report > registration && report > drop,
			"A character snapshot can overtake this frame's carried registration or drop event.");
	}

	[Theory]
	[InlineData("GameAdapterBridge.cs")]
	[InlineData("RemoteIntentApplier.cs")]
	[InlineData("PlayerInteractionApply.cs")]
	[InlineData("RemoteDragIntentDispatcher.cs")]
	public void ProducersLeaveDeferredRequestsWithThePublisher(string file)
	{
		var root = Parse(file);
		Assert.Contains(root.DescendantNodes().OfType<InvocationExpressionSyntax>(),
			call => call.Expression.ToString().EndsWith(".ReportInventoryChanged", StringComparison.Ordinal));
		Assert.DoesNotContain(root.DescendantNodes().OfType<IdentifierNameSyntax>(),
			name => name.Identifier.ValueText is "HasPendingDropReport" or "HasReportOwed");
	}

	[Theory]
	[InlineData("ReportInventoryChanged", true)]
	[InlineData("PublishPeriodic", false)]
	public void BothOrdinaryPathsShareTheSameDecision(string method, bool immediate)
	{
		var call = Assert.Single(Method(Sync, method).DescendantNodes().OfType<InvocationExpressionSyntax>());
		Assert.Equal("Publish", call.Expression.ToString());
		Assert.Equal(immediate, Assert.IsType<LiteralExpressionSyntax>(call.ArgumentList.Arguments.Last().Expression).Token.Value);
	}

	[Fact]
	public void OnlyTheLeavingBodyCanBypassTheInventoryHold()
	{
		var senders = Parse(Sync).DescendantNodes().OfType<InvocationExpressionSyntax>()
			.Where(call => call.Expression.ToString() == "Reports.Send")
			.Select(call => call.Ancestors().OfType<MethodDeclarationSyntax>().First().Identifier.ValueText)
			.Order(StringComparer.Ordinal).ToArray();
		Assert.Equal(new[] { "NotifyBodyLeft", "Publish" }, senders);

		var publish = Method(Sync, "Publish");
		var calls = publish.DescendantNodes().OfType<InvocationExpressionSyntax>().ToList();
		var take = Assert.Single(calls, call => call.Expression.ToString() == "_cadence.Take");
		var inputs = take.ArgumentList.Arguments.Last().Expression;
		Assert.True(inputs.IsEquivalentTo(SyntaxFactory.ParseExpression("carried.RegistrationPending || drops.HasReportOwed")));
		var capture = Assert.Single(calls, call => call.Expression.ToString() == "CaptureWithDeaths");
		var guard = Assert.Single(publish.Body!.Statements.OfType<IfStatementSyntax>(),
			block => block.Condition.IsEquivalentTo(SyntaxFactory.ParseExpression("kind == CharacterReportCadence.Kind.None")));
		Assert.True(take.Span.End < guard.SpanStart && guard.Span.End < capture.SpanStart);
		Assert.IsType<ReturnStatementSyntax>(Assert.IsType<BlockSyntax>(guard.Statement).Statements.Last());
	}

	[Theory]
	[InlineData("BeginRun")]
	[InlineData("OnContinueRequested")]
	public void ReplacingTheWorldRetiresTheOldDisplayWithoutEndingTheLobby(string method)
	{
		var entry = Method("Run/RunSaveCoordinator.cs", method);
		Assert.Contains(entry.DescendantNodes().OfType<InvocationExpressionSyntax>(),
			call => call.Expression.ToString() == "_characterData.ResetRunView");
		var reset = Method(Sync, "ResetRunView");
		Assert.Equal(new[] { "_cadence.Reset", "_factTable.Clear" }, reset.DescendantNodes()
			.OfType<InvocationExpressionSyntax>().Select(call => call.Expression.ToString()).ToArray());
	}

	private static MethodDeclarationSyntax Method(string file, string name) =>
		Parse(file).DescendantNodes().OfType<MethodDeclarationSyntax>().Single(method => method.Identifier.ValueText == name);

	private static SyntaxNode Parse(string file) => CSharpSyntaxTree.ParseText(RepositoryPaths.ReadText(Root + file)).GetRoot();
}
