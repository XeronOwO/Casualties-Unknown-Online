using System;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using CasualtiesUnknownOnline.GameAdapter.Items;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Patching;

/// <summary>
/// Grapple presentation needs the three native private flags to survive a snapshot round trip.
/// </summary>
[Trait("Category", "Integration")]
public class GrapplingHookComponentSyncContractTests
{
	private static readonly string[] GrappleFields = ["fired", "hookLatched", "pulling"];

	[Fact]
	public void Codec_RoundTripsAllGrappleVisualStateFields()
	{
		var type = GameAssemblyHost.Game.GetType("GrapplingHook", throwOnError: true)!;
		var plan = ItemComponentFields.For(type);
		var source = RuntimeHelpers.GetUninitializedObject(type);
		var display = RuntimeHelpers.GetUninitializedObject(type);
		foreach (var name in GrappleFields)
		{
			var field = type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!;
			field.SetValue(source, true);
			var message = plan.Capture(source).Single(f => f.Name == name);
			Assert.Equal(SaveableFieldKind.Bool, message.Kind);
			Assert.True(message.BoolValue);
			plan.Restore(display, message);
			Assert.True((bool)field.GetValue(display)!);
			field.SetValue(source, false);
			plan.Restore(display, plan.Capture(source).Single(f => f.Name == name));
			Assert.False((bool)field.GetValue(display)!);
		}
	}

	[Fact]
	public void GameFields_RemainPrivateBools()
	{
		var type = GameAssemblyHost.Game.GetType("GrapplingHook", throwOnError: true)!;
		foreach (var name in GrappleFields)
		{
			var field = type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)
				?? throw new InvalidOperationException($"GrapplingHook.{name} not found.");
			Assert.True(field.FieldType == typeof(bool), $"GrapplingHook.{name} must stay bool, got {field.FieldType}.");
			Assert.False(field.IsPublic, $"GrapplingHook.{name} must remain private (it is an owner-local gameplay flag, not a public API).");
		}
	}
}
