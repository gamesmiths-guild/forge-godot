// Copyright © Gamesmiths Guild.

using FluentAssertions;
using Gamesmiths.Forge.Core;
using Gamesmiths.Forge.Cues;
using Gamesmiths.Forge.Godot.Nodes;
using GdUnit4;
using Godot;

namespace Gamesmiths.Forge.Godot.Tests.Nodes;

/// <summary>
/// Cues are dispatched at the end of the frame, so a cue handler can be handed a target that was freed during the
/// frame, such as an enemy that died from the hit the cue is for.
/// </summary>
[TestSuite]
public partial class ForgeCueHandlerTests
{
	[TestCase]
	[RequireGodotRuntime]
	public void A_freed_target_skips_the_targets_half_and_keeps_the_target_free_half()
	{
		var handler = new RecordingCueHandler();
		var entity = new ForgeEntity();
		entity.Free();

		try
		{
			handler.OnApply(entity, null);
			handler.OnExecute(entity, null);
			handler.OnUpdate(entity, null);
			handler.OnRemove(entity, false);

			handler.TargetCalls.Should().Be(0, "a freed node has nowhere to play a cue");
			handler.TargetFreeCalls.Should().Be(4);
		}
		finally
		{
			handler.Free();
		}
	}

	[TestCase]
	[RequireGodotRuntime]
	public void A_live_target_gets_both_halves()
	{
		var handler = new RecordingCueHandler();
		var entity = new ForgeEntity();

		try
		{
			handler.OnExecute(entity, null);

			handler.TargetCalls.Should().Be(1);
			handler.TargetFreeCalls.Should().Be(1);
		}
		finally
		{
			entity.Free();
			handler.Free();
		}
	}

	[TestCase]
	[RequireGodotRuntime]
	public void Removing_a_world_attached_scene_after_its_target_was_freed_frees_the_scene()
	{
		Window root = ((SceneTree)Engine.GetMainLoop()).Root;
		var bubble = new Node3D { Name = "FreedTargetBubble" };
		var scene = new PackedScene();
		scene.Pack(bubble);
		bubble.Free();

		var handler = new InstantiateSceneCueHandler { Scene = scene, Attach = CueAttachMode.World };
		var entity = new ForgeEntity();
		root.AddChild(entity);
		Node? parent = entity.GetTree().CurrentScene ?? root;

		try
		{
			handler.OnApply(entity, null);
			Node instance = parent.GetNode("FreedTargetBubble");

			entity.Free();
			handler.OnRemove(entity, false);

			instance.IsQueuedForDeletion().Should().BeTrue("the scene was the cue's, and the cue is gone");
			instance.Free();
		}
		finally
		{
			handler.Free();
		}
	}

	[TestCase]
	[RequireGodotRuntime]
	public void An_executed_scene_plays_at_the_cue_s_position_facing_its_normal()
	{
		Window root = ((SceneTree)Engine.GetMainLoop()).Root;
		var spark = new Node3D { Name = "PlacedSpark" };
		var scene = new PackedScene();
		scene.Pack(spark);
		spark.Free();

		var handler = new InstantiateSceneCueHandler { Scene = scene, Attach = CueAttachMode.World };
		var entity = new ForgeEntity();
		root.AddChild(entity);
		Node? parent = entity.GetTree().CurrentScene ?? root;

		try
		{
			handler.OnExecute(
				entity,
				new CueParameters(0, 0, null, new System.Numerics.Vector3(1, 2, 3), System.Numerics.Vector3.UnitX));
			Node3D instance = parent.GetNode<Node3D>("PlacedSpark");

			instance.GlobalPosition.Should().Be(new Vector3(1, 2, 3));
			instance.GlobalBasis.Y.IsEqualApprox(Vector3.Right).Should().BeTrue("its up points along the normal");
			instance.Free();
		}
		finally
		{
			entity.Free();
			handler.Free();
		}
	}

	[TestCase]
	[RequireGodotRuntime]
	public void A_scene_under_an_unevenly_scaled_parent_faces_the_cue_s_normal_2D()
	{
		Window root = ((SceneTree)Engine.GetMainLoop()).Root;
		var spark = new Node2D { Name = "ScaledSpark" };
		var scene = new PackedScene();
		scene.Pack(spark);
		spark.Free();

		var handler = new InstantiateSceneCueHandler { Scene = scene, Attach = CueAttachMode.TargetEntity };
		var owner = new Node2D { Scale = new Vector2(2, 1) };
		var entity = new ForgeEntity();
		owner.AddChild(entity);
		root.AddChild(owner);

		try
		{
			handler.OnExecute(entity, new CueParameters(0, 0, null, null, new System.Numerics.Vector3(1, 1, 0)));
			Node2D instance = owner.GetNode<Node2D>("ScaledSpark");

			instance.GlobalTransform.Y.Normalized().IsEqualApprox(new Vector2(1, 1).Normalized())
				.Should().BeTrue("its up points along the normal");
		}
		finally
		{
			owner.Free();
			handler.Free();
		}
	}

	[TestCase]
	[RequireGodotRuntime]
	public void A_top_level_scene_faces_the_cue_s_normal_whatever_its_parent_s_turn()
	{
		Window root = ((SceneTree)Engine.GetMainLoop()).Root;
		var spark = new Node3D { Name = "TopLevelSpark", TopLevel = true };
		var scene = new PackedScene();
		scene.Pack(spark);
		spark.Free();

		var handler = new InstantiateSceneCueHandler { Scene = scene, Attach = CueAttachMode.TargetEntity };
		var owner = new Node3D { Rotation = new Vector3(0, 0, Mathf.Pi / 2) };
		var entity = new ForgeEntity();
		owner.AddChild(entity);
		root.AddChild(owner);

		try
		{
			handler.OnExecute(entity, new CueParameters(0, 0, null, null, System.Numerics.Vector3.UnitY));
			Node3D instance = owner.GetNode<Node3D>("TopLevelSpark");

			instance.GlobalBasis.Y.IsEqualApprox(Vector3.Up).Should().BeTrue("a top-level scene ignores its parent");
		}
		finally
		{
			owner.Free();
			handler.Free();
		}
	}

	private sealed partial class RecordingCueHandler : ForgeCueHandler
	{
		public int TargetCalls { get; private set; }

		public int TargetFreeCalls { get; private set; }

		public override void _CueOnApply(IForgeEntity forgeEntity, CueParameters? parameters)
		{
			TargetCalls++;
		}

		public override void _CueOnApply(CueParameters? parameters)
		{
			TargetFreeCalls++;
		}

		public override void _CueOnExecute(IForgeEntity forgeEntity, CueParameters? parameters)
		{
			TargetCalls++;
		}

		public override void _CueOnExecute(CueParameters? parameters)
		{
			TargetFreeCalls++;
		}

		public override void _CueOnUpdate(IForgeEntity forgeEntity, CueParameters? parameters)
		{
			TargetCalls++;
		}

		public override void _CueOnUpdate(CueParameters? parameters)
		{
			TargetFreeCalls++;
		}

		public override void _CueOnRemove(IForgeEntity forgeEntity, bool interrupted)
		{
			TargetCalls++;
		}

		public override void _CueOnRemove(bool interrupted)
		{
			TargetFreeCalls++;
		}
	}
}
