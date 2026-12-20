// Copyright © Gamesmiths Guild.

#if TOOLS
using System.Linq;
using FluentAssertions;
using Gamesmiths.Forge.Godot.Editor.Statescript;
using Gamesmiths.Forge.Godot.Resources.Statescript;
using Gamesmiths.Forge.Godot.Resources.Statescript.Resolvers;
using Gamesmiths.Forge.Statescript.Nodes.Action;
using Gamesmiths.Forge.Statescript.Nodes.State;
using Godot;

namespace Gamesmiths.Forge.Godot.Tests.Editor;

/// <summary>
/// Copy Value and Paste Value on graph node inputs, driven through the dock in a live headless editor.
/// </summary>
internal static class InputClipboardTests
{
	private static readonly string _switchNodeType = typeof(SwitchNode).FullName!;
	private static readonly string _timerNodeType = typeof(TimerNode).FullName!;

	/// <summary>
	/// A constant travels as its plain value, so it pastes into another input of its type, and the paste undoes.
	/// </summary>
	/// <param name="context">The test context.</param>
	[EditorTest]
	public static void Constant_pastes_into_an_input_of_its_type(EditorTestContext context)
	{
		StatescriptGraph graph = context.OpenNewGraph();
		StatescriptGraphNode source = AddNode(context, graph, _switchNodeType, out _);
		StatescriptGraphNode target = AddNode(context, graph, _switchNodeType, out StatescriptNode targetNode);

		Bind(source, IntConstant(7));
		Bind(target, IntConstant(3));
		source.TestOnlyPickInputMenu(0, paste: false);

		EditorInspector.GetPropertyClipboard().AsInt32().Should().Be(
			7, "a constant goes on the Inspector's clipboard as its plain value");

		target.TestOnlyPickInputMenu(0, paste: true);

		Resolver(targetNode).Should().BeOfType<VariantResolverResource>()
			.Which.Value.AsInt32().Should().Be(7, "pasting sets the input to the copied constant");

		context.HistoryFor(graph).Undo();

		Resolver(targetNode).Should().BeOfType<VariantResolverResource>()
			.Which.Value.AsInt32().Should().Be(3, "the paste is one undo step");
	}

	/// <summary>
	/// A value on the clipboard pastes only into an input whose type matches it.
	/// </summary>
	/// <param name="context">The test context.</param>
	[EditorTest]
	public static void Value_of_another_type_does_not_paste(EditorTestContext context)
	{
		StatescriptGraph graph = context.OpenNewGraph();
		StatescriptGraphNode switchNode = AddNode(context, graph, _switchNodeType, out _);
		StatescriptGraphNode timerNode = AddNode(context, graph, _timerNodeType, out _);

		EditorInspector.SetPropertyClipboard(1.5);

		switchNode.TestOnlyCanPasteInput(0).Should().BeFalse("a float does not fit an int input");
		timerNode.TestOnlyCanPasteInput(0).Should().BeTrue("a float fits a double input");

		EditorInspector.SetPropertyClipboard(Vector3.One);

		timerNode.TestOnlyCanPasteInput(0).Should().BeFalse("a Vector3 does not fit a double input");
	}

	/// <summary>
	/// Any other binding travels as a copy of its resolver and pastes only into an input of the same type and shape.
	/// </summary>
	/// <param name="context">The test context.</param>
	[EditorTest]
	public static void Resolver_pastes_only_into_an_input_of_the_same_type(EditorTestContext context)
	{
		StatescriptGraph graph = context.OpenNewGraph();
		StatescriptGraphNode source = AddNode(context, graph, _switchNodeType, out _);
		StatescriptGraphNode target = AddNode(context, graph, _switchNodeType, out StatescriptNode targetNode);
		StatescriptGraphNode timerNode = AddNode(context, graph, _timerNodeType, out _);

		Bind(source, new VariableResolverResource { VariableName = "count" });
		source.TestOnlyPickInputMenu(0, paste: false);

		timerNode.TestOnlyCanPasteInput(0).Should().BeFalse("the resolver was copied from an int input");

		target.TestOnlyPickInputMenu(0, paste: true);

		VariableResolverResource pasted = Resolver(targetNode).Should().BeOfType<VariableResolverResource>().Subject;
		pasted.VariableName.Should().Be("count");
		pasted.GetMetaList().Should().BeEmpty("the clipboard's bookkeeping must not reach the graph");
	}

	private static StatescriptGraphNode AddNode(
		EditorTestContext context,
		StatescriptGraph graph,
		string runtimeTypeName,
		out StatescriptNode node)
	{
		string nodeId = context.Dock.TestOnlyAddNode(runtimeTypeName, runtimeTypeName);
		node = graph.Nodes.First(x => x.NodeId == nodeId);
		return context.Dock.TestOnlyNodeVisual(graph, nodeId)!;
	}

	private static VariantResolverResource IntConstant(int value)
	{
		return new VariantResolverResource { Value = value, ValueType = StatescriptVariableType.Int };
	}

	private static void Bind(StatescriptGraphNode visual, StatescriptResolverResource resolver)
	{
		visual.ApplyResolverBindingInternal((int)StatescriptPropertyDirection.Input, 0, resolver);
	}

	private static StatescriptResolverResource? Resolver(StatescriptNode node)
	{
		return node.PropertyBindings
			.FirstOrDefault(x => x.Direction == StatescriptPropertyDirection.Input && x.PropertyIndex == 0)?
			.Resolver;
	}
}
#endif
