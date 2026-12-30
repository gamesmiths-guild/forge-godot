// Copyright © Gamesmiths Guild.

#if TOOLS
using FluentAssertions;
using Gamesmiths.Forge.Godot.Resources.Statescript;
using Godot;

namespace Gamesmiths.Forge.Godot.Tests.Editor;

/// <summary>
/// Restoring the tabs of an earlier session in the Statescript graph editor, driven through the dock in a live headless
/// editor.
/// </summary>
internal static class TabRestoringTests
{
	/// <summary>
	/// A saved tab whose file is gone is skipped without disturbing the others. The saved states line up with the saved
	/// paths, but were read by restored tab, so a missing file shifted every later tab onto its predecessor's state.
	/// </summary>
	/// <param name="context">The test context.</param>
	[EditorTest]
	public static void Restoring_past_a_missing_file_keeps_each_tab_state(EditorTestContext context)
	{
		const string firstPath = "user://forge_editor_tests_restore_first.tres";
		const string secondPath = "user://forge_editor_tests_restore_second.tres";
		ResourceSaver.Save(new StatescriptGraph { StatescriptName = "First" }, firstPath);
		ResourceSaver.Save(new StatescriptGraph { StatescriptName = "Second" }, secondPath);

		// As at startup, the dock restores into no tabs at all.
		while (context.Dock.CurrentGraph is not null)
		{
			context.Dock.CloseCurrentTab();
		}

		context.Dock.RestoreFromPaths(
			["user://forge_editor_tests_restore_missing.tres", firstPath, secondPath],
			activeIndex: 2,
			variablesStates: [true, false, true]);

		context.Dock.CurrentGraph!.ResourcePath.Should().Be(secondPath, "the second graph was the active tab");
		context.Dock.GetVariablesPanelStates()[0].Should().BeFalse("the first graph had its variables panel closed");

		context.Dock.CloseCurrentTab();
		context.Dock.CloseCurrentTab();
	}

	/// <summary>
	/// Each tab has its variables panel open or closed on its own, through a restart, an assembly reload and switching
	/// between tabs.
	/// </summary>
	/// <param name="context">The test context.</param>
	[EditorTest]
	public static void Each_tab_keeps_its_variables_panel(EditorTestContext context)
	{
		const string openPath = "user://forge_editor_tests_panel_open.tres";
		const string closedPath = "user://forge_editor_tests_panel_closed.tres";
		ResourceSaver.Save(new StatescriptGraph { StatescriptName = "Open" }, openPath);
		ResourceSaver.Save(new StatescriptGraph { StatescriptName = "Closed" }, closedPath);

		context.Dock.RestoreFromPaths([openPath, closedPath], activeIndex: 1, variablesStates: [true, false]);

		context.Dock.TestOnlyVariablesPanelVisible.Should().BeFalse("it was closed in the active tab");

		context.Dock.TestOnlyReload();

		context.Dock.TestOnlyVariablesPanelVisible.Should().BeFalse("a reload changes nothing");

		context.Dock.OpenGraph(ResourceLoader.Load<StatescriptGraph>(openPath));

		context.Dock.TestOnlyVariablesPanelVisible.Should().BeTrue("it was open in this tab");

		context.Dock.OpenGraph(ResourceLoader.Load<StatescriptGraph>(closedPath));

		context.Dock.TestOnlyVariablesPanelVisible.Should().BeFalse("opening it in one tab opens it in no other");

		context.Dock.CloseCurrentTab();
		context.Dock.CloseCurrentTab();
	}

	/// <summary>
	/// The first graph opens with its variables panel open, and a later one like the tab it's opened from.
	/// </summary>
	/// <param name="context">The test context.</param>
	[EditorTest]
	public static void A_new_tab_takes_the_variables_panel_of_the_current_one(EditorTestContext context)
	{
		while (context.Dock.CurrentGraph is not null)
		{
			context.Dock.CloseCurrentTab();
		}

		context.OpenNewGraph();

		context.Dock.TestOnlyVariablesPanelVisible.Should().BeTrue("no other tab is open");

		context.Dock.TestOnlyToggleVariablesPanel();
		context.OpenNewGraph();

		context.Dock.TestOnlyVariablesPanelVisible.Should().BeFalse("it was closed in the current tab");

		context.Dock.CloseCurrentTab();
		context.Dock.CloseCurrentTab();
	}
}
#endif
