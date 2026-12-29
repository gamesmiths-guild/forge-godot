// Copyright © Gamesmiths Guild.

using System.Collections.Generic;
using FluentAssertions;
using Gamesmiths.Forge.Core;
using Gamesmiths.Forge.Godot.Core.Statescript.Nodes;
using Gamesmiths.Forge.Godot.Core.Statescript.Nodes.State;
using Gamesmiths.Forge.Godot.Tests.Helpers;
using Gamesmiths.Forge.Statescript;
using Gamesmiths.Forge.Statescript.Nodes;
using Gamesmiths.Forge.Statescript.Nodes.Action;
using GdUnit4;
using Godot;
using ForgeGraph = Gamesmiths.Forge.Statescript.Graph;
using NumericsVector3 = System.Numerics.Vector3;

namespace Gamesmiths.Forge.Godot.Tests.Statescript.Nodes;

/// <summary>
/// How many steps the plugin's timed state nodes take. The steps' lengths add up with rounding errors, which must not
/// cost a step more.
/// </summary>
[TestSuite]
public class StateNodeTimingTests
{
	private const double Step = 1.0 / 60;

	private static Window Root => ((SceneTree)Engine.GetMainLoop()).Root;

	[TestCase]
	[RequireGodotRuntime]
	public void A_move_takes_the_steps_its_duration_has()
	{
		Run(15 * Step, new MoveTo3DNode(), MoveTo3DNode.ValueInput, MoveTo3DNode.OnArrivedPort).Should().Be(15);
	}

	[TestCase]
	[RequireGodotRuntime]
	public void A_scene_lives_the_steps_its_lifetime_has()
	{
		Run(
			15 * Step,
			new Scene3DNode(InstantiateParentMode.Entity, passOwnership: false),
			SceneNodeBase.LifetimeInput,
			SceneNodeBase.OnLifetimeEndPort).Should().Be(15);
	}

	[TestCase]
	[RequireGodotRuntime]
	public void An_animation_plays_the_steps_its_length_has()
	{
		Run(
			15 * Step,
			new PlayAnimationNode(animation: "swing"),
			null,
			PlayAnimationNode.OnFinishedPort).Should().Be(15);
	}

	// Rounding along the way, which grows with the distance from the origin, can leave the last step a hair short.
	[TestCase(0)]
	[TestCase(5000)]
	[RequireGodotRuntime]
	public void A_body_with_nothing_in_its_way_arrives(int from)
	{
		var wrong = new List<string>();

		for (int steps = 1; steps <= 90; steps++)
		{
			int taken = Run(
				steps * Step,
				new MoveBody3DNode(nodePath: "Body"),
				MoveBody3DNode.ValueInput,
				MoveBody3DNode.OnArrivedPort,
				from);

			if (taken != steps)
			{
				wrong.Add($"{steps}: {taken}");
			}
		}

		wrong.Should().BeEmpty();
	}

	// Runs the node for that long, and returns the step it left through the port in, or -1 if it left by another.
	private static int Run<T>(double duration, StateNode<T> node, byte? durationInput, byte port, int from = 0)
		where T : StateNodeContext, new()
	{
		var entity = new TestEntity3D { Position = new Vector3(from, 0, 0) };
		entity.AddChild(new CharacterBody3D { Name = "Body" });
		var player = new AnimationPlayer();
		var library = new AnimationLibrary();
		library.AddAnimation("swing", new Animation { Length = (float)duration });
		player.AddAnimationLibrary(string.Empty, library);
		entity.AddChild(player);
		Root.AddChild(entity);

		try
		{
			var graph = new ForgeGraph();
			graph.VariableDefinitions.DefineObjectVariable<IForgeEntity>("entity", entity);
			graph.VariableDefinitions.DefineVariable("duration", duration);
			graph.VariableDefinitions.DefineVariable("destination", new NumericsVector3(from + 7, 0, 0));
			graph.VariableDefinitions.DefineObjectVariable("scene", Scene());

			if (durationInput is byte input)
			{
				node.BindInput(input, "duration");
			}

			switch (node)
			{
				case SceneNodeBase:
					node.BindInput(SceneNodeBase.SceneInput, "scene");
					node.BindInput(SceneNodeBase.ParentEntityInput, "entity");
					break;

				case PlayAnimationNode:
					node.BindInput(PlayAnimationNode.EntityInput, "entity");
					break;

				default:
					node.BindInput(MoveTo3DNode.EntityInput, "entity");
					node.BindInput(MoveTo3DNode.DestinationInput, "destination");
					break;
			}

			graph.VariableDefinitions.DefineVariable("left", false);
			graph.VariableDefinitions.DefineVariable("yes", true);
			var left = new SetVariableNode();
			left.BindInput(SetVariableNode.SourceInput, "yes");
			left.BindOutput(SetVariableNode.TargetOutput, "left");
			graph.AddNode(node);
			graph.AddNode(left);
			graph.AddConnection(new Connection(
				graph.EntryNode.OutputPorts[EntryNode.OutputPort],
				node.InputPorts[StateNode<T>.InputPort]));
			graph.AddConnection(new Connection(node.OutputPorts[port], left.InputPorts[ActionNode.InputPort]));

			var processor = new GraphProcessor(graph);
			processor.StartGraph();

			for (int step = 1; step <= 100; step++)
			{
				processor.FixedUpdateGraph(Step);

				if (!processor.GraphContext.IsActive)
				{
					processor.GraphContext.GraphVariables.TryGetVar("left", out bool hasLeft).Should().BeTrue();
					return hasLeft ? step : -1;
				}
			}

			return -1;
		}
		finally
		{
			entity.Free();
		}
	}

	private static PackedScene Scene()
	{
		var template = new Node3D();
		var scene = new PackedScene();
		scene.Pack(template);
		template.Free();
		return scene;
	}
}
