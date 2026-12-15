extern alias GameRef;

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using CasualtiesUnknownOnline.GameAdapter.Items;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Tests.Patching;
using Xunit;
using Xunit.Abstractions;

namespace CasualtiesUnknownOnline.Tests.Items;

[Collection(GameAssemblyCollection.Name)]
[Trait("Category", "Integration")]
public sealed class ItemComponentFieldsTests(ITestOutputHelper output)
{
	[GameRef::Saveable]
	private sealed class Sample
	{
		public float Condition = 0.75f;
		public bool Enabled = true;
		public string Label = "first";
		public DayOfWeek Day = DayOfWeek.Friday;
		public List<string> Names = ["a"];
		public readonly int Constant = 7;
		public object Unsupported = new();
		[GameRef::UnityEngine.SerializeField] private int _saved = 5;
		private int _local = 3;
		public int Local { get => _local; set => _local = value; }
		public int Saved { get => _saved; set => _saved = value; }
	}

	[Fact]
	public void RoundTrip_RetainsOnlyDeclaredValues_AndNeverAliasesTheSourceOrMessage()
	{
		var source = new Sample();
		var target = new Sample { Condition = 1, Enabled = false, Label = "other", Day = DayOfWeek.Monday, Saved = 0, Local = 8 };
		var plan = ItemComponentFields.For(typeof(Sample));
		var fields = plan.Capture(source);
		Assert.Equal(6, fields.Count);
		source.Names.Add("later");
		source.Label = "second";
		foreach (var field in fields)
		{
			plan.Restore(target, field);
		}
		fields.Single(f => f.Name == nameof(Sample.Names)).StringList.Clear();
		Assert.Equal(["a"], target.Names);
		Assert.Equal("first", target.Label);
		Assert.True(target.Enabled);
		Assert.Equal(DayOfWeek.Friday, target.Day);
		Assert.Equal(5, target.Saved);
		Assert.Equal(0.75f, target.Condition);
		plan.Restore(target, new() { Name = "_local", Kind = SaveableFieldKind.Int, IntValue = 42 });
		plan.Restore(target, new() { Name = "_saved", Kind = SaveableFieldKind.String, StringValue = "bad" });
		Assert.Equal(8, target.Local);
		Assert.Equal(5, target.Saved);
		Assert.Same(plan, ItemComponentFields.For(typeof(Sample)));
		Assert.Equal("second", plan.Capture(source).Single(f => f.Name == nameof(Sample.Label)).StringValue);
	}

	[Fact]
	public void NativeExceptions_KeepTheirDedicatedWireState()
	{
		Assert.False(ItemComponentFields.For(typeof(GameRef::WaterContainerItem)).Included);
		Assert.False(ItemComponentFields.For(typeof(GameRef::UnityEngine.Transform)).Included);
		Assert.Contains("time", Names<GameRef::BoughtItem>());
		Assert.Contains("state", Names<GameRef::CustomItemBehaviour>());
		Assert.Contains("activated", Names<GameRef::FlareScript>());

		static string[] Names<T>() => [.. ItemComponentFields.For(typeof(T)).Capture(RuntimeHelpers.GetUninitializedObject(typeof(T))).Select(f => f.Name)];
	}

	[Fact]
	public void RepeatedDiscovery_AllocatesLessForTheSameFieldSet()
	{
		const int passes = 40;
		const int items = 1024;
		var type = typeof(Sample);
		var plan = ItemComponentFields.For(type);
		var expected = plan.Capture(new Sample()).Count;
		Assert.Equal(expected, Discover());
		var reflected = Measure(Discover);
		var cached = Measure(() => ItemComponentFields.For(type).Count);
		output.WriteLine($"Metadata per {items} components: reflection {reflected.ms:F3} ms, {reflected.bytes} B, cache {cached.ms:F3} ms, {cached.bytes} B");
		Assert.True(cached.bytes < reflected.bytes);

		int Discover()
		{
			if (type.GetCustomAttribute<GameRef::Saveable>(false) is null)
			{
				return 0;
			}
			var count = 0;
			foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
			{
				if (!field.IsInitOnly && (field.IsPublic || field.GetCustomAttribute<GameRef::UnityEngine.SerializeField>() is not null)
					&& SaveableFieldKind.Of(field.FieldType) != SaveableFieldKind.Unsupported)
				{
					count++;
				}
			}
			return count;
		}

		(double ms, long bytes) Measure(Func<int> lookup)
		{
			var count = 0;
			var start = Stopwatch.GetTimestamp();
			var allocated = GC.GetAllocatedBytesForCurrentThread();
			for (var i = 0; i < items * passes; i++)
			{
				count += lookup();
			}
			var bytes = GC.GetAllocatedBytesForCurrentThread() - allocated;
			var elapsed = Stopwatch.GetElapsedTime(start);
			Assert.Equal(expected * items * passes, count);
			return (elapsed.TotalMilliseconds / passes, bytes / passes);
		}
	}
}
