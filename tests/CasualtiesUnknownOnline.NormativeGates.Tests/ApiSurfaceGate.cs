using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CasualtiesUnknownOnline.Tests.Tooling.NormativeGates;

/// <summary>One recorded public surface entry: its stable key and the canonical baseline line.</summary>
internal sealed record ApiSurfaceEntry(string Key, string Line);

/// <summary>A source declaration the scanner cannot represent unambiguously.</summary>
internal sealed record ApiSurfaceFinding(string Kind, string Detail);

/// <summary>The scanned surface, the number of source files it came from, and the extraction's own findings.</summary>
internal sealed record ApiSurfaceScan(
	IReadOnlyList<ApiSurfaceEntry> Entries,
	int FileCount,
	IReadOnlyList<ApiSurfaceFinding> Findings);

/// <summary>
/// The reviewed Mod API snapshot contains exactly the current Abstractions declarations.
/// Roslyn emits one canonical representation; only platform line endings may differ.
///
/// Boundaries, stated rather than implied: the surface is the DECLARED source
/// surface (a compiler-synthesized member — a record's equality members — is
/// implied by its declaration and is not listed, while a primary constructor IS
/// listed because it is how a consumer builds the type); type references are
/// recorded by their simple name so that a <c>using</c> edit is not an API change;
/// a member's accessors and default values are recorded as written after the
/// whitespace normalization <c>dotnet format</c> enforces; declaration modifiers
/// are recorded because <c>static</c> versus instance is an API difference; and a
/// C# 14 <c>extension</c> block is modeled with its receiver folded into each
/// member's parameter list, so an extension member is visible to a caller. Attribute
/// lists other than <c>[ApiStability]</c> are not recorded; an attribute that changes
/// behavior belongs to a member whose signature or documentation changes with it.
/// </summary>
internal static class ApiSurfaceGate
{
	internal const string ProjectSourceDir = "src/CasualtiesUnknownOnline.Abstractions";
	internal const string BaselinePath = "docs/contracts/abstractions-api-baseline.txt";
	internal const string EmittedBaselinePath = "artifacts/api-surface/abstractions-api-baseline.txt";

	/// <summary>Census floors: roughly 60% of the measured tree (92 source files, 92 public types and 756 entries at 2026-09-20), so a scan that silently finds nothing cannot pass.</summary>
	internal const int SourceFileFloor = 60;
	internal const int TypeCensusFloor = 54;
	internal const int EntryCensusFloor = 450;

	private static readonly string[] Levels = ["Stable", "Experimental", "Advanced", "Obsolete"];
	private static readonly string[] AccessibilityModifiers = ["public", "private", "protected", "internal"];

	private static readonly Regex WhitespaceRegex = new(@"\s+");
	private static readonly Regex QualifiedNameRegex = new(@"\b(?:[A-Za-z_][A-Za-z0-9_]*\.)+([A-Za-z_][A-Za-z0-9_]*)");
	private static readonly Regex PrimitiveRegex = new(@"\b(Int32|UInt32|Int64|UInt64|Int16|UInt16|Byte|SByte|Single|Double|Boolean|String|Char|Object|Void|Decimal)\b");

	private static readonly Dictionary<string, string> Primitives = new(StringComparer.Ordinal)
	{
		["Int32"] = "int",
		["UInt32"] = "uint",
		["Int64"] = "long",
		["UInt64"] = "ulong",
		["Int16"] = "short",
		["UInt16"] = "ushort",
		["Byte"] = "byte",
		["SByte"] = "sbyte",
		["Single"] = "float",
		["Double"] = "double",
		["Boolean"] = "bool",
		["String"] = "string",
		["Char"] = "char",
		["Object"] = "object",
		["Void"] = "void",
		["Decimal"] = "decimal"
	};

	internal static ApiSurfaceScan ScanTree()
	{
		var directory = RepositoryPaths.File(ProjectSourceDir);
		var files = Directory
			.EnumerateFiles(directory, "*.cs", SearchOption.AllDirectories)
			.Where(path => !IsBuildOutput(path))
			.OrderBy(path => path, StringComparer.Ordinal)
			.ToList();
		return ExtractFromSources(files.Select(path => (path, File.ReadAllText(path))));
	}

	internal static ApiSurfaceScan ExtractFromSources(IEnumerable<(string Path, string Source)> sources)
	{
		var entries = new List<ApiSurfaceEntry>();
		var findings = new List<ApiSurfaceFinding>();
		var fileCount = 0;
		foreach (var (path, source) in sources)
		{
			fileCount++;
			var root = CSharpSyntaxTree.ParseText(source, new CSharpParseOptions(LanguageVersion.Preview), path).GetRoot();
			foreach (var type in root.DescendantNodes().Where(IsPublicType))
			{
				AddType(entries, findings, type);
			}
		}

		// Identical declarations recur in partial types. Conflicting shapes for one key are invalid.
		var surface = entries.Distinct()
			.OrderBy(entry => entry.Key, StringComparer.Ordinal)
			.ThenBy(entry => entry.Line, StringComparer.Ordinal)
			.ToArray();
		foreach (var group in surface.GroupBy(entry => entry.Key, StringComparer.Ordinal).Where(group => group.Count() > 1))
		{
			findings.Add(new ApiSurfaceFinding("DUPLICATE", $"Conflicting declarations for '{group.Key}'."));
		}

		return new ApiSurfaceScan(surface, fileCount, findings);
	}

	internal static bool Matches(ApiSurfaceScan scan, string baselineText) =>
		scan.Findings.Count == 0 && string.Equals(BaselineTextFor(scan.Entries), baselineText.ReplaceLineEndings(), StringComparison.Ordinal);

	internal static string BaselineTextFor(IEnumerable<ApiSurfaceEntry> entries)
	{
		var builder = new StringBuilder();
		builder.AppendLine("# CUO Mod API public surface baseline — the reviewed record of the ONLY assembly a mod may");
		builder.AppendLine("# reference. Policy: docs/en/reference/modification-policy.md. Gate: ApiSurfaceGateTests.");
		builder.AppendLine("#");
		builder.AppendLine("# One entry per line, '|'-separated; a leading '#' starts a comment.");
		builder.AppendLine("#   type|<level>|<fully qualified name>|<kind and modifiers>|<base list, '-' when there is none>");
		builder.AppendLine("#   member|<level>|<owner>.<name>(<parameter type list>)|<kind and modifiers>|<signature>");
		builder.AppendLine("# <level> is the ApiStabilityLevel from [ApiStability]; a type without it is Stable.");
		builder.AppendLine("# This snapshot contains only the current public API. Review and replace it as a whole.");
		builder.AppendLine("# Type references are recorded by their simple name (a using edit is not an API change),");
		builder.AppendLine("# whitespace is collapsed, and implicit enum values are recorded as 'implicit #<ordinal>'.");
		builder.AppendLine("# A C# 14 extension block folds its receiver into each member's parameter list.");
		builder.AppendLine();
		foreach (var entry in entries)
		{
			builder.AppendLine(entry.Line);
		}

		return builder.ToString();
	}

	internal static void EmitForReview(ApiSurfaceScan scan)
	{
		var path = RepositoryPaths.File(EmittedBaselinePath);
		var directory = Path.GetDirectoryName(path);
		if (directory is not null)
		{
			Directory.CreateDirectory(directory);
		}

		File.WriteAllText(path, BaselineTextFor(scan.Entries), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
	}

	private static bool IsBuildOutput(string path)
	{
		var separator = Path.DirectorySeparatorChar;
		return path.Contains($"{separator}obj{separator}", StringComparison.Ordinal)
			|| path.Contains($"{separator}bin{separator}", StringComparison.Ordinal);
	}

	private static bool IsPublicType(SyntaxNode node)
	{
		if (node is not MemberDeclarationSyntax member
			|| node is not (TypeDeclarationSyntax or EnumDeclarationSyntax or DelegateDeclarationSyntax))
		{
			return false;
		}

		return IsEffectivelyPublic(member);
	}

	private static bool IsEffectivelyPublic(MemberDeclarationSyntax member)
	{
		if (!HasModifier(member, "public") && !IsImplicitlyPublicInterfaceMember(member))
		{
			return false;
		}

		// Only TYPE ancestors count: a namespace declaration is a MemberDeclarationSyntax too, and it
		// carries no accessibility — reading it as one would hide every type in the project.
		foreach (var ancestor in member.Ancestors().OfType<TypeDeclarationSyntax>())
		{
			if (!IsEffectivelyPublic(ancestor))
			{
				return false;
			}
		}

		return true;
	}

	private static bool IsImplicitlyPublicInterfaceMember(MemberDeclarationSyntax member) =>
		member.Parent is InterfaceDeclarationSyntax
		&& !HasModifier(member, "private")
		&& !HasModifier(member, "protected")
		&& !HasModifier(member, "internal");

	private static bool HasModifier(SyntaxNode node, string modifier) => ModifiersOf(node).Contains(modifier);

	private static IReadOnlyList<string> ModifiersOf(SyntaxNode node) => node switch
	{
		MemberDeclarationSyntax member => member.Modifiers.Select(token => token.ValueText).ToList(),
		_ => []
	};

	/// <summary>The declared modifiers minus accessibility: accessibility already decides whether a member is surface, and <c>static</c> versus instance is an API difference a caller sees.</summary>
	private static string ContractModifiersOf(SyntaxNode node) =>
		string.Join(" ", ModifiersOf(node).Where(modifier => !AccessibilityModifiers.Contains(modifier)));

	private static string KindOf(SyntaxNode node, string kind)
	{
		var modifiers = ContractModifiersOf(node);
		return modifiers.Length == 0 ? kind : $"{modifiers} {kind}";
	}

	private static void AddType(List<ApiSurfaceEntry> entries, List<ApiSurfaceFinding> findings, SyntaxNode type)
	{
		var name = QualifiedNameOf(type);
		var level = LevelOf(type, "Stable", findings);
		var shape = TypeShapeOf(type);
		entries.Add(new ApiSurfaceEntry($"type|{name}", $"type|{level}|{name}|{KindOf(type, TypeKindOf(type))}|{shape}"));

		// A primary constructor is public surface too: it is the way a consumer builds the type, and no
		// ConstructorDeclarationSyntax exists for it, so it is recorded from the type's own parameter list.
		if (type is TypeDeclarationSyntax { ParameterList: not null } primary)
		{
			Add(entries, KindOf(type, "constructor"), $"{name}.ctor({Parameters(primary.ParameterList)})", $"-> {name}", level);
		}

		switch (type)
		{
			case EnumDeclarationSyntax @enum:
				AddEnumMembers(entries, @enum, name, level);
				break;
			case TypeDeclarationSyntax declaration:
				foreach (var member in declaration.Members)
				{
					AddMember(entries, findings, member, name, level, receiver: "");
				}

				break;
		}
	}

	private static void AddMember(
		List<ApiSurfaceEntry> entries,
		List<ApiSurfaceFinding> findings,
		MemberDeclarationSyntax member,
		string owner,
		string ownerLevel,
		string receiver)
	{
		if (!IsSurfaceMember(member))
		{
			return;
		}

		var level = LevelOf(member, ownerLevel, findings);
		switch (member)
		{
			case ExtensionBlockDeclarationSyntax extension:
				// A C# 14 extension block is a TypeDeclarationSyntax, so this case must precede it: it is
				// neither a named type nor a method, and its members are callable as extensions, so each one
				// is recorded with the block's receiver folded into its parameters.
				foreach (var nested in extension.Members)
				{
					AddMember(entries, findings, nested, owner, level, Parameters(extension.ParameterList));
				}

				break;
			case TypeDeclarationSyntax:
			case EnumDeclarationSyntax:
			case DelegateDeclarationSyntax:
				// Nested types are recorded as their own type entries by AddType.
				break;
			case MethodDeclarationSyntax method when method.ExplicitInterfaceSpecifier is null:
				Add(
					entries,
					KindOf(member, "method"),
					$"{owner}.{method.Identifier.ValueText}{TypeParametersOf(method.TypeParameterList)}({Parameters(method.ParameterList, receiver)})",
					$"-> {Normalize(method.ReturnType.ToString())}{ConstraintsOf(method.ConstraintClauses)}",
					level);
				break;
			case ConstructorDeclarationSyntax constructor:
				Add(entries, KindOf(member, "constructor"), $"{owner}.ctor({Parameters(constructor.ParameterList)})", $"-> {owner}", level);
				break;
			case PropertyDeclarationSyntax property:
				var propertyName = receiver.Length == 0
					? property.Identifier.ValueText
					: $"{property.Identifier.ValueText}({receiver})";
				Add(entries, KindOf(member, "property"), $"{owner}.{propertyName}", $"-> {Normalize(property.Type.ToString())} {Accessors(property.AccessorList, property.ExpressionBody)}", level);
				break;
			case IndexerDeclarationSyntax indexer:
				Add(entries, KindOf(member, "indexer"), $"{owner}.this[{Parameters(indexer.ParameterList)}]", $"-> {Normalize(indexer.Type.ToString())} {Accessors(indexer.AccessorList, indexer.ExpressionBody)}", level);
				break;
			case EventFieldDeclarationSyntax eventField:
				foreach (var variable in eventField.Declaration.Variables)
				{
					Add(entries, KindOf(member, "event"), $"{owner}.{variable.Identifier.ValueText}", $"-> {Normalize(eventField.Declaration.Type.ToString())}", level);
				}

				break;
			case EventDeclarationSyntax @event:
				Add(entries, KindOf(member, "event"), $"{owner}.{@event.Identifier.ValueText}", $"-> {Normalize(@event.Type.ToString())}", level);
				break;
			case FieldDeclarationSyntax field:
				foreach (var variable in field.Declaration.Variables)
				{
					var value = variable.Initializer is null ? "" : $" = {Normalize(variable.Initializer.Value.ToString())}";
					Add(entries, KindOf(member, "field"), $"{owner}.{variable.Identifier.ValueText}", $"-> {Normalize(field.Declaration.Type.ToString())}{value}", level);
				}

				break;
			case OperatorDeclarationSyntax @operator:
				Add(entries, KindOf(member, "operator"), $"{owner}.operator{@operator.OperatorToken.ValueText}({Parameters(@operator.ParameterList)})", $"-> {Normalize(@operator.ReturnType.ToString())}", level);
				break;
			case ConversionOperatorDeclarationSyntax conversion:
				Add(entries, KindOf(member, "operator"), $"{owner}.{conversion.ImplicitOrExplicitKeyword.ValueText}({Parameters(conversion.ParameterList)})", $"-> {Normalize(conversion.Type.ToString())}", level);
				break;
			default:
				// A declaration kind this gate does not model is recorded explicitly instead of skipped, and
				// its own member declarations are visited, so a future C# shape cannot hide public surface
				// the way the C# 14 extension block would have.
				Add(entries, KindOf(member, "unmodeled"), $"{owner}.{member.Kind()}", "-> this declaration kind is not modeled by the gate", level);
				foreach (var nested in member.ChildNodes().OfType<MemberDeclarationSyntax>())
				{
					AddMember(entries, findings, nested, owner, level, receiver);
				}

				break;
		}
	}

	private static void AddEnumMembers(List<ApiSurfaceEntry> entries, EnumDeclarationSyntax @enum, string owner, string level)
	{
		var implicitOrdinal = 0;
		foreach (var member in @enum.Members)
		{
			var value = member.EqualsValue is null
				? $"implicit #{implicitOrdinal}"
				: $"= {Normalize(member.EqualsValue.Value.ToString())}";
			implicitOrdinal++;
			Add(entries, "enumvalue", $"{owner}.{member.Identifier.ValueText}", value, level);
		}
	}

	private static void Add(List<ApiSurfaceEntry> entries, string kind, string key, string signature, string level) =>
		entries.Add(new ApiSurfaceEntry($"member|{key}", $"member|{level}|{key}|{kind}|{signature}"));

	private static bool IsSurfaceMember(MemberDeclarationSyntax member)
	{
		if (member is EnumMemberDeclarationSyntax)
		{
			return false;
		}

		if (HasModifier(member, "public"))
		{
			return true;
		}

		// An extension block is public surface when its containing class is; its own members are visited
		// through it. Interface members carry no accessibility modifier and are public by definition.
		return member is ExtensionBlockDeclarationSyntax
			|| (IsImplicitlyPublicInterfaceMember(member) && member is not ConstructorDeclarationSyntax);
	}

	private static string QualifiedNameOf(SyntaxNode type)
	{
		var segments = new List<string>();
		foreach (var ancestor in type.Ancestors().OfType<BaseNamespaceDeclarationSyntax>())
		{
			segments.Insert(0, ancestor.Name.ToString());
		}

		var names = new List<string>();
		foreach (var ancestor in type.Ancestors().OfType<MemberDeclarationSyntax>())
		{
			if (ancestor is TypeDeclarationSyntax or EnumDeclarationSyntax)
			{
				names.Insert(0, NameOf(ancestor));
			}
		}

		names.Add(NameOf(type));
		segments.Add(string.Join("+", names));
		return string.Join(".", segments.Where(segment => segment.Length > 0));
	}

	private static string NameOf(SyntaxNode type) => type switch
	{
		TypeDeclarationSyntax declaration => declaration.Identifier.ValueText,
		EnumDeclarationSyntax @enum => @enum.Identifier.ValueText,
		DelegateDeclarationSyntax @delegate => @delegate.Identifier.ValueText,
		_ => "?"
	};

	private static string TypeKindOf(SyntaxNode type) => type switch
	{
		TypeDeclarationSyntax declaration => declaration.Keyword.ValueText,
		EnumDeclarationSyntax => "enum",
		DelegateDeclarationSyntax => "delegate",
		_ => "?"
	};

	private static string TypeShapeOf(SyntaxNode type) => type switch
	{
		TypeDeclarationSyntax declaration => declaration.BaseList is null || declaration.BaseList.Types.Count == 0
			? "-"
			: string.Join(", ", declaration.BaseList.Types.Select(baseType => Normalize(baseType.Type.ToString()))),
		DelegateDeclarationSyntax @delegate => $"-> {Normalize(@delegate.ReturnType.ToString())}({Parameters(@delegate.ParameterList)})",
		_ => "-"
	};

	private static string Parameters(BaseParameterListSyntax? list, string receiver = "")
	{
		var rendered = list is null ? "" : string.Join(", ", list.Parameters.Select(Parameter));
		if (receiver.Length == 0)
		{
			return rendered;
		}

		return rendered.Length == 0 ? receiver : $"{receiver}, {rendered}";
	}

	private static string Parameter(ParameterSyntax parameter)
	{
		var parts = parameter.Modifiers.Select(modifier => modifier.ValueText).ToList();
		parts.Add(Normalize(parameter.Type?.ToString() ?? "?"));
		parts.Add(parameter.Identifier.ValueText);
		if (parameter.Default is not null)
		{
			parts.Add($"= {Normalize(parameter.Default.Value.ToString())}");
		}

		return string.Join(" ", parts);
	}

	private static string TypeParametersOf(TypeParameterListSyntax? list) =>
		list is null ? "" : Normalize(list.ToString());

	private static string ConstraintsOf(SyntaxList<TypeParameterConstraintClauseSyntax> clauses) =>
		clauses.Count == 0 ? "" : " " + string.Join(" ", clauses.Select(clause => Normalize(clause.ToString())));

	private static string Accessors(AccessorListSyntax? list, ArrowExpressionClauseSyntax? expressionBody)
	{
		if (list is null || list.Accessors.Count == 0)
		{
			return expressionBody is null ? "" : "{ get; }";
		}

		var accessors = list.Accessors.Select(accessor =>
		{
			var accessibility = accessor.Modifiers
				.Where(modifier => modifier.ValueText is "private" or "protected" or "internal")
				.Select(modifier => modifier.ValueText + " ");
			return $"{string.Concat(accessibility)}{accessor.Keyword.ValueText};";
		});
		return $"{{ {string.Join(" ", accessors)} }}";
	}

	/// <summary>
	/// The declared stability level: the attribute when it resolves to a level, otherwise the inherited
	/// one. An <c>[ApiStability]</c> argument the gate cannot reduce to a level name is reported as a
	/// finding — a marker whose intent silently degrades to the default is the one failure this marker
	/// cannot afford.
	/// </summary>
	private static string LevelOf(SyntaxNode node, string inherited, List<ApiSurfaceFinding> findings)
	{
		foreach (var attribute in node.ChildNodes().OfType<AttributeListSyntax>().SelectMany(list => list.Attributes))
		{
			var name = attribute.Name.ToString();
			if (!name.EndsWith("ApiStability", StringComparison.Ordinal)
				&& !name.EndsWith("ApiStabilityAttribute", StringComparison.Ordinal))
			{
				continue;
			}

			var argument = attribute.ArgumentList?.Arguments.FirstOrDefault()?.Expression.ToString() ?? "";
			var level = argument.Split('.').Last().Trim();
			if (Levels.Contains(level))
			{
				return level;
			}

			findings.Add(new ApiSurfaceFinding(
				"MALFORMED",
				$"[ApiStability] argument '{argument}' does not name a level (Stable / Experimental / Advanced / Obsolete)"));
		}

		return inherited;
	}

	private static string Normalize(string text)
	{
		var normalized = QualifiedNameRegex.Replace(WhitespaceRegex.Replace(text, " ").Trim(), "$1");
		return PrimitiveRegex.Replace(normalized, match => Primitives[match.Groups[1].Value]);
	}
}
