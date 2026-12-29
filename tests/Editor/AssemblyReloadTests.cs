// Copyright © Gamesmiths Guild.

#if TOOLS
using System.Linq;
using FluentAssertions;
using Gamesmiths.Forge.Godot.Editor.Statescript.Resolvers;
using Godot;

namespace Gamesmiths.Forge.Godot.Tests.Editor;

/// <summary>
/// What the plugin connects to objects that outlive an assembly reload has to be disconnectable after one. A delegate
/// isn't: it stays connected, and crashes the editor as it closes.
/// </summary>
internal static class AssemblyReloadTests
{
	/// <summary>
	/// The plugin and an open collision mask editor listen to the project settings and to saved resources by method.
	/// </summary>
	[EditorTest]
	public static void Editor_signals_are_not_connected_to_delegates()
	{
		Node root = ((SceneTree)Engine.GetMainLoop()).Root;
		Node plugin = root.FindChildren("*", nameof(EditorPlugin), true, false).Single(x => x is ForgePluginLoader);
		var maskEditor = new CollisionMaskResolverEditor();
		root.AddChild(maskEditor);

		try
		{
			GodotObject settings = ProjectSettings.Singleton;
			StringName settingsChanged = ProjectSettings.SignalName.SettingsChanged;
			StringName resourceSaved = EditorPlugin.SignalName.ResourceSaved;

			DelegatesOn(settings, settingsChanged).Should().Be(0);
			DelegatesOn(plugin, resourceSaved).Should().Be(0);

			ConnectionsTo(settings, settingsChanged, plugin).Should().Be(1);
			ConnectionsTo(settings, settingsChanged, maskEditor).Should().Be(1);
			ConnectionsTo(plugin, resourceSaved, plugin).Should().Be(1);
		}
		finally
		{
			maskEditor.Free();
		}
	}

	// Godot's own C# tools connect a delegate too, from an assembly that never reloads.
	private static int DelegatesOn(GodotObject source, StringName signal)
	{
		return source.GetSignalConnectionList(signal).Count(
			x => x["callable"].AsCallable().Delegate?.Method.Module.Assembly == typeof(ForgePluginLoader).Assembly);
	}

	private static int ConnectionsTo(GodotObject source, StringName signal, GodotObject target)
	{
		return source.GetSignalConnectionList(signal).Count(x => x["callable"].AsCallable().Target == target);
	}
}
#endif
