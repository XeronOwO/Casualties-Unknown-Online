using System;
using CasualtiesUnknownOnline.Abstractions;

namespace CasualtiesCraft;

/// <summary>The recipient simulates their own blood and only changes HUD rows at stage boundaries.</summary>
internal sealed class BloodReserve : IModBloodAppearance
{
	private const float BlueThreshold = 2500f;
	private const string Transplant = "blueblood_transplantation";
	private const string Oxygen = "oxygen_supersaturation";
	private IModContext? _context;
	private ulong _recipient;
	private int _stage;
	private bool _showOxygen;

	internal float Volume { get; private set; }
	internal float StoredOxygen { get; private set; }
	internal bool Active => Volume > 0f || StoredOxygen > 0f;
	public string WallSprite { get; } = Catalog.WorldSprite("wallblood_blue.png");
	public bool AppliesToLocalPlayer => IsBlue(Volume);

	// The visible stain threshold is absolute. The gauge and transplant
	// stage depend on the size of the patient's circulatory system.
	internal static bool IsBlue(float ml) => ml >= BlueThreshold;

	internal static float Gauge(float ml, float scale, float total) =>
		ml > 0 && scale > 0 && total > 0 ? Math.Min(Math.Min(1f, total), ml / (5000f * scale)) : 0f;

	internal void Bind(CasualtiesCraftMod mod)
	{
		_context = mod.Context;
		for (var stage = 1; stage <= 4; stage++)
		{
			Register(Transplant + stage, "blue_blood_moodle.png", stage + 3, false);
		}
		Register(Oxygen, "oxygen_supersaturation_moodle.png", 8, true);

		var runtime = _context.StatusRuntime;
		if (!runtime.TryDeclare(Transplant, ModStatusScope.Body, ModDataScope.LocalOnly)
			|| !runtime.TryDeclare(Oxygen, ModStatusScope.Body, ModDataScope.LocalOnly)
			|| !_context.MoodleRuntime.TryRegisterResolver(Transplant, request =>
				request.Value != null && request.Value.TryGetInteger(out var stage) && stage is >= 1 and <= 4
					? Transplant + stage : null)
			|| !_context.MoodleRuntime.TryRegisterResolver(Oxygen, _ => Oxygen))
		{
			throw new InvalidOperationException("Cannot bind blue blood indicators.");
		}

		void Register(string id, string icon, int intensity, bool important)
		{
			if (!mod.Context.Content.TryRegister(new ModMoodleDefinition
			{
				Id = id,
				DisplayName = mod.Translate("moodle", id),
				Description = mod.Translate("moodle", id + "dsc"),
				IconId = ModSprite.Embedded(icon),
				Intensity = intensity,
				Important = important
			}))
			{
				throw new InvalidOperationException($"Cannot register blood indicator {id}.");
			}
		}
	}

	internal void Restore(float volume, float oxygen)
	{
		Volume = volume;
		StoredOxygen = oxygen;
		if (!Active)
		{
			Present(0, false);
		}
	}

	internal void Infuse(float ml)
	{
		if (!float.IsFinite(ml) || ml <= 0f)
		{
			return;
		}
		Volume += ml;
		StoredOxygen += ml / 750f * 100f;
	}

	internal int Stage(float scale)
	{
		var volume = Volume / scale;
		return volume switch
		{
			>= 5000f => 4,
			>= 4200f => 3,
			>= 3400f => 2,
			>= BlueThreshold => 1,
			_ => 0
		};
	}

	internal void Advance(float seconds, float scale, bool breathing, float respiration, float oxygen,
		out float boost, out float transfer)
	{
		boost = 0f;
		transfer = 0f;
		if (scale <= 0f || seconds <= 0f)
		{
			return;
		}

		var threshold = BlueThreshold * scale;
		var multiplier = 1f + Volume / threshold;
		if (Volume < threshold)
		{
			Volume = Math.Max(0f, Volume - multiplier * seconds);
		}
		if (Volume > 0f)
		{
			boost = multiplier * seconds;
			var intake = breathing ? (respiration + boost) * 0.01f : 0f;
			StoredOxygen = Math.Clamp(StoredOxygen + (intake - 0.5f) * seconds, 0f, 600f * multiplier);
		}
		transfer = Math.Min(StoredOxygen, Math.Min(2f * seconds, Math.Max(0f, 100f - oxygen)));
		StoredOxygen -= transfer;
		Present(Stage(scale), StoredOxygen > 0f);
	}

	internal void Reset()
	{
		Volume = 0f;
		StoredOxygen = 0f;
		Present(0, false);
		_recipient = 0;
	}

	private void Present(int stage, bool oxygen)
	{
		if (_context == null || (_stage == stage && _showOxygen == oxygen))
		{
			return;
		}
		var runtime = _context.StatusRuntime;
		_recipient = _recipient == 0 ? _context.Session.LocalSteamId : _recipient;
		if (_recipient == 0)
		{
			return;
		}
		if (_stage != stage)
		{
			if (stage == 0)
			{
				runtime.TryRemoveBodyStatus(Transplant, _recipient);
			}
			else
			{
				runtime.TrySetBodyStatus(Transplant, _recipient, ModValue.Integer(stage));
			}
			_stage = stage;
		}
		if (_showOxygen != oxygen)
		{
			if (oxygen)
			{
				runtime.TrySetBodyStatus(Oxygen, _recipient, ModValue.Boolean(true));
			}
			else
			{
				runtime.TryRemoveBodyStatus(Oxygen, _recipient);
			}
			_showOxygen = oxygen;
		}
	}
}
