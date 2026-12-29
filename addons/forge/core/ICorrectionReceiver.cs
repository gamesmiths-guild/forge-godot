// Copyright © Gamesmiths Guild.

using System.Numerics;
using Gamesmiths.Forge.Core;

namespace Gamesmiths.Forge.Godot.Core;

/// <summary>
/// Implemented by an entity's <see cref="IForgeEntity.Mover"/> to ease what shows its body after the client predicting
/// the entity puts the body right, rather than letting it jump.
/// </summary>
/// <remarks>
/// Implementing this interface is optional; without it, a correction shows at once. One can come while the last still
/// eases, so add it to what is left.
/// </remarks>
public interface ICorrectionReceiver
{
	/// <summary>
	/// Called after each correction, with the body already where the correction left it.
	/// </summary>
	/// <param name="moved">Where the body was shown before the correction, from where it is now, in global space. A 2D
	/// body's is on X and Y.</param>
	void EaseCorrection(Vector3 moved);
}
