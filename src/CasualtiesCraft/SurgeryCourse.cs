using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CasualtiesCraft;

/// <summary>The patient owns the timed procedure. Losing the table or the body always releases input.</summary>
internal sealed class SurgeryCourse
{
	private readonly CasualtiesCraftMod _mod;
	private readonly Body _body;
	private readonly OperatingTable _table;
	private readonly SurgeryPose _pose;
	private readonly Item _kit;
	private readonly IEnumerator<float> _steps;
	private readonly float _started;
	private RadioactiveObject? _source;
	private float _previousRadiation;
	private bool _addedSource;
	private bool _asleep;
	private float _due;
	private bool _succeeded;
	internal bool Finished { get; private set; }
	private SurgeryComplication _complication;

	internal SurgeryCourse(CasualtiesCraftMod mod, Body body, OperatingTable table, Item kit)
	{
		_mod = mod;
		_body = body;
		_table = table;
		_kit = kit;
		_pose = new SurgeryPose(body, table);
		_started = Time.realtimeSinceStartup;
		_steps = Operate().GetEnumerator();
	}

	internal bool Tick()
	{
		if (_table == null || !_table.Active || _body == null || !_body.alive || PlayerCamera.main == null
			|| PlayerCamera.main.body != _body || !_mod.Context.Session.SessionActive
			|| _table.State.Patient != _mod.Context.Session.LocalSteamId || WorldGeneration.world == null
			|| !WorldGeneration.world.worldExists || WorldGeneration.world.generatingWorld)
		{
			return false;
		}
		_pose.Hold();
		var elapsed = Time.realtimeSinceStartup - _started;
		if (!_asleep)
		{
			_body.consciousness = Mathf.Lerp(100, 40, elapsed / 3f);
		}
		else
		{
			Support();
		}
		while (elapsed >= _due)
		{
			if (!_steps.MoveNext())
			{
				Finished = true;
				return false;
			}
			_due += _steps.Current;
		}
		return true;
	}

	internal void End(bool interrupted)
	{
		_steps.Dispose();
		_pose.Release();
		if (_source != null)
		{
			_source.radAtZero = _previousRadiation;
			if (_addedSource)
			{
				Object.Destroy(_source);
			}
		}
		if (_table != null && _table.Active && _table.State.Patient == _mod.Context.Session.LocalSteamId)
		{
			_mod.Tables.RequestUse(_table, _succeeded && !interrupted ? "complete" : "leave");
		}
		if (interrupted && PlayerCamera.main != null && _body != null && _body.alive && PlayerCamera.main.body == _body)
		{
			Alert("interrupt");
		}
	}

	private void Support()
	{
		_body.consciousness = 40;
		if (_body.HasWearable(SurgeryActions.Pump))
		{
			if (_body.bloodPressure < 85)
			{
				_body.bloodPressure += 44;
			}
			if (_body.bloodOxygen < 90)
			{
				_body.bloodOxygen += 5;
			}
		}
		if (_source != null)
		{
			_body.radiationSickness -= Time.deltaTime * 0.25f;
		}
		switch (_complication)
		{
			case SurgeryComplication.Infection:
				Head.infectionAmount += Time.deltaTime;
				break;
			case SurgeryComplication.Embolism:
				_body.hasPulmonaryEmbolism = true;
				_body.bloodViscosity = 60;
				break;
			case SurgeryComplication.Fibrillation:
				_body.fibrillationProgress = 100;
				break;
			case SurgeryComplication.Starvation:
				_body.hunger -= Time.deltaTime * 5;
				_body.thirst -= Time.deltaTime * 5;
				break;
		}
	}

	private Limb Head => _body.limbs[0];
	private void Alert(string key) => PlayerCamera.main.DoAlert(_mod.Translate("other", "brainsurgery_" + key), false);
	private void Play(string sound) => Sound.Play(sound, _body.transform.position);

	private IEnumerable<float> Operate()
	{
		yield return 3;
		_asleep = true;
		Play("flashlighttoggle");
		yield return 3;
		var reboot = _body.GetWearable("mindrebootdevice");
		if (reboot != null && reboot.condition > 0 && reboot.battery != null && reboot.battery.hasBattery)
		{
			Play("zap");
			_body.brainHealth -= 50;
			Head.pain = Mathf.Min(Head.pain + 50, 80);
			Head.skinHealth = Mathf.Max(Head.skinHealth - 50, 20);
			Head.muscleHealth = Mathf.Max(Head.muscleHealth - 50, 20);
			_body.adrenaline = 50;
			_body.shock = 0;
			_body.sleeping = false;
			reboot.battery.DrainCharge(0.05f);
			reboot.condition = Mathf.Max(0, reboot.condition);
			Alert("fail_01");
			yield break;
		}

		foreach (var limb in _body.limbs)
		{
			limb.SetDisinfect(limb == Head ? 1000 : 100);
		}
		Play("spray");
		yield return 1;
		var relief = _body.GetComponent<Painkillers>() ?? _body.gameObject.AddComponent<Painkillers>();
		relief.opiateAmount += 15;
		Play("pills");
		yield return 5;
		Incision(1);
		yield return 1;
		CoUtils.instance.DoTimedOp("procoagulant", () =>
		{
			_body.internalBleeding *= 0.95f;
			_body.bloodViscosity += 1.75f;
			_body.strokeAmount -= 10;
			foreach (var limb in _body.limbs)
			{
				_mod.Context.Treatments.TryReduceBleeding(limb.GetInstanceID(), 0.04f);
			}
		}, 20);
		Play("syringe");
		yield return 0.5f;

		var prepared = SurgeryActions.Assess(_mod, _body, _kit, _table.Condition);
		var skilled = prepared.Skill >= 1 || prepared.Skill > 0 && Random.value <= prepared.Skill;
		if (skilled)
		{
			yield return 1;
		}
		var supplied = _kit != null && _body.HoldingItem(_kit) && _kit.condition > 0 && Random.value <= _kit.condition;
		if (skilled && _kit != null && _body.HoldingItem(_kit))
		{
			var limit = 0.8f - Mathf.Clamp01((21f - _body.skills.INT) / 3) - 0.2f * Random.value;
			_kit.SetCondition(Mathf.Min(_kit.condition, Mathf.Max(0.00001f, limit)));
		}
		if (!skilled || !supplied)
		{
			Alert(skilled ? "fail_03" : "fail_02");
			Incision(2);
			for (var i = 0; i < 30; i++)
			{
				yield return 0.1f;
				_body.brainHealth -= 3.34f;
			}
			yield break;
		}

		BeginExposure();
		yield return 5;
		_body.brainHealth -= 5;
		yield return 5;
		prepared = SurgeryActions.Assess(_mod, _body, _kit, _table.Condition);
		var complication = prepared.Roll(Random.value);
		Drain(SurgeryActions.Pump);
		Drain(SurgeryActions.Feeder);
		Drain(SurgeryActions.Jammer);
		if (complication != SurgeryComplication.None)
		{
			foreach (var delay in Complicate(complication))
			{
				yield return delay;
			}
			if (complication == SurgeryComplication.Detected)
			{
				yield break;
			}
			_complication = complication;
		}
		foreach (var delay in Recover(relief))
		{
			yield return delay;
		}
		_succeeded = _body.alive;
	}

	private void Incision(float severity)
	{
		Head.skinHealth -= severity * 25;
		Head.muscleHealth -= severity * 10;
		Head.bleedAmount += severity * 10;
		Head.pain += severity == 1 ? 30 : 50;
	}

	private void BeginExposure()
	{
		CoUtils.instance.DoTimedOp("antirad", () =>
		{
			_body.radiationSickness -= 0.2f;
			if (CoUtils.instance.DurationOf("antirad") > 180)
			{
				_body.sicknessAmount += 0.6f;
				_body.limbs[1].pain += 1.5f;
				_body.overdoseIndex = 3;
			}
		}, 3);
		Play("pills");
		_source = _body.GetComponent<RadioactiveObject>();
		_addedSource = _source == null;
		if (_source == null)
		{
			_source = _body.gameObject.AddComponent<RadioactiveObject>();
		}
		_previousRadiation = _source.radAtZero;
		_source.radAtZero = 1;
	}

	private void Drain(string id)
	{
		var device = _body.GetWearable(id);
		if (device != null && device.battery != null && device.battery.hasBattery)
		{
			device.SetCondition(0);
		}
	}

	private IEnumerable<float> Complicate(SurgeryComplication kind)
	{
		Alert(kind switch
		{
			SurgeryComplication.Infection => "fail_04",
			SurgeryComplication.Embolism => "fail_05",
			SurgeryComplication.Fibrillation => "fail_06",
			SurgeryComplication.Starvation => "fail_07",
			_ => "fail_08"
		});
		if (kind == SurgeryComplication.Detected)
		{
			if (!Body.censorPain)
			{
				_body.eyeScareTime = 10;
				_body.talker.Talk(Locale.GetCharacter("selfdestruct"), null, false, true);
				yield return 3;
				_body.eyeCloseTime = 10;
				yield return 1.15f;
				Utils.Create("BloodExplosion", Head.transform.position, 0);
				Utils.Create("Special/ExplosionParticle", Head.transform.position, 0);
				Head.muscleHealth = 0;
				Head.skinHealth = 0;
				Head.bleedAmount = 100;
				_body.Disfigure();
				_body.RemoveEye();
				_body.RemoveEye();
				_body.DoGoreSound();
			}
			else
			{
				Sound.Play("observerlaugh", _body.transform.position, twoDimensional: true, pitchShift: false, noReverb: true, ignoreMixer: true);
			}
			_body.brainHealth = 0;
			_body.consciousness = 0;
			yield break;
		}
		for (var i = 0; i < 50; i++)
		{
			yield return 0.1f;
			_body.brainHealth -= kind == SurgeryComplication.Starvation ? 0.6f : 0.2f;
			switch (kind)
			{
				case SurgeryComplication.Infection:
					Head.infectionAmount += 2;
					break;
				case SurgeryComplication.Fibrillation:
					_body.fibrillationProgress += 2;
					break;
				case SurgeryComplication.Starvation:
					_body.hunger -= 1;
					_body.thirst -= 1;
					break;
			}
		}
	}

	private IEnumerable<float> Recover(Painkillers relief)
	{
		yield return 1;
		_body.happiness -= 2.5f;
		_body.septicShock -= 12.5f;
		_body.antibioticImmunityTime += 1250;
		Play("pills");
		yield return 5;
		Liquids.Registry["highgradestimulant"].onHealthUse(1f, Head);
		Play("syringe");
		yield return 5;
		_body.brainHealth -= 3;
		yield return 5;
		_body.brainHealth -= 1;
		yield return 10;
		Head.muscleHealth += 50;
		Head.infectionAmount -= 10 * Head.infectionSpeedMult;
		Head.SetDisinfect(600);
		_mod.Context.Treatments.TryReduceBleeding(Head.GetInstanceID(), 0.3f);
		_body.caffeinated += 60;
		_body.adrenaline += 90;
		if (relief != null)
		{
			relief.opiateAmount += 10;
		}
		_body.venomTotal = Mathf.MoveTowards(_body.venomTotal, 0, 12);
		foreach (var limb in Head.connectedLimbs)
		{
			if (!limb.prostheticInfo.hasProsthetic)
			{
				limb.muscleHealth += 40;
				limb.infectionAmount -= 5 * limb.infectionSpeedMult;
				limb.SetDisinfect(300);
				_mod.Context.Treatments.TryReduceBleeding(limb.GetInstanceID(), 0.15f);
			}
		}
		Play("syringe");
		yield return 1;
		CoUtils.instance.DoTimedOp("braingrow", () =>
		{
			if (_body.alive)
			{
				_body.brainHealth += 0.1f;
				_body.strokeAmount -= 1.5f;
			}
		}, 100);
		Play("pills");
		yield return 1;
		Head.CreateTemporarySprite(Resources.Load<Sprite>("Special/bandageWrap"), 0, Color.white, scaleLimb: true);
		yield return 5;
	}
}
