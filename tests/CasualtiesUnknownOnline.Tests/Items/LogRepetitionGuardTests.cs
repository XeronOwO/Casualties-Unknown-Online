using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Tests.Fakes;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Items;

public class LogRepetitionGuardTests
{
	[Fact]
	public void StreamSamplesRetainChangesAndTheNumberOfHeldRows()
	{
		var window = new StreamLogWindow<int>();
		Assert.True(window.TryLog(1, 0, out var initial));
		Assert.Equal(0, initial);
		for (var tick = 1; tick < 300; tick++)
		{
			Assert.False(window.TryLog(1, tick * 100, out _));
		}
		Assert.True(window.TryLog(1, 30000, out var held));
		Assert.Equal(299, held);
		Assert.False(window.TryLog(1, 30001, out _));
		Assert.True(window.TryLog(2, 30002, out var last));
		Assert.Equal(1, last);
		Assert.Equal(0, window.Reset());
		Assert.True(window.TryLog(2, 30003, out _));
	}

	[Fact]
	public void TheFirstReport_IsWritten_AndSaysSo()
	{
		var guard = new LogRepetitionGuard(suppressAfter: 8);

		Assert.True(guard.TryLog("item", "6.31", out var repeat));

		Assert.Equal(0, repeat);
	}

	[Fact]
	public void Repeats_CountUpToTheWindow()
	{
		var guard = new LogRepetitionGuard(suppressAfter: 8);
		guard.TryLog("item", "6.31", out _);

		for (var i = 1; i <= 7; i++)
		{
			Assert.True(guard.TryLog("item", "6.31", out var repeat), $"repeat {i} is still inside the window");
			Assert.Equal(i, repeat);
		}
	}

	[Fact]
	public void BeyondTheWindow_TheSameValueStopsWriting()
	{
		var guard = new LogRepetitionGuard(suppressAfter: 8);
		for (var i = 1; i <= 8; i++)
		{
			Assert.True(guard.TryLog("item", "6.31", out _), $"report {i} is one of the window's own lines");
		}

		for (var i = 0; i < 20; i++)
		{
			Assert.False(guard.TryLog("item", "6.31", out _), "the ninth and every later identical line is refused");
		}

		Assert.True(20 == guard.Suppressed("item"), $"the guard counted every refused line (got {guard.Suppressed("item")})");
	}

	[Fact]
	public void AChangedKey_IsNewsWithAFreshWindow()
	{
		var guard = new LogRepetitionGuard(suppressAfter: 2);
		guard.TryLog("band-126", "6.31", out _);
		guard.TryLog("band-126", "6.31", out _);
		Assert.False(guard.TryLog("band-126", "6.31", out _), "the window is spent");

		Assert.True(guard.TryLog("band-180", "9.02", out var repeat), "a moved subject is a different key, and it is news");

		Assert.Equal(0, repeat);
		Assert.True(0 == guard.Suppressed("band-180"), $"the fresh window starts clean (got {guard.Suppressed("band-180")})");
	}

	[Fact]
	public void AWindow_EndsAndRearmsOnFlush()
	{
		var guard = new LogRepetitionGuard(suppressAfter: 1);
		guard.TryLog("item", "6.31", out _);
		Assert.False(guard.TryLog("item", "6.31", out _), "the window is spent");
		Assert.False(guard.TryLog("item", "6.31", out _));

		Assert.True(guard.TryFlush("item", out var suppressed), "the flush hands back what the window swallowed");

		Assert.Equal(2, suppressed);
		Assert.True(guard.TryLog("item", "6.31", out var repeat), "after the flush the same value is news again");
		Assert.Equal(0, repeat);
		Assert.True(1 == guard.TrackedKeys, $"the flushed window reopened for the same value (got {guard.TrackedKeys})");
	}

	[Fact]
	public void AnotherKey_ReportsItsOwnFirstLine()
	{
		var guard = new LogRepetitionGuard(suppressAfter: 1);
		guard.TryLog("item", "6.31", out _);
		Assert.False(guard.TryLog("item", "6.31", out _), "the first key's window is spent");

		Assert.True(guard.TryLog("item@1.02", "1.02", out var repeat), "another subject reports its own first line");

		Assert.Equal(0, repeat);
		Assert.True(0 == guard.Suppressed("item@1.02"), "the fresh window starts clean");
	}

	[Fact]
	public void Keys_AreIndependent()
	{
		var guard = new LogRepetitionGuard(suppressAfter: 1);
		guard.TryLog("item-a", "6.31", out _);
		Assert.False(guard.TryLog("item-a", "6.31", out _), "the first key's window is spent");

		Assert.True(guard.TryLog("item-b", "6.31", out _), "another key has its own window");

		Assert.True(2 == guard.TrackedKeys, $"two keys are tracked (got {guard.TrackedKeys})");
	}

	[Fact]
	public void TheGuard_StopsGrowingPastItsCapacity()
	{
		var guard = new LogRepetitionGuard(suppressAfter: 1, capacity: 2);

		Assert.True(guard.TryLog("a", "1", out _));
		Assert.True(guard.TryLog("b", "1", out _));
		Assert.True(guard.TryLog("c", "1", out _), "a new subject still reports");

		Assert.True(2 == guard.TrackedKeys, $"the oldest entry was dropped (got {guard.TrackedKeys})");
	}

	[Fact]
	public void TheWindow_NamesTheSubjectsItIsStillHolding()
	{
		var guard = new LogRepetitionGuard(suppressAfter: 1);
		guard.TryLog("member-1", "1", out _);
		Assert.False(guard.TryLog("member-1", "1", out _), "the first subject's window is spent");
		guard.TryLog("member-2", "1", out _);

		Assert.Equal(["member-1", "member-2"], guard.Subjects);
	}

	[Fact]
	public void TheSubjectList_IsACopyTheWindDownCanFlushThrough()
	{
		var guard = new LogRepetitionGuard(suppressAfter: 1);
		guard.TryLog("member-1", "1", out _);
		Assert.False(guard.TryLog("member-1", "1", out _));
		Assert.False(guard.TryLog("member-1", "1", out _));
		guard.TryLog("member-2", "1", out _);

		// The wind-down reads the list while TryFlush drops the entries it reports — the copy is what makes
		// that legal, and only the subject that cost lines comes back.
		var reported = new List<(string Key, int Suppressed)>();
		foreach (var subject in guard.Subjects)
		{
			if (guard.TryFlush(subject, out var suppressed))
			{
				reported.Add(((string)subject, suppressed));
			}
		}

		Assert.Equal(1, reported.Count);
		Assert.Equal("member-1", reported[0].Key);
		Assert.Equal(2, reported[0].Suppressed);
		Assert.True(0 == guard.TrackedKeys, $"the wind-down forgot every subject (got {guard.TrackedKeys})");
	}

	[Fact]
	public void TheSubjectList_IsBoundedByTheCapacityAndEmptiedByClear()
	{
		var guard = new LogRepetitionGuard(suppressAfter: 1, capacity: 2);
		guard.TryLog("a", "1", out _);
		guard.TryLog("b", "1", out _);
		guard.TryLog("c", "1", out _);

		var subjects = guard.Subjects;
		Assert.Equal(["b", "c"], subjects);

		guard.Clear();
		Assert.True(0 == guard.Subjects.Count, $"a cleared window holds nothing (got {guard.Subjects.Count})");
		Assert.Equal(["b", "c"], subjects);
	}

	[Fact]
	public void AStormOfOneThousandIdenticalFrames_CostsTheWindowOnly()
	{
		var guard = new LogRepetitionGuard(suppressAfter: 8);
		var lines = 0;
		for (var frame = 0; frame < 1000; frame++)
		{
			if (guard.TryLog("item", "6.31", out _))
			{
				lines++;
			}
		}

		Assert.Equal(8, lines);
	}

	[Fact]
	public void WindowOfOne_WritesTheFirstLineOnly()
	{
		var guard = new LogRepetitionGuard(suppressAfter: 1);

		Assert.True(guard.TryLog("pair", "AA|BB", out _));
		Assert.False(guard.TryLog("pair", "AA|BB", out _));
	}

	[Fact]
	public void ZeroWindow_IsRefused() =>
		Assert.Throws<ArgumentOutOfRangeException>(ZeroWindow);

	private static void ZeroWindow() => _ = new LogRepetitionGuard(suppressAfter: 0);

	[Fact]
	public void EveryRepeatedCorrectionRemainsVisibleEvenAtTheSameDistance()
	{
		var logger = new RecordingLogger<ItemDistanceLog>();
		var log = new ItemDistanceLog(logger);
		for (var n = 0; n < 100; n++)
		{
			log.Settle(7, 6.31f, 6.17f);
			log.Snap(9, 3.5f);
		}
		Assert.Equal(100, logger.Entries.FindAll(e => e.Message.Contains("settle 7 d=", StringComparison.Ordinal)).Count);
		Assert.Equal(100, logger.Entries.FindAll(e => e.Message.Contains("snap 9 d=", StringComparison.Ordinal)).Count);
	}

	[Fact]
	public void ClosingOneSettleDoesNotTurnAnInterruptedCorrectionIntoRecovery()
	{
		var logger = new RecordingLogger<ItemDistanceLog>();
		var log = new ItemDistanceLog(logger);
		log.Settle(7, 6.31f, 6.17f);
		log.Settle(7, 5.0f, 4.0f);
		log.Settle(9, 1f, 0.5f);
		log.End(9, "within tolerance");
		log.End(9, "within tolerance");
		log.Reset("layer changed");
		log.Reset("session ended");
		Assert.Equal(5, logger.Entries.Count);
		Assert.Contains("settle 9 ended (within tolerance)", logger.Entries[3].Message, StringComparison.Ordinal);
		Assert.Contains("settle 7 interrupted (layer changed)", logger.Entries[4].Message, StringComparison.Ordinal);
		Assert.Contains("4.000", logger.Entries[4].Message, StringComparison.Ordinal);
	}

	[Fact]
	public void ASnapReplacesAnUnfinishedSettleAndLeavesNoPreviousLayerEntry()
	{
		var logger = new RecordingLogger<ItemDistanceLog>();
		var log = new ItemDistanceLog(logger);
		log.Settle(7, 6f, 5f);
		log.Snap(7, 2f);
		log.Reset("layer changed");
		log.Settle(7, 6f, 5f);
		log.End(7, "attached to support");
		Assert.Equal(5, logger.Entries.Count);
		Assert.Contains("moving sample", logger.Entries[1].Message, StringComparison.Ordinal);
		Assert.Contains("attached to support", logger.Entries[4].Message, StringComparison.Ordinal);
	}
}
