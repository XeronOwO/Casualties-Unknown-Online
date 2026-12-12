using System;
using CasualtiesUnknownOnline.Runtime.Configuration;
using CasualtiesUnknownOnline.Runtime.Session.Commands;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Xunit;
using static CasualtiesUnknownOnline.Tests.Session.CommandConsoleTestSession;

namespace CasualtiesUnknownOnline.Tests.Session;

[Trait("Category", "Integration")]
public class AcceptanceTraderReportTests
{
	[Fact]
	public void AcceptanceReportIsNotAPlayerCommandEvenWithCheatAuthority()
	{
		var rules = new MutableOptionsMonitor<HostRulesOptions>(new HostRulesOptions { AllowMemberCheatVerbs = true });
		var (host, guest) = CreateSession(services =>
			services.Replace(ServiceDescriptor.Singleton<IOptionsMonitor<HostRulesOptions>>(rules)));
		GrantAndAnnounceCheatVerbs(host, guest);

		foreach (var node in new[] { host, guest })
		{
			var completion = node.Services.GetRequiredService<ICommandCompletionSource>();
			var console = node.Services.GetRequiredService<ICommandControl>();
			Assert.Contains(completion.Suggest("/gi"), suggestion => suggestion.Text == "give");
			Assert.Empty(completion.Suggest("/trader"));
			Assert.False(console.TryExecute("/traderreport 12 45 7001 60"));
			Assert.Contains("Unknown command", console.Lines[console.Lines.Count - 1].Text, StringComparison.Ordinal);
		}
	}
}
