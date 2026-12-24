// Copyright © Gamesmiths Guild.

#if TOOLS
using Godot;

namespace Gamesmiths.Forge.Godot.Editor;

/// <summary>
/// Converts sizes between a 100% display and the editor's display scale.
/// </summary>
/// <remarks>
/// Fonts, icons and theme margins already follow the scale. A size set from code doesn't, and neither does a node's
/// position in a graph, which is saved for a 100% display so the graph looks the same on every screen.
/// </remarks>
internal static partial class EditorScale
{
	/// <summary>
	/// Scales a size up to the editor's display scale.
	/// </summary>
	/// <param name="size">The size on a 100% display.</param>
	/// <returns>The size in the editor.</returns>
	public static int Apply(int size)
	{
		return Mathf.RoundToInt(size * GetScale());
	}

	/// <inheritdoc cref="Apply(int)"/>
	public static float Apply(float size)
	{
		return size * GetScale();
	}

	/// <inheritdoc cref="Apply(int)"/>
	public static Vector2 Apply(Vector2 size)
	{
		return size * GetScale();
	}

	/// <inheritdoc cref="Apply(int)"/>
	public static Vector2I Apply(Vector2I size)
	{
		return new Vector2I(Apply(size.X), Apply(size.Y));
	}

	/// <summary>
	/// Scales a size in the editor back to a 100% display.
	/// </summary>
	/// <param name="size">The size in the editor.</param>
	/// <returns>The size on a 100% display.</returns>
	public static float Remove(float size)
	{
		return size / GetScale();
	}

	/// <inheritdoc cref="Remove(float)"/>
	public static Vector2 Remove(Vector2 size)
	{
		return size / GetScale();
	}

	// The editor only reads its scale as it starts, so the tests replace it to run at another one.
	static partial void TestOnlyReplaceScale(ref float scale);

	private static float GetScale()
	{
		float scale = EditorInterface.Singleton.GetEditorScale();
		TestOnlyReplaceScale(ref scale);
		return scale;
	}
}
#endif
