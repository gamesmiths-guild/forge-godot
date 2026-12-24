// Copyright © Gamesmiths Guild.

using Gamesmiths.Forge.Core;
using Gamesmiths.Forge.Effects;
using Gamesmiths.Forge.Godot.Core;
using Gamesmiths.Forge.Tags;
using Godot;

namespace Gamesmiths.Forge.Godot.Scripting;

/// <summary>
/// An effect ready to apply, with its owner, source and level settled, as GDScript holds it. One spec can be applied
/// to any number of entities.
/// </summary>
[GlobalClass]
[Icon("uid://obsk7rrtq1xd")]
public partial class ForgeEffectSpec : RefCounted
{
	public GodotObject? Owner => ScriptValues.ToObject(Effect.Ownership.Owner);

	public GodotObject? Source => ScriptValues.ToObject(Effect.Ownership.Source);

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
	/// A <c>bool</c>, <c>int</c>, <c>float</c>, <c>String</c>, <c>Vector2</c> or <c>Vector3</c> is applied as its C#
	/// type, so C# reads it as <see cref="bool"/>, <see cref="int"/>, <see cref="float"/> and so on. Anything else is
	/// applied as a <see cref="Variant"/>.</param>
	/// <returns>The active effect, or <see langword="null"/> for an instant effect or one that didn't apply.</returns>
	public ForgeActiveEffect? ApplyTo(GodotObject target, Variant contextData)
	{
		IForgeEntity entity = ScriptValues.ToEntity(target)!;
		EffectsManager effects = entity.EffectsManager;

		return ForgeActiveEffect.From(contextData.VariantType switch
		{
			Variant.Type.Nil => effects.ApplyEffect(Effect),
			Variant.Type.Bool => effects.ApplyEffect(Effect, contextData.AsBool()),
			Variant.Type.Int => effects.ApplyEffect(Effect, contextData.AsInt32()),
			Variant.Type.Float => effects.ApplyEffect(Effect, contextData.AsSingle()),
			Variant.Type.String => effects.ApplyEffect(Effect, contextData.AsString()),
			Variant.Type.Vector2 => effects.ApplyEffect(Effect, contextData.AsVector2()),
			Variant.Type.Vector3 => effects.ApplyEffect(Effect, contextData.AsVector3()),
			_ => effects.ApplyEffect(Effect, contextData),
		});
	}
}
