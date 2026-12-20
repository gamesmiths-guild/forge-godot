// Copyright © Gamesmiths Guild.

using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using Gamesmiths.Forge.Core;
using Gamesmiths.Forge.Effects;
using Gamesmiths.Forge.Effects.Duration;
using Gamesmiths.Forge.Effects.Magnitudes;
using Gamesmiths.Forge.Godot.Core;
using Gamesmiths.Forge.Godot.Nodes;
using GdUnit4;
using Godot;

namespace Gamesmiths.Forge.Godot.Tests.Nodes;

/// <summary>
/// How a <see cref="ForgeEntity"/> drives its simulation: effects advance on the physics tick through
/// <see cref="EntitySimulation"/>, never on the frame, and every entity draws from its own seeded random.
/// </summary>
[TestSuite]
public partial class ForgeEntityTickTests
{
	// A power of two, so the float duration below is exactly one step.
	private const double Step = 1.0 / 64.0;

	private static Window Root => ((SceneTree)Engine.GetMainLoop()).Root;

	[TestCase]
	[RequireGodotRuntime]
	public void Every_entity_gets_its_own_simulation_random_when_ready()
	{
		var first = new ForgeEntity();
		var second = new ForgeEntity();
		Root.AddChild(first);
		Root.AddChild(second);

		try
		{
			first.Random.Should().NotBeNull();
			((IForgeEntity)first).Random.Should().BeSameAs(first.Random);
			first.Random.Seed.Should().NotBe(second.Random.Seed);
		}
		finally
		{
			first.Free();
			second.Free();
		}
	}

	[TestCase]
	[RequireGodotRuntime]
	public void Effects_advance_on_the_physics_tick_and_not_on_the_frame()
	{
		var entity = new ForgeEntity();
		Root.AddChild(entity);

		try
		{
			entity.EffectsManager.ApplyEffect(new Effect(OneStep(), new EffectOwnership(entity, entity)));

			entity._Process(1.0);
			entity.EffectsManager.GetActiveEffects().Should().ContainSingle("a frame no longer counts down effects");

			entity._PhysicsProcess(Step);
			entity.EffectsManager.GetActiveEffects().Should().BeEmpty("one physics tick uses up the one-step effect");
		}
		finally
		{
			entity.Free();
		}
	}

	[TestCase]
	[RequireGodotRuntime]
	public void The_bootstrap_restarts_every_entity_random_before_any_entity_advances()
	{
		var first = new ForgeEntity();
		var second = new ForgeEntity();
		Root.AddChild(first);
		Root.AddChild(second);

		try
		{
			first.Random.NextInt64();
			second.Random.NextInt64();

			Root.GetChildren().OfType<ForgeBootstrap>().Single()._PhysicsProcess(Step);

			long tick = ForgeManagers.Instance.Clock.Tick;
			second.Random.NextInt64().Should().Be(Draws(second.Random.Seed, tick)[0]);
			first.Random.NextInt64().Should().Be(Draws(first.Random.Seed, tick)[0]);
			first._PhysicsProcess(Step);
			first.Random.NextInt64().Should().Be(Draws(first.Random.Seed, tick)[1], "advancing does not restart it");
		}
		finally
		{
			first.Free();
			second.Free();
		}
	}

	[TestCase]
	[RequireGodotRuntime]
	public async Task An_entity_entering_before_the_bootstrap_in_a_physics_step_advances_that_step()
	{
		var spawner = new EarlySpawner();
		Root.AddChild(spawner);

		try
		{
			for (int frame = 0; frame < 60 && spawner.EffectsAfterItsStep is null; frame++)
			{
				await Root.ToSignal(Root.GetTree(), SceneTree.SignalName.ProcessFrame);
			}

			spawner.EffectsAfterItsStep.Should().Be(
				0,
				"the tick its step began is one it runs, as a server's spawn sent then says to the client predicting it");
		}
		finally
		{
			spawner.Spawned?.Free();
			spawner.Free();
		}
	}

	[TestCase]
	[RequireGodotRuntime]
	public void The_bootstrap_restarts_randoms_while_the_tree_is_paused()
	{
		Root.GetChildren().OfType<ForgeBootstrap>().Single().ProcessMode.Should().Be(
			Node.ProcessModeEnum.Always,
			"an entity set to process while paused still advances, so its random must still restart");
	}

	private static long[] Draws(ulong seed, long tick)
	{
		var random = new DeterministicRandom(seed);
		random.BeginTick(tick);
		return [random.NextInt64(), random.NextInt64()];
	}

	private static EffectData OneStep()
	{
		return new EffectData(
			"One step",
			new DurationData(
				DurationType.HasDuration,
				new ModifierMagnitude(MagnitudeCalculationType.ScalableFloat, new ScalableFloat((float)Step))));
	}

	// Spawns an entity in its physics step, ahead of the bootstrap as a server session's update does, and counts the
	// entity's effects at the start of the next step.
	private sealed partial class EarlySpawner : Node
	{
		public ForgeEntity? Spawned { get; private set; }

		public int? EffectsAfterItsStep { get; private set; }

		public EarlySpawner()
		{
			ProcessPhysicsPriority = int.MinValue;
		}

		public override void _PhysicsProcess(double delta)
		{
			if (Spawned is not null)
			{
				EffectsAfterItsStep ??= Spawned.EffectsManager.GetActiveEffects().Count();
				return;
			}

			Spawned = new ForgeEntity();
			Root.AddChild(Spawned);
			Spawned.EffectsManager.ApplyEffect(new Effect(OneStep(), new EffectOwnership(Spawned, Spawned)));
		}
	}
}
