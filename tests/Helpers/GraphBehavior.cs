// Copyright © Gamesmiths Guild.

using Gamesmiths.Forge.Abilities;
using Gamesmiths.Forge.Godot.Resources.Abilities;
using Gamesmiths.Forge.Statescript;

namespace Gamesmiths.Forge.Godot.Tests.Helpers;

// A behavior resource for a graph built in code.
internal sealed partial class GraphBehavior : ForgeAbilityBehavior
{
	public required Graph Graph { get; init; }

	public override IAbilityBehavior GetBehavior()
	{
		return new GraphAbilityBehavior(Graph);
	}
}
