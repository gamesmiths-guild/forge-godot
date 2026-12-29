// Copyright © Gamesmiths Guild.

using System;
using Gamesmiths.Forge.Abilities;
using Gamesmiths.Forge.Core;
using Gamesmiths.Forge.Godot.Nodes;
using Gamesmiths.Forge.Networking.Replication;
using Gamesmiths.Forge.Statescript;
using Godot;
using Node = Godot.Node;
using NumericsQuaternion = System.Numerics.Quaternion;
using NumericsVector2 = System.Numerics.Vector2;
using NumericsVector3 = System.Numerics.Vector3;

namespace Gamesmiths.Forge.Godot.Core.Statescript.Nodes;

/// <summary>
/// The instantiation shared by the scene nodes, so the fire-and-forget one and the lifetime-owning one cannot drift
/// apart in how they parent, place, or hand ownership to what they create.
/// </summary>
/// <remarks>
/// Parenting and ownership are the same question in both dimensions and are answered once; only placement differs, so
/// the two entry points are a dimension of transform apart and share everything else.
/// </remarks>
internal static class SceneInstantiationUtilities
{
	/// <summary>
	/// Instantiates a scene, parents it, places it in 3D, and hands it its Forge ownership.
	/// </summary>
	/// <param name="graphContext">The graph execution context.</param>
	/// <param name="node">The index of the node instantiating, in its graph.</param>
	/// <param name="scene">The scene to instantiate.</param>
	/// <param name="parentMode">Where to parent the instance.</param>
	/// <param name="parentNode">The parent to use under <see cref="InstantiateParentMode.Node"/>.</param>
	/// <param name="parentEntity">The entity to parent under in <see cref="InstantiateParentMode.Entity"/>, also used
	/// as the placement anchor when no position was resolved.</param>
	/// <param name="position">The world position, when one was resolved.</param>
	/// <param name="rotation">The world rotation, when one was resolved.</param>
	/// <param name="passOwnership">Whether to call <see cref="IInstantiationReceiver.OnInstantiated"/> on the instance.
	/// </param>
	/// <returns>The instance node, or <see langword="null"/> when it could not be parented.</returns>
	public static Node? Instantiate3D(
		GraphContext graphContext,
		int node,
		PackedScene scene,
		InstantiateParentMode parentMode,
		Node? parentNode,
		IForgeEntity? parentEntity,
		NumericsVector3? position,
		NumericsQuaternion? rotation,
		bool passOwnership)
	{
		return Instantiate(
			graphContext,
			node,
			scene,
			parentMode,
			parentNode,
			parentEntity,
			passOwnership,
			(instance, parent) => Place3D(instance, parent, parentEntity, position, rotation));
	}

	/// <summary>
	/// Instantiates a scene, parents it, places it in 2D, and hands it its Forge ownership.
	/// </summary>
	/// <param name="graphContext">The graph execution context.</param>
	/// <param name="node">The index of the node instantiating, in its graph.</param>
	/// <param name="scene">The scene to instantiate.</param>
	/// <param name="parentMode">Where to parent the instance.</param>
	/// <param name="parentNode">The parent to use under <see cref="InstantiateParentMode.Node"/>.</param>
	/// <param name="parentEntity">The entity to parent under in <see cref="InstantiateParentMode.Entity"/>, also used
	/// as the placement anchor when no position was resolved.</param>
	/// <param name="position">The world position, when one was resolved.</param>
	/// <param name="rotation">The world rotation in radians, when one was resolved.</param>
	/// <param name="passOwnership">Whether to call <see cref="IInstantiationReceiver.OnInstantiated"/> on the instance.
	/// </param>
	/// <returns>The instance node, or <see langword="null"/> when it could not be parented.</returns>
	public static Node? Instantiate2D(
		GraphContext graphContext,
		int node,
		PackedScene scene,
		InstantiateParentMode parentMode,
		Node? parentNode,
		IForgeEntity? parentEntity,
		NumericsVector2? position,
		double? rotation,
		bool passOwnership)
	{
		return Instantiate(
			graphContext,
			node,
			scene,
			parentMode,
			parentNode,
			parentEntity,
			passOwnership,
			(instance, parent) => Place2D(instance, parent, parentEntity, position, rotation));
	}

	/// <summary>
	/// Frees a node a graph is done with. One that is an entity of a world history, or one a client predicts, goes to
	/// limbo rather than away, so a rollback to while it was there brings it back.
	/// </summary>
	/// <param name="node">The node to free.</param>
	public static void Free(Node node)
	{
		ForgeNetworkSession.ForgetCosmetic(node);

		if (!ForgeWorldHistory.TryDespawn(node) && !ForgeNetworkSession.TryDespawnPredicted(node))
		{
			node.QueueFree();
		}
	}

	private static void MarkCosmetic(Node node)
	{
		if (node is ForgeEntity entity)
		{
			entity.IsCosmetic = true;
		}

		foreach (Node child in node.GetChildren())
		{
			MarkCosmetic(child);
		}
	}

	private static Node? Instantiate(
		GraphContext graphContext,
		int node,
		PackedScene scene,
		InstantiateParentMode parentMode,
		Node? parentNode,
		IForgeEntity? parentEntity,
		bool passOwnership,
		Action<Node, Node> place)
	{
		Node? parent = ResolveParent(parentMode, parentNode, parentEntity);

		if (parent is null || !GodotObject.IsInstanceValid(parent))
		{
			GD.PushWarning(
				"Statescript: a scene node found no parent to add its instance to. Nothing was instantiated.");
			return null;
		}

		var session = ForgeNetworkSession.Of(parent);
		bool networked = session?.IsNetworkedScene(scene) == true;

		// What only this machine shows is numbered apart from the networked spawns, which the server numbers alone.
		SpawnKey? key = session?.KeySpawn(graphContext, networked ? node : ~node);

		// A networked scene is the server's to spawn: a client makes one only ahead of the server, for a graph of an
		// entity it predicts, and gets every other one, and everything about it, from the server.
		if (session?.Mode == NetworkMode.Client && networked && key is null)
		{
			return null;
		}

		// A tick run again finds what it made the first time: a predicted spawn a correction rolled back to before, or
		// what only this machine shows. Its inputs are resolved by now, so a random one draws what the tick drew.
		if (key is SpawnKey made && networked && session!.FindSpawn(made) is Node spawn)
		{
			return spawn;
		}

		if (key is SpawnKey shown && !networked && session!.TryFindCosmetic(shown, scene, parent, out Node? kept))
		{
			return kept;
		}

		// Without a key a correction can't tell whether the tick made it the first time.
		if (graphContext.IsCorrecting && !networked && key is null)
		{
			return null;
		}

		Node instance = scene.Instantiate();
		ForgeEntity? predicted = null;

		if (networked && ForgeEntityBridge.TryGetEntity(instance, out IForgeEntity? spawned)
			&& spawned is ForgeEntity { Networked: true } entity)
		{
			if (key is SpawnKey predictedKey)
			{
				predicted = entity;
				session!.PreparePredictedSpawn(entity, instance, predictedKey);
			}
			else if (session!.IsServer)
			{
				// What an entity spawns belongs to the same player, so its owner's input and relevancy reach it, and
				// the client predicting the spawner made it ahead of the server under the key the server gives it.
				if (entity.NetworkOwner == 0 && parentEntity is ForgeEntity spawner)
				{
					entity.NetworkOwner = spawner.NetworkOwner;
				}

				entity.SpawnKey = session.Session!.Replication!.KeySpawn(graphContext, node);
			}
		}
		else if (networked && session!.Mode == NetworkMode.Client)
		{
			instance.Free();
			return null;
		}

		if (!networked && key is not null)
		{
			MarkCosmetic(instance);
		}

		// Placed before it is added, because AddChild readies the instance: a scene that reads its own transform in
		// _Ready - as ForgeProjectile3D does to record where it launched from - would otherwise measure from the
		// scene's authored position and only afterwards be teleported to the one the graph asked for.
		place(instance, parent);

		parent.AddChild(instance);

		if (predicted is not null && !session!.PredictSpawn(predicted, instance, key!.Value))
		{
			return null;
		}

		if (!networked && key is SpawnKey cosmetic)
		{
			session!.KeepCosmetic(cosmetic, scene, parent, instance);
		}

		if (passOwnership && instance is IInstantiationReceiver receiver)
		{
			ResolveOwnership(graphContext, parentEntity, out IForgeEntity? owner, out IForgeEntity? source);
			receiver.OnInstantiated(owner, source);
		}

		return instance;
	}

	private static Node? ResolveParent(InstantiateParentMode parentMode, Node? parentNode, IForgeEntity? entity)
	{
		return parentMode switch
		{
			InstantiateParentMode.Node => parentNode,

			// The node the entity lives on, whichever dimension. Asking for a Node3D found nothing in a 2D game, so
			// this mode instantiated nothing at all there; "attach it to them" means the same thing in both.
			InstantiateParentMode.Entity =>
				ForgeEntityBridge.TryGetOwningNode(entity, string.Empty, out Node? owningNode)
					? owningNode
					: null,

			// Reached through the entity rather than a scene-tree singleton, because an editor-time or headless graph
			// build has no current scene to speak of.
			_ => ForgeEntityBridge.TryGetEntityNode(entity, out Node? entityNode)
								? entityNode.GetTree()?.CurrentScene ?? entityNode.GetTree()?.Root
								: null,
		};
	}

	private static void Place3D(
		Node instance,
		Node parent,
		IForgeEntity? entity,
		NumericsVector3? position,
		NumericsQuaternion? rotation)
	{
		if (instance is not Node3D spatialInstance)
		{
			ReportUnplaceable(instance, "3D", position.HasValue || rotation.HasValue);
			return;
		}

		// The instance is not in the tree yet, so it has no global transform to write; the world values are put
		// through the parent's transform and written as local ones instead. A non-spatial parent breaks the transform
		// chain, which makes the instance its own spatial root and its local transform the global one.
		Transform3D parentTransform = parent is Node3D spatialParent
			? spatialParent.GlobalTransform
			: Transform3D.Identity;

		// An unbound position means "where the caster is", which is the sane default for an instance that only cares
		// about rotation, and avoids dropping it at the world origin.
		if (position.HasValue)
		{
			spatialInstance.Position = parentTransform.AffineInverse()
				* new Vector3(position.Value.X, position.Value.Y, position.Value.Z);
		}
		else if (ForgeEntityBridge.TryGetSpatialNode3D(entity, out Node3D? entityNode))
		{
			spatialInstance.Position = parentTransform.AffineInverse() * entityNode.GlobalPosition;
		}

		if (rotation.HasValue)
		{
			var quaternion = new Quaternion(
				rotation.Value.X,
				rotation.Value.Y,
				rotation.Value.Z,
				rotation.Value.W);

			if (quaternion.LengthSquared() > 0.000001f)
			{
				spatialInstance.Basis = parentTransform.Basis.Inverse() * new Basis(quaternion.Normalized());
			}
		}
	}

	private static void Place2D(
		Node instance,
		Node parent,
		IForgeEntity? entity,
		NumericsVector2? position,
		double? rotation)
	{
		if (instance is not Node2D flatInstance)
		{
			ReportUnplaceable(instance, "2D", position.HasValue || rotation.HasValue);
			return;
		}

		Transform2D parentTransform = parent is Node2D spatialParent
			? spatialParent.GlobalTransform
			: Transform2D.Identity;

		if (position.HasValue)
		{
			flatInstance.Position =
				parentTransform.AffineInverse() * new Vector2(position.Value.X, position.Value.Y);
		}
		else if (ForgeEntityBridge.TryGetSpatialNode2D(entity, out Node2D? entityNode))
		{
			flatInstance.Position = parentTransform.AffineInverse() * entityNode.GlobalPosition;
		}

		if (rotation.HasValue)
		{
			// Subtracting the parent's own rotation is the 2D spelling of putting a world value through the parent's
			// transform, exactly as the basis inverse does above. There is no zero-quaternion case to guard: an angle
			// of zero is simply unturned.
			flatInstance.Rotation = (float)rotation.Value - parentTransform.Rotation;
		}
	}

	// Only worth saying when a transform was authored. A scene with no spatial root is a legitimate thing to
	// instantiate - a logic node, a pure data scene - and has nothing to place either way; what is a mistake is
	// binding a position or a rotation and having it silently dropped, which is what the dimension-specific placement
	// used to do for every instance of the other dimension.
	private static void ReportUnplaceable(Node instance, string dimension, bool transformAuthored)
	{
		if (!transformAuthored)
		{
			return;
		}

		GD.PushWarning(
			$"Statescript: a {dimension} scene node instantiated a {instance.GetType().Name}, which has no " +
			$"{dimension} transform to place. The position and rotation it was given were not applied.");
	}

	private static void ResolveOwnership(
		GraphContext graphContext,
		IForgeEntity? entity,
		out IForgeEntity? owner,
		out IForgeEntity? source)
	{
		if (graphContext.TryGetActivationContext(out AbilityBehaviorContext? abilityContext))
		{
			owner = abilityContext.Owner;
			source = abilityContext.Source;
			return;
		}

		owner = entity;
		source = entity;
	}
}
