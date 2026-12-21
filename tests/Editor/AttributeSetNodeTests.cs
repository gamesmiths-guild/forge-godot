// Copyright © Gamesmiths Guild.

#if TOOLS
using System.Linq;
using FluentAssertions;
using Gamesmiths.Forge.Godot.Editor.Attributes;
using Gamesmiths.Forge.Godot.Nodes;
using Gamesmiths.Forge.Godot.Resources;
using Gamesmiths.Forge.Godot.Resources.Attributes;
using Godot;

namespace Gamesmiths.Forge.Godot.Tests.Editor;

/// <summary>
/// A <see cref="ForgeAttributeSet"/> node edited in a live headless editor.
/// </summary>
internal static class AttributeSetNodeTests
{
	/// <summary>
	/// Another definition starts without the last one's values, and undoing back to the last one brings them back.
	/// </summary>
	[EditorTest]
	public static void Undoing_a_change_of_definition_brings_its_values_back()
	{
		ForgeAttributeSetDefinition first = Definition("First");
		var set = new ForgeAttributeSet { Definition = first };
		EditorInterface.Singleton.GetBaseControl().AddChild(set);

		try
		{
			set.InitialAttributeValues = new() { ["Health"] = new AttributeValues(80, 0, 150) };
			EditorUndoRedoManager undoRedo = EditorInterface.Singleton.GetEditorUndoRedo();
			undoRedo.CreateAction("Set Definition", customContext: set);
			undoRedo.AddDoProperty(set, nameof(ForgeAttributeSet.Definition), Definition("Second"));
			undoRedo.AddUndoProperty(set, nameof(ForgeAttributeSet.Definition), first);
			undoRedo.CommitAction();

			set.InitialAttributeValues.Should().BeEmpty("the values were the first definition's");

			undoRedo.GetHistoryUndoRedo(undoRedo.GetObjectHistoryId(set)).Undo();

			set.Definition.Should().BeSameAs(first);
			set.InitialAttributeValues.Should().ContainKey("Health").WhoseValue.Default.Should().Be(80);
		}
		finally
		{
			set.Free();
		}
	}

	/// <summary>
	/// A definition that can't build a set shows no attributes, rather than those of the class it replaces.
	/// </summary>
	[EditorTest]
	public static void An_incomplete_definition_shows_no_attributes()
	{
		var withClass = new ForgeAttributeSet
		{
			AttributeSetClass = "CharacterAttributes",
			InitialAttributeValues = [],
		};
		var incomplete = new ForgeAttributeSet
		{
			AttributeSetClass = "CharacterAttributes",
			Definition = Definition(string.Empty),
			InitialAttributeValues = [],
		};

		try
		{
			ShownAttributes(withClass).Should().BePositive("the class has attributes to show");
			ShownAttributes(incomplete).Should().Be(0, "the node builds no set from it");
		}
		finally
		{
			// Inspected nodes cannot be freed while the inspector is still showing them.
			EditorInterface.Singleton.InspectObject(new ForgeTag { Tag = string.Empty });
			withClass.Free();
			incomplete.Free();
		}
	}

	private static int ShownAttributes(ForgeAttributeSet set)
	{
		EditorInterface.Singleton.InspectObject(set);

		return EditorInterface.Singleton.GetInspector()
			.FindChildren("AttributesRoot", owned: false)
			.Single(x => !x.IsQueuedForDeletion())
			.GetChildCount();
	}

	private static ForgeAttributeSetDefinition Definition(string name)
	{
		return new ForgeAttributeSetDefinition
		{
			AttributeSetName = name,
			Attributes = [new ForgeAttributeDefinition { AttributeName = "Health", DefaultValue = 100 }],
		};
	}
}
#endif
