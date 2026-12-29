// Copyright © Gamesmiths Guild.

using Gamesmiths.Forge.Abilities;
using Gamesmiths.Forge.Effects;
using Gamesmiths.Forge.Godot.Resources;
using Godot;

namespace Gamesmiths.Forge.Godot.Scripting;

/// <summary>
/// The activation a <see cref="Resources.Abilities.GDScriptAbilityBehavior"/> runs for, as GDScript sees it.
/// </summary>
[GlobalClass]
[Icon("uid://dyh7auj2blvkl")]
public partial class ForgeAbilityContext : RefCounted
{
	public GodotObject? Owner => ScriptValues.ToObject(Context.Owner);

	public GodotObject? Source => ScriptValues.ToObject(Context.Source);

	public GodotObject? Target => ScriptValues.ToObject(Context.Target);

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
	public ForgeActiveEffect? ApplyEffect(ForgeEffectData effectData, GodotObject target)
	{
		return ForgeActiveEffect.From(
			ScriptValues.ToEntity(target)!.EffectsManager.ApplyEffect(CreateEffect(effectData).Effect));
	}

	/// <summary>
	/// Makes an effect with the ability's owner, source and level, to set up and apply from GDScript.
	/// </summary>
	/// <param name="effectData">The effect's data.</param>
	/// <returns>The effect.</returns>
	public ForgeEffectSpec CreateEffect(ForgeEffectData effectData)
	{
		return new ForgeEffectSpec
		{
			Effect = new Effect(effectData.GetEffectData(), Context.Ownership, Context.Level),
		};
	}
}
