// Copyright © Gamesmiths Guild.

#if TOOLS
using System.Linq;
using FluentAssertions;
using Gamesmiths.Forge.Godot.Editor.Statescript;
using Gamesmiths.Forge.Godot.Resources.Statescript;

namespace Gamesmiths.Forge.Godot.Tests.Editor;

/// <summary>
/// Searching the add-node dialog, driven through the dock in a live headless editor.
/// </summary>
internal static class AddNodeDialogTests
{
	/// <summary>
	/// The search selects its best match even when the query skips spaces, has a typo or swaps words, so Enter can
	/// create it.
	/// </summary>
	/// <param name="context">The test context.</param>
	[EditorTest]
	public static void Search_selects_the_best_match(EditorTestContext context)
	{
		context.OpenNewGraph();
		StatescriptAddNodeDialog dialog = context.Dock.TestOnlyOpenAddNodeDialog();

		try
		{
			dialog.TestOnlyType("setvar");
			dialog.TestOnlySelectedText().Should().Be("Set Variable", "spaces skipped in the query still match");

			dialog.TestOnlyType("tiemr");
			dialog.TestOnlySelectedText().Should().Be("Timer", "a typo still matches");

			dialog.TestOnlyType("sight line");
			dialog.TestOnlySelectedText().Should().StartWith("Line Of Sight", "words in any order still match");
		}
		finally
		{
			dialog.Hide();
		}
	}

	/// <summary>
	/// Enter in the search bar adds the selected match to the graph.
	/// </summary>
	/// <param name="context">The test context.</param>
	[EditorTest]
	public static void Enter_adds_the_selected_match(EditorTestContext context)
	{
		StatescriptGraph graph = context.OpenNewGraph();
		StatescriptAddNodeDialog dialog = context.Dock.TestOnlyOpenAddNodeDialog();

		dialog.TestOnlyType("set variable");
		dialog.TestOnlySubmit();

		graph.Nodes.Select(x => x.Title).Should().Contain("Set Variable");
		dialog.Visible.Should().BeFalse("confirming closes the dialog");
	}
}
#endif
