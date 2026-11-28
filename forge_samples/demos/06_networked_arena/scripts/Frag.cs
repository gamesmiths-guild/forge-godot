// Copyright © Gamesmiths Guild.

using Gamesmiths.Forge.Core;
using Gamesmiths.Forge.Effects;

namespace Gamesmiths.Forge.Example;

/// <summary>
/// The payload of the event a lethal hit raises on its target: who dealt it, and with what.
/// </summary>
/// <param name="Fragger">The entity whose effect dealt the hit.</param>
/// <param name="Damage">The effect that dealt the hit, which names the weapon even after the fragger switched.</param>
public readonly record struct Frag(IForgeEntity? Fragger, EffectData? Damage);
