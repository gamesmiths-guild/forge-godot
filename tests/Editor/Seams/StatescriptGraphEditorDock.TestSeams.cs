// Copyright © Gamesmiths Guild.

#if TOOLS
using System;
using System.Linq;
using System.Reflection;
using Gamesmiths.Forge.Godot.Resources.Statescript;
using Godot;
using GodotCollections = Godot.Collections;

namespace Gamesmiths.Forge.Godot.Editor.Statescript;

/// <content>
/// Entry points used by the editor test suite to drive the dock the way a user would.
/// </content>
/// <remarks>
/// <para>
/// These exist so the tests exercise the real recording paths - the same methods the UI signals call - rather than a
/// parallel implementation that could drift from what actually runs. They are intentionally thin: each one forwards to
/// the private handler a signal would have invoked.
/// </para>
/// <para>
/// A seam that does not match the real signal sequence produces a test that passes while the product is broken, or the
/// reverse, so keep each one a faithful replay of what the control emits.
/// </para>
/// <para>
/// This is a partial of the shipping dock but lives under <c>tests/</c>, so it compiles only for this repository's own
/// Debug builds and never reaches an installed copy of the plugin.
/// </para>
/// </remarks>
public partial class StatescriptGraphEditorDock
{
	/// <summary>
	/// Gets where the graph edit is scrolled to.
	/// </summary>
	/// <remarks>
	/// Read-only because an assembly reload restores every settable property, before <c>_graphEdit</c> is back.
	/// </remarks>
	internal Vector2 TestOnlyScrollOffset => _graphEdit!.ScrollOffset;

	/// <summary>
	/// Gets a value indicating whether the variables panel is shown.
	/// </summary>
	internal bool TestOnlyVariablesPanelVisible => _variablePanel!.Visible;

	/// <summary>
	/// Presses the Variables button, which opens or closes the variables panel.
	/// </summary>
	internal void TestOnlyToggleVariablesPanel()
	{
		_variablesToggleButton!.ButtonPressed = !_variablesToggleButton.ButtonPressed;
	}

	/// <summary>
	/// Scrolls the graph edit, as panning does.
	/// </summary>
	/// <param name="offset">The new scroll offset.</param>
	internal void TestOnlyScrollTo(Vector2 offset)
	{
		_graphEdit!.ScrollOffset = offset;
	}

	/// <summary>
	/// Adds a node at the origin, as the add-node dialog does.
	/// </summary>
	/// <param name="title">The node's title.</param>
	/// <param name="runtimeTypeName">The runtime type the node builds.</param>
	/// <returns>The new node's id.</returns>
	internal string TestOnlyAddNode(string title, string runtimeTypeName)
	{
		return AddNodeAtPosition(StatescriptNodeType.Action, title, runtimeTypeName, Vector2.Zero);
	}

	/// <summary>
	/// Deletes the given nodes, as the graph edit's delete request does.
	/// </summary>
	/// <param name="nodeIds">The ids of the nodes to delete.</param>
	internal void TestOnlyDeleteNodes(GodotCollections.Array<StringName> nodeIds)
	{
		OnDeleteNodesRequest(nodeIds);
	}

	/// <summary>
	/// Writes a node configuration value through the same path a Settings control uses.
	/// </summary>
	/// <param name="graph">The graph owning the node.</param>
	/// <param name="nodeId">The node to configure.</param>
	/// <param name="key">The CustomData key.</param>
	/// <param name="value">The value to store.</param>
	internal void TestOnlySetNodeConfig(StatescriptGraph graph, string nodeId, string key, Variant value)
	{
		if (TryGetLiveNodeVisual(graph, nodeId, out StatescriptGraphNode? visual))
		{
			visual.TestOnlySetNodeConfig(key, value);
		}
	}

	/// <summary>
	/// Returns the visual the graph edit shows for a node, for tests that drive its controls directly.
	/// </summary>
	/// <param name="graph">The graph owning the node.</param>
	/// <param name="nodeId">The node whose visual is wanted.</param>
	/// <returns>The live visual, or <see langword="null"/> when the graph is not the one shown.</returns>
	internal StatescriptGraphNode? TestOnlyNodeVisual(StatescriptGraph graph, string nodeId)
	{
		return TryGetLiveNodeVisual(graph, nodeId, out StatescriptGraphNode? visual) ? visual : null;
	}

	/// <summary>
	/// Resizes a node through the same path the resize handle uses.
	/// </summary>
	/// <param name="graph">The graph owning the node.</param>
	/// <param name="nodeId">The node to resize.</param>
	/// <param name="width">The new width.</param>
	internal void TestOnlySetNodeWidth(StatescriptGraph graph, string nodeId, float width)
	{
		if (TryGetLiveNodeVisual(graph, nodeId, out StatescriptGraphNode? visual))
		{
			visual.TestOnlySetWidth(width);
		}
	}

	/// <summary>
	/// Connects two nodes, as the graph edit's connection request does. Ports are the visual port indexes.
	/// </summary>
	/// <param name="fromNodeId">The node the connection leaves.</param>
	/// <param name="fromPort">The visual output port on that node.</param>
	/// <param name="toNodeId">The node the connection enters.</param>
	/// <param name="toPort">The visual input port on that node.</param>
	internal void TestOnlyConnect(string fromNodeId, int fromPort, string toNodeId, int toPort)
	{
		OnConnectionRequest(fromNodeId, fromPort, toNodeId, toPort);
	}

	/// <summary>
	/// Drags a node to a new position, as the graph edit's node move signals do.
	/// </summary>
	/// <param name="nodeId">The node to move.</param>
	/// <param name="position">The node's new position.</param>
	internal void TestOnlyMoveNode(string nodeId, Vector2 position)
	{
		StatescriptGraphNode? visual = FindGraphNodeVisual(nodeId);
		if (visual is null)
		{
			return;
		}

		visual.Selected = true;
		OnBeginNodeMove();
		visual.PositionOffset = position;
		OnEndNodeMove();
	}

	/// <summary>
	/// Picks an entry of the File menu, as the menu's item press does.
	/// </summary>
	/// <param name="id">The menu item id.</param>
	internal void TestOnlyPressFileMenu(long id)
	{
		OnFileMenuIdPressed(id);
	}

	/// <summary>
	/// Picks an entry of the Region menu, as the menu's item press does.
	/// </summary>
	/// <param name="id">The menu item id.</param>
	internal void TestOnlyPressRegionMenu(long id)
	{
		OnRegionMenuIdPressed(id);
	}

	/// <summary>
	/// Drops nodes onto a region's frame, as the graph edit's link-to-frame request does.
	/// </summary>
	/// <param name="nodeIds">The ids of the dropped nodes.</param>
	/// <param name="frame">The frame's name.</param>
	internal void TestOnlyDropOnFrame(GodotCollections.Array nodeIds, StringName frame)
	{
		OnGraphElementsLinkedToFrameRequest(nodeIds, frame);
	}

	/// <summary>
	/// Gets each region frame the graph edit shows, by name, with the nodes attached to it.
	/// </summary>
	/// <returns>The frames.</returns>
	internal GodotCollections.Dictionary<StringName, GodotCollections.Array<StringName>> TestOnlyRegionFrames()
	{
		var frames = new GodotCollections.Dictionary<StringName, GodotCollections.Array<StringName>>();

		foreach (GraphFrame frame in _graphEdit?.GetChildren().OfType<GraphFrame>() ?? [])
		{
			if (!frame.IsQueuedForDeletion())
			{
				frames[frame.Name] = _graphEdit!.GetAttachedNodesOfFrame(frame.Name);
			}
		}

		return frames;
	}

	/// <summary>
	/// Runs the refresh of frames and kind badges a change of the graph schedules for the end of the frame.
	/// </summary>
	internal void TestOnlyRefreshNetworkView()
	{
		RefreshNetworkView();
	}

	/// <summary>
	/// Arranges the nodes, as the graph edit's arrange button does.
	/// </summary>
	internal void TestOnlyArrangeNodes()
	{
		_graphEdit?.ArrangeNodes();
	}

	/// <summary>
	/// Changes a graph variable's initial value in the variables panel, as its value editor does.
	/// </summary>
	/// <param name="variableName">The variable to change.</param>
	/// <param name="value">The new initial value.</param>
	internal void TestOnlySetVariableValue(string variableName, Variant value)
	{
		EnsureVariablesPanelVisible();
		_variablePanel?.TestOnlySetVariableValue(variableName, value);
	}

	/// <summary>
	/// Selects a graph variable in the variables panel, as its name button does.
	/// </summary>
	/// <param name="variableName">The variable to select.</param>
	internal void TestOnlySelectVariable(string variableName)
	{
		EnsureVariablesPanelVisible();
		_variablePanel?.TestOnlySelectVariable(variableName);
	}

	/// <summary>
	/// Removes a graph variable in the variables panel, as its remove button does.
	/// </summary>
	/// <param name="variableName">The variable to remove.</param>
	internal void TestOnlyRemoveVariable(string variableName)
	{
		EnsureVariablesPanelVisible();
		_variablePanel?.TestOnlyRemoveVariable(variableName);
	}

	/// <summary>
	/// Goes through an assembly reload's steps on the dock: serialize, deserialize, then the tab restore the reload
	/// defers to the next frame, run at once. What the dock serialized comes back only when Godot can store its type,
	/// which is when the field has a name in <see cref="PropertyName"/>.
	/// </summary>
	internal void TestOnlyReload()
	{
		_variablePanel!.OnBeforeSerialize();
		OnBeforeSerialize();

		foreach (FieldInfo field in GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic))
		{
			if (field.Name.StartsWith("_serialized", StringComparison.Ordinal)
				&& typeof(PropertyName).GetField(field.Name) is null)
			{
				field.SetValue(this, null);
			}
		}

		_variablePanel.OnAfterDeserialize();
		OnAfterDeserialize();
		RestoreTabs();
	}

	/// <summary>
	/// Presses the Add Node button, which opens the add-node dialog.
	/// </summary>
	/// <returns>The dialog it opened.</returns>
	internal StatescriptAddNodeDialog TestOnlyOpenAddNodeDialog()
	{
		OnAddNodeButtonPressed();
		return _addNodeDialog!;
	}

	/// <summary>
	/// Returns the open graph whose node visuals the graph edit is showing, regardless of which tab is selected.
	/// </summary>
	/// <returns>The displayed graph, or <see langword="null"/> when nothing is shown.</returns>
	internal StatescriptGraph? TestOnlyDisplayedGraph()
	{
		StatescriptGraphNode? visual = _graphEdit?.GetChildren().OfType<StatescriptGraphNode>().FirstOrDefault();
		if (visual?.NodeResource is null)
		{
			return null;
		}

		return _openTabs.Select(x => x.GraphResource).FirstOrDefault(x => x.Nodes.Contains(visual.NodeResource));
	}
}
#endif
