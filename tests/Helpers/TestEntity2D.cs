// Copyright © Gamesmiths Guild.

using Gamesmiths.Forge.Core;
using Gamesmiths.Forge.Cues;
using Gamesmiths.Forge.Effects;
using Gamesmiths.Forge.Events;
using Gamesmiths.Forge.Statescript;
using Godot;

namespace Gamesmiths.Forge.Godot.Tests.Helpers;

/// <summary>
/// The 2D counterpart of <see cref="TestEntity3D"/>.
/// </summary>
internal sealed partial class TestEntity2D : Node2D, IForgeEntity
{
	public EntityAttributes Attributes => null!;

	public EntityTags Tags => null!;

	public EffectsManager EffectsManager => null!;

	public CuesManager CuesManager => null!;

	public EntityAbilities Abilities => null!;

	public EventManager Events => null!;

	public Variables SharedVariables => null!;

	public IEntityMover? Mover { get; init; }
}
