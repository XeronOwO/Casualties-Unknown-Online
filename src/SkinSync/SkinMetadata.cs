using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace SkinSyncMod;

internal static class SkinMetadata
{
	private static readonly HashSet<string> Accessory = Fields("id sprite limb enabled offX offY rot z requireWornSlot secondaryLimbs");
	private static readonly HashSet<string> Wings = Fields("wingUL wingDL wingUR wingDR x y rotation zOrder");
	private static readonly HashSet<string> Blood = Fields("particleStartColor particleEndColor randomColors particleSize particleLifetime fadeCurve bloodDark bloodLight glow glowIntensity animated animFrames animFps");
	private static readonly HashSet<string> Zones = Fields("zones id light particle animation color intensity outerRadius innerRadius color2 mode direction spread falloffPower breathing breathSpeed breathAmplitude rate lifetime startSize startColor gravity shape shapeRadius endColor speed endSizeScale fadeCurve frames fps loop");

	private static HashSet<string> Fields(string names) => new(names.Split(' '), StringComparer.Ordinal);

	internal static byte[] Normalize(string name, byte[] input)
	{
		if (input.Length > 64 * 1024)
		{
			throw new InvalidDataException();
		}
		using var text = new StringReader(Encoding.UTF8.GetString(input).TrimStart('\uFEFF'));
		using var reader = new JsonTextReader(text) { MaxDepth = 10, DateParseHandling = DateParseHandling.None };
		var token = JToken.ReadFrom(reader);
		if (name.Equals("baseSizes.json", StringComparison.OrdinalIgnoreCase))
		{
			var sizes = new JObject();
			if (token is JObject obj && obj["entries"] is JObject entries)
			{
				foreach (var prop in entries.Properties().Take(SkinBundle.EntryLimit))
				{
					var key = prop.Name.Replace('\\', '/').Split('/').Last();
					if (prop.Value is JArray { Count: >= 2 } size && SafeIdentifier(key)
						&& size[0].Type == JTokenType.Integer && size[1].Type == JTokenType.Integer
						&& (int)size[0] is > 0 and <= 4096 && (int)size[1] is > 0 and <= 4096)
					{
						sizes[key] = new JArray((int)size[0], (int)size[1]);
					}
				}
			}
			token = new JObject { ["entries"] = sizes };
		}
		else
		{
			var fields = name.ToLowerInvariant() switch
			{
				"accessories.json" => Accessory,
				"wings.json" => Wings,
				"blood.json" => Blood,
				_ => Zones,
			};
			Filter(token, fields);
		}
		return Encoding.UTF8.GetBytes(token.ToString(Formatting.None));
	}

	internal static bool SafeIdentifier(string? name) => name != null && !string.IsNullOrWhiteSpace(name) && Encoding.UTF8.GetByteCount(name) <= 128
		&& !name.Contains("..") && name.All(c => char.IsLetterOrDigit(c) || " _-.[()]".Contains(c));

	private static void Filter(JToken token, HashSet<string> fields)
	{
		switch (token)
		{
			case JObject row:
				foreach (var prop in row.Properties().ToArray())
				{
					if (fields.Contains(prop.Name))
					{
						Filter(prop.Value, fields);
					}
					else
					{
						prop.Remove();
					}
				}
				break;
			case JArray list:
				if (list.Count > 64)
				{
					throw new InvalidDataException();
				}
				foreach (var item in list)
				{
					Filter(item, fields);
				}
				break;
			default:
				if (token.Type == JTokenType.String && token.ToString().Length > 0 && !SafeIdentifier((string?)token))
				{
					throw new InvalidDataException();
				}
				if (token.Type is JTokenType.Float or JTokenType.Integer
					&& (!double.IsFinite((double)token) || Math.Abs((double)token) > 65536))
				{
					throw new InvalidDataException();
				}
				break;
		}
	}
}
