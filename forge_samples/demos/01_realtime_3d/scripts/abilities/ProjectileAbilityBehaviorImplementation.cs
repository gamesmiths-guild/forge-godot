// Copyright © Gamesmiths Guild.

using Gamesmiths.Forge.Abilities;
using Gamesmiths.Forge.Godot.Nodes;
using Godot;

namespace Gamesmiths.Forge.Example;

public sealed class ProjectileAbilityBehaviorImplementation : IAbilityBehavior<Character3D.TargetData>
{
	private readonly PackedScene _projectileScene;

	public ProjectileAbilityBehaviorImplementation(PackedScene projectileScene)
	{
		_projectileScene = projectileScene;
	}

	public void OnStarted(AbilityBehaviorContext context, Character3D.TargetData data)
	{
		if (context.Owner is not ForgeEntity ownerNode)
		{
			context.InstanceHandle.End();
			return;
		}

		// No direction means the aim missed the floor.
		if (data.Direction == Vector3.Zero || !context.AbilityHandle.TryCommitAbility())
		{
			context.InstanceHandle.End();
			return;
		}

		Projectile projectile = _projectileScene.Instantiate<Projectile>();
		Node3D parentNode = ownerNode.GetParent<Node3D>();
		parentNode.GetParent().AddChild(projectile);

		projectile.GlobalTransform = parentNode.GlobalTransform.Translated(data.Direction + Vector3.Up);
		projectile.Launch(data.Direction, 10f, ownerNode);
		context.InstanceHandle.End();
	}

	public void OnEnded(AbilityBehaviorContext context)
	{
	}
}
