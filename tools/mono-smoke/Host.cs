using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;

namespace CasualtiesUnknownOnline.Tools.MonoSmoke;

// The SDK runs this host. Only the embedded game Mono loads the probe and plugin.
internal static class Host
{
	private const string Mono = "mono-2.0-bdwgc.dll";

	[DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
	private static extern IntPtr LoadLibrary(string name);

	[DllImport(Mono)]
	private static extern void mono_set_dirs([MarshalAs(UnmanagedType.LPUTF8Str)] string lib, [MarshalAs(UnmanagedType.LPUTF8Str)] string etc);

	[DllImport(Mono)]
	private static extern void mono_set_assemblies_path([MarshalAs(UnmanagedType.LPUTF8Str)] string path);

	[DllImport(Mono)]
	private static extern void mono_config_parse(IntPtr filename);

	[DllImport(Mono)]
	private static extern IntPtr mono_get_runtime_build_info();

	[DllImport(Mono)]
	private static extern void mono_debug_init(int format);

	[DllImport(Mono)]
	private static extern IntPtr mono_jit_init_version(string domain, string version);

	[DllImport(Mono)]
	private static extern IntPtr mono_domain_assembly_open(IntPtr domain, [MarshalAs(UnmanagedType.LPUTF8Str)] string file);

	[DllImport(Mono)]
	private static extern int mono_jit_exec(IntPtr domain, IntPtr assembly, int argc, [In] string[] argv);

	[DllImport(Mono)]
	private static extern void mono_jit_cleanup(IntPtr domain);

	private static int Main(string[] args)
	{
		var game = args[0];
		var mono = Path.Combine(game, "MonoBleedingEdge");
		var embed = Path.Combine(mono, "EmbedRuntime");
		var managed = Path.Combine(game, "CasualtiesUnknown_Data", "Managed");
		var core = Path.Combine(game, "BepInEx", "core");
		Environment.SetEnvironmentVariable("PATH", embed + ";" + Environment.GetEnvironmentVariable("PATH"));
		Environment.SetEnvironmentVariable("MONO_PATH", null);
		Environment.SetEnvironmentVariable("MONO_GAC_PREFIX", null);
		if (LoadLibrary(Path.Combine(embed, Mono)) == IntPtr.Zero)
		{
			throw new Win32Exception(Marshal.GetLastWin32Error());
		}

		Console.WriteLine("Embedded Mono: " + Marshal.PtrToStringAnsi(mono_get_runtime_build_info()));
		mono_set_dirs(managed, Path.Combine(mono, "etc"));
		mono_set_assemblies_path(string.Join(";", managed, core, Environment.CurrentDirectory));
		mono_config_parse(IntPtr.Zero);
		// Enable source locations like the Unity player. No debugger agent or listener is needed.
		const int MonoDebugFormatMono = 1;
		mono_debug_init(MonoDebugFormatMono);
		var domain = mono_jit_init_version("CUO Smoke", "v4.0.30319");
		if (domain == IntPtr.Zero)
		{
			throw new InvalidOperationException("Could not initialize the game's Mono runtime.");
		}

		try
		{
			var assembly = mono_domain_assembly_open(domain, Path.GetFullPath("Probe.exe"));
			if (assembly == IntPtr.Zero)
			{
				throw new InvalidOperationException("Mono could not load Probe.exe.");
			}

			return mono_jit_exec(domain, assembly, 1, ["Probe.exe", null]);
		}
		finally
		{
			mono_jit_cleanup(domain);
		}
	}
}
