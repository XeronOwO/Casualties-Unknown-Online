namespace CasualtiesUnknownOnline.Runtime.Protocol;

/// <summary>Actor-only outcome. A repeated hug can receive a reply without another mood change.</summary>
public enum TraderReaction : byte
{
	None = 0,
	BargainWon = 1,
	BargainLost = 2,
	NoReply = 3,
	Bite = 4,
	HugBonus = 5,
	HugPush = 6,
	HugAccepted = 7,
	HugRefused = 8,
	Moved = 9,
	Stayed = 10,
}
