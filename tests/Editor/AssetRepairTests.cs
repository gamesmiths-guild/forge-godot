// Copyright © Gamesmiths Guild.

#if TOOLS
using FluentAssertions;
using Gamesmiths.Forge.Godot.Editor;
using Gamesmiths.Forge.Godot.Resources.Statescript.Resolvers;
using Godot;

namespace Gamesmiths.Forge.Godot.Tests.Editor;

/// <summary>
/// The repair that strips the tags no source declares any more.
/// </summary>
internal static class AssetRepairTests
{
	/// <summary>
	/// An effect's SetByCaller tags pair with their magnitudes by position, so an unregistered one is emptied instead
	/// of removed, which would move every magnitude after it to another tag.
	/// </summary>
	[EditorTest]
	public static void Caller_magnitudes_keep_their_tags()
	{
		const string path = "user://forge_editor_tests_repair.tres";

		ResourceSaver.Save(
			new EffectResolverResource
			{
				SetByCallerTags = ["not.registered", "set_by_caller.damage"],
				SetByCallerMagnitudes = [new AbilityLevelResolverResource(), new AbilityMagnitudeResolverResource()],
			},
			path)
			.Should().Be(Error.Ok);

		AssetRepairTool.TestOnlyRepair(path);

		ResourceLoader.Load<EffectResolverResource>(path, cacheMode: ResourceLoader.CacheMode.Ignore)
			.SetByCallerTags.Should().Equal(string.Empty, "set_by_caller.damage");

		DirAccess.RemoveAbsolute(path);
	}
}
#endif
