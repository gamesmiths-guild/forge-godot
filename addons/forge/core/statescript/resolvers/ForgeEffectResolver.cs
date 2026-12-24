// Copyright © Gamesmiths Guild.

using System;
using System.Collections.Generic;
using Gamesmiths.Forge.Effects;
using Gamesmiths.Forge.Godot.Resources;
using Gamesmiths.Forge.Statescript;
using Gamesmiths.Forge.Statescript.Properties;
using Gamesmiths.Forge.Tags;

namespace Gamesmiths.Forge.Godot.Core.Statescript.Resolvers;

/// <summary>
/// Lazily builds an <see cref="Effect"/> from a <see cref="ForgeEffectData"/> resource plus optional level, ownership
/// and SetByCaller magnitude resolvers.
/// </summary>
/// <remarks>
/// Deferring <see cref="ForgeEffectData.GetEffectData"/> to resolve time keeps graph building (including editor-time
/// builds such as connection loop detection) from eagerly materializing effect data, which is unsafe before the runtime
/// managers are available.
/// </remarks>
/// <param name="effectResource">The <see cref="ForgeEffectData"/> resource to build the effect from.</param>
/// <param name="levelResolver">Optional resolver used for the effect level.</param>
/// <param name="ownershipResolver">Optional resolver used for the effect ownership.</param>
/// <param name="setByCallerMagnitudes">Optional SetByCaller magnitude resolvers, keyed by identifier tag.</param>
internal sealed class ForgeEffectResolver(
	ForgeEffectData effectResource,
	IPropertyResolver? levelResolver = null,
	IObjectResolver<EffectOwnership>? ownershipResolver = null,
	Lazy<IReadOnlyList<KeyValuePair<Tag, IPropertyResolver>>>? setByCallerMagnitudes = null)
	: ObjectResolver<Effect>
{
	private readonly ForgeEffectData _effectResource = effectResource;
	private readonly IPropertyResolver? _levelResolver = levelResolver;
	private readonly IObjectResolver<EffectOwnership>? _ownershipResolver = ownershipResolver;

	private readonly Lazy<IReadOnlyList<KeyValuePair<Tag, IPropertyResolver>>>? _setByCallerMagnitudes =
		setByCallerMagnitudes;

	public override Effect Resolve(GraphContext graphContext)
	{
		return new EffectFromDataResolver(
			_effectResource.GetEffectData(),
			_levelResolver,
			_ownershipResolver,
			_setByCallerMagnitudes?.Value)
			.Resolve(graphContext);
	}
}
