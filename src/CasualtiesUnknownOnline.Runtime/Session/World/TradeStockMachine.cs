using System;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.Runtime.Session.World;

/// <summary>
/// Host decisions over the shared merchant. Random draws are explicit
/// inputs. Only the requester applies the returned personal outcome.
/// </summary>
internal static class TradeStockMachine
{
	/// <summary>TraderScript.cs:825 — the lifetime credit cap.</summary>
	internal const int MaxValueGiven = 60;

	/// <summary>MeetPlayer (TraderScript.cs:107-154): the reputation re-roll — the
	/// body-state chain (offset/scale/post) was computed on the acting side
	/// (deterministic) and carried; the random base and the bandage stock entry
	/// land here.</summary>
	internal static TradeStockState MeetPlayer(TradeStockState s, float repRoll, float repOffset, float repScale, float repPostOffset, byte flags, int bandageValue)
	{
		// The native render only starts a conversation once. A guest can still
		// report its first local greeting before it receives the host's state.
		if (s.StartedConvo)
		{
			return s;
		}

		var state = s with
		{
			StartedConvo = true,
			Reputation = (repRoll + repOffset) * repScale + repPostOffset,
		};
		if ((flags & TraderActionMsg.FlagHasGun) != 0)
		{
			state = state with { Hostility = state.Hostility + 50f };
		}

		if ((flags & TraderActionMsg.FlagBleeding) != 0)
		{
			var items = state.Items.Append(new TraderItemMsg
			{
				Id = "bandage",
				Preference = (byte)PreferenceIndifferent,
				Value = bandageValue,
			}).ToList();
			state = state with { FreeDressing = true, Items = [.. items.OrderBy(x => x.Preference)] }; // the game's OrderBy (TraderScript.cs:151) — the list order is the UI order
		}

		return state;
	}

	// The native trader offers trade only when friendly and above 200 health.
	internal static bool CanTrade(float health, float hostility) => health > 200f && hostility < 100f;

	/// <summary>Reserve exactly one listing. The adapter publishes the item before committing this state.</summary>
	internal static (bool Accepted, TradeStockState State) TryPurchase(TradeStockState s, int offerIndex, int price, bool declinedByBuyer = false)
	{
		if (!CanTrade(s.BuildHealth, s.Hostility) || (uint)offerIndex >= (uint)s.Items.Count)
		{
			return (false, s);
		}

		// A stale low balance is still a decline. A newer balance never authorizes spending on the buyer’s behalf.
		if (declinedByBuyer || s.ValueGiven < price)
		{
			return (false, s with { Reputation = s.Reputation - 2f });
		}

		var state = s with { ValueGiven = s.ValueGiven - price, FreeDressing = false };
		if (price > 0)
		{
			if (s.Items[offerIndex].Preference == PreferenceWantsTrade)
			{
				state = state with { Reputation = state.Reputation + 7f };
			}
			else if (s.Items[offerIndex].Preference == PreferenceIndifferent)
			{
				state = state with { Reputation = state.Reputation + 4f };
			}
		}

		if (state.FreeAmount > 0)
		{
			state = state with { FreeAmount = state.FreeAmount - 1 };
		}

		// Remove ONE entry — the game removes the sold TraderItem by reference
		// (TraderScript.cs:791), a duplicate listing stays for a second sale.
		var remaining = state.Items.ToList();
		remaining.RemoveAt(offerIndex);
		return (true, state with { Items = remaining });
	}

	/// <summary>
	/// The item's own worth — <c>ItemInfo.GetValue</c> transcribed (ItemInfo.cs:29-49) over the
	/// instance state the HOST's kernel row carries:
	/// <code>
	/// float num = (float)this.value * item.condition;
	/// if (item has AmmoScript &amp;&amp; itemType == Magazine) num *= (float)rounds / (float)maxRounds;
	/// float num2 = Σ amount * 0.001f * valuePerLiter;
	/// num2 = Mathf.Min(num2, 50f);
	/// num += num2;
	/// return Mathf.RoundToInt(num);
	/// </code>
	/// The arithmetic is transcribed rather than re-invented because the give CREDIT is this number: the
	/// host compares the acting side's claim against it (<see cref="JudgeGiveItem"/>), so the two sides
	/// must round the same way. Same float types, same operation order, same banker's rounding
	/// (<c>Mathf.RoundToInt</c> is <c>(int)Math.Round(float)</c>), so an unchanged row yields the same
	/// integer the giver's own client computed. The liquid sum is passed in already weighted by the
	/// game's own <c>valuePerLiter</c> table, in the stack's own order (the adapter owns both).
	/// </summary>
	internal static int GiveItemValue(int baseValue, float condition, bool magazine, int rounds, int maxRounds, float liquidValue)
	{
		var num = (float)baseValue * condition;
		if (magazine && maxRounds > 0)
		{
			// maxRounds <= 0 is not a state the game produces (a magazine's prefab fills it); the
			// guard keeps a corrupt row from turning the whole credit into NaN/Infinity.
			num *= (float)rounds / (float)maxRounds;
		}

		num += Math.Min(liquidValue, 50f);
		return (int)Math.Round((double)num);
	}

	/// <summary>
	/// The give CREDIT the host will accept, judged as DATA (decision 265): the claim is the acting side's
	/// own <c>GetValue</c> over its live item, and the host holds the item's recorded state, which can be a
	/// frame behind. Decay makes the row OVER-state (harmless: the claim sits below it, nothing is clamped);
	/// a gain that has not reached the host yet — a repair, a refill, a reload — makes it under-state, and
	/// there the claim is CLAMPED to the host's own number instead of refused, so the honest giver loses a few
	/// credits but never the item over a snapshot that moved. The clamp is answered
	/// (<see cref="ClaimExceeded"/>) and the claim can never inflate the credit. A credit of 0 is the honest
	/// "no claim" (the native method credits nothing for a zero-worth or bought item).
	/// </summary>
	internal static GiveItemClaim JudgeGiveItem(int reportedValue, int itemValue)
	{
		var credit = Math.Min(Math.Max(reportedValue, 0), Math.Max(itemValue, 0));
		return new GiveItemClaim(credit, reportedValue > itemValue);
	}

	/// <summary>The judged credit and whether the claim had to be clamped to the host's own number (the answer the host logs and marks).</summary>
	internal readonly record struct GiveItemClaim(int Credit, bool ClaimExceeded);

	/// <summary>GiveItem (TraderScript.cs:604-639): credit the value — the item
	/// itself was destroyed on the acting side (the item domain reported it).
	/// False when the credit would exceed the lifetime cap (the acting side's own
	/// cap check ran against its local value and can race a concurrent give —
	/// the overwrite restores the authoritative total).</summary>
	internal static (bool Accepted, TradeStockState State) TryGiveItem(TradeStockState s, int value)
	{
		if (!CanTrade(s.BuildHealth, s.Hostility) || value <= 0 || s.TotalValueGiven >= MaxValueGiven)
		{
			return (false, s);
		}

		var capped = Math.Min(value, MaxValueGiven - s.TotalValueGiven);
		return (capped > 0, s with
		{
			ValueGiven = Math.Min(s.ValueGiven + capped, MaxValueGiven),
			TotalValueGiven = Math.Min(s.TotalValueGiven + capped, MaxValueGiven),
		});
	}

	/// <summary>Resolve one request against current stock, including the actor's private consequence.</summary>
	internal static (TradeStockState State, TraderReaction Reaction) Interact(TradeStockState state,
		TraderActionMsg request, float roll = 0f, int biteCredit = 0)
	{
		if (!CanTrade(state.BuildHealth, state.Hostility))
		{
			return (state, TraderReaction.None);
		}

		var flags = request.PlayerFlags;
		switch (request.Action)
		{
			case TraderActionKind.Haggle:
				if (state.HaggleAmount >= 10f || (state.Character != 2 && (flags & TraderActionMsg.FlagDune) != 0))
				{
					return (state, TraderReaction.None);
				}
				if (state.Character == 2)
				{
					if (state.TotalValueGiven >= MaxValueGiven)
					{
						return (state, TraderReaction.NoReply);
					}
					if ((flags & TraderActionMsg.FlagBiteSite) == 0)
					{
						return (state, TraderReaction.None);
					}
					var factor = (flags & TraderActionMsg.FlagProstheticSite) == 0 ? 1f : 0.4f;
					return (Haggle(state, 0, roll * factor, (int)Math.Round(biteCredit * factor)), TraderReaction.Bite);
				}

				var result = Haggle(state, roll, 0, 0);
				return (result, result.HaggleAmount >= 8 ? TraderReaction.NoReply
					: roll > 0 ? TraderReaction.BargainWon : TraderReaction.BargainLost);
			case TraderActionKind.Hug:
				if ((flags & TraderActionMsg.FlagDune) != 0)
				{
					return (state, TraderReaction.None);
				}
				var dirty = (flags & TraderActionMsg.FlagDirty) != 0;
				var hug = Hug(state, dirty);
				if (dirty || state.Reputation < state.MinHugReputation)
				{
					return (hug, state.DidHug ? TraderReaction.HugRefused : TraderReaction.HugPush);
				}
				return (hug, state.DidHug || state.Character == 2 ? TraderReaction.HugAccepted : TraderReaction.HugBonus);
			case TraderActionKind.MoveTo when !state.DidMove:
				var move = MoveTo(state);
				return (move, move.DidMove ? TraderReaction.Moved : TraderReaction.Stayed);
			default:
				return (state, TraderReaction.None);
		}
	}

	/// <summary>Native reputation and credit changes for an eligible bargain or bite.</summary>
	internal static TradeStockState Haggle(TradeStockState s, float repRoll, float repRoll2, int biteRoll)
	{
		if (!CanTrade(s.BuildHealth, s.Hostility) || s.HaggleAmount >= 10f)
		{
			return s;
		}

		if (s.Character != 2)
		{
			return s with
			{
				HaggleAmount = s.HaggleAmount + 1f,
				Reputation = s.Reputation + repRoll / (s.HaggleAmount + 1f),
			};
		}

		if (s.TotalValueGiven >= MaxValueGiven)
		{
			return s;
		}

		return s with
		{
			Reputation = s.Reputation + repRoll2,
			ValueGiven = Math.Min(s.ValueGiven + biteRoll, MaxValueGiven),
			TotalValueGiven = Math.Min(s.TotalValueGiven + biteRoll, MaxValueGiven),
		};
	}

	/// <summary>Threaten (TraderScript.cs:517-545): reputation cut, then the
	/// outcome roll — the free items or the hostility (the acting player's held
	/// gun lerps the roll toward success).</summary>
	internal static TradeStockState Threaten(TradeStockState s, bool hasGun, float outcomeRoll, int freeRoll, bool dune = false)
	{
		if (!CanTrade(s.BuildHealth, s.Hostility) || s.Reputation < 30f)
		{
			return s;
		}

		var state = s with { Reputation = s.Reputation * 0.3f };
		var num = hasGun ? outcomeRoll + (1f - outcomeRoll) * 0.25f : outcomeRoll; // Mathf.Lerp(num, 1f, 0.25f)
		if (state.Character == 2)
		{
			num *= 0.5f;
		}

		if (dune)
		{
			num *= 1.3f;
		}

		if (num > 0.6f && state.Reputation > 30f)
		{
			return state with { FreeAmount = state.FreeAmount + freeRoll };
		}

		if (num <= 0.3f)
		{
			return state with { Hostility = 100f };
		}

		return state;
	}

	/// <summary>The first hug changes reputation. Further hugs can still receive a reply.</summary>
	internal static TradeStockState Hug(TradeStockState s, bool dirty)
	{
		var state = s;
		if (state.Reputation < state.MinHugReputation || dirty)
		{
			if (!state.DidHug)
			{
				state = state with { Reputation = state.Reputation - 8f, DidHug = true };
			}
		}
		else if (!state.DidHug && state.Character != 2)
		{
			state = state with { Reputation = state.Reputation + 5f, DidHug = true };
		}

		return state.Reputation < 30f ? state with { Hostility = 100f } : state;
	}

	/// <summary>AskToMove (TraderScript.cs:89-104): the reputation gate and the
	/// move flag — the destination itself is deterministic (the move range's
	/// midpoint, TraderScript.cs:99-103) and computed by the adapter against the
	/// trader's range; this is the gate + the flag.</summary>
	internal static TradeStockState MoveTo(TradeStockState s)
	{
		if (s.Reputation < 70f)
		{
			return s with { Reputation = s.Reputation - 3f };
		}

		return s with { Reputation = s.Reputation - 1f, DidMove = true };
	}

	/// <summary>TraderScript.TraderItemPreference (TraderScript.cs:972-980) — the wire byte values.</summary>
	internal const byte PreferenceWantsTrade = 0;
	internal const byte PreferenceIndifferent = 1;
}
