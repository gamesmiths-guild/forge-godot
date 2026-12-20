// Copyright © Gamesmiths Guild.

#if TOOLS
using Godot;

namespace Gamesmiths.Forge.Godot.Editor.Statescript;

/// <summary>
/// Entry points used by the editor test suite to drive the add-node dialog the way a user would.
/// </summary>
/// <remarks>
/// Like the dock's seams, this is a partial of the shipping dialog that lives under <c>tests/</c>, so it compiles only
/// for this repository's own Debug builds.
/// </remarks>
internal sealed partial class StatescriptAddNodeDialog
{
	/// <summary>
	/// Types into the search bar, as a key press does: the text changes, then the bar emits text_changed.
	/// </summary>
	/// <param name="text">The search text.</param>
	internal void TestOnlyType(string text)
	{
		_searchBar!.Text = text;
		OnSearchTextChanged(text);
	}

	/// <summary>
	/// Presses Enter in the search bar.
	/// </summary>
	internal void TestOnlySubmit()
	{
		_searchBar!.EmitSignal(LineEdit.SignalName.TextSubmitted, _searchBar.Text);
	}

	/// <summary>
	/// Returns the text of the selected tree item.
	/// </summary>
	/// <returns>The selected item's text, or <see langword="null"/> when nothing is selected.</returns>
	internal string? TestOnlySelectedText()
	{
		return _tree?.GetSelected()?.GetText(0);
	}
}
#endif
