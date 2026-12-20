// Copyright © Gamesmiths Guild.

using Gamesmiths.Forge.Godot.Core.Shots;
using Gamesmiths.Forge.Godot.Nodes;
using Gamesmiths.Forge.Godot.Resources;
using Godot;

namespace Gamesmiths.Forge.Example;

/// <summary>
/// A weapon that launches a lightweight projectile: every machine flies it from its launch, and its impact applies its
/// effects and its blast.
/// </summary>
[Tool]
[GlobalClass]
public partial class ProjectileWeapon : WeaponFire
{
	private const float Skin = 0.1f;

	private static readonly PhysicsCastMotionResult3D _sweep = new();

	private static readonly PhysicsGetRestInfoResult3D _rest = new();

	/// <summary>
	/// Gets or sets the projectile.
	/// </summary>
	[Export]
	public ForgeProjectileData? Projectile { get; set; }

	/// <summary>
	/// Gets or sets how far ahead of the eye the projectile starts, so it clears the shooter's hands.
	/// </summary>
	[Export]
	public float LaunchAhead { get; set; } = 0.3f;

	/// <summary>
	/// Gets or sets the layers a projectile mustn't start inside: it starts short of them instead, so a shot fired
	/// against a wall meets it rather than going through.
	/// </summary>
	[Export(PropertyHint.Layers3DPhysics)]
	public uint WallMask { get; set; } = 1;

	/// <inheritdoc/>
	protected override void Fire(ForgeEntity owner, Vector3 eye, Vector3 aim)
	{
		if (Projectile is null)
		{
			return;
		}

		// A sweep leaves out what it starts inside or touching, so the projectile starts only as far as its sphere is
		// clear, with a skin to spare. The sweep starts a sphere behind the eye, so a ball wider than the gap between
		// the eye and a wall still meets the wall instead of starting inside it.
		float back = Projectile.Radius + Skin;
		var query = new PhysicsShapeQueryParameters3D
		{
			Shape = new SphereShape3D { Radius = back },
			Transform = new Transform3D(Basis.Identity, eye - (aim * back)),
			Motion = aim * (back + LaunchAhead),
			CollisionMask = WallMask,
		};
		PhysicsDirectSpaceState3D space = ((Node3D)owner.GetParent()).GetWorld3D().DirectSpaceState;
		space.CastMotionInto(query, _sweep);
		Vector3 start = eye - (aim * back) + (aim * (back + LaunchAhead) * _sweep.SafeFraction);

		// A wall the sweep started inside, beside the eye at a shallow aim, is still overlapped there, and the flight
		// would leave it out too. The launch backs out of it along the wall's normal, twice for a corner's two walls.
		for (int i = 0; i < 2; i++)
		{
			query.Transform = new Transform3D(Basis.Identity, start);
			query.Motion = Vector3.Zero;
			if (!space.GetRestInfoInto(query, _rest))
			{
				break;
			}

			Vector3 outside = start + (_rest.Normal * back * 2);
			query.Transform = new Transform3D(Basis.Identity, outside);
			query.Motion = start - outside;
			space.CastMotionInto(query, _sweep);
			start = outside + (query.Motion * _sweep.SafeFraction);
		}

		ForgeShots3D.Launch(owner, Projectile, start, aim);
	}
}
