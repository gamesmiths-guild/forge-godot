// Copyright © Gamesmiths Guild.

using System.Linq;
using FluentAssertions;
using Gamesmiths.Forge.Abilities;
using Gamesmiths.Forge.Core;
using Gamesmiths.Forge.Effects.Duration;
using Gamesmiths.Forge.Godot.Nodes;
using Gamesmiths.Forge.Godot.Resources;
using Gamesmiths.Forge.Godot.Resources.Abilities;
using Gamesmiths.Forge.Godot.Scripting;
using GdUnit4;
using Godot;
using GodotDictionary = Godot.Collections.Dictionary;

namespace Gamesmiths.Forge.Godot.Tests.Scripting;

/// <summary>
/// The parts of the GDScript API that read an entity's random and effects, hear failed activations, and apply context
/// data that C# reads typed.
/// </summary>
[TestSuite]
public class ScriptingApiTests
{
	private static Window Root => ((SceneTree)Engine.GetMainLoop()).Root;

	[TestCase]
	[RequireGodotRuntime]
	public void Entities_with_the_same_seed_draw_the_same_numbers_in_range()
	{
		ForgeEntity first = Entity(seed: 7);
		ForgeEntity second = Entity(seed: 7);

		try
		{
			int[] firstRolls = [.. Enumerable.Range(0, 20).Select(_ => first.RandomInt(1, 6))];
			int[] secondRolls = [.. Enumerable.Range(0, 20).Select(_ => second.RandomInt(1, 6))];

			firstRolls.Should().Equal(secondRolls).And.OnlyContain(x => x >= 1 && x <= 6);
			first.RandomFloat(2, 3).Should().Be(second.RandomFloat(2, 3)).And.BeInRange(2, 3);
		}
		finally
		{
			first.Free();
			second.Free();
		}
	}

	[TestCase]
	[RequireGodotRuntime]
	public void A_random_float_stays_below_the_maximum_where_floats_are_coarse()
	{
		ForgeEntity entity = Entity(seed: 7);

		try
		{
			// Floats near a million are 0.0625 apart, so the highest draws round up to the maximum.
			Enumerable.Range(0, 500).Select(_ => entity.RandomFloat(1000000, 1000001))
				.Should().OnlyContain(x => x >= 1000000 && x < 1000001);
			entity.RandomFloat(5, 5).Should().Be(5);
		}
		finally
		{
			entity.Free();
		}
	}

	[TestCase]
	[RequireGodotRuntime]
	public void Active_effects_list_with_their_names_and_durations()
	{
		ForgeEntity entity = Entity(seed: 1);

		try
		{
			entity.ApplyEffect(new ForgeEffectData { Name = "Lasting", DurationType = DurationType.Infinite }, null);

			ForgeActiveEffect effect = entity.GetActiveEffects().Should().ContainSingle().Subject;
			effect.Name.Should().Be("Lasting");
			effect.TotalDuration.Should().Be(-1);
		}
		finally
		{
			entity.Free();
		}
	}

	[TestCase]
	[RequireGodotRuntime]
	public void A_failed_activation_reaches_the_script_with_its_reasons()
	{
		var ability = new ForgeAbilityData
		{
			Name = "Picky",
			ActivationRequiredTags = new ForgeTagContainer { ContainerTags = ["trait.damageable"] },
		};
		ForgeEntity entity = Entity(seed: 1);
		GodotObject listener = Inline("""
			extends RefCounted

			var heard: Array = []

			func listen(entity: ForgeEntity) -> void:
				entity.SubscribeAbilityActivationFailed(_on_failed)

			func _on_failed(ability, reasons: PackedStringArray) -> void:
				heard.append(ability.IsActive)
				heard.append_array(reasons)
			""").New().AsGodotObject();

		try
		{
			entity.Abilities.GrantAbilityPermanently(ability.GetAbilityData(), 1, LevelComparison.None, null);
			listener.Call("listen", entity);

			entity.TryActivateAbility(ability).Should().BeFalse();

			listener.Get("heard").AsGodotArray().Select(x => x.ToString()).Should()
				.Equal("false", nameof(AbilityActivationFailures.OwnerTagRequirements));
		}
		finally
		{
			entity.Free();
		}
	}

	[TestCase]
	[RequireGodotRuntime]
	public void Simple_context_data_from_gdscript_is_applied_as_its_csharp_type()
	{
		ForgeEntity entity = Entity(seed: 1);
		ForgeEffectSpec Spec()
		{
			return new ForgeEffectData { Name = "Lasting", DurationType = DurationType.Infinite }
			.CreateEffect(entity, entity, 1);
		}

		try
		{
			Spec().ApplyTo(entity, 2.5)!.Handle.TryGetContextData(out float amount).Should().BeTrue();
			amount.Should().Be(2.5f);
			Spec().ApplyTo(entity, 3)!.Handle.TryGetContextData(out int count).Should().BeTrue();
			count.Should().Be(3);
			Spec().ApplyTo(entity, Vector3.Up)!.Handle.TryGetContextData(out Vector3 direction).Should().BeTrue();
			direction.Should().Be(Vector3.Up);

			var hit = new GodotDictionary { ["kind"] = "fire" };
			Spec().ApplyTo(entity, hit)!.Handle.TryGetContextData(out Variant data).Should().BeTrue();
			data.AsGodotDictionary()["kind"].AsString().Should().Be("fire");
		}
		finally
		{
			entity.Free();
		}
	}

	private static GDScript Inline(string source)
	{
		var script = new GDScript { SourceCode = source };
		script.Reload();
		return script;
	}

	private static ForgeEntity Entity(ulong seed)
	{
		var entity = new ForgeEntity { SpawnSeed = seed };
		Root.AddChild(entity);
		return entity;
	}
}
