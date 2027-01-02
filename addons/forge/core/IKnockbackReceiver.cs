// Copyright © Gamesmiths Guild.

using System.Numerics;
using Gamesmiths.Forge.Core;

namespace Gamesmiths.Forge.Godot.Core;

/// <summary>
/// Implemented by an entity's <see cref="IForgeEntity.Mover"/> to take the push of a blast.
/// </summary>
/// <remarks>
/// Implementing this interface is optional; without it, a blast applies its effects to the entity and doesn't push it.
/// </remarks>
public interface IKnockbackReceiver
{
	/// <summary>
	/// Called when a blast pushes the entity, in the tick of whoever caused it. Add the push to the velocity that
	/// <see cref="IEntityMover.CaptureState"/> captures, so a rollback takes it back with the tick. It's never called
	/// on a client's mirror: the server's push arrives with the body.
	/// </summary>
	/// <param name="impulse">The velocity to add, in units per second, in global space. A 2D body's is on X and Y.
	/// </param>
	void Knockback(Vector3 impulse);
}
