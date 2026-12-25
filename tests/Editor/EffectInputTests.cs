// Copyright © Gamesmiths Guild.

#if TOOLS
using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using Gamesmiths.Forge.Godot.Core.Statescript.Providers;
using Gamesmiths.Forge.Godot.Editor.Statescript;
using Gamesmiths.Forge.Godot.Editor.Statescript.Resolvers;
using Gamesmiths.Forge.Godot.Editor.Tags;
using Gamesmiths.Forge.Godot.Resources.Statescript;
using Gamesmiths.Forge.Godot.Resources.Statescript.Resolvers;
using Gamesmiths.Forge.Godot.Resources.Statescript.Resolvers.Bases;
using Gamesmiths.Forge.Statescript.Nodes.Action;
using Gamesmiths.Forge.Statescript.Nodes.Condition;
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
	private const int ActivationDataInput = 3;

	private static readonly string[] _elementResolvers =
		["Element", "Element Entity", "Element Index", "Element Value"];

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
				ContextData(new DistanceResolverResource
				{
					Left = new EntityPosition3DResolverResource(),
					Right = new EntityPosition3DResolverResource
					{
						EntityResolver = new ElementEntityResolverResource(),
					},
				}));

		DistanceResolverResource distance = saved.InputResolvers.Should().ContainSingle()
			.Which.Should().BeOfType<DistanceResolverResource>().Subject;
		distance.Right.Should().BeOfType<EntityPosition3DResolverResource>()
			.Which.EntityResolver.Should().BeOfType<ElementEntityResolverResource>();
	}

	/// <summary>
	/// Every editor hands the target on to the editors nested in it, so a value can read it at any depth.
	/// </summary>
	/// <param name="context">The test context.</param>
	[EditorTest]
	public static void Context_data_can_read_the_target_at_any_depth(EditorTestContext context)
	{
		StatescriptResolverResource value = new RandomResolverResource
		{
			ValueType = StatescriptVariableType.Float,
			Left = new RoundResolverResource
			{
				Operand = new VectorComponentResolverResource
				{
					Operand = new EulerAnglesFromQuaternionResolverResource
					{
						Operand = new QuaternionFromEulerAnglesResolverResource
						{
							Operand = new EntityPosition3DResolverResource
							{
								EntityResolver = new ElementEntityResolverResource(),
							},
						},
					},
				},
			},
		};

		EffectContextDataResolverResource saved =
			OpenAndSave<EffectContextDataResolverEditor, EffectContextDataResolverResource>(
				context,
				ContextDataInput,
				ContextData(value));

		Describe(saved.InputResolvers.Single()).Should().Be(Describe(value));
	}

	/// <summary>
	/// The Effect input is resolved once for all targets, so it has no current element to offer.
	/// </summary>
	/// <param name="context">The test context.</param>
	[EditorTest]
	public static void Effect_does_not_offer_the_current_element(EditorTestContext context)
	{
		OfferedResolvers<EffectResolverEditor>(
			context,
			typeof(ApplyEffectNode),
			EffectInput,
			new EffectResolverResource { Ownership = new OwnershipResolverResource() })
			.Should().Contain("Ability Level").And.Contain("Ability Owner").And.NotContain(_elementResolvers);
	}

	/// <summary>
	/// The activation data is resolved once for the whole activation, so it has no current element to offer either.
	/// </summary>
	/// <param name="context">The test context.</param>
	[EditorTest]
	public static void Activation_data_does_not_offer_the_current_element(EditorTestContext context)
	{
		OfferedResolvers<AbilityActivatorResolverEditor>(
			context,
			typeof(TryActivateAbilitiesByTagNode),
			ActivationDataInput,
			new AbilityActivatorResolverResource { ProviderClassName = typeof(AimActivationDataProvider).FullName! })
			.Should().Contain("Entity Position 3D").And.NotContain(_elementResolvers);
	}

	/// <summary>
	/// Up to 0.5.0, the Effect input offered the current element. A graph saved with it keeps it when something else in
	/// the input changes.
	/// </summary>
	/// <param name="context">The test context.</param>
	[EditorTest]
	public static void Effect_keeps_a_current_element_it_was_saved_with(EditorTestContext context)
	{
		EffectResolverResource saved = OpenAndSave<EffectResolverEditor, EffectResolverResource>(
			context,
			EffectInput,
			new EffectResolverResource
			{
				LevelResolver = new ElementIndexResolverResource(),
				Ownership = new OwnershipResolverResource
				{
					Owner = new ElementEntityResolverResource(),
					Source = new ElementEntityResolverResource(),
				},
			});

		saved.LevelResolver.Should().BeOfType<ElementIndexResolverResource>();
		saved.Ownership!.Owner.Should().BeOfType<ElementEntityResolverResource>();
		saved.Ownership.Source.Should().BeOfType<ElementEntityResolverResource>();
	}

	/// <summary>
	/// Up to 0.5.0, activation data offered the current element too, and it's kept in the same way.
	/// </summary>
	/// <param name="context">The test context.</param>
	[EditorTest]
	public static void Activation_data_keeps_a_current_element_it_was_saved_with(EditorTestContext context)
	{
		AbilityActivatorResolverEditor editor = Open<AbilityActivatorResolverEditor>(
			context,
			typeof(TryActivateAbilitiesByTagNode),
			ActivationDataInput,
			new AbilityActivatorResolverResource
			{
				ProviderClassName = typeof(AimActivationDataProvider).FullName!,
				InputNames = [AimActivationDataProvider.OriginMember],
				InputResolvers = [new ElementValueResolverResource { ValueType = StatescriptVariableType.Vector3 }],
			});

		Save<AbilityActivatorResolverResource>(editor).InputResolvers[0]
			.Should().BeOfType<ElementValueResolverResource>()
			.Which.ValueType.Should().Be(StatescriptVariableType.Vector3);
	}

	/// <summary>
	/// A magnitude is stored under one tag, so picking another one replaces it.
	/// </summary>
	/// <param name="context">The test context.</param>
	[EditorTest]
	public static void Caller_magnitude_holds_the_last_tag_picked(EditorTestContext context)
	{
		SetByCallerMagnitudeResolverEditor editor = Open<SetByCallerMagnitudeResolverEditor>(
			context,
			typeof(ApplyEffectNode),
			ContextDataInput,
			ContextData(new SetByCallerMagnitudeResolverResource { IdentifierTag = "cooldown" }));

		PickTag(editor, "set_by_caller");

		Save<SetByCallerMagnitudeResolverResource>(editor).IdentifierTag.Should().Be("set_by_caller");
	}

	/// <summary>
	/// A cooldown is read for one tag, so picking another one replaces it.
	/// </summary>
	/// <param name="context">The test context.</param>
	[EditorTest]
	public static void Ability_cooldown_holds_the_last_tag_picked(EditorTestContext context)
	{
		AbilityCooldownResolverEditor editor = Open<AbilityCooldownResolverEditor>(
			context,
			typeof(ApplyEffectNode),
			ContextDataInput,
			ContextData(new AbilityCooldownResolverResource { CooldownTag = "cooldown" }));

		PickTag(editor, "cooldown.heal");

		Save<AbilityCooldownResolverResource>(editor).CooldownTag.Should().Be("cooldown.heal");
	}

	private static string Describe(StatescriptResolverResource? resolver)
	{
		return resolver switch
		{
			UnaryNestedResolverResourceBase unary => $"{unary.ResolverTypeId}({Describe(unary.Operand)})",
			BinaryNestedResolverResourceBase binary => $"{binary.ResolverTypeId}({Describe(binary.Left)})",
			EntityPosition3DResolverResource position =>
				$"{position.ResolverTypeId}({Describe(position.EntityResolver)})",
			_ => resolver?.ResolverTypeId ?? "none",
		};
	}

	private static EffectContextDataResolverResource ContextData(StatescriptResolverResource value)
	{
		return new EffectContextDataResolverResource
		{
			ProviderClassName = typeof(FloatContextDataProvider).FullName!,
			InputNames = [FloatContextDataProvider.ValueInput],
			InputResolvers = [value],
		};
	}

	private static void PickTag(NodeEditorProperty editor, string tag)
	{
		TagContainerSelectionControl picker = FindAll<TagContainerSelectionControl>(editor).Single();
		picker.TestOnlyClickTag(tag);
	}

	private static List<string> OfferedResolvers<TEditor>(
		EditorTestContext context,
		Type nodeType,
		int inputIndex,
		StatescriptResolverResource resolver)
		where TEditor : NodeEditorProperty
	{
		return
		[
			.. FindAll<OptionButton>(Open<TEditor>(context, nodeType, inputIndex, resolver))
				.SelectMany(x => Enumerable.Range(0, x.ItemCount).Select(x.GetItemText)),
		];
	}

	private static TEditor Open<TEditor>(
		EditorTestContext context,
		Type nodeType,
		int inputIndex,
		StatescriptResolverResource resolver)
		where TEditor : NodeEditorProperty
	{
		StatescriptGraph graph = context.OpenNewGraph();
		string nodeId = context.Dock.TestOnlyAddNode(nodeType.Name, nodeType.FullName!);
		context.Dock.TestOnlyNodeVisual(graph, nodeId)!
			.ApplyResolverBindingInternal((int)StatescriptPropertyDirection.Input, inputIndex, resolver);

		return FindAll<TEditor>(context.Dock.TestOnlyNodeVisual(graph, nodeId)!).Single();
	}

	private static TResource Save<TResource>(NodeEditorProperty editor)
		where TResource : StatescriptResolverResource
	{
		var property = new StatescriptNodeProperty();
		editor.SaveTo(property);

		return property.Resolver.Should().BeOfType<TResource>().Subject;
	}

	private static TResource OpenAndSave<TEditor, TResource>(
		EditorTestContext context,
		int inputIndex,
		TResource resolver)
		where TEditor : NodeEditorProperty
		where TResource : StatescriptResolverResource
	{
		return Save<TResource>(Open<TEditor>(context, typeof(ApplyEffectNode), inputIndex, resolver));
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
