// Copyright © Gamesmiths Guild.

#if TOOLS
using System.Linq;

namespace Gamesmiths.Forge.Godot.Editor.Tags;

/// <content>
/// Entry points used by the editor test suite to pick tags the way the tree's check boxes do.
/// </content>
/// <remarks>
/// A partial of the shipping control, kept under <c>tests/</c> so it compiles only for this repository's own Debug
/// builds and never reaches an installed copy of the plugin.
/// </remarks>
public partial class TagContainerSelectionControl
{
	/// <summary>
	/// Clicks a tag's check box.
	/// </summary>
	/// <param name="tag">The tag to pick or drop.</param>
	internal void TestOnlyClickTag(string tag)
	{
		_tree!.EmitSignal(
			global::Godot.Tree.SignalName.ButtonClicked,
			_treeItemToTag.Single(x => x.Value == tag).Key,
			0,
			0,
			1);
	}
}
#endif
