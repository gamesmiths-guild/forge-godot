// Copyright © Gamesmiths Guild.

using Gamesmiths.Forge.Effects;
using Gamesmiths.Forge.Godot.Core;
using Gamesmiths.Forge.Godot.Nodes;
using Gamesmiths.Forge.Tags;
using Godot;

namespace Gamesmiths.Forge.Godot.Scripting;

/// <summary>
/// An effect ready to apply, with its owner, source and level settled, as GDScript holds it. One spec can be applied
/// to any number of entities.
/// </summary>
[GlobalClass]
public partial class ForgeEffectSpec : RefCounted
{
	public ForgeEntity? Owner => Effect.Ownership.Owner as ForgeEntity;

	public ForgeEntity? Source => Effect.Ownership.Source as ForgeEntity;

	public int Level => Effect.Level;

	internal Effect Effect { get; init; } = null!;

	public void SetSetByCallerMagnitude(string tag, float magnitude)
	{
		Effect.SetSetByCallerMagnitude(Tag.RequestTag(ForgeManagers.Instance.TagsManager, tag), magnitude);
	}

	/// <summary>
	/// Applies the effect to <paramref name="target"/>.
	/// </summary>
	/// <param name="target">The entity to apply it to.</param>
	/// <param name="contextData">Data for the effect's executions and calculators to read, or <see langword="null"/>.
	/// </param>
	/// <returns>The active effect, or <see langword="null"/> for an instant effect or one that didn't apply.</returns>
	public ForgeActiveEffect? ApplyTo(ForgeEntity target, Variant contextData)
	{
		return ForgeActiveEffect.From(contextData.VariantType == Variant.Type.Nil
			? target.EffectsManager.ApplyEffect(Effect)
			: target.EffectsManager.ApplyEffect(Effect, contextData));
	}
}
