// Copyright © Gamesmiths Guild.

#if TOOLS
using Gamesmiths.Forge.Godot.Resources.Statescript;
using Godot;

namespace Gamesmiths.Forge.Godot.Editor.Statescript;

/// <content>
/// Entry points used by the editor test suite to drive a node visual the way its controls do.
/// </content>
/// <remarks>
/// A partial of the shipping node visual, kept under <c>tests/</c> so it compiles only for this repository's own Debug
/// builds and never reaches an installed copy of the plugin.
/// </remarks>
public partial class StatescriptGraphNode
{
	/// <summary>
	/// Returns whether the node is lit up for using the selected variable.
	/// </summary>
	/// <returns><see langword="true"/> while the node is highlighted.</returns>
	internal bool TestOnlyIsHighlighted()
	{
		return _isHighlighted;
	}

	/// <summary>
	/// Applies a node configuration value through the recording path a Settings control uses.
	/// </summary>
	/// <param name="key">The CustomData key.</param>
	/// <param name="value">The value to store.</param>
	internal void TestOnlySetNodeConfig(string key, Variant value)
	{
		SetNodeConfigWithUndo(key, value, $"Change {key}", rebuildOnChange: false);
	}

	/// <summary>
	/// Applies a width change through the recording path the resize handle uses.
	/// </summary>
	/// <remarks>
	/// Emits both halves of a real drag: <c>ResizeRequest</c> applies and persists the width, <c>ResizeEnd</c> records
	/// the step. Sending only the second would record an action whose "before" state was never written.
	/// </remarks>
	/// <param name="width">The new width.</param>
	internal void TestOnlySetWidth(float width)
	{
		_widthBeforeResize = CustomMinimumSize.X;
		OnResizeRequest(new Vector2(width, 0));
		OnResizeEnd(new Vector2(width, 0));
	}

	/// <summary>
	/// Right-clicks an input row, as the mouse does: the row emits gui_input with a right-button press.
	/// </summary>
	/// <param name="index">The input slot.</param>
	/// <returns>The context menu the click opened.</returns>
	internal PopupMenu TestOnlyRightClickInput(int index)
	{
		FoldableContainer foldable =
			_inputPropertyFoldables[new PropertySlotKey(StatescriptPropertyDirection.Input, index)].Foldable;

		foldable.EmitSignal(
			Control.SignalName.GuiInput,
			new InputEventMouseButton { ButtonIndex = MouseButton.Right, Pressed = true });

		return foldable.GetNode<PopupMenu>(InputContextMenuName);
	}

	/// <summary>
	/// Right-clicks an input row and picks Copy Value or Paste Value from its menu.
	/// </summary>
	/// <param name="index">The input slot.</param>
	/// <param name="paste"><see langword="true"/> for Paste Value, <see langword="false"/> for Copy Value.</param>
	internal void TestOnlyPickInputMenu(int index, bool paste)
	{
		PopupMenu menu = TestOnlyRightClickInput(index);
		menu.EmitSignal(PopupMenu.SignalName.IdPressed, paste ? PasteValueId : CopyValueId);
		menu.Hide();
	}

	/// <summary>
	/// Returns whether an input row's Paste Value item is enabled.
	/// </summary>
	/// <param name="index">The input slot.</param>
	/// <returns><see langword="true"/> when the clipboard can be pasted into the slot.</returns>
	internal bool TestOnlyCanPasteInput(int index)
	{
		PopupMenu menu = TestOnlyRightClickInput(index);
		bool enabled = !menu.IsItemDisabled(menu.GetItemIndex(PasteValueId));
		menu.Hide();
		return enabled;
	}
}
#endif
