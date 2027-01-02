using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Items;

public class ModItemAssemblyTests
{
	[Fact]
	public void EditingNewGearFirstRegistersItAndDoesNotPublishTwice()
	{
		var reports = 0;
		using (var batch = new ModItemAssembly())
		{
			var bag = new object();
			var shell = new object();
			batch.Created(bag);
			batch.Created(shell);
			Assert.True(batch.Stage(bag, shell, () => Assert.Fail()));
			batch.Carried(bag, () => reports++);
			batch.Flush(new object());
			Assert.Equal(0, reports);
			batch.Flush(bag);
			Assert.Equal(1, reports);
		}
		Assert.Equal(1, reports);
	}

	[Fact]
	public void GuestRegistersAllEquippedBagsOnceBeforeReportingLooseItems()
	{
		var sent = new List<string>();
		using (var batch = new ModItemAssembly())
		{
			for (var i = 0; i < 4; i++)
			{
				var bag = new object();
				var child = new object();
				batch.Created(bag);
				batch.Created(child);
				Assert.True(batch.Stage(bag, child, () => sent.Add("loose")));
				if (i < 3)
				{
					batch.Carried(bag, () => sent.Add("register"));
				}
			}
			Assert.Empty(sent);
		}
		Assert.Equal(["register", "loose"], sent);
	}

	[Fact]
	public void TwoNewBags_OnlyTheEquippedBagReplacesItsPlacementsWithOneTree()
	{
		var carried = new object();
		var loose = new object();
		var sent = new List<int>();
		using (var batch = new ModItemAssembly())
		{
			batch.Created(carried);
			batch.Created(loose);
			for (var index = 0; index < 60; index++)
			{
				var child = new object();
				var number = index;
				batch.Created(child);
				Assert.True(batch.Stage(index < 58 ? carried : loose, child, () => sent.Add(number)));
				Assert.False(batch.Stage(loose, child, () => sent.Add(-1)));
			}
			Assert.True(batch.HasContents(carried));
			batch.Carried(carried);
			Assert.False(batch.HasContents(carried));
			Assert.Empty(sent);
		}
		Assert.Equal([58, 59], sent);
		Assert.Null(ModItemAssembly.Current);
	}

	[Fact]
	public void ExistingItemsAndOtherCallbacksNeverBecomeNewContents()
	{
		using var outer = new ModItemAssembly();
		var bag = new object();
		var child = new object();
		outer.Created(bag);
		outer.Created(child);
		Assert.False(outer.Stage(bag, new object(), () => Assert.Fail()));
		Assert.False(outer.Stage(new object(), child, () => Assert.Fail()));
		using (var inner = new ModItemAssembly())
		{
			Assert.Same(inner, ModItemAssembly.Current);
			Assert.False(inner.Stage(bag, child, () => Assert.Fail()));
		}
		Assert.Same(outer, ModItemAssembly.Current);
		var sent = 0;
		Assert.True(outer.Stage(bag, child, () => sent++));
		outer.Flush(bag);
		outer.Flush(bag);
		Assert.Equal(1, sent);
		Assert.False(outer.HasContents(bag));
	}

	[Fact]
	public void InterruptedCommandPublishesLooseItemsAndRestoresTheOuterScope()
	{
		var sent = 0;
		Assert.Throws<InvalidOperationException>((Action)(() =>
		{
			using var batch = new ModItemAssembly();
			var bag = new object();
			var drug = new object();
			batch.Created(bag);
			batch.Created(drug);
			Assert.True(batch.Stage(bag, drug, () => sent++));
			throw new InvalidOperationException();
		}));
		Assert.Equal(1, sent);
		Assert.Null(ModItemAssembly.Current);
	}
}
