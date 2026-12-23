// Copyright © Gamesmiths Guild.

#if TOOLS
namespace Gamesmiths.Forge.Godot.Editor;

/// <summary>
/// Lets the editor test suite run at another display scale, which the editor itself only reads as it starts.
/// </summary>
/// <remarks>
/// Like the dock's seams, this is a partial of the shipping class that lives under <c>tests/</c>, so it compiles only
/// for this repository's own Debug builds.
/// </remarks>
internal static partial class EditorScale
{
	/// <summary>
	/// Gets or sets the scale to use instead of the editor's. Outside a test run it's <see langword="null"/>, and the
	/// editor's is used.
	/// </summary>
	internal static float? TestOnlyScale { get; set; }

	static partial void TestOnlyReplaceScale(ref float scale)
	{
		scale = TestOnlyScale ?? scale;
	}
}
#endif
