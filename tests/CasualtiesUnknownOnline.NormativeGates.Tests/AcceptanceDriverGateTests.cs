using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using CasualtiesUnknownOnline.AcceptanceSuite;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Tooling.NormativeGates;

/// <summary>
/// Compile the driver, recipes and named declarations against the evaluator's C# version.
/// Check each recipe's argument list and prohibit OS input and focus changes in all scripts,
/// including declarations. Only the separate desktop input command has a narrow API allowance.
/// Positive and negative samples keep each matcher effective.
/// </summary>
public class AcceptanceDriverGateTests
{
	private const string TemplatePath = "tools/acceptance/driver/InProcessDriver.cs";
	private const string DriverPath = "tests/CasualtiesUnknownOnline.AcceptanceSuite/SessionDriver.cs";
	private const string CueInputPatchPath = "src/CasualtiesUnknownOnline.Acceptance/CueInputPatch.cs";

	/// <summary>The OS-input families the ban must cover: actuation, cursor and key state, focus and hook
	/// manipulation, window messages, and the managed clipboard/cursor wrappers. The scan is capability
	/// shaped on purpose — a shortlist of famous API names is what let the first cut through.</summary>
	private static readonly string[] OsInputApis =
	[
		"SendKeys",
		"SendInput",
		"keybd_event",
		"mouse_event",
		"SetCursorPos",
		"GetCursorPos",
		"GetAsyncKeyState",
		"GetKeyboardState",
		"BlockInput",
		"AttachThreadInput",
		"SetForegroundWindow",
		"SetFocus",
		"SetWindowsHookEx",
		"SendMessage",
		"PostMessage",
		"PostThreadMessage",
		"SendNotifyMessage",
		"Clipboard",
		"Cursor]::Position",
		"Cursor.Position"
	];

	/// <summary>Every actuation family a future helper could reach for; each sample must be caught by at
	/// least one token, so a ban list that shrank back to a shortlist fails here.</summary>
	private static readonly string[] OsInputSamples =
	[
		"using System.Windows.Forms; SendKeys.SendWait(\"x\");",
		"[DllImport(\"user32.dll\")] static extern uint SendInput(uint count, INPUT[] inputs, int size);",
		"[DllImport(\"user32.dll\")] static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);",
		"[DllImport(\"user32.dll\")] static extern void mouse_event(uint flags, uint x, uint y, uint data, int extra);",
		"[DllImport(\"user32.dll\")] static extern bool SetCursorPos(int x, int y);",
		"[DllImport(\"user32.dll\")] static extern bool GetCursorPos(out POINT point);",
		"[DllImport(\"user32.dll\")] static extern short GetAsyncKeyState(int key);",
		"[DllImport(\"user32.dll\")] static extern bool BlockInput(bool block);",
		"[DllImport(\"user32.dll\")] static extern bool AttachThreadInput(uint a, uint b, bool attach);",
		"[DllImport(\"user32.dll\")] static extern bool SetForegroundWindow(IntPtr window);",
		"[DllImport(\"user32.dll\")] static extern bool SetWindowsHookEx(int id, IntPtr proc, IntPtr module, uint thread);",
		"SendMessage(hWnd, 0x0100, 0, 0);",
		"PostMessage(hWnd, 0x0201, 0, 0);",
		"PostThreadMessage(threadId, 0x0100, 0, 0);",
		"SendNotifyMessage(hWnd, 0x0100, 0, 0);",
		"[System.Windows.Forms.Cursor]::Position = new System.Drawing.Point(0, 0);",
		"var point = System.Windows.Forms.Cursor.Position;",
		"var text = System.Windows.Forms.Clipboard.GetText();"
	];

	/// <summary>The directory of whole-source eval declarations. It has no exception from the OS-input ban;
	/// keyboard and pointer gestures are staged through the acceptance plugin's VirtualInput channel.</summary>
	private const string DeclarationDirectory = "tools/acceptance/driver/eval-declarations";

	/// <summary>
	/// Restrict the desktop input APIs to a single explicit tool. This source check does not
	/// grant permission to run it. Automated cases use in-process VirtualInput.
	/// </summary>
	private const string AuthorizedInputPath = "tools/acceptance/host/InputCommand.cs";

	/// <summary>Desktop APIs used by the separate input command.</summary>
	private static readonly string[] AuthorizedInputApis =
	[
		"SendInput",
		"SetCursorPos",
		"AttachThreadInput",
		"SetForegroundWindow",
		"BringWindowToTop",
		"SwitchToThisWindow",
		"GetForegroundWindow",
		"GetWindowThreadProcessId",
		"ClientToScreen",
	];

	/// <summary>The CUO and Unity references an offline compile cannot resolve: the shared diagnostics are
	/// pinned by census, so a typo, a wrong argument count or a duplicate declaration — each of which
	/// changes this number — fails here instead of passing as "both versions agree". Update it deliberately
	/// when the template legitimately gains a game or plugin reference (22 since the single-file entry split
	/// made the driver look up the `PluginHost` component by type name instead of reading `Plugin._onlineUi`,
	/// which added two `UnityEngine.Object.FindObjectsOfType` / `MonoBehaviour` reference sites; 25 after
	/// `block-force` added three `IWorldControl` reference sites; 23 after the isolated host exposed one field
	/// on the resolver-safe entry, removing the probe's two `UnityEngine` component references).</summary>
	private const int UnresolvedReferenceCensus = 23;

	private static readonly string[] UnresolvedReferenceIds = ["CS0246", "CS0103", "CS0234"];

	/// <summary>The BCL set a snippet is compiled against. CUO and Unity types stay out on purpose:
	/// every snippet carries the same unknown-type errors at both language versions, so the version
	/// comparison cancels them and only a language-version difference survives.</summary>
	private static readonly IReadOnlyList<MetadataReference> PlatformReferences = BuildPlatformReferences();

	[Fact]
	public void TheInProcessTemplateIsCsharp7()
	{
		var template = RepositoryPaths.ReadText(TemplatePath);
		Assert.True(template.Length > 2000, $"the template is only {template.Length} characters; the check would pass by checking nothing");
		var program = new DriverProgram(template);
		var substituted = program.Invocation("state", "", "", install: true);
		var hot = program.Invocation("state", "", "", install: false);
		Assert.DoesNotContain(template, hot, StringComparison.Ordinal);
		Assert.Empty(SharedErrors("public static class __Probe { public static string Run() { return " + hot + "; } }"));

		// The evaluator wraps the snippet in a method body, so parsing it the same way is the honest
		// check: a bare expression is not a legal compilation unit at all.
		var source = "public static class __Probe { public static object Run() { var result = " + substituted + ";\nreturn result; } }";

		var syntax = SyntaxErrors(source);
		Assert.True(syntax.Length == 0, "the in-process template is not valid C#:" + Environment.NewLine + string.Join(Environment.NewLine, syntax.Select(diagnostic => diagnostic.ToString())));

		// The errors both versions share are the CUO/Unity references this offline compile cannot resolve.
		// Their census is pinned, so a template that picked up a typo, a wrong argument count or a duplicate
		// declaration is refused here instead of hiding behind the version comparison.
		var shared = SharedErrors(source);
		Assert.True(shared.Length == UnresolvedReferenceCensus, $"the offline compile reported {shared.Length} shared error(s), not the pinned {UnresolvedReferenceCensus}; an ordinary template error changes this census — fix the template, or update the census deliberately if the template gained a new game/plugin reference:{Environment.NewLine}{string.Join(Environment.NewLine, shared.Select(diagnostic => diagnostic.ToString()))}");
		var unexpected = shared.Where(diagnostic => !UnresolvedReferenceIds.Contains(diagnostic.Id, StringComparer.Ordinal)).ToArray();
		Assert.True(unexpected.Length == 0, "the shared errors must all be unresolved CUO/Unity references:" + Environment.NewLine + string.Join(Environment.NewLine, unexpected.Select(diagnostic => diagnostic.ToString())));

		var versionOnly = VersionOnlyErrors(source);
		Assert.True(versionOnly.Length == 0, "the in-process template uses a construct the evaluator's C# 7 language version cannot take:" + Environment.NewLine + string.Join(Environment.NewLine, versionOnly.Select(diagnostic => diagnostic.ToString())));

		// The version check's own teeth: a construct the newer compilers accept must appear as a
		// 7.3-only error, or the comparison above would pass by comparing nothing.
		Assert.NotEmpty(VersionOnlyErrors("public static class __Probe { public static int Run() { var value = 1; return value switch { 1 => 2, _ => 3 }; } }"));

		// The census check's own teeth: an ordinary error in the template's own code changes it.
		var broken = source.Replace("finish(fields)", "finish(fields, escape)", StringComparison.Ordinal);
		Assert.NotEqual(UnresolvedReferenceCensus, SharedErrors(broken).Length);
	}

	[Fact]
	public async Task DriverReusesOnlyTheDelegateAndRunsEachActionOnceAcrossAProcessReset()
	{
		var domain = AppDomain.CurrentDomain;
		var source = "probe." + Guid.NewGuid().ToString("N");
		var template = $"(System.Func<string,string,string,string>)System.AppDomain.CurrentDomain.GetData(\"{source}\")";
		var program = new DriverProgram(template);
		Assert.NotEqual(program.Slot, new DriverProgram(template + " ").Slot);
		var actions = new List<string>();
		var requests = 0;
		domain.SetData(source, new Func<string, string, string, string>((action, argument, text) =>
		{
			actions.Add(action);
			return JsonSerializer.Serialize(argument + text);
		}));
		try
		{
			const string input = "\"\\\n\t{{TEXT}}\u2028";
			var first = await program.InvokeAsync("click", "{{ARGUMENT}}", input, Evaluate);
			Assert.Equal("{{ARGUMENT}}" + input, first?.GetString());
			Assert.Equal(2, requests);
			var next = await program.InvokeAsync("state", "new", " scene", Evaluate);
			Assert.Equal("new scene", next?.GetString());
			Assert.Equal(3, requests);
			domain.SetData(program.Slot, null);
			var restarted = await program.InvokeAsync("click", "", "again", Evaluate);
			Assert.Equal("again", restarted?.GetString());
			Assert.Equal(5, requests);
			Assert.Equal(["click", "state", "click"], actions);
		}
		finally
		{
			domain.SetData(source, null);
			domain.SetData(program.Slot, null);
		}

		Task<JsonElement?> Evaluate(string expression)
		{
			requests++;
			var code = "public static class Probe { public static string Run() { return " + expression + "; } }";
			using var stream = new MemoryStream();
			var result = CSharpCompilation.Create("DriverProbe" + requests,
				[CSharpSyntaxTree.ParseText(code, new CSharpParseOptions(LanguageVersion.CSharp7_3))],
				PlatformReferences, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)).Emit(stream);
			Assert.True(result.Success, string.Join(Environment.NewLine, result.Diagnostics));
			var run = Assembly.Load(stream.ToArray()).GetType("Probe")!.GetMethod("Run")!.CreateDelegate<Func<string>>();
			using var reply = JsonDocument.Parse(run());
			return Task.FromResult<JsonElement?>(reply.RootElement.Clone());
		}
	}

	[Fact]
	public async Task MissingOrRejectedActionRepliesAreNotCacheMisses()
	{
		var calls = 0;
		foreach (var reply in new JsonElement?[] { null, JsonSerializer.SerializeToElement(new { ok = false, cuoDriverNotInstalled = true }) })
		{
			var answer = await DriverProgram.Current.InvokeAsync("click", "control", "", _ =>
			{
				calls++;
				return Task.FromResult(reply);
			});
			Assert.Equal(reply, answer);
		}
		Assert.Equal(2, calls);
	}

	[Fact]
	public void TheAcceptanceToolsNeverUseOsLevelInput()
	{
		var directory = RepositoryPaths.File("tools/acceptance");
		var files = Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories).ToArray();

		// A census floor: the scan must see the script and the template it sends.
		Assert.True(files.Length >= 2, $"tools/acceptance/ held only {files.Length} file(s); the check would pass by scanning nothing");
		Assert.Contains(files, file => file.EndsWith("InProcessDriver.cs", StringComparison.Ordinal));
		Assert.Contains(files, file => file.EndsWith("InputCommand.cs", StringComparison.Ordinal));

		var failures = new List<string>();
		var declarations = 0;
		foreach (var file in files)
		{
			var relative = Path.GetRelativePath(RepositoryPaths.Root, file).Replace('\\', '/');
			// Build output is not source: a compiled copy repeats the text the gate already judged above it.
			if (relative.Contains("/bin/", StringComparison.Ordinal) || relative.Contains("/obj/", StringComparison.Ordinal)) { continue; }
			if (IsDeclarationDirectory(relative)) { declarations++; }
			var text = File.ReadAllText(file);
			foreach (var token in OsInputApis)
			{
				if (!text.Contains(token, StringComparison.Ordinal)) { continue; }
				if (IsAuthorizedInput(relative, token)) { continue; }
				failures.Add($"{relative}: '{token}' is an OS-level input API; an acceptance run drives in process only");
			}
		}

		Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
		// The directory must retain a probe and real declarations; none can bypass the OS-input ban.
		Assert.True(declarations >= 2, $"the eval declaration directory contains only {declarations} file(s); the probe and declarations live there");

		// The matcher's own teeth: every input family must be covered, a real call must be caught, and the
		// rule's own sentence must stay clean.
		foreach (var sample in OsInputSamples)
		{
			Assert.True(OsInputApis.Any(token => sample.Contains(token, StringComparison.Ordinal)), $"the banned list no longer covers an OS-input family: {sample}");
		}

		Assert.True(OsInputApis.Any(token => "using System.Windows.Forms; SendKeys.SendWait(\"x\");".Contains(token, StringComparison.Ordinal)), "the banned list must catch a real OS-input call");
		Assert.False(OsInputApis.Any(token => "the driver acts in process and takes no OS input".Contains(token, StringComparison.Ordinal)), "the banned list must not fire on the rule's own sentence");

		Assert.False(IsAuthorizedInput("tools/acceptance/recipes/key-hold.cs", "PostMessage"), "key holds use VirtualInput, not window messages");
		Assert.False(IsAuthorizedInput("tools/acceptance/recipes/key-tap.cs", "GetAsyncKeyState"), "key taps use VirtualInput, not OS key-state reads");
		Assert.False(IsAuthorizedInput(DeclarationDirectory + "/sample.cs", "SetForegroundWindow"), "eval declarations never activate a window");
		Assert.False(IsAuthorizedInput("tools/acceptance/host/InputCommand.cs", "PostMessage"), "the explicitly authorized host input surface does not extend to arbitrary message calls");
	}

	[Fact]
	public void TheEvalDeclarationsCarryTheirNameAndCompileAtTheEvaluatorsLanguage()
	{
		var directory = RepositoryPaths.File(DeclarationDirectory);
		var files = Directory.EnumerateFiles(directory, "*.cs", SearchOption.AllDirectories).OrderBy(file => file, StringComparer.Ordinal).ToArray();

		// The probe plus at least one declaration: the census floor keeps a gutted directory from passing.
		Assert.True(files.Length >= 2, $"{DeclarationDirectory} held only {files.Length} file(s); the probe and every declaration live there");

		var declaredFiles = new List<string>();
		foreach (var file in files)
		{
			var stem = Path.GetFileNameWithoutExtension(file);
			var relative = Path.GetRelativePath(RepositoryPaths.Root, file).Replace('\\', '/');
			var text = File.ReadAllText(file);
			if (stem == "check-declared")
			{
				// The probe is the one committed expression the driver substitutes a type name into, and it
				// has to stay a single trailing expression at the evaluator's own language version.
				Assert.Single(Regex.Matches(text, Regex.Escape("{{s:type}}")));
				var substituted = text.Replace("{{s:type}}", "\"x\"", StringComparison.Ordinal);
				var probeProblems = ExpressionProblems(substituted);
				Assert.True(probeProblems.Length == 0, $"{relative}:{Environment.NewLine}{string.Join(Environment.NewLine, probeProblems)}");
				continue;
			}

			// A declaration is a whole input of its own: the driver's presence probe asks for the type its
			// `// declares:` line names, so a declaration without one has nothing to ask about.
			var declares = Regex.Match(text, @"^// declares: (?<name>[A-Za-z_][A-Za-z0-9_.]*)[ \t]*\r?$", RegexOptions.Multiline);
			Assert.True(declares.Success, $"{relative} carries no '// declares: <type>' line; the driver's presence probe would have nothing to ask about");
			var declared = declares.Groups["name"].Value;
			Assert.Contains("class " + declared, text, StringComparison.Ordinal);
			var unitProblems = UnitProblems(text);
			Assert.True(unitProblems.Length == 0, $"{relative}:{Environment.NewLine}{string.Join(Environment.NewLine, unitProblems)}");
			declaredFiles.Add(stem);
		}

		Assert.NotEmpty(declaredFiles);

		// A recipe that names a declaration must name one that exists: a typo would otherwise surface only
		// in a live client, as an unresolved type inside the evaluator. The matcher is pinned and the
		// recipes that name one are counted, so a `// requires:` line that stopped being seen fails here
		// instead of turning the loop into a no-op.
		Assert.Equal("window-key", RequiredDeclaration("// recipe: sample\n// requires: window-key - the declaration it calls\ncode"));
		Assert.Equal("window-key", RequiredDeclaration("// recipe: sample\r\n// requires: window-key\r\ncode"));
		Assert.Null(RequiredDeclaration("// recipe: sample\n// args: none\ncode"));
		Assert.Null(RequiredDeclaration("// recipe: sample\n//   requires: window-key\ncode"));
		Assert.Null(RequiredDeclaration("// recipe: sample\n// Requires: window-key\ncode"));

		var recipes = Directory.EnumerateFiles(RepositoryPaths.File("tools/acceptance/recipes"), "*.cs", SearchOption.TopDirectoryOnly).OrderBy(file => file, StringComparer.Ordinal).ToArray();
		var requiring = recipes.Where(recipe => RequiredDeclaration(File.ReadAllText(recipe)) is not null).ToArray();
		Assert.NotEmpty(requiring);
		foreach (var recipe in requiring)
		{
			var name = RequiredDeclaration(File.ReadAllText(recipe))!;
			Assert.True(declaredFiles.Contains(name, StringComparer.Ordinal), $"{Path.GetFileName(recipe)} requires the '{name}' eval declaration, which does not exist under {DeclarationDirectory} (declared: {string.Join(", ", declaredFiles)})");
		}
	}

	[Fact]
	public void TheDriverActsThroughTheOnlineUiControls()
	{
		var script = RepositoryPaths.ReadText(DriverPath);
		var template = RepositoryPaths.ReadText(TemplatePath);

		// The scenario vocabulary is the Online UI's own control ids and the native start entry: the
		// driver must not fall back to calling Steam directly, which is the policy bypass this whole
		// capability exists to avoid. The C# driver hands over the id its case names (the lobby ids
		// come from the live action table at run time), so the literal that must survive here is the
		// one the suite itself clicks; the intent path below is what proves the ids reach the UI.
		Assert.Contains("tab.home", script, StringComparison.Ordinal);
		Assert.True(
			template.Contains("action table", StringComparison.Ordinal) || template.Contains("home.create_lobby", StringComparison.Ordinal),
			"the driver must take the lobby controls from the live action table (or name them literally), never from a Steam call");

		Assert.Contains("Runtime.OnlineUi.OnlineUiIntent", template, StringComparison.Ordinal);
		Assert.Contains("ControlInvoked", template, StringComparison.Ordinal);
		Assert.Contains("ControlEdited", template, StringComparison.Ordinal);
		Assert.Contains("PreRunScript", template, StringComparison.Ordinal);
		Assert.False(template.Contains("SteamService.CreateLobby", StringComparison.Ordinal), "the driver must not create a lobby behind the Online UI's policy");
		Assert.False(template.Contains("SteamService.JoinLobby", StringComparison.Ordinal), "the driver must not join a lobby behind the Online UI's policy");
	}

	[Fact]
	public void IpDirectAcceptanceSetupProvidesRequiredDisplayNames()
	{
		var script = RepositoryPaths.ReadText(DriverPath);

		Assert.Contains("ip.display_name", script, StringComparison.Ordinal);
		Assert.Contains("AcceptanceHostDisplayName", script, StringComparison.Ordinal);
		Assert.Contains("AcceptanceMemberDisplayName", script, StringComparison.Ordinal);
		Assert.Contains("await SetIpDisplayNameAsync(_options.HostUrl, AcceptanceHostDisplayName,", script, StringComparison.Ordinal);
		Assert.Contains("await SetIpDisplayNameAsync(_options.MemberUrl, AcceptanceMemberDisplayName,", script, StringComparison.Ordinal);
		Assert.Contains("await SetIpDisplayNameAsync(url, AcceptanceMemberDisplayName,", script, StringComparison.Ordinal);
		Assert.Contains("await JoinMemberSessionAsync(_options.MemberUrl,", script, StringComparison.Ordinal);
		var second = script[script.IndexOf("public async Task<string> EnsureSecondMemberAsync(", StringComparison.Ordinal)..];
		second = second[..second.IndexOf("private async Task<bool> IsInHostRunAsync(", StringComparison.Ordinal)];
		Assert.Contains("var url = _options.AltUrl", second, StringComparison.Ordinal);
		Assert.Contains("await JoinMemberSessionAsync(url,", second, StringComparison.Ordinal);
		Assert.Contains("await ReadJoiningMemberAsync(url,", second, StringComparison.Ordinal);
		Assert.Contains("!IsTrue(result, \"offered\") || !IsTrue(result, \"applied\")", script, StringComparison.Ordinal);
	}

	[Fact]
	public void AcceptanceVirtualInputReachesBothNativeConsolePathsAndTheOnlineHotkeys()
	{
		var source = RepositoryPaths.ReadText(CueInputPatchPath);

		Assert.Contains("Patch(harmony, typeof(ConsoleScript), \"HandleConsoleActiveState\")", source, StringComparison.Ordinal);
		Assert.Contains("Patch(harmony, typeof(ConsoleScript), \"HandleBinds\")", source, StringComparison.Ordinal);
		Assert.Contains("AccessTools.TypeByName(\"CasualtiesUnknownOnline.OnlineUiHost\"), \"HotkeyPressed\"", source, StringComparison.Ordinal);
	}

	[Fact]
	public void TheRecipesStayInTheEvaluatorsLanguageAndDeclareTheirArguments()
	{
		var directory = RepositoryPaths.File("tools/acceptance/recipes");
		var files = Directory.EnumerateFiles(directory, "*.cs", SearchOption.TopDirectoryOnly)
			.OrderBy(file => file, StringComparer.Ordinal)
			.ToArray();

		Assert.True(files.Length >= 6, $"tools/acceptance/recipes/ held only {files.Length} recipe(s); the census floor would let a gutted directory pass");

		foreach (var file in files)
		{
			var name = Path.GetFileNameWithoutExtension(file);
			var problems = RecipeProblems(name, File.ReadAllText(file));
			Assert.True(problems.Length == 0, $"{Path.GetRelativePath(RepositoryPaths.Root, file)}:{Environment.NewLine}{string.Join(Environment.NewLine, problems)}");
		}

		// The matcher's own teeth: an undeclared placeholder, a declared argument that is never used, a
		// brace form that is not {{s:key}}/{{n:key}} and a construct newer than the evaluator's language
		// version each have to fail, or the scan above passes by checking nothing.
		Assert.NotEmpty(RecipeProblems("sample", "// recipe: sample\n// args: a=s\n((System.Func<string>)(() => {{s:b}}))()"));
		Assert.NotEmpty(RecipeProblems("sample", "// recipe: sample\n// args: a=s b=n\n((System.Func<string>)(() => {{s:a}}))()"));
		Assert.NotEmpty(RecipeProblems("sample", "// recipe: sample\n// args: none\n((System.Func<string>)(() => \"{{t:x}}\"))()"));
		Assert.NotEmpty(RecipeProblems("sample", "// recipe: sample\n// args: none\n((System.Func<int>)(() => 1 switch { 1 => 2, _ => 3 }))()"));
		Assert.Empty(RecipeProblems("sample", "// recipe: sample\n// args: a=s b=n\n((System.Func<string>)(() => {{s:a}} + {{n:b}}))()"));
		// A CRLF checkout reads the declaration the same as LF: the ending is not an argument, an
		// invalid kind must still be reported, and a `none` declaration must still be accepted.
		Assert.Empty(RecipeProblems("sample", "// recipe: sample\r\n// args: a=s b=n\r\n((System.Func<string>)(() => {{s:a}} + {{n:b}}))()\r\n"));
		Assert.Empty(RecipeProblems("sample", "// recipe: sample\r\n// args: a=s b=n\r\n((System.Func<string>)(() => {{s:a}} + {{n:b}}))()"));
		Assert.NotEmpty(RecipeProblems("sample", "// recipe: sample\r\n// args: a=x\r\n((System.Func<string>)(() => {{s:a}}))()\r\n"));
		Assert.Empty(RecipeProblems("sample", "// recipe: sample\r\n// args: none\r\n((System.Func<string>)(() => \"x\"))()\r\n"));
	}

	[Fact]
	public void TheDriverAndRecipesNeverBlockTheGameThread()
	{
		// Acceptance rule (2026-11-15): the evaluator runs on Unity's main thread. A Thread.Sleep or a
		// Task.Delay here stalls every frame the game would have run, and hides a stall as a timeout.
		// The suite may time out a wait; it must never sleep the game to wait for one.
		var files = Directory.EnumerateFiles(RepositoryPaths.File("tools/acceptance"), "*.cs", SearchOption.AllDirectories)
			.OrderBy(file => file, StringComparer.Ordinal)
			.ToArray();
		var offenders = files
			// The host is a separate console process, not the game's main thread: it may wait between a
			// window-capture attempt and an input gesture. Only the in-process driver and the recipes
			// (which run on Unity's thread) are bound by the rule.
			.Where(file => !Path.GetRelativePath(RepositoryPaths.Root, file).Replace('\\', '/').StartsWith("tools/acceptance/host/", StringComparison.Ordinal))
			.Where(file => Regex.IsMatch(File.ReadAllText(file), @"\b(?:System\.Threading\.)?Thread\.Sleep\s*\("))
			.Select(file => Path.GetRelativePath(RepositoryPaths.Root, file))
			.ToArray();
		Assert.True(offenders.Length == 0, $"blocking sleeps under tools/acceptance/: {string.Join(", ", offenders)}");
	}

	/// <summary>
	/// The problems a committed recipe would present to the evaluator, or none. Split out so the gate's
	/// own matcher is pinned with positive and negative samples instead of trusting the directory scan.
	/// </summary>
	private static string[] RecipeProblems(string name, string text)
	{
		var problems = new List<string>();
		if (!text.Contains($"// recipe: {name}", StringComparison.Ordinal))
		{
			problems.Add($"the recipe does not declare itself with '// recipe: {name}'");
		}

		var declared = new HashSet<string>(StringComparer.Ordinal);
		// The capture stops at the line terminator: `.gitattributes` declares CRLF checkouts, and on
		// one of those `$` matches before the `\n`, so `.*` would keep the `\r` inside the last
		// argument; a line ending is not part of the declaration.
		var argsLine = Regex.Match(text, @"^// args: (?<args>[^\r\n]*)", RegexOptions.Multiline);
		if (!argsLine.Success)
		{
			problems.Add("the recipe carries no '// args:' line");
		}
		else if (argsLine.Groups["args"].Value.Trim() != "none")
		{
			foreach (var part in argsLine.Groups["args"].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
			{
				var split = part.Split('=');
				if (split.Length != 2 || (split[1] != "s" && split[1] != "n"))
				{
					problems.Add($"the declared argument '{part}' is not <key>=s or <key>=n");
				}
				else if (!declared.Add(split[0]))
				{
					problems.Add($"the argument '{split[0]}' is declared twice");
				}
			}
		}

		var used = new Dictionary<string, int>(StringComparer.Ordinal);
		foreach (Match match in Regex.Matches(text, @"\{\{(?<kind>[sn]):(?<key>[A-Za-z0-9-]+)\}\}"))
		{
			var key = match.Groups["key"].Value;
			used[key] = used.TryGetValue(key, out var count) ? count + 1 : 1;
			if (!declared.Contains(key))
			{
				problems.Add($"the placeholder '{key}' is not declared in '// args:'");
			}
		}

		foreach (var key in declared)
		{
			if (!used.TryGetValue(key, out var count))
			{
				problems.Add($"the declared argument '{key}' has no placeholder");
			}
			else if (count != 1)
			{
				problems.Add($"the placeholder '{key}' appears {count} times; one value is substituted once");
			}
		}

		var substituted = Regex.Replace(text, @"\{\{[sn]:[A-Za-z0-9-]+\}\}", match => match.Value.StartsWith("{{s:", StringComparison.Ordinal) ? "\"x\"" : "0");
		if (substituted.Contains("{{", StringComparison.Ordinal))
		{
			problems.Add("a brace form other than {{s:key}} / {{n:key}} survived");
		}

		// The recipes are expressions; the evaluator wraps them in a method body, so parsing the same way
		// is the honest check (a bare expression is not a compilation unit).
		var source = "public static class __Probe { public static object Run() { var result = " + substituted + ";\nreturn result; } }";
		var syntax = SyntaxErrors(source);
		if (syntax.Length != 0)
		{
			problems.Add("the recipe is not C# 7.x syntax: " + string.Join("; ", syntax.Select(diagnostic => diagnostic.ToString())));
		}

		var versionOnly = VersionOnlyErrors(source);
		if (versionOnly.Length != 0)
		{
			problems.Add("the recipe uses a construct the evaluator's language version cannot take: " + string.Join("; ", versionOnly.Select(diagnostic => diagnostic.ToString())));
		}

		var unexpected = SharedErrors(source).Where(diagnostic => !UnresolvedReferenceIds.Contains(diagnostic.Id, StringComparer.Ordinal)).ToArray();
		if (unexpected.Length != 0)
		{
			problems.Add("the recipe has errors beyond unresolved game/CUO types: " + string.Join("; ", unexpected.Select(diagnostic => diagnostic.ToString())));
		}

		return [.. problems];
	}

	/// <summary>The eval declaration a recipe says it needs, or null. A recipe names one on its own
	/// `// requires:` line at the start of the line, which is the name the run passes to
	/// `-Action declare`.</summary>
	private static string? RequiredDeclaration(string recipeText)
	{
		var match = Regex.Match(recipeText, @"^// requires: (?<name>[a-z0-9-]+)", RegexOptions.Multiline);
		return match.Success ? match.Groups["name"].Value : null;
	}

	/// <summary>True when a repository-relative path is inside the eval declaration directory.</summary>
	private static bool IsDeclarationDirectory(string relativePath) =>
		relativePath.StartsWith(DeclarationDirectory + "/", StringComparison.Ordinal);

	/// <summary>Only the explicitly authorized host command may name its send/focus APIs.</summary>
	private static bool IsAuthorizedInput(string relativePath, string token) =>
		string.Equals(relativePath, AuthorizedInputPath, StringComparison.Ordinal)
			&& AuthorizedInputApis.Contains(token, StringComparer.Ordinal);

	/// <summary>The problems a whole eval-declaration input would present to the evaluator, or none. It is
	/// a compilation unit of its own — the evaluator refuses a declaration with a trailing expression —
	/// so it is parsed and compiled the same way.</summary>
	private static string[] UnitProblems(string source)
	{
		var problems = new List<string>();
		var unexpected = CompilationErrors(source, LanguageVersion.CSharp7_3)
			.Where(diagnostic => !UnresolvedReferenceIds.Contains(diagnostic.Id, StringComparer.Ordinal))
			.ToArray();
		if (unexpected.Length != 0)
		{
			problems.Add("the declaration does not compile at the evaluator's language version: " + string.Join("; ", unexpected.Select(diagnostic => diagnostic.ToString())));
		}

		var versionOnly = VersionOnlyErrors(source);
		if (versionOnly.Length != 0)
		{
			problems.Add("the declaration uses a construct the evaluator's language version cannot take: " + string.Join("; ", versionOnly.Select(diagnostic => diagnostic.ToString())));
		}

		return [.. problems];
	}

	/// <summary>The problems the presence probe would present to the evaluator, or none — the same shape a
	/// recipe is checked in, because both are one trailing expression in a method body.</summary>
	private static string[] ExpressionProblems(string expression)
	{
		var source = "public static class __Probe { public static object Run() { var result = " + expression + ";\nreturn result; } }";
		var problems = new List<string>();
		var syntax = SyntaxErrors(source);
		if (syntax.Length != 0)
		{
			problems.Add("the probe is not C# 7.x syntax: " + string.Join("; ", syntax.Select(diagnostic => diagnostic.ToString())));
		}

		var versionOnly = VersionOnlyErrors(source);
		if (versionOnly.Length != 0)
		{
			problems.Add("the probe uses a construct the evaluator's language version cannot take: " + string.Join("; ", versionOnly.Select(diagnostic => diagnostic.ToString())));
		}

		var unexpected = CompilationErrors(source, LanguageVersion.CSharp7_3)
			.Where(diagnostic => !UnresolvedReferenceIds.Contains(diagnostic.Id, StringComparer.Ordinal))
			.ToArray();
		if (unexpected.Length != 0)
		{
			problems.Add("the probe has errors beyond unresolved game/CUO types: " + string.Join("; ", unexpected.Select(diagnostic => diagnostic.ToString())));
		}

		return [.. problems];
	}

	private static Diagnostic[] SyntaxErrors(string source) =>
		[.. CSharpSyntaxTree
			.ParseText(source, new CSharpParseOptions(LanguageVersion.CSharp7_3))
			.GetDiagnostics()
			.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)];

	/// <summary>Errors the C# 7.3 compilation reports that the latest language version does not: the language-version-only differences, with every error both versions share cancelled out.</summary>
	private static Diagnostic[] VersionOnlyErrors(string source)
	{
		var latest = CompilationErrors(source, LanguageVersion.Latest).Select(Key).ToHashSet(StringComparer.Ordinal);
		return [.. CompilationErrors(source, LanguageVersion.CSharp7_3).Where(diagnostic => !latest.Contains(Key(diagnostic)))];
	}

	/// <summary>The errors both language versions report for the same position: the CUO and Unity references an offline compile cannot resolve, and nothing else in a healthy template.</summary>
	private static Diagnostic[] SharedErrors(string source)
	{
		var latest = CompilationErrors(source, LanguageVersion.Latest).Select(Key).ToHashSet(StringComparer.Ordinal);
		return [.. CompilationErrors(source, LanguageVersion.CSharp7_3).Where(diagnostic => latest.Contains(Key(diagnostic)))];
	}

	private static Diagnostic[] CompilationErrors(string source, LanguageVersion version) =>
		[.. CSharpCompilation
			.Create(
				"__AcceptanceDriverProbe",
				[CSharpSyntaxTree.ParseText(source, new CSharpParseOptions(version))],
				PlatformReferences,
				new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary))
			.GetDiagnostics()
			.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)];

	private static string Key(Diagnostic diagnostic) =>
		diagnostic.Id + "|" + diagnostic.Location.GetLineSpan().StartLinePosition.Line;

	private static IReadOnlyList<MetadataReference> BuildPlatformReferences()
	{
		var paths = (AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") as string)
			?.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
			?? [.. AppDomain.CurrentDomain.GetAssemblies()
				.Where(assembly => !assembly.IsDynamic && !string.IsNullOrEmpty(assembly.Location))
				.Select(assembly => assembly.Location)];
		return [.. paths.Distinct(StringComparer.OrdinalIgnoreCase).Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))];
	}
}
