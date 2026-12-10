// Copyright © Gamesmiths Guild.

using Gamesmiths.Forge.Abilities;
using Gamesmiths.Forge.Effects;
using Gamesmiths.Forge.Godot.Nodes;
using Gamesmiths.Forge.Godot.Resources;
using Godot;

namespace Gamesmiths.Forge.Godot.Scripting;

/// <summary>
/// The activation a <see cref="Resources.Abilities.GDScriptAbilityBehavior"/> runs for, as GDScript sees it.
/// </summary>
[GlobalClass]
public partial class ForgeAbilityContext : RefCounted
{
	public ForgeEntity? Owner => Context.Owner as ForgeEntity;

	public ForgeEntity? Source => Context.Source as ForgeEntity;

	public ForgeEntity? Target => Context.Target as ForgeEntity;

	public int Level => Context.Level;

	public float Magnitude => Context.Magnitude;

	/// <summary>
	/// Gets the data the ability was activated with, or the payload of the event that triggered it.
	/// </summary>
	public Variant Data { get; init; }

	internal AbilityBehaviorContext Context { get; init; } = null!;

	/// <summary>
	/// Commits the ability's cost and cooldown.
	/// </summary>
	/// <returns><see langword="true"/> if both were committed.</returns>
	public bool CommitAbility()
	{
		return Context.AbilityHandle.TryCommitAbility();
	}

	public bool CommitCost()
	{
		return Context.AbilityHandle.TryCommitCost();
	}

	public bool CommitCooldown()
	{
		return Context.AbilityHandle.TryCommitCooldown();
	}

	/// <summary>
	/// Ends this activation of the ability.
	/// </summary>
	public void End()
	{
		Context.InstanceHandle.End();
	}

	/// <summary>
	/// Applies an effect to <paramref name="target"/> on the ability's behalf, at the ability's level.
	/// </summary>
	/// <param name="effectData">The effect to apply.</param>
	/// <param name="target">The entity to apply it to.</param>
	/// <returns>The active effect, or <see langword="null"/> for an instant effect or one that didn't apply.</returns>
	public ForgeActiveEffect? ApplyEffect(ForgeEffectData effectData, ForgeEntity target)
	{
		return ForgeActiveEffect.From(target.EffectsManager.ApplyEffect(
			new Effect(effectData.GetEffectData(), Context.Ownership, Context.Level)));
	}
}
