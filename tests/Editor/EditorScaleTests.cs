// Copyright © Gamesmiths Guild.

#if TOOLS
using System.Linq;
using FluentAssertions;
using Gamesmiths.Forge.Godot.Core.Statescript.Nodes.Action;
using Gamesmiths.Forge.Godot.Editor;
using Gamesmiths.Forge.Godot.Editor.Statescript;
using Gamesmiths.Forge.Godot.Resources.Statescript;
using Godot;

namespace Gamesmiths.Forge.Godot.Tests.Editor;

/// <summary>
/// Graphs in an editor that isn't at 100%, as on a 4K screen: the nodes follow the display scale, and the graph keeps
/// their positions and widths at 100%. Before, it kept what showed, so nodes twice as large opened on top of each
/// other.
/// </summary>
internal static class EditorScaleTests
{
	// Scaled up and back down in single precision, this pair loses its last digit.
	private const float RoundingScale = 1.2f;
	private const float RoundingPosition = 220f;

	private static readonly string _debugNodeType = typeof(DebugNode).FullName!;

	/// <summary>
	/// A node moved and resized at 200% keeps half of each in the graph, through undo and redo as well.
	/// </summary>
	/// <param name="context">The test context.</param>
	[EditorTest]
	public static void Moving_and_resizing_a_node_keeps_the_graph_at_100_percent(EditorTestContext context)
	{
		EditorScale.TestOnlyScale = 2f;

		StatescriptGraph graph = context.OpenNewGraph();
		string nodeId = context.Dock.TestOnlyAddNode("Debug", _debugNodeType);
		StatescriptNode node = graph.Nodes.First(x => x.NodeId == nodeId);
		StatescriptGraphNode visual = context.Dock.TestOnlyNodeVisual(graph, nodeId)!;

		context.Dock.TestOnlyMoveNode(nodeId, new Vector2(200, 80));
		context.Dock.TestOnlySetNodeWidth(graph, nodeId, 600f);
		context.Dock.TestOnlyMoveNode(nodeId, new Vector2(640, 320));
		context.Dock.TestOnlySetNodeWidth(graph, nodeId, 840f);

		node.PositionOffset.Should().Be(new Vector2(320, 160));
		SavedWidth(node).Should().Be(420f);

		UndoRedo history = context.HistoryFor(graph);
		history.Undo();
		history.Undo();

		node.PositionOffset.Should().Be(new Vector2(100, 40), "undo restores the saved position");
		SavedWidth(node).Should().Be(300f, "undo restores the saved width");
		visual.PositionOffset.Should().Be(new Vector2(200, 80), "undo restores what showed");
		visual.CustomMinimumSize.X.Should().Be(600f, "undo restores what showed");

		history.Redo();
		history.Redo();

		node.PositionOffset.Should().Be(new Vector2(320, 160), "redo restores the saved position");
		SavedWidth(node).Should().Be(420f, "redo restores the saved width");
		visual.PositionOffset.Should().Be(new Vector2(640, 320), "redo restores what showed");
		visual.CustomMinimumSize.X.Should().Be(840f, "redo restores what showed");

		context.Dock.CloseCurrentTab();
	}

	/// <summary>
	/// A graph made at 100% opens with its nodes scaled, and looking at it there is not a change to save.
	/// </summary>
	/// <param name="context">The test context.</param>
	[EditorTest]
	public static void Opening_a_graph_at_another_scale_does_not_change_it(EditorTestContext context)
	{
		const string path = "user://forge_editor_tests_scaled.tres";

		StatescriptGraph graph = context.OpenNewGraph();
		graph.TakeOverPath(path);
		string nodeId = context.Dock.TestOnlyAddNode("Debug", _debugNodeType);
		context.Dock.TestOnlyMoveNode(nodeId, new Vector2(RoundingPosition, RoundingPosition));
		context.Dock.TestOnlySetNodeWidth(graph, nodeId, 300f);
		context.Dock.SaveAllOpenGraphs();
		context.Dock.CloseCurrentTab();
		DirAccess.RemoveAbsolute(path);

		EditorScale.TestOnlyScale = RoundingScale;

		context.Dock.OpenGraph(graph);
		StatescriptGraphNode visual = context.Dock.TestOnlyNodeVisual(graph, nodeId)!;

		visual.PositionOffset.X.Should().BeApproximately(RoundingPosition * RoundingScale, 0.01f);
		visual.CustomMinimumSize.X.Should().BeApproximately(300f * RoundingScale, 0.01f);

		context.Dock.SaveAllOpenGraphs();

		FileAccess.FileExists(path).Should().BeFalse("a graph that was only looked at is not written on save-all");

		context.Dock.CloseCurrentTab();
	}

	/// <summary>
	/// A node added at 200% lands on the point the dialog was opened at.
	/// </summary>
	/// <param name="context">The test context.</param>
	[EditorTest]
	public static void A_new_node_lands_where_it_was_asked_for(EditorTestContext context)
	{
		EditorScale.TestOnlyScale = 2f;

		StatescriptGraph graph = context.OpenNewGraph();
		StatescriptAddNodeDialog dialog = context.Dock.TestOnlyOpenAddNodeDialog();
		dialog.ShowAtPosition(new Vector2(600, 400), Vector2I.Zero);

		dialog.TestOnlyType("set variable");
		dialog.TestOnlySubmit();

		StatescriptNode node = graph.Nodes.First(x => x.Title == "Set Variable");

		node.PositionOffset.Should().Be(new Vector2(300, 200));
		context.Dock.TestOnlyNodeVisual(graph, node.NodeId)!.PositionOffset.Should().Be(new Vector2(600, 400));

		context.Dock.CloseCurrentTab();
	}

	/// <summary>
	/// A tab left at 200% comes back at 100% on the same part of the graph. The nodes were saved at 100% but the scroll
	/// offset as it showed, so the graph came back looking elsewhere.
	/// </summary>
	/// <param name="context">The test context.</param>
	[EditorTest]
	public static void A_tab_comes_back_on_the_same_part_of_the_graph(EditorTestContext context)
	{
		const string path = "user://forge_editor_tests_scrolled.tres";

		// The graph edit only scrolls as far as its nodes reach.
		var graph = new StatescriptGraph { StatescriptName = "Scrolled" };
		graph.EnsureEntryNode();
		graph.Nodes[0].PositionOffset = new Vector2(2000, 2000);
		ResourceSaver.Save(graph, path);

		// As at startup, the dock restores into no tabs at all.
		while (context.Dock.CurrentGraph is not null)
		{
			context.Dock.CloseCurrentTab();
		}

		EditorScale.TestOnlyScale = 2f;
		Restore();
		context.Dock.TestOnlyScrollOffset = new Vector2(1800, 600);
		context.Dock.GetViewStates(out Vector2[] scrollOffsets, out float[] zooms);
		context.Dock.CloseCurrentTab();

		EditorScale.TestOnlyScale = 1f;
		Restore(scrollOffsets, zooms);

		context.Dock.TestOnlyScrollOffset.Should().Be(new Vector2(900, 300));

		context.Dock.CloseCurrentTab();

		void Restore(Vector2[]? scrollOffsets = null, float[]? zooms = null)
		{
			context.Dock.RestoreFromPaths([path], activeIndex: 0, scrollOffsets: scrollOffsets, zooms: zooms);

			// The dock scrolls on the frame after the graph opens.
			context.Dock.GetTree().EmitSignal(SceneTree.SignalName.ProcessFrame);
		}
	}

	/// <summary>
	/// Saving at 200% keeps the view, and a copy saved under another name opens on the same part of the graph. Both
	/// kept the scroll offset as it showed, so the next time the graph loaded it was scaled again.
	/// </summary>
	/// <param name="context">The test context.</param>
	[EditorTest]
	public static void Saving_keeps_the_view(EditorTestContext context)
	{
		const string path = "user://forge_editor_tests_saved_view.tres";

		EditorScale.TestOnlyScale = 2f;

		StatescriptGraph graph = context.OpenNewGraph();
		context.Dock.TestOnlyMoveNode(graph.Nodes[0].NodeId, new Vector2(4000, 4000));
		context.Dock.TestOnlyScrollOffset = new Vector2(1800, 600);

		// A graph without a file goes from Save to the Save As dialog.
		context.Dock.TestOnlyPressFileMenu(2);

		graph.ScrollOffset.Should().Be(new Vector2(900, 300), "Save keeps the offset at 100%");

		EditorFileDialog dialog = context.Dock.GetChildren().OfType<EditorFileDialog>().Last();
		dialog.EmitSignal(FileDialog.SignalName.FileSelected, path);
		dialog.Free();

		// The dock scrolls on the frame after the graph opens.
		context.Dock.GetTree().EmitSignal(SceneTree.SignalName.ProcessFrame);

		context.Dock.CurrentGraph!.ResourcePath.Should().Be(path);
		context.Dock.TestOnlyScrollOffset.Should().Be(new Vector2(1800, 600), "the copy opens where the original was");

		context.Dock.CloseCurrentTab();
	}

	private static float SavedWidth(StatescriptNode node)
	{
		return node.CustomData[StatescriptGraphNode.CustomWidthKey].AsSingle();
	}
}
#endif
