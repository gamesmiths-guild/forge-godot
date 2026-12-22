// Copyright © Gamesmiths Guild.

using System;
using System.Linq;
using Gamesmiths.Forge.Abilities;
using Gamesmiths.Forge.Attributes;
using Gamesmiths.Forge.Core;
using Gamesmiths.Forge.Effects;
using Gamesmiths.Forge.Events;
using Gamesmiths.Forge.Godot.Core;
using Gamesmiths.Forge.Godot.Resources;
using Gamesmiths.Forge.Godot.Resources.Abilities;
using Gamesmiths.Forge.Tags;
using Godot;
using Godot.Collections;

namespace Gamesmiths.Forge.Godot.Scripting;

/// <summary>
/// The members GDScript reaches on any entity, shared by <see cref="Nodes.ForgeEntity"/> and
/// <see cref="ForgeEntityRef"/>.
/// </summary>
internal static class EntityScripting
{
	public static int GetAttributeValue(IForgeEntity entity, string attribute)
	{
		return entity.Attributes[attribute].CurrentValue;
	}

	public static int GetAttributeMax(IForgeEntity entity, string attribute)
	{
		return entity.Attributes[attribute].Max;
	}

	public static int GetAttributeMin(IForgeEntity entity, string attribute)
	{
		return entity.Attributes[attribute].Min;
	}

	public static bool HasTag(IForgeEntity entity, string tag)
	{
		return entity.Tags.AllTags.HasTag(RequestTag(tag));
	}

	public static string[] GetTags(IForgeEntity entity)
	{
		return [.. entity.Tags.AllTags.Select(x => x.ToString())];
	}

	public static bool IsInputHeld(IForgeEntity entity, string action)
	{
		return entity.Input?.IsHeld(action) == true;
	}

	public static bool WasInputPressed(IForgeEntity entity, string action)
	{
		return entity.Input?.WasPressed(action) == true;
	}

	public static int RandomInt(IForgeEntity entity, int min, int max)
	{
		return RandomOf(entity).NextIntInclusive(min, max);
	}

	public static float RandomFloat(IForgeEntity entity, float min, float max)
	{
		float value = min + ((max - min) * RandomOf(entity).NextSingle());

		// Where floats are coarse, a draw just below the maximum rounds up to it.
		return min < max && value >= max ? MathF.BitDecrement(max) : value;
	}

	public static Array<ForgeActiveEffect> GetActiveEffects(IForgeEntity entity)
	{
		return [.. entity.EffectsManager.GetActiveEffects().Select(x => ForgeActiveEffect.From(x)!)];
	}

	public static ForgeActiveEffect? ApplyEffect(IForgeEntity entity, ForgeEffectData effectData, GodotObject? source)
	{
		IForgeEntity owner = ScriptValues.ToEntity(source) ?? entity;
		return ForgeActiveEffect.From(
			entity.EffectsManager.ApplyEffect(
				new Effect(effectData.GetEffectData(), new EffectOwnership(owner, owner))));
	}

	public static bool TryActivateAbility(IForgeEntity entity, ForgeAbilityData abilityData)
	{
		return entity.Abilities.TryGetAbility(abilityData.GetAbilityData(), out AbilityHandle? handle)
			&& handle.TryActivate(out _);
	}

	public static ForgeAbilityHandle? GetAbility(IForgeEntity entity, ForgeAbilityData abilityData)
	{
		return entity.Abilities.TryGetAbility(abilityData.GetAbilityData(), out AbilityHandle? handle)
			? new ForgeAbilityHandle { Handle = handle }
			: null;
	}

	public static void ApplyCue(IForgeEntity entity, string cueTag)
	{
		entity.CuesManager.ApplyCue(RequestTag(cueTag), entity, null);
	}

	public static void RemoveCue(IForgeEntity entity, string cueTag, bool interrupted)
	{
		entity.CuesManager.RemoveCue(RequestTag(cueTag), entity, interrupted);
	}

	public static void ExecuteCue(IForgeEntity entity, string cueTag)
	{
		entity.CuesManager.ExecuteCue(RequestTag(cueTag), entity, null);
	}

	public static void RaiseEvent(
		IForgeEntity entity,
		string eventTag,
		GodotObject? source,
		GodotObject? target,
		float magnitude,
		Variant payload)
	{
		entity.Events.Raise(new EventData<Variant>
		{
			EventTags = new TagContainer(RequestTag(eventTag)),
			Source = ScriptValues.ToEntity(source),
			Target = ScriptValues.ToEntity(target),
			EventMagnitude = magnitude,
			Payload = payload,
		});
	}

	public static ForgeSubscription SubscribeAttribute(IForgeEntity entity, string attribute, Variant handler)
	{
		EntityAttribute entityAttribute = entity.Attributes[attribute];
		var subscription = ForgeSubscription.For(handler);

		void OnValueChanged(EntityAttribute changed, int change)
		{
			subscription.Fire(changed.CurrentValue, change);
		}

		entityAttribute.OnValueChanged += OnValueChanged;
		subscription.OnCancel = () => entityAttribute.OnValueChanged -= OnValueChanged;
		return subscription;
	}

	public static ForgeSubscription SubscribeEvent(IForgeEntity entity, string eventTag, Variant handler)
	{
		var subscription = ForgeSubscription.For(handler);
		EventSubscriptionToken token = entity.Events.Subscribe(
			RequestTag(eventTag),
			data => subscription.Fire(
				Variant.From(ScriptValues.ToObject(data.Source)),
				Variant.From(ScriptValues.ToObject(data.Target)),
				data.EventMagnitude,
				ScriptValues.ToVariant(data.Payload)));

		subscription.OnCancel = () => entity.Events.Unsubscribe(token);
		return subscription;
	}

	public static ForgeSubscription SubscribeAbilityActivationFailed(IForgeEntity entity, Variant handler)
	{
		var subscription = ForgeSubscription.For(handler);

		void OnFailed(AbilityHandle ability, AbilityActivationFailures failures)
		{
			string[] reasons =
			[
				.. Enum.GetValues<AbilityActivationFailures>()
					.Where(x => x != AbilityActivationFailures.None && failures.HasFlag(x))
					.Select(x => x.ToString()),
			];
			subscription.Fire(new ForgeAbilityHandle { Handle = ability }, reasons);
		}

		entity.Abilities.OnAbilityActivationFailed += OnFailed;
		subscription.OnCancel = () => entity.Abilities.OnAbilityActivationFailed -= OnFailed;
		return subscription;
	}

	private static DeterministicRandom RandomOf(IForgeEntity entity)
	{
		return entity.Random ?? throw new InvalidOperationException("The entity has no seeded random.");
	}

	private static Tag RequestTag(string tag)
	{
		return Tag.RequestTag(ForgeManagers.Instance.TagsManager, tag);
	}
}
