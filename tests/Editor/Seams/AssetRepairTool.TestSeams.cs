// Copyright © Gamesmiths Guild.

#if TOOLS
using Gamesmiths.Forge.Godot.Editor.Tags;

namespace Gamesmiths.Forge.Godot.Editor;

/// <content>
/// Lets the editor test suite repair one asset, where the tool itself goes through the whole project.
/// </content>
/// <remarks>
/// Like the dock's seams, this is a partial of the shipping class that lives under <c>tests/</c>, so it compiles only
/// for this repository's own Debug builds.
/// </remarks>
public partial class AssetRepairTool
{
	/// <summary>
	/// Strips the unregistered tags from a single asset.
	/// </summary>
	/// <param name="assetPath">The asset to repair.</param>
	internal static void TestOnlyRepair(string assetPath)
	{
		ProcessAsset(assetPath, ForgeTagsRegistry.MergedTags, BuildDescriptors(), applyChanges: true, []);
	}
}
#endif
