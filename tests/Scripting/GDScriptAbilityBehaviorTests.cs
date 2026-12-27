// Copyright © Gamesmiths Guild.

using System.Linq;
using FluentAssertions;
using Gamesmiths.Forge.Abilities;
using Gamesmiths.Forge.Attributes;
using Gamesmiths.Forge.Core;
using Gamesmiths.Forge.Effects;
using Gamesmiths.Forge.Effects.Duration;
using Gamesmiths.Forge.Effects.Magnitudes;
using Gamesmiths.Forge.Effects.Modifiers;
using Gamesmiths.Forge.Events;
using Gamesmiths.Forge.Godot.Core;
using Gamesmiths.Forge.Godot.Nodes;
using Gamesmiths.Forge.Godot.Resources;
using Gamesmiths.Forge.Godot.Resources.Abilities;
using Gamesmiths.Forge.Godot.Scripting;
using Gamesmiths.Forge.Tags;
using GdUnit4;
using Godot;

namespace Gamesmiths.Forge.Godot.Tests.Scripting;

/// <summary>
/// An ability written in GDScript runs through <see cref="GDScriptAbilityBehavior"/>, and reaches its entity through
/// the GDScript members of <see cref="ForgeEntity"/>.
/// </summary>
[TestSuite]
public class GDScriptAbilityBehaviorTests
{
	private const string Fixture = "res://tests/Scripting/recording_ability.gd";
	private const double Step = 1.0 / 60.0;

	private static Window Root => ((SceneTree)Engine.GetMainLoop()).Root;

	[TestCase]
	[RequireGodotRuntime]
	public void An_activation_runs_the_script_s_callbacks_on_a_copy_of_it()
	{
		Resource script = Script();
		ForgeAbilityData ability = Ability(script);
		ForgeEntity entity = Entity(ability, out AbilityHandle handle);

		try
		{
			entity.Call(ForgeEntity.MethodName.TryActivateAbility, ability).AsBool().Should().BeTrue();
			entity.Abilities.UpdateAbilities(Step);
			entity.Abilities.FixedUpdateAbilities(Step);
			handle.Cancel();

			Log(entity).Should().Equal(
				"started level=1 committed=true data=<null>",
				"health=100 max=1000",
				"damageable=true burning=false",
				"effect valid=true stacks=1",
				"update",
				"fixed_update",
				"ended effect valid=false");
			entity.EffectsManager.GetActiveEffects().Should().BeEmpty();
			script.Get("_entity").VariantType.Should().Be(Variant.Type.Nil, "each instance runs its own copy");
		}
		finally
		{
			entity.Free();
		}
	}

	[TestCase]
	[RequireGodotRuntime]
	public void Subscriptions_deliver_until_cancelled()
	{
		ForgeEntity entity = Entity(Ability(Script()), out AbilityHandle handle);

		try
		{
			handle.TryActivate(out _).Should().BeTrue();
			Heal(entity);
			entity.RaiseEvent("event.damage.taken", entity, null, 3, "fire");
			handle.Cancel();
			Heal(entity);
			entity.RaiseEvent("event.damage.taken", entity, null, 3, "fire");

			Log(entity).Skip(4).Should().Equal(
				"health 105 +5",
				"damage taken self=true target=<null> magnitude=3.0 payload=fire",
				"ended effect valid=false");
		}
		finally
		{
			entity.Free();
		}
	}

	[TestCase]
	[RequireGodotRuntime]
	public void Input_reads_follow_the_entity_s_input()
	{
		var entity = new ForgeEntity();
		Root.AddChild(entity);

		try
		{
			entity.WasInputPressed("skill_3").Should().BeFalse("the entity has no input");

			entity.Input = new EntityInput(new InputActionSet(["skill_3"]));
			entity.Input.Submit(new InputFrame { Held = 1, Pressed = 1 });
			EntitySimulation.Tick(entity, 1, 1.0 / 60.0);

			entity.WasInputPressed("skill_3").Should().BeTrue();
			entity.IsInputHeld("skill_3").Should().BeTrue();
			entity.IsInputHeld("skill_1").Should().BeFalse("the input doesn't carry it");

			entity.Input.Submit(new InputFrame { Held = 1 });
			EntitySimulation.Tick(entity, 2, 1.0 / 60.0);

			entity.WasInputPressed("skill_3").Should().BeFalse();
			entity.IsInputHeld("skill_3").Should().BeTrue();
		}
		finally
		{
			entity.Free();
		}
	}

	[TestCase]
	[RequireGodotRuntime]
	public void Activation_data_and_event_payloads_reach_the_script()
	{
		ForgeAbilityData ability = Ability(Script());
		ability.TriggerSource = TriggerSource.Event;
		ability.TriggerTag = new ForgeTag { Tag = "event.damage.taken" };
		ForgeEntity entity = Entity(ability, out AbilityHandle handle);

		try
		{
			entity.GetAbility(ability)!.TryActivate(null, Vector3.Right).Should().BeTrue();
			handle.Cancel();
			entity.RaiseEvent("event.damage.taken", entity, null, 3, "fire");
			handle.Cancel();

			Log(entity).Where(x => x.StartsWith("started", System.StringComparison.Ordinal)).Should().Equal(
				"started level=1 committed=true data=(1.0, 0.0, 0.0)",
				"started level=1 committed=true data=fire");
		}
		finally
		{
			entity.Free();
		}
	}

	[TestCase]
	[RequireGodotRuntime]
	public void An_effect_the_script_makes_has_the_ability_s_owner_source_and_level()
	{
		var script = (Resource)Inline("""
			extends ForgeAbilityScript

			func _on_started(context: ForgeAbilityContext) -> void:
				var owner: ForgeEntity = context.Owner
				owner.set_meta("spec", context.CreateEffect(ForgeEffectData.new()))
			""").New().AsGodotObject();
		ForgeEntity entity = Entity(Ability(script), out _);
		var source = new ForgeEntity();
		Root.AddChild(source);

		try
		{
			AbilityHandle handle = entity.Abilities.GrantAbilityPermanently(
				Ability(script).GetAbilityData(), 3, LevelComparison.None, source);
			handle.TryActivate(out _).Should().BeTrue();

			var spec = (ForgeEffectSpec)entity.GetMeta("spec").AsGodotObject();
			spec.Owner.Should().BeSameAs(entity);
			spec.Source.Should().BeSameAs(source);
			spec.Level.Should().Be(3);
		}
		finally
		{
			entity.Free();
			source.Free();
		}
	}

	[TestCase]
	[RequireGodotRuntime]
	public void Events_raised_from_csharp_trigger_the_script_with_their_payload_converted()
	{
		var script = (Resource)Inline("""
			extends ForgeAbilityScript

			func _on_started(context: ForgeAbilityContext) -> void:
				var owner: ForgeEntity = context.Owner
				var heard: Array = owner.get_meta("heard", [])
				heard.append(context.Data.kind if context.Data != null else "none")
				owner.set_meta("heard", heard)
			""").New().AsGodotObject();
		ForgeAbilityData ability = Ability(script);
		ability.TriggerSource = TriggerSource.Event;
		ability.TriggerTag = new ForgeTag { Tag = "event.damage.taken" };
		ForgeEntity entity = Entity(ability, out AbilityHandle handle);
		TagContainer damageTaken = Tag.RequestTag(ForgeManagers.Instance.TagsManager, "event.damage.taken")
			.GetSingleTagContainer()!;

		try
		{
			entity.Events.Raise(new EventData<Damage> { EventTags = damageTaken, Payload = new Damage("frost") });
			handle.Cancel();
			entity.Events.Raise(new EventData { EventTags = damageTaken });
			handle.Cancel();

			entity.GetMeta("heard").AsStringArray().Should().Equal("frost", "none");
		}
		finally
		{
			entity.Free();
		}
	}

	[TestCase]
	[RequireGodotRuntime]
	public void Lambdas_and_bound_callables_receive_subscriptions()
	{
		ForgeEntity entity = Entity(Ability(Script()), out _);
		GodotObject listener = Inline("""
			extends RefCounted

			var heard: Array[String] = []

			func listen(entity: ForgeEntity) -> void:
				entity.SubscribeAttribute("TestScriptAttributes.Health", func(value: int, _change: int) -> void:
					heard.append("lambda %d" % value))
				entity.SubscribeEvent("event.damage.taken", _on_damage.bind("bound"))

			func _on_damage(_source, _target, magnitude: float, _payload, how: String) -> void:
				heard.append("%s %s" % [how, magnitude])
			""").New().AsGodotObject();

		try
		{
			listener.Call("listen", entity);
			Heal(entity);
			entity.RaiseEvent("event.damage.taken", null, null, 2, default);

			listener.Get("heard").AsStringArray().Should().Equal("lambda 105", "bound 2.0");
		}
		finally
		{
			entity.Free();
		}
	}

	[TestCase]
	[RequireGodotRuntime]
	public void Each_run_gets_its_own_arrays_and_its_data_again_when_it_ends()
	{
		var script = (Resource)Inline("""
			extends ForgeAbilityScript

			@export var seen: Array = []

			func _on_started(context: ForgeAbilityContext) -> void:
				seen.append(context.Data)
				var owner: ForgeEntity = context.Owner
				owner.set_meta("seen", seen.size())

			func _on_ended(context: ForgeAbilityContext) -> void:
				var owner: ForgeEntity = context.Owner
				owner.set_meta("ended", context.Data)
			""").New().AsGodotObject();
		ForgeAbilityData ability = Ability(script);
		ForgeEntity entity = Entity(ability, out AbilityHandle handle);

		try
		{
			for (int run = 0; run < 2; run++)
			{
				entity.GetAbility(ability)!.TryActivate(null, run).Should().BeTrue();
				handle.Cancel();

				entity.GetMeta("seen").AsInt32().Should().Be(1, "each run starts from the template's empty array");
				entity.GetMeta("ended").AsInt32().Should().Be(run);
			}

			script.Get("seen").AsGodotArray().Should().BeEmpty();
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

	private static Resource Script()
	{
		var script = (Resource)GD.Load<GDScript>(Fixture).New().AsGodotObject();
		script.Set("effect", new ForgeEffectData { DurationType = DurationType.Infinite });
		return script;
	}

	private static ForgeAbilityData Ability(Resource script)
	{
		return new ForgeAbilityData
		{
			Name = "Scripted",
			AbilityBehavior = new GDScriptAbilityBehavior { Behavior = script },
		};
	}

	private static ForgeEntity Entity(ForgeAbilityData ability, out AbilityHandle handle)
	{
		var entity = new ForgeEntity
		{
			BaseTags = new ForgeTagContainer { ContainerTags = ["trait.damageable"] },
		};

		Root.AddChild(entity);
		entity.Attributes.AddAttributeSet(new TestScriptAttributes());
		handle = entity.Abilities.GrantAbilityPermanently(ability.GetAbilityData(), 1, LevelComparison.None, null);
		return entity;
	}

	private static void Heal(ForgeEntity entity)
	{
		var heal = new EffectData(
			"Heal",
			new DurationData(DurationType.Instant),
			[
				new Modifier(
					"TestScriptAttributes.Health",
					ModifierOperation.FlatBonus,
					new ModifierMagnitude(MagnitudeCalculationType.ScalableFloat, new ScalableFloat(5))),
			]);

		entity.EffectsManager.ApplyEffect(new Effect(heal, new EffectOwnership(entity, entity)));
	}

	private static string[] Log(ForgeEntity entity)
	{
		return [.. entity.GetMeta("log").AsGodotArray().Select(x => x.AsString())];
	}

	private sealed record Damage(string Kind);

	private sealed class TestScriptAttributes : AttributeSet
	{
		public EntityAttribute Health { get; }

		public TestScriptAttributes()
		{
			Health = InitializeAttribute(nameof(Health), 100, 0, 1000);
		}
	}
}
