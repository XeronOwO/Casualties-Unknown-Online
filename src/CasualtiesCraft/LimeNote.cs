using UnityEngine;

namespace CasualtiesCraft;

internal sealed class LimeNote : MonoBehaviour
{
	private void Awake()
	{
		var use = gameObject.AddComponent<UsableObject>();
		use.didLangString = true;
		use.toggleString = Locale.GetOther("read");
	}

	private BuildingEntity _building = null!;

	private void Start()
	{
		_building = GetComponent<BuildingEntity>();
		GameBindings.Active?.Game?.Notes.Add(this);
		GameBindings.Active?.Buildings.Track(_building);
	}

	private void OnDestroy()
	{
		GameBindings.Active?.Game?.Notes.Remove(this);
		GameBindings.Active?.Buildings.Forget(_building);
	}

	public void OnUse()
	{
		var body = PlayerCamera.main == null ? null : PlayerCamera.main.body;
		var point = transform.position;
		if (body == null || !body.canRead || ScrollableText.textExists || GameBindings.Active is not { } mod
			|| Vector2.Distance(point, body.transform.position) >= 6f)
		{
			return;
		}
		var ending = body.skills.INT >= 18 ? "lime_note_success" : "lime_note_fail";
		ScrollableText.CreateText(mod.Translate("other", "lime_note") + "\n<>\n" + mod.Translate("other", ending));
		mod.Journal.ReadNote(point.x, point.y);
	}
}
