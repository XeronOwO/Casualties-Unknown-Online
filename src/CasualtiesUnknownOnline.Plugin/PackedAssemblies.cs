using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace CasualtiesUnknownOnline;

/// <summary>
/// The resolver a PACKED single-file artifact relies on: every assembly the packaging step embedded as a
/// <c>Packed.&lt;name&gt;.dll</c> manifest resource is served from this assembly's own bytes when the runtime asks
/// for it.
///
/// <para>
/// The entry type's static constructor installs it, and that position is the whole point: the ENTRY must carry
/// no field whose signature names a packed assembly, so the entry itself loads before the resolver exists; the
/// resolver is then in place by the time <see cref="PluginHost"/> (whose fields name CUO and dependency types) is
/// loaded. In the normal deployment the assembly carries no <c>Packed.</c> resources, so every request falls
/// through (<c>null</c>) to the loader's own probing and nothing changes.
/// </para>
/// </summary>
internal static class PackedAssemblyResolver
{
	private const string ResourcePrefix = "Packed.";
	private const string ResourceSuffix = ".dll";
	// Mono can request the same resource again under another reference version.
	// Loading its bytes twice would give the two callers incompatible type identities.
	private static readonly Dictionary<string, Lazy<Assembly>> Packed = typeof(PackedAssemblyResolver).Assembly
		.GetManifestResourceNames()
		.Where(name => name.StartsWith(ResourcePrefix, StringComparison.Ordinal) && name.EndsWith(ResourceSuffix, StringComparison.Ordinal))
		.ToDictionary(name => name, name => new Lazy<Assembly>(() => Load(name)), StringComparer.Ordinal);

	/// <summary>Registers the handler and loads every embedded assembly eagerly.</summary>
	internal static void Install()
	{
		if (Packed.Count == 0)
		{
			return;
		}

		AppDomain.CurrentDomain.AssemblyResolve -= Resolve;
		AppDomain.CurrentDomain.AssemblyResolve += Resolve;

		foreach (var assembly in Packed.Values)
		{
			_ = assembly.Value;
		}
	}

	private static Assembly? Resolve(object? sender, ResolveEventArgs args)
	{
		var requested = new AssemblyName(args.Name).Name;
		if (string.IsNullOrEmpty(requested))
		{
			return null;
		}

		return Packed.TryGetValue(ResourcePrefix + requested + ResourceSuffix, out var assembly) ? assembly.Value : null;
	}

	private static Assembly Load(string resource)
	{
		var image = Read(resource) ?? throw new FileNotFoundException(resource);
		var symbols = Read(Path.ChangeExtension(resource, ".pdb"));
		return symbols is null ? Assembly.Load(image) : Assembly.Load(image, symbols);
	}

	private static byte[]? Read(string name)
	{
		using var stream = typeof(PackedAssemblyResolver).Assembly.GetManifestResourceStream(name);
		if (stream is null)
		{
			return null;
		}

		using var buffer = new MemoryStream();
		stream.CopyTo(buffer);
		return buffer.ToArray();
	}
}
