// Copyright © Gamesmiths Guild.

#if TOOLS
using System.Linq;
using FluentAssertions;
using Gamesmiths.Forge.Godot.Editor.Statescript.Resolvers.Bases;
using Gamesmiths.Forge.Godot.Resources.Statescript;
using Gamesmiths.Forge.Godot.Resources.Statescript.Resolvers;
using Gamesmiths.Forge.Statescript;
using Gamesmiths.Forge.Statescript.Nodes.Action;
using Gamesmiths.Forge.Statescript.Nodes.State;
using Godot;

namespace Gamesmiths.Forge.Godot.Tests.Editor;

/// <summary>
/// The nodes that use a graph variable, which light up when it is selected and are cleared when it is removed.
/// </summary>
internal static class VariableUseTests
{
	private const string VariableName = "Damage";
	private const int EffectInput = 0;
	private const int PayloadInput = 2;

	/// <summary>
	/// A node that uses the selected variable only inside a list, such as its caller magnitudes, lights up too.
	/// </summary>
	/// <param name="context">The test context.</param>
	[EditorTest]
	public static void Selecting_a_variable_highlights_uses_in_lists(EditorTestContext context)
	{
		StatescriptGraph graph = OpenGraphWithVariable(context);
		string inEffect = AddNode<ApplyEffectNode>(context, graph, EffectInput, CallerMagnitude(UseVariable()));
		string inPayload = AddNode<EventListenerNode>(context, graph, PayloadInput, PayloadOutput());
		string unused = AddNode<ApplyEffectNode>(context, graph, EffectInput, CallerMagnitude(UseSharedVariable()));

		context.Dock.TestOnlySelectVariable(VariableName);

		context.Dock.TestOnlyNodeVisual(graph, inEffect)!.TestOnlyIsHighlighted().Should().BeTrue();
		context.Dock.TestOnlyNodeVisual(graph, inPayload)!.TestOnlyIsHighlighted().Should().BeTrue();
		context.Dock.TestOnlyNodeVisual(graph, unused)!.TestOnlyIsHighlighted().Should().BeFalse();
	}

	/// <summary>
	/// Removing a variable clears it wherever a node uses it, and undoing the removal brings those uses back with it.
	/// </summary>
	/// <param name="context">The test context.</param>
	[EditorTest]
	public static void Removing_a_variable_clears_every_use_until_undone(EditorTestContext context)
	{
		StatescriptGraph graph = OpenGraphWithVariable(context);
		EffectResolverResource effect = CallerMagnitude(UseVariable());
		effect.LevelResolver = new AddResolverResource { Left = UseVariable(), Right = UseSharedVariable() };
		string effectNode = AddNode<ApplyEffectNode>(context, graph, EffectInput, effect);
		string payloadNode = AddNode<EventListenerNode>(context, graph, PayloadInput, PayloadOutput());

		context.Dock.TestOnlyRemoveVariable(VariableName);

		graph.Variables.Should().BeEmpty();
		CallerMagnitudeName(graph, effectNode).Should().BeEmpty("it is used in a list");
		LevelNames(graph, effectNode).Should().Equal([string.Empty, VariableName], "only the shared variable remains");
		PayloadNames(graph, payloadNode).Should().Equal(string.Empty);

		context.HistoryFor(graph).Undo();

		graph.Variables.Should().ContainSingle();
		CallerMagnitudeName(graph, effectNode).Should().Be(VariableName);
		LevelNames(graph, effectNode).Should().Equal(VariableName, VariableName);
		PayloadNames(graph, payloadNode).Should().Equal(VariableName);
	}

	/// <summary>
	/// Older undo steps share parts of the resolvers they bring back, so a removal must not change those in place.
	/// </summary>
	/// <param name="context">The test context.</param>
	[EditorTest]
	public static void Undoing_past_a_removal_keeps_the_variable_in_use(EditorTestContext context)
	{
		StatescriptGraph graph = OpenGraphWithVariable(context);
		string nodeId = AddNode<ApplyEffectNode>(context, graph, EffectInput, CallerMagnitude(UseVariable()));

		context.Dock.TestOnlyNodeVisual(graph, nodeId)!.FindChildren("*", owned: false)
			.OfType<SetByCallerMagnitudesEditor>().Single()
			.FindChildren("*", owned: false)
			.OfType<Button>().Single(x => x.Text == "Add")
			.EmitSignal(BaseButton.SignalName.Pressed);
		Effect(graph, nodeId).SetByCallerMagnitudes.Should().HaveCount(2, "adding a magnitude is the older step");

		context.Dock.TestOnlyRemoveVariable(VariableName);
		context.HistoryFor(graph).Undo();
		context.HistoryFor(graph).Undo();

		Effect(graph, nodeId).SetByCallerMagnitudes.Should().ContainSingle();
		CallerMagnitudeName(graph, nodeId).Should().Be(VariableName);
	}

	/// <summary>
	/// The history is shared by every open graph, so a removal can be redone while another graph is on show.
	/// </summary>
	/// <param name="context">The test context.</param>
	[EditorTest]
	public static void Redoing_a_removal_leaves_the_graph_on_show_alone(EditorTestContext context)
	{
		StatescriptGraph removedFrom = OpenGraphWithVariable(context);
		string removedFromNode =
			AddNode<ApplyEffectNode>(context, removedFrom, EffectInput, CallerMagnitude(UseVariable()));
		context.Dock.TestOnlyRemoveVariable(VariableName);
		context.HistoryFor(removedFrom).Undo();

		StatescriptGraph onShow = OpenGraphWithVariable(context);
		onShow.Nodes.Add(new StatescriptNode
		{
			NodeId = "effect",
			PropertyBindings =
			[
				new StatescriptNodeProperty { PropertyIndex = EffectInput, Resolver = CallerMagnitude(UseVariable()) },
			],
		});

		context.HistoryFor(removedFrom).Redo();

		CallerMagnitudeName(removedFrom, removedFromNode).Should().BeEmpty();
		CallerMagnitudeName(onShow, "effect").Should().Be(VariableName);
	}

	private static StatescriptGraph OpenGraphWithVariable(EditorTestContext context)
	{
		StatescriptGraph graph = context.OpenNewGraph();
		graph.Variables.Add(new StatescriptGraphVariable { VariableName = VariableName });
		return graph;
	}

	private static string AddNode<TNode>(
		EditorTestContext context,
		StatescriptGraph graph,
		int inputIndex,
		StatescriptResolverResource resolver)
		where TNode : Forge.Statescript.Node
	{
		string nodeId = context.Dock.TestOnlyAddNode(typeof(TNode).Name, typeof(TNode).FullName!);
		context.Dock.TestOnlyNodeVisual(graph, nodeId)!
			.ApplyResolverBindingInternal((int)StatescriptPropertyDirection.Input, inputIndex, resolver);
		return nodeId;
	}

	private static VariableResolverResource UseVariable()
	{
		return new VariableResolverResource { VariableName = VariableName };
	}

	private static VariableResolverResource UseSharedVariable()
	{
		return new VariableResolverResource { VariableName = VariableName, Scope = VariableScope.Shared };
	}

	private static EffectResolverResource CallerMagnitude(StatescriptResolverResource magnitude)
	{
		return new EffectResolverResource
		{
			SetByCallerTags = ["set_by_caller"],
			SetByCallerMagnitudes = [magnitude],
		};
	}

	private static EventPayloadOutputResolverResource PayloadOutput()
	{
		return new EventPayloadOutputResolverResource { OutputNames = ["Value"], VariableNames = [VariableName] };
	}

	private static StatescriptResolverResource Resolver(StatescriptGraph graph, string nodeId)
	{
		return graph.Nodes.Single(x => x.NodeId == nodeId).PropertyBindings
			.Single(x => x.Resolver is EffectResolverResource or EventPayloadOutputResolverResource).Resolver!;
	}

	private static EffectResolverResource Effect(StatescriptGraph graph, string nodeId)
	{
		return (EffectResolverResource)Resolver(graph, nodeId);
	}

	private static string CallerMagnitudeName(StatescriptGraph graph, string nodeId)
	{
		return ((VariableResolverResource)Effect(graph, nodeId).SetByCallerMagnitudes[0]).VariableName;
	}

	private static string[] LevelNames(StatescriptGraph graph, string nodeId)
	{
		var level = (AddResolverResource)Effect(graph, nodeId).LevelResolver!;
		return
		[
			((VariableResolverResource)level.Left!).VariableName,
			((VariableResolverResource)level.Right!).VariableName,
		];
	}

	private static string[] PayloadNames(StatescriptGraph graph, string nodeId)
	{
		return [.. ((EventPayloadOutputResolverResource)Resolver(graph, nodeId)).VariableNames];
	}
}
#endif
