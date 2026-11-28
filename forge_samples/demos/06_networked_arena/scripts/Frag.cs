// Copyright © Gamesmiths Guild.

using Gamesmiths.Forge.Core;
using Gamesmiths.Forge.Effects;
using Gamesmiths.Forge.Events;
using Gamesmiths.Forge.Godot.Core;
using Gamesmiths.Forge.Tags;

namespace Gamesmiths.Forge.Example;

/// <summary>
/// The payload of the event a lethal hit raises on its target: who dealt it, and with what.
/// </summary>
/// <param name="Fragger">The entity whose effect dealt the hit.</param>
/// <param name="Damage">The effect that dealt the hit, which names the weapon even after the fragger switched.</param>
public readonly record struct Frag(IForgeEntity? Fragger, EffectData? Damage)
{
	/// <summary>
	/// Raises <c>event.arena.frag</c> on the fragged entity, which its Die ability answers.
	/// </summary>
	/// <param name="fragged">The entity fragged.</param>
	/// <param name="frag">Who fragged it, and with what.</param>
	public static void Raise(IForgeEntity fragged, Frag frag)
	{
		fragged.Events.Raise(new EventData<Frag>
		{
			EventTags = Tag.RequestTag(ForgeManagers.Instance.TagsManager, "event.arena.frag").GetSingleTagContainer()!,
			Source = frag.Fragger,
			Target = fragged,
			Payload = frag,
		});
	}
}
