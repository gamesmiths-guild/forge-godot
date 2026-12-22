// Copyright © Gamesmiths Guild.

using System.ComponentModel;
using Gamesmiths.Forge.Godot.Resources;
using Gamesmiths.Forge.Godot.Resources.Abilities;
using Gamesmiths.Forge.Godot.Scripting;
using Godot;
using Godot.Collections;

namespace Gamesmiths.Forge.Godot.Nodes;

/// <summary>
/// What GDScript can reach of a <see cref="ForgeEntity"/>: members that take and return only types that cross into
/// GDScript. Tags and attributes are named by their full keys, in any case, such as <c>"CharacterAttributes.Mana"</c>.
/// Entities are passed and returned as a <see cref="ForgeEntity"/>, or as the <see cref="ForgeEntityRef"/> of an entity
/// that is not one.
/// <para>
/// C# code reaches all of this through the entity's managers, typed, so these members are hidden from its code
/// completion.
/// </para>
/// </summary>
public partial class ForgeEntity
{
	/// <summary>
	/// Gets an attribute's current value.
	/// </summary>
	/// <param name="attribute">The attribute's key.</param>
	/// <returns>The value.</returns>
	[EditorBrowsable(EditorBrowsableState.Never)]
	public int GetAttributeValue(string attribute)
	{
		return EntityScripting.GetAttributeValue(this, attribute);
	}

	/// <summary>
	/// Gets an attribute's maximum.
	/// </summary>
	/// <param name="attribute">The attribute's key.</param>
	/// <returns>The maximum.</returns>
	[EditorBrowsable(EditorBrowsableState.Never)]
	public int GetAttributeMax(string attribute)
	{
		return EntityScripting.GetAttributeMax(this, attribute);
	}

	/// <summary>
	/// Gets an attribute's minimum.
	/// </summary>
	/// <param name="attribute">The attribute's key.</param>
	/// <returns>The minimum.</returns>
	[EditorBrowsable(EditorBrowsableState.Never)]
	public int GetAttributeMin(string attribute)
	{
		return EntityScripting.GetAttributeMin(this, attribute);
	}

	/// <summary>
	/// Gets whether the entity has a tag, or one of its children.
	/// </summary>
	/// <param name="tag">The tag.</param>
	/// <returns><see langword="true"/> if it has it.</returns>
	[EditorBrowsable(EditorBrowsableState.Never)]
	public bool HasTag(string tag)
	{
		return EntityScripting.HasTag(this, tag);
	}

	/// <summary>
	/// Gets the entity's tags.
	/// </summary>
	/// <returns>The tags.</returns>
	[EditorBrowsable(EditorBrowsableState.Never)]
	public string[] GetTags()
	{
		return EntityScripting.GetTags(this);
	}

	/// <summary>
	/// Gets whether the entity's input holds an action this tick: the input its ticks run with, which a networked
	/// client predicting the entity and the server read alike.
	/// </summary>
	/// <param name="action">The action's name.</param>
	/// <returns><see langword="true"/> if the action is held; <see langword="false"/> if not, or if the entity has no
	/// input or its input doesn't carry the action.</returns>
	[EditorBrowsable(EditorBrowsableState.Never)]
	public bool IsInputHeld(string action)
	{
		return EntityScripting.IsInputHeld(this, action);
	}

	/// <summary>
	/// Gets whether the entity's input pressed an action since its last tick.
	/// </summary>
	/// <param name="action">The action's name.</param>
	/// <returns><see langword="true"/> if the action was pressed; <see langword="false"/> if not, or if the entity has
	/// no input or its input doesn't carry the action.</returns>
	[EditorBrowsable(EditorBrowsableState.Never)]
	public bool WasInputPressed(string action)
	{
		return EntityScripting.WasInputPressed(this, action);
	}

	/// <summary>
	/// Draws a whole number from the entity's seeded random. A networked client and the server draw the same numbers
	/// for the entity on the same tick, so a predicted script can roll with it.
	/// </summary>
	/// <param name="min">The smallest number it can draw.</param>
	/// <param name="max">The largest number it can draw.</param>
	/// <returns>A number from <paramref name="min"/> to <paramref name="max"/>, both included.</returns>
	[EditorBrowsable(EditorBrowsableState.Never)]
	public int RandomInt(int min, int max)
	{
		return EntityScripting.RandomInt(this, min, max);
	}

	/// <summary>
	/// Draws a number from the entity's seeded random, like <see cref="RandomInt"/>.
	/// </summary>
	/// <param name="min">The smallest number it can draw.</param>
	/// <param name="max">The number it stays below.</param>
	/// <returns>A number from <paramref name="min"/> up to <paramref name="max"/>.</returns>
	[EditorBrowsable(EditorBrowsableState.Never)]
	public float RandomFloat(float min, float max)
	{
		return EntityScripting.RandomFloat(this, min, max);
	}

	/// <summary>
	/// Applies an effect to the entity.
	/// </summary>
	/// <param name="effectData">The effect to apply.</param>
	/// <param name="source">The entity applying it, or <see langword="null"/> for the entity itself.</param>
	/// <returns>The active effect, or <see langword="null"/> for an instant effect or one that didn't apply.</returns>
	[EditorBrowsable(EditorBrowsableState.Never)]
	public ForgeActiveEffect? ApplyEffect(ForgeEffectData effectData, GodotObject? source)
	{
		return EntityScripting.ApplyEffect(this, effectData, source);
	}

	/// <summary>
	/// Gets the effects active on the entity.
	/// </summary>
	/// <returns>The active effects.</returns>
	[EditorBrowsable(EditorBrowsableState.Never)]
	public Array<ForgeActiveEffect> GetActiveEffects()
	{
		return EntityScripting.GetActiveEffects(this);
	}

	/// <summary>
	/// Activates an ability the entity was granted.
	/// </summary>
	/// <param name="abilityData">The ability to activate.</param>
	/// <returns><see langword="true"/> if it was granted and activated.</returns>
	[EditorBrowsable(EditorBrowsableState.Never)]
	public bool TryActivateAbility(ForgeAbilityData abilityData)
	{
		return EntityScripting.TryActivateAbility(this, abilityData);
	}

	/// <summary>
	/// Gets an ability the entity was granted, to activate, cancel or show.
	/// </summary>
	/// <param name="abilityData">The ability.</param>
	/// <returns>The ability, or <see langword="null"/> if the entity was not granted it.</returns>
	[EditorBrowsable(EditorBrowsableState.Never)]
	public ForgeAbilityHandle? GetAbility(ForgeAbilityData abilityData)
	{
		return EntityScripting.GetAbility(this, abilityData);
	}

	/// <summary>
	/// Applies a cue to the entity until it is removed.
	/// </summary>
	/// <param name="cueTag">The cue's tag.</param>
	[EditorBrowsable(EditorBrowsableState.Never)]
	public void ApplyCue(string cueTag)
	{
		EntityScripting.ApplyCue(this, cueTag);
	}

	/// <summary>
	/// Removes a cue applied to the entity.
	/// </summary>
	/// <param name="cueTag">The cue's tag.</param>
	/// <param name="interrupted">Whether the cue was cut short.</param>
	[EditorBrowsable(EditorBrowsableState.Never)]
	public void RemoveCue(string cueTag, bool interrupted)
	{
		EntityScripting.RemoveCue(this, cueTag, interrupted);
	}

	/// <summary>
	/// Plays a cue on the entity once.
	/// </summary>
	/// <param name="cueTag">The cue's tag.</param>
	[EditorBrowsable(EditorBrowsableState.Never)]
	public void ExecuteCue(string cueTag)
	{
		EntityScripting.ExecuteCue(this, cueTag);
	}

	/// <summary>
	/// Raises an event on the entity. Scripted abilities it triggers receive <paramref name="payload"/> as their data.
	/// </summary>
	/// <param name="eventTag">The event's tag.</param>
	/// <param name="source">The entity that caused the event.</param>
	/// <param name="target">The entity the event is about.</param>
	/// <param name="magnitude">The event's magnitude.</param>
	/// <param name="payload">Any value to carry with it, or <see langword="null"/>.</param>
	[EditorBrowsable(EditorBrowsableState.Never)]
	public void RaiseEvent(string eventTag, GodotObject? source, GodotObject? target, float magnitude, Variant payload)
	{
		EntityScripting.RaiseEvent(this, eventTag, source, target, magnitude, payload);
	}

	/// <summary>
	/// Calls <paramref name="handler"/> with <c>(value: int, change: int)</c> whenever <paramref name="attribute"/>
	/// changes its current value.
	/// </summary>
	/// <param name="attribute">The attribute's key.</param>
	/// <param name="handler">What to call: a method, a lambda or a bound callable.</param>
	/// <returns>The subscription, to cancel when it is no longer wanted.</returns>
	[EditorBrowsable(EditorBrowsableState.Never)]
	public ForgeSubscription SubscribeAttribute(string attribute, Variant handler)
	{
		return EntityScripting.SubscribeAttribute(this, attribute, handler);
	}

	/// <summary>
	/// Calls <paramref name="handler"/> with. <code>(source: Object, target: Object, magnitude: float,
	/// payload: Variant) </code> for every event the entity raises that carries <paramref name="eventTag"/>. A payload
	/// raised from C# arrives converted for GDScript, whatever its type.
	/// </summary>
	/// <param name="eventTag">The event's tag.</param>
	/// <param name="handler">What to call: a method, a lambda or a bound callable.</param>
	/// <returns>The subscription, to cancel when it is no longer wanted.</returns>
	[EditorBrowsable(EditorBrowsableState.Never)]
	public ForgeSubscription SubscribeEvent(string eventTag, Variant handler)
	{
		return EntityScripting.SubscribeEvent(this, eventTag, handler);
	}

	/// <summary>
	/// Calls <paramref name="handler"/> with <c>(ability: ForgeAbilityHandle, reasons: PackedStringArray)</c> whenever
	/// one of the entity's abilities fails to activate. The reasons are the names of the
	/// <see cref="Abilities.AbilityActivationFailures"/> that stopped it, such as <c>"Cooldown"</c>.
	/// </summary>
	/// <param name="handler">What to call: a method, a lambda or a bound callable.</param>
	/// <returns>The subscription, to cancel when it is no longer wanted.</returns>
	[EditorBrowsable(EditorBrowsableState.Never)]
	public ForgeSubscription SubscribeAbilityActivationFailed(Variant handler)
	{
		return EntityScripting.SubscribeAbilityActivationFailed(this, handler);
	}
}
