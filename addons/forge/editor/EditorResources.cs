// Copyright © Gamesmiths Guild.

#if TOOLS
using System.Collections.Generic;
using Godot;

namespace Gamesmiths.Forge.Godot.Editor;

/// <summary>
/// Loads the resources the editor reads over and over, and keeps them loaded.
/// </summary>
/// <remarks>
/// Godot aborts when a C# resource that nothing holds is loaded again after the garbage collector has collected its
/// object and before that object's finalizer has run.
/// </remarks>
internal static class EditorResources
{
	private static readonly Dictionary<string, Resource> _kept = [];

	/// <summary>
	/// Loads a resource and keeps it.
	/// </summary>
	/// <typeparam name="T">The type of the resource.</typeparam>
	/// <param name="path">The resource path.</param>
	/// <returns>The resource, or <see langword="null"/> when the path doesn't hold one of that type.</returns>
	public static T? Load<T>(string path)
		where T : Resource
	{
		Resource? resource = ResourceLoader.Load(path);

		if (resource is not null)
		{
			_kept[path] = resource;
		}

		return resource as T;
	}
}
#endif
