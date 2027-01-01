// Adapted from SkinSync v1.2.14. See ../LICENSE.
#nullable disable
using System;
using System.Collections.Generic;
using System.IO;

namespace SkinSyncMod;

/// <summary>解析皮肤目录的实际根路径、索引目录文件列表并校验皮肤名称安全性。</summary>
public static class SkinPathResolver
{
	private static readonly HashSet<string> _standardTopDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
	{
		"Body", "Head", "Wings", "Accessories", "Blood", "WoundView",
	};
	private static readonly HashSet<string> _excludedTopDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
	{
		"backups", "layers",
	};
	internal static bool IsExcludedSkinRelPath(string relPath)
	{
		if (string.IsNullOrEmpty(relPath))
		{
			return false;
		}

		var norm = relPath.Replace('\\', '/').TrimStart('/');
		var slash = norm.IndexOf('/');
		if (slash <= 0)
		{
			return false;
		}

		return _excludedTopDirs.Contains(norm.Substring(0, slash));
	}

	/// <summary>判断相对路径是否位于 Menu/ 子目录下（避免菜单/立绘素材混入身体贴图字典）。</summary>
	internal static bool IsMenuRelPath(string relPath)
	{
		if (string.IsNullOrEmpty(relPath))
		{
			return false;
		}

		var norm = relPath.Replace('\\', '/').TrimStart('/');
		return norm.StartsWith("Menu/", StringComparison.OrdinalIgnoreCase)
			|| norm.IndexOf("/Menu/", StringComparison.OrdinalIgnoreCase) >= 0;
	}

	/// <summary>判断磁盘路径相对于皮肤根目录是否位于 Menu/ 子目录下。</summary>
	internal static bool IsInsideMenuSubdir(string baseDir, string fullPath)
	{
		if (string.IsNullOrEmpty(baseDir) || string.IsNullOrEmpty(fullPath))
		{
			return false;
		}

		var normBase = baseDir.TrimEnd('/', '\\');
		var rel = fullPath.Length > normBase.Length
			? fullPath.Substring(normBase.Length).TrimStart('/', '\\')
			: Path.GetFileName(fullPath);
		return IsMenuRelPath(rel);
	}

	/// <summary>计算皮肤相对路径的加载优先级：顶层文件 &lt; 标准子目录 &lt; 其他嵌套目录（按深度由浅到深）。</summary>
	internal static int GetSkinRelPathPriority(string relPath)
	{
		if (string.IsNullOrEmpty(relPath))
		{
			return int.MaxValue;
		}

		var norm = relPath.Replace('\\', '/').TrimStart('/');
		var firstSlash = norm.IndexOf('/');
		if (firstSlash < 0)
		{
			return 0;
		}

		var depth = 0;
		for (var i = 0; i < norm.Length; i++)
		{
			if (norm[i] == '/')
			{
				depth++;
			}
		}

		var topDir = norm.Substring(0, firstSlash);
		return (_standardTopDirs.Contains(topDir) ? 100 : 1000) + depth;
	}

	/// <summary>稳定比较两条皮肤相对路径的加载优先级，确保顶层与标准目录文件永远优先于残留旧子目录同名文件。</summary>
	internal static int CompareSkinRelPathPriority(string relA, string relB)
	{
		var cmp = GetSkinRelPathPriority(relA).CompareTo(GetSkinRelPathPriority(relB));
		if (cmp != 0)
		{
			return cmp;
		}

		cmp = StringComparer.OrdinalIgnoreCase.Compare(relA ?? string.Empty, relB ?? string.Empty);
		if (cmp != 0)
		{
			return cmp;
		}

		return StringComparer.Ordinal.Compare(relA ?? string.Empty, relB ?? string.Empty);
	}

}
