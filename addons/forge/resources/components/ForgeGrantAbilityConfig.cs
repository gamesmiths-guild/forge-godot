// Copyright © Gamesmiths Guild.

using System.Diagnostics;
using Gamesmiths.Forge.Abilities;
using Gamesmiths.Forge.Core;
using Gamesmiths.Forge.Effects.Components;
using Gamesmiths.Forge.Godot.Resources.Abilities;
using Gamesmiths.Forge.Godot.Resources.Magnitudes;
using Godot;

namespace Gamesmiths.Forge.Godot.Resources.Components;

[Tool]
[GlobalClass]
[Icon("uid://dvttxj4o2u2gm")]
public partial class ForgeGrantAbilityConfig : Resource
{
	[Export]
	public ForgeAbilityData? AbilityData { get; set; }

	[Export]
	public ForgeScalableInt AbilityLevel { get; set; } = new(1);

	[Export]
	public AbilityDeactivationPolicy RemovalPolicy { get; set; } = AbilityDeactivationPolicy.CancelImmediately;

	[Export]
	public AbilityDeactivationPolicy InhibitionPolicy { get; set; } = AbilityDeactivationPolicy.CancelImmediately;

	[Export]
	public bool TryActivateOnGrant { get; set; }

	[Export]
	public bool TryActivateOnEnable { get; set; }

	[Export]
	public LevelComparison LevelOverridePolicy { get; set; } = LevelComparison.None;

	public GrantAbilityConfig GetGrantAbilityConfig()
	{
		Debug.Assert(AbilityData is not null, $"{nameof(AbilityData)} reference is missing.");

		return new GrantAbilityConfig(
			AbilityData.GetAbilityData(),
			AbilityLevel.GetScalableInt(),
			RemovalPolicy,
			InhibitionPolicy,
			TryActivateOnGrant,
			TryActivateOnEnable,
			LevelOverridePolicy);
	}
}
