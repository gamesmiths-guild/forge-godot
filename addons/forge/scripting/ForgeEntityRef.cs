// Copyright © Gamesmiths Guild.

using System.Runtime.CompilerServices;
using Gamesmiths.Forge.Core;
using Gamesmiths.Forge.Godot.Nodes;
using Gamesmiths.Forge.Godot.Resources;
using Gamesmiths.Forge.Godot.Resources.Abilities;
using Godot;
using Godot.Collections;

namespace Gamesmiths.Forge.Godot.Scripting;

/// <summary>
/// An entity that is not a <see cref="ForgeEntity"/> node, such as a C# node that implements
/// <see cref="IForgeEntity"/> itself, as GDScript sees it. It has the same members as a <see cref="ForgeEntity"/>, and
/// GDScript gets the same one for the same entity, so two can be compared with <c>==</c>.
/// </summary>
[GlobalClass]
[Icon("uid://cu6ncpuumjo20")]
public partial class ForgeEntityRef : RefCounted
{
	private static readonly ConditionalWeakTable<IForgeEntity, ForgeEntityRef> _refs = [];

	/// <summary>
	/// Gets the entity's node, or <see langword="null"/> if it is not a node.
	/// </summary>
	public Node? Node => Entity as Node;

	internal IForgeEntity Entity { get; private init; } = null!;

	/// <inheritdoc cref="ForgeEntity.GetAttributeValue"/>
	public int GetAttributeValue(string attribute)
	{
		return EntityScripting.GetAttributeValue(Entity, attribute);
	}

	/// <inheritdoc cref="ForgeEntity.GetAttributeMax"/>
	public int GetAttributeMax(string attribute)
	{
		return EntityScripting.GetAttributeMax(Entity, attribute);
	}

	/// <inheritdoc cref="ForgeEntity.GetAttributeMin"/>
	public int GetAttributeMin(string attribute)
	{
		return EntityScripting.GetAttributeMin(Entity, attribute);
	}

	/// <inheritdoc cref="ForgeEntity.HasTag"/>
	public bool HasTag(string tag)
	{
		return EntityScripting.HasTag(Entity, tag);
	}

	/// <inheritdoc cref="ForgeEntity.GetTags"/>
	public string[] GetTags()
	{
		return EntityScripting.GetTags(Entity);
	}

	/// <inheritdoc cref="ForgeEntity.IsInputHeld"/>
	public bool IsInputHeld(string action)
	{
		return EntityScripting.IsInputHeld(Entity, action);
	}

	/// <inheritdoc cref="ForgeEntity.WasInputPressed"/>
	public bool WasInputPressed(string action)
	{
		return EntityScripting.WasInputPressed(Entity, action);
	}

	/// <inheritdoc cref="ForgeEntity.RandomInt"/>
	public int RandomInt(int min, int max)
	{
		return EntityScripting.RandomInt(Entity, min, max);
	}

	/// <inheritdoc cref="ForgeEntity.RandomFloat"/>
	public float RandomFloat(float min, float max)
	{
		return EntityScripting.RandomFloat(Entity, min, max);
	}

	/// <inheritdoc cref="ForgeEntity.ApplyEffect"/>
	public ForgeActiveEffect? ApplyEffect(ForgeEffectData effectData, GodotObject? source)
	{
		return EntityScripting.ApplyEffect(Entity, effectData, source);
	}

	/// <inheritdoc cref="ForgeEntity.GetActiveEffects"/>
	public Array<ForgeActiveEffect> GetActiveEffects()
	{
		return EntityScripting.GetActiveEffects(Entity);
	}

	/// <inheritdoc cref="ForgeEntity.TryActivateAbility"/>
	public bool TryActivateAbility(ForgeAbilityData abilityData)
	{
		return EntityScripting.TryActivateAbility(Entity, abilityData);
	}

	/// <inheritdoc cref="ForgeEntity.GetAbility"/>
	public ForgeAbilityHandle? GetAbility(ForgeAbilityData abilityData)
	{
		return EntityScripting.GetAbility(Entity, abilityData);
	}

	/// <inheritdoc cref="ForgeEntity.ApplyCue"/>
	public void ApplyCue(string cueTag)
	{
		EntityScripting.ApplyCue(Entity, cueTag);
	}

	/// <inheritdoc cref="ForgeEntity.RemoveCue"/>
	public void RemoveCue(string cueTag, bool interrupted)
	{
		EntityScripting.RemoveCue(Entity, cueTag, interrupted);
	}

	/// <inheritdoc cref="ForgeEntity.ExecuteCue"/>
	public void ExecuteCue(string cueTag)
	{
		EntityScripting.ExecuteCue(Entity, cueTag);
	}

	/// <inheritdoc cref="ForgeEntity.RaiseEvent"/>
	public void RaiseEvent(string eventTag, GodotObject? source, GodotObject? target, float magnitude, Variant payload)
	{
		EntityScripting.RaiseEvent(Entity, eventTag, source, target, magnitude, payload);
	}

	/// <inheritdoc cref="ForgeEntity.SubscribeAttribute"/>
	public ForgeSubscription SubscribeAttribute(string attribute, Variant handler)
	{
		return EntityScripting.SubscribeAttribute(Entity, attribute, handler);
	}

	/// <inheritdoc cref="ForgeEntity.SubscribeEvent"/>
	public ForgeSubscription SubscribeEvent(string eventTag, Variant handler)
	{
		return EntityScripting.SubscribeEvent(Entity, eventTag, handler);
	}

	/// <inheritdoc cref="ForgeEntity.SubscribeAbilityActivationFailed"/>
	public ForgeSubscription SubscribeAbilityActivationFailed(Variant handler)
	{
		return EntityScripting.SubscribeAbilityActivationFailed(Entity, handler);
	}

	internal static ForgeEntityRef For(IForgeEntity entity)
	{
		return _refs.GetValue(entity, x => new ForgeEntityRef { Entity = x });
	}
}
