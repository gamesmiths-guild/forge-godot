// Copyright © Gamesmiths Guild.

using Gamesmiths.Forge.Abilities;
using Gamesmiths.Forge.Core;
using Godot;

namespace Gamesmiths.Forge.Godot.Scripting;

/// <summary>
/// An ability granted to an entity, as GDScript holds it.
/// </summary>
[GlobalClass]
public partial class ForgeAbilityHandle : RefCounted
{
	public bool IsActive => Handle.IsActive;

	internal AbilityHandle Handle { get; init; } = null!;

	/// <summary>
	/// Activates the ability.
	/// </summary>
	/// <param name="target">The ability's target, or <see langword="null"/>.</param>
	/// <param name="data">Data for the ability's behavior to read, or <see langword="null"/>.</param>
	/// <returns><see langword="true"/> if it activated.</returns>
	public bool TryActivate(GodotObject? target, Variant data)
	{
		IForgeEntity? entity = ScriptValues.ToEntity(target);
		return data.VariantType == Variant.Type.Nil
			? Handle.TryActivate(out _, entity)
			: Handle.TryActivate(data, out _, entity);
	}

	public void Cancel()
	{
		Handle.Cancel();
	}

	/// <summary>
	/// Gets the full length of the ability's first cooldown.
	/// </summary>
	/// <returns>The length in seconds, or 0 when the ability has no cooldown.</returns>
	public float GetCooldownDuration()
	{
		CooldownData[]? cooldowns = Handle.GetCooldownData();
		return cooldowns is { Length: > 0 } ? cooldowns[0].TotalTime : 0;
	}

	/// <summary>
	/// Gets what is left of the ability's first cooldown.
	/// </summary>
	/// <returns>The time left in seconds, or 0 when it is not cooling down.</returns>
	public float GetCooldownRemaining()
	{
		CooldownData[]? cooldowns = Handle.GetCooldownData();
		return cooldowns is { Length: > 0 } ? cooldowns[0].RemainingTime : 0;
	}

	/// <summary>
	/// Gets the ability's first cost.
	/// </summary>
	/// <returns>The change it makes to its attribute, negative for a spend, or 0 when the ability costs nothing.
	/// </returns>
	public int GetCost()
	{
		CostData[]? costs = Handle.GetCostData();
		return costs is { Length: > 0 } ? costs[0].Cost : 0;
	}
}
