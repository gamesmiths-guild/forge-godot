// Copyright © Gamesmiths Guild.

using System.Linq;
using Gamesmiths.Forge.Abilities;
using Gamesmiths.Forge.Attributes;
using Gamesmiths.Forge.Effects;
using Gamesmiths.Forge.Events;
using Gamesmiths.Forge.Godot.Core;
using Gamesmiths.Forge.Godot.Resources;
using Gamesmiths.Forge.Godot.Resources.Abilities;
using Gamesmiths.Forge.Godot.Scripting;
using Gamesmiths.Forge.Tags;
using Godot;

namespace Gamesmiths.Forge.Godot.Nodes;

/// <summary>
/// What GDScript can reach of a <see cref="ForgeEntity"/>: members that take and return only types that cross into
/// GDScript. Tags and attributes are named by their full keys, in any case, such as <c>"CharacterAttributes.Mana"</c>.
/// </summary>
public partial class ForgeEntity
{
	public int GetAttributeValue(string attribute)
	{
		return Attributes[attribute].CurrentValue;
	}

	public int GetAttributeMax(string attribute)
	{
		return Attributes[attribute].Max;
	}

	public int GetAttributeMin(string attribute)
	{
		return Attributes[attribute].Min;
	}

	public bool HasTag(string tag)
	{
		return Tags.AllTags.HasTag(RequestTag(tag));
	}

	public string[] GetTags()
	{
		return [.. Tags.AllTags.Select(x => x.ToString())];
	}

	/// <summary>
	/// Gets whether the entity's input holds an action this tick: the input its ticks run with, which a networked
	/// client predicting the entity and the server read alike.
	/// </summary>
	/// <param name="action">The action's name.</param>
	/// <returns><see langword="true"/> if the action is held; <see langword="false"/> if not, or if the entity has no
	/// input or its input doesn't carry the action.</returns>
	public bool IsInputHeld(string action)
	{
		return Input?.IsHeld(action) == true;
	}

	/// <summary>
	/// Gets whether the entity's input pressed an action since its last tick.
	/// </summary>
	/// <param name="action">The action's name.</param>
	/// <returns><see langword="true"/> if the action was pressed; <see langword="false"/> if not, or if the entity has
	/// no input or its input doesn't carry the action.</returns>
	public bool WasInputPressed(string action)
	{
		return Input?.WasPressed(action) == true;
	}

	/// <summary>
	/// Applies an effect to the entity.
	/// </summary>
	/// <param name="effectData">The effect to apply.</param>
	/// <param name="source">The entity applying it, or <see langword="null"/> for the entity itself.</param>
	/// <returns>The active effect, or <see langword="null"/> for an instant effect or one that didn't apply.</returns>
	public ForgeActiveEffect? ApplyEffect(ForgeEffectData effectData, ForgeEntity? source)
	{
		ForgeEntity owner = source ?? this;
		return ForgeActiveEffect.From(
			EffectsManager.ApplyEffect(new Effect(effectData.GetEffectData(), new EffectOwnership(owner, owner))));
	}

	/// <summary>
	/// Activates an ability the entity was granted.
	/// </summary>
	/// <param name="abilityData">The ability to activate.</param>
	/// <returns><see langword="true"/> if it was granted and activated.</returns>
	public bool TryActivateAbility(ForgeAbilityData abilityData)
	{
		return Abilities.TryGetAbility(abilityData.GetAbilityData(), out AbilityHandle? handle)
			&& handle.TryActivate(out _);
	}

	/// <summary>
	/// Gets an ability the entity was granted, to activate, cancel or show.
	/// </summary>
	/// <param name="abilityData">The ability.</param>
	/// <returns>The ability, or <see langword="null"/> if the entity was not granted it.</returns>
	public ForgeAbilityHandle? GetAbility(ForgeAbilityData abilityData)
	{
		return Abilities.TryGetAbility(abilityData.GetAbilityData(), out AbilityHandle? handle)
			? new ForgeAbilityHandle { Handle = handle }
			: null;
	}

	public void ApplyCue(string cueTag)
	{
		CuesManager.ApplyCue(RequestTag(cueTag), this, null);
	}

	public void RemoveCue(string cueTag, bool interrupted)
	{
		CuesManager.RemoveCue(RequestTag(cueTag), this, interrupted);
	}

	public void ExecuteCue(string cueTag)
	{
		CuesManager.ExecuteCue(RequestTag(cueTag), this, null);
	}

	/// <summary>
	/// Raises an event on the entity. Scripted abilities it triggers receive <paramref name="payload"/> as their data.
	/// </summary>
	/// <param name="eventTag">The event's tag.</param>
	/// <param name="source">The entity that caused the event.</param>
	/// <param name="target">The entity the event is about.</param>
	/// <param name="magnitude">The event's magnitude.</param>
	/// <param name="payload">Any value to carry with it, or <see langword="null"/>.</param>
	public void RaiseEvent(string eventTag, ForgeEntity? source, ForgeEntity? target, float magnitude, Variant payload)
	{
		Events.Raise(new EventData<Variant>
		{
			EventTags = new TagContainer(RequestTag(eventTag)),
			Source = source,
			Target = target,
			EventMagnitude = magnitude,
			Payload = payload,
		});
	}

	/// <summary>
	/// Calls <paramref name="handler"/> with <c>(value: int, change: int)</c> whenever <paramref name="attribute"/>
	/// changes its current value.
	/// </summary>
	/// <param name="attribute">The attribute's key.</param>
	/// <param name="handler">What to call: a method, a lambda or a bound callable.</param>
	/// <returns>The subscription, to cancel when it is no longer wanted.</returns>
	public ForgeSubscription SubscribeAttribute(string attribute, Variant handler)
	{
		EntityAttribute entityAttribute = Attributes[attribute];
		var subscription = ForgeSubscription.For(handler);

		void OnValueChanged(EntityAttribute changed, int change)
		{
			subscription.Fire(changed.CurrentValue, change);
		}

		entityAttribute.OnValueChanged += OnValueChanged;
		subscription.OnCancel = () => entityAttribute.OnValueChanged -= OnValueChanged;
		return subscription;
	}

	/// <summary>
	/// Calls <paramref name="handler"/> with <c>(source: ForgeEntity, target: ForgeEntity, magnitude: float,
	/// payload: Variant)</c> for every event the entity raises that carries <paramref name="eventTag"/>. The payload is
	/// <see langword="null"/> unless the event was raised from GDScript.
	/// </summary>
	/// <param name="eventTag">The event's tag.</param>
	/// <param name="handler">What to call: a method, a lambda or a bound callable.</param>
	/// <returns>The subscription, to cancel when it is no longer wanted.</returns>
	public ForgeSubscription SubscribeEvent(string eventTag, Variant handler)
	{
		var subscription = ForgeSubscription.For(handler);
		EventSubscriptionToken token = Events.Subscribe(
			RequestTag(eventTag),
			data => subscription.Fire(
				Variant.From(data.Source as ForgeEntity),
				Variant.From(data.Target as ForgeEntity),
				data.EventMagnitude,
				data.Payload is Variant payload ? payload : default));

		subscription.OnCancel = () => Events.Unsubscribe(token);
		return subscription;
	}

	private static Tag RequestTag(string tag)
	{
		return Tag.RequestTag(ForgeManagers.Instance.TagsManager, tag);
	}
}
