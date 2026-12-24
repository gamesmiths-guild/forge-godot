// Copyright © Gamesmiths Guild.

#if TOOLS
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using Gamesmiths.Forge.Godot.Core.Statescript.Providers;
using Gamesmiths.Forge.Godot.Editor.Statescript;
using Gamesmiths.Forge.Godot.Editor.Statescript.Resolvers;
using Gamesmiths.Forge.Godot.Resources.Statescript;
using Gamesmiths.Forge.Godot.Resources.Statescript.Resolvers;
using Gamesmiths.Forge.Statescript.Nodes.Action;
using Godot;

namespace Gamesmiths.Forge.Godot.Tests.Editor;

/// <summary>
/// The editors of an Apply Effect node's inputs. An editor writes its whole value on every change, so anything it does
/// not load from the graph is gone after the first edit.
/// </summary>
internal static class EffectInputTests
{
	private const int EffectInput = 0;
	private const int ContextDataInput = 2;

	/// <summary>
	/// The Effect input keeps the SetByCaller magnitudes it was saved with.
	/// </summary>
	/// <param name="context">The test context.</param>
	[EditorTest]
	public static void Effect_keeps_its_caller_magnitudes(EditorTestContext context)
	{
		EffectResolverResource saved = OpenAndSave<EffectResolverEditor, EffectResolverResource>(
			context,
			EffectInput,
			new EffectResolverResource
			{
				SetByCallerTags = ["set_by_caller.damage"],
				SetByCallerMagnitudes = [new AbilityMagnitudeResolverResource()],
			});

		saved.SetByCallerTags.Should().ContainSingle().Which.Should().Be("set_by_caller.damage");
		saved.SetByCallerMagnitudes.Should().ContainSingle()
			.Which.Should().BeOfType<AbilityMagnitudeResolverResource>();
	}

	/// <summary>
	/// The Context Data input is built once per target, so its values can read that target as the current element.
	/// </summary>
	/// <param name="context">The test context.</param>
	[EditorTest]
	public static void Context_data_can_read_the_target(EditorTestContext context)
	{
		EffectContextDataResolverResource saved =
			OpenAndSave<EffectContextDataResolverEditor, EffectContextDataResolverResource>(
				context,
				ContextDataInput,
				new EffectContextDataResolverResource
				{
					ProviderClassName = typeof(FloatContextDataProvider).FullName!,
					InputNames = [FloatContextDataProvider.ValueInput],
					InputResolvers =
					[
						new DistanceResolverResource
						{
							Left = new EntityPosition3DResolverResource(),
							Right = new EntityPosition3DResolverResource
							{
								EntityResolver = new ElementEntityResolverResource(),
							},
						},
					],
				});

		DistanceResolverResource distance = saved.InputResolvers.Should().ContainSingle()
			.Which.Should().BeOfType<DistanceResolverResource>().Subject;
		distance.Right.Should().BeOfType<EntityPosition3DResolverResource>()
			.Which.EntityResolver.Should().BeOfType<ElementEntityResolverResource>();
	}

	private static TResource OpenAndSave<TEditor, TResource>(
		EditorTestContext context,
		int inputIndex,
		TResource resolver)
		where TEditor : NodeEditorProperty
		where TResource : StatescriptResolverResource
	{
		StatescriptGraph graph = context.OpenNewGraph();
		string nodeId = context.Dock.TestOnlyAddNode("Apply Effect", typeof(ApplyEffectNode).FullName!);
		context.Dock.TestOnlyNodeVisual(graph, nodeId)!
			.ApplyResolverBindingInternal((int)StatescriptPropertyDirection.Input, inputIndex, resolver);

		var property = new StatescriptNodeProperty();
		FindAll<TEditor>(context.Dock.TestOnlyNodeVisual(graph, nodeId)!).Single().SaveTo(property);

		return property.Resolver.Should().BeOfType<TResource>().Subject;
	}

	private static IEnumerable<T> FindAll<T>(Node root)
		where T : Node
	{
		foreach (Node child in root.GetChildren())
		{
			if (child is T match)
			{
				yield return match;
			}

			foreach (T nested in FindAll<T>(child))
			{
				yield return nested;
			}
		}
	}
}
#endif
