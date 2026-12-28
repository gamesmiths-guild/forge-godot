// Copyright © Gamesmiths Guild.

#if TOOLS
using System;
using System.Runtime.CompilerServices;
using FluentAssertions;
using Gamesmiths.Forge.Godot.Editor;
using Gamesmiths.Forge.Godot.Resources.Attributes;

namespace Gamesmiths.Forge.Godot.Tests.Editor;

/// <summary>
/// Resources the editor loads for a moment, as for a dropdown's options. Collected between two loads, one could make
/// Godot abort.
/// </summary>
internal static class EditorResourcesTests
{
	/// <summary>
	/// A resource stays loaded after what read it lets go of it.
	/// </summary>
	[EditorTest]
	public static void A_loaded_resource_is_not_collected()
	{
		WeakReference definition = LoadDefinition();

#pragma warning disable S1215 // The collection is what the test is about.
		GC.Collect();
		GC.WaitForPendingFinalizers();
		GC.Collect();
#pragma warning restore S1215

		definition.IsAlive.Should().BeTrue();
	}

	// In a method of its own, so no local here holds it.
	[MethodImpl(MethodImplOptions.NoInlining)]
	private static WeakReference LoadDefinition()
	{
		return new WeakReference(
			EditorResources.Load<ForgeAttributeSetDefinition>(
				"res://forge_samples/demos/00_quick_start/attributes/hero_attributes.tres"));
	}
}
#endif
