// Copyright © Gamesmiths Guild.

using System.Linq;
using FluentAssertions;
using Gamesmiths.Forge.Abilities;
using Gamesmiths.Forge.Core;
using Gamesmiths.Forge.Godot.Core.Statescript.Providers;
using Gamesmiths.Forge.Godot.Nodes;
using Gamesmiths.Forge.Godot.Resources.Abilities;
using GdUnit4;
using Godot;
using Godot.Collections;

namespace Gamesmiths.Forge.Godot.Tests.Scripting;

/// <summary>
/// A GDScript ability takes the aim an input binding builds, and one that says it can be predicted takes part in
/// entity snapshots: a restore puts its variables back and lets go of and takes hold of what it holds.
/// </summary>
[TestSuite]
public class GDScriptPredictionTests
{
	private const string Predicted = "res://tests/Scripting/predicted_ability.gd";
	private const double Step = 1.0 / 60.0;

	private static Window Root => ((SceneTree)Engine.GetMainLoop()).Root;

	[TestCase]
	[RequireGodotRuntime]
	public void An_input_binding_s_aim_reaches_the_script_as_a_dictionary()
	{
		ForgeEntity entity = Entity(Predicted, out AbilityHandle handle);

		try
		{
			handle.TryActivate(
				new AimActivationData(Vector3.Zero, Vector3.Forward, new Vector3(0, 0, -4)),
				out _).Should().BeTrue();

			Dictionary aim = entity.GetMeta("data").AsGodotDictionary();
			aim["origin"].AsVector3().Should().Be(Vector3.Zero);
			aim["direction"].AsVector3().Should().Be(Vector3.Forward);
			aim["target_point"].AsVector3().Should().Be(new Vector3(0, 0, -4));

			handle.Cancel();
			handle.TryActivate(
				new AimActivationData2D(Vector2.Zero, Vector2.Right, new Vector2(3, 0)),
				out _).Should().BeTrue();

			entity.GetMeta("data").AsGodotDictionary()["direction"].AsVector2().Should().Be(Vector2.Right);
		}
		finally
		{
			entity.Free();
		}
	}

	[TestCase]
	[RequireGodotRuntime]
	public void A_restore_puts_a_predicted_script_s_run_back_and_it_goes_on_from_there()
	{
		ForgeEntity entity = Entity(Predicted, out AbilityHandle handle);

		try
		{
			handle.TryActivate(out _).Should().BeTrue();
			EntitySimulation.Tick(entity, 1, Step);
			EntitySimulation.Tick(entity, 2, Step);
			EntitySnapshot snapshot = EntitySimulation.CaptureSnapshot(entity);

			for (int tick = 3; tick <= 5; tick++)
			{
				EntitySimulation.Tick(entity, tick, Step);
			}

			handle.IsActive.Should().BeFalse("the script ended itself on its fifth tick");

			EntitySimulation.RestoreSnapshot(entity, snapshot);

			handle.IsActive.Should().BeTrue();
			GodotObject run = entity.GetMeta("run").AsGodotObject();
			run.Get("ticks").AsInt32().Should().Be(2);
			run.Get("counted").AsInt32Array().Should().Equal([1, 2], "an array is copied, not shared");

			entity.RaiseEvent("event.damage.taken", null, null, 1, default);
			EntitySimulation.Tick(entity, 3, Step);

			Log(entity).Should().Equal("started", "ended", "hit at 2");
			handle.IsActive.Should().BeTrue();

			EntitySimulation.Tick(entity, 4, Step);
			EntitySimulation.Tick(entity, 5, Step);

			handle.IsActive.Should().BeFalse("the restored run ends on its fifth tick again");
			entity.RaiseEvent("event.damage.taken", null, null, 1, default);
			Log(entity).Should().Equal("started", "ended", "hit at 2", "ended");
		}
		finally
		{
			entity.Free();
		}
	}

	[TestCase]
	[RequireGodotRuntime]
	public void A_restore_to_before_a_predicted_run_drops_it_without_ending_it()
	{
		ForgeEntity entity = Entity(Predicted, out AbilityHandle handle);

		try
		{
			EntitySnapshot snapshot = EntitySimulation.CaptureSnapshot(entity);
			handle.TryActivate(out _).Should().BeTrue();
			EntitySimulation.Tick(entity, 1, Step);

			EntitySimulation.RestoreSnapshot(entity, snapshot);
			entity.RaiseEvent("event.damage.taken", null, null, 1, default);

			handle.IsActive.Should().BeFalse();
			Log(entity).Should().Equal("started", "dropped");
		}
		finally
		{
			entity.Free();
		}
	}

	[TestCase]
	[RequireGodotRuntime]
	public void A_script_that_isn_t_predicted_stays_out_of_snapshots()
	{
		ForgeEntity entity = Entity(null, out AbilityHandle handle);

		try
		{
			EntitySnapshot snapshot = EntitySimulation.CaptureSnapshot(entity);
			handle.TryActivate(out _).Should().BeTrue();

			EntitySimulation.RestoreSnapshot(entity, snapshot);

			handle.IsActive.Should().BeTrue("a restore leaves a run it can't reach as it is");
			handle.Cancel();
		}
		finally
		{
			entity.Free();
		}
	}

	private static ForgeEntity Entity(string? fixture, out AbilityHandle handle)
	{
		// No fixture: a script that overrides nothing, so isn't predicted.
		GDScript gdScript = fixture is null
			? new GDScript { SourceCode = "extends ForgeAbilityScript\n" }
			: GD.Load<GDScript>(fixture);
		gdScript.Reload();
		var script = (Resource)gdScript.New().AsGodotObject();

		var ability = new ForgeAbilityData
		{
			Name = "Scripted",
			AbilityBehavior = new GDScriptAbilityBehavior { Behavior = script },
		};

		var entity = new ForgeEntity();
		Root.AddChild(entity);
		handle = entity.Abilities.GrantAbilityPermanently(ability.GetAbilityData(), 1, LevelComparison.None, null);
		return entity;
	}

	private static string[] Log(ForgeEntity entity)
	{
		return [.. entity.GetMeta("log").AsGodotArray().Select(x => x.AsString())];
	}
}
