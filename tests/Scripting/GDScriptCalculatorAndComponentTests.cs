// Copyright © Gamesmiths Guild.

using System.Linq;
using FluentAssertions;
using Gamesmiths.Forge.Attributes;
using Gamesmiths.Forge.Core;
using Gamesmiths.Forge.Effects;
using Gamesmiths.Forge.Effects.Duration;
using Gamesmiths.Forge.Effects.Magnitudes;
using Gamesmiths.Forge.Effects.Modifiers;
using Gamesmiths.Forge.Effects.Stacking;
using Gamesmiths.Forge.Godot.Nodes;
using Gamesmiths.Forge.Godot.Resources;
using Gamesmiths.Forge.Godot.Resources.Calculators;
using Gamesmiths.Forge.Godot.Resources.Components;
using Gamesmiths.Forge.Godot.Resources.Magnitudes;
using Gamesmiths.Forge.Godot.Scripting;
using GdUnit4;
using Godot;

namespace Gamesmiths.Forge.Godot.Tests.Scripting;

/// <summary>
/// Custom calculators and effect components written in GDScript run through <see cref="GDScriptCustomCalculator"/>
/// and <see cref="GDScriptEffectComponent"/>.
/// </summary>
[TestSuite]
public class GDScriptCalculatorAndComponentTests
{
	private static Window Root => ((SceneTree)Engine.GetMainLoop()).Root;

	[TestCase]
	[RequireGodotRuntime]
	public void A_calculator_reads_its_captures_live_with_the_level_and_context_data()
	{
		ForgeEffectData effect = Calculated();

		var strengthen = new ForgeEffectData
		{
			Name = "Strengthen",
			DurationType = DurationType.Instant,
			Modifiers =
			[
				new ForgeModifier
				{
					Attribute = "TestScriptAttributes.Strength",
					Operation = ModifierOperation.FlatBonus,
					CalculationType = MagnitudeCalculationType.ScalableFloat,
					ScalableFloat = new ForgeScalableFloat(5),
				},
			],
		};

		ForgeEntity entity = Entity();

		try
		{
			effect.CreateEffect(entity, entity, 3).ApplyTo(entity, 4.0f);

			entity.GetAttributeValue("TestScriptAttributes.Health").Should().Be(127, "100 + 2 × 10 strength + 3 + 4");

			strengthen.CreateEffect(entity, entity, 1).ApplyTo(entity, default);

			entity.GetAttributeValue("TestScriptAttributes.Health").Should().Be(137, "strength is captured live");
		}
		finally
		{
			entity.Free();
		}
	}

	[TestCase]
	[RequireGodotRuntime]
	public void A_calculator_reads_typed_context_data_applied_from_csharp()
	{
		ForgeEntity entity = Entity();

		try
		{
			entity.EffectsManager.ApplyEffect(
				new Effect(Calculated().GetEffectData(), new EffectOwnership(entity, entity), 3),
				4.0f);

			entity.GetAttributeValue("TestScriptAttributes.Health").Should().Be(127, "100 + 2 × 10 strength + 3 + 4");
		}
		finally
		{
			entity.Free();
		}
	}

	[TestCase]
	[RequireGodotRuntime]
	public void A_calculator_s_reused_context_lets_go_of_its_target_after_the_call()
	{
		var script = new GDScript
		{
			SourceCode = """
				extends ForgeCalculatorScript

				static var kept: ForgeCalculatorContext

				func _calculate(context: ForgeCalculatorContext) -> float:
					kept = context
					return 1.0 if context.Target != null else 0.0
				""",
		};
		script.Reload();
		ForgeEffectData effect = Calculated();
		effect.Modifiers![0].CustomCalculatorClass =
			new GDScriptCustomCalculator { Calculator = (Resource)script.New().AsGodotObject() };
		ForgeEntity entity = Entity();

		try
		{
			entity.ApplyEffect(effect, null);

			entity.GetAttributeValue("TestScriptAttributes.Health").Should().Be(101);
			((ForgeCalculatorContext)script.Get("kept").AsGodotObject()).Target.Should().BeNull();
		}
		finally
		{
			entity.Free();
		}
	}

	[TestCase]
	[RequireGodotRuntime]
	public void A_component_follows_its_effect_and_each_active_application_runs_its_own_copy()
	{
		Resource component = New("recording_component.gd");
		ForgeEffectData effect = Persistent(component);
		ForgeEntity first = Entity();
		ForgeEntity second = Entity();

		try
		{
			ForgeActiveEffect active = effect.CreateEffect(first, first, 2).ApplyTo(first, default)!;
			effect.CreateEffect(first, first, 2).ApplyTo(second, default).Should().NotBeNull();
			active.Handle.SetInhibit(true);
			active.Remove();

			Log(first).Should().Equal(
				"can_apply level=2 owner=true",
				"added stacks=1 level=2",
				"applied",
				"post_added",
				"changed 1",
				"unapplied removed=true reason=REMOVED");
			Log(second).Should().Equal(
				"can_apply level=2 owner=false",
				"added stacks=1 level=2",
				"applied",
				"post_added");

			first.GetMeta("component").Should().NotBe(second.GetMeta("component"));
			second.GetMeta("component").AsGodotObject().Get("changes").AsInt32().Should().Be(0);
			component.Get("changes").AsInt32().Should().Be(0, "the effect's own copy is left alone");

			second.SetMeta("blocked", true);
			effect.CreateEffect(first, first, 2).ApplyTo(second, default).Should().BeNull();
		}
		finally
		{
			first.Free();
			second.Free();
		}
	}

	[TestCase]
	[RequireGodotRuntime]
	public void A_component_hears_a_stack_bring_its_effect_another_owner()
	{
		ForgeEffectData effect = Persistent(New("recording_component.gd"));
		effect.CanStack = true;
		effect.StackLimit = new ForgeScalableInt(3);
		effect.SourcePolicy = StackPolicy.AggregateByTarget;
		effect.InstigatorOverridePolicy = StackOwnerOverridePolicy.Override;
		ForgeEntity target = Entity();
		ForgeEntity other = Entity();

		try
		{
			effect.CreateEffect(target, target, 1).ApplyTo(target, default);
			effect.CreateEffect(target, target, 1).ApplyTo(target, default);
			Log(target).Should().NotContain(x => x.StartsWith("owned"), "the owner is the same");

			effect.CreateEffect(other, other, 1).ApplyTo(target, default);
			Log(target).Should().ContainSingle(x => x.StartsWith("owned")).Which.Should().Be("owned owner=false");
		}
		finally
		{
			target.Free();
			other.Free();
		}
	}

	[TestCase]
	[RequireGodotRuntime]
	public void An_instant_effect_s_component_hears_it_apply_and_execute()
	{
		var effect = new ForgeEffectData
		{
			Name = "Instant",
			DurationType = DurationType.Instant,
			Components = [new GDScriptEffectComponent { Component = New("recording_component.gd") }],
		};

		ForgeEntity entity = Entity();

		try
		{
			effect.CreateEffect(entity, entity, 1).ApplyTo(entity, default);

			Log(entity).Should().Equal("can_apply level=1 owner=true", "applied", "executed");
		}
		finally
		{
			entity.Free();
		}
	}

	[TestCase]
	[RequireGodotRuntime]
	public void A_restore_puts_a_component_s_variables_back_and_lets_go_and_takes_hold_again()
	{
		ForgeEffectData effect = Persistent(New("recording_component.gd"));
		ForgeEntity entity = Entity();

		try
		{
			ForgeActiveEffect active = effect.CreateEffect(entity, entity, 1).ApplyTo(entity, default)!;
			EntitySnapshot snapshot = EntitySimulation.CaptureSnapshot(entity);
			active.Handle.SetInhibit(true);
			entity.GetMeta("component").AsGodotObject().Get("changes").AsInt32().Should().Be(1);

			EntitySimulation.RestoreSnapshot(entity, snapshot);

			entity.GetMeta("component").AsGodotObject().Get("changes").AsInt32().Should().Be(0);
			Log(entity).Should().EndWith(["detach", "attach"]);
		}
		finally
		{
			entity.Free();
		}
	}

	private static ForgeEffectData Persistent(Resource component)
	{
		return new ForgeEffectData
		{
			Name = "Persistent",
			DurationType = DurationType.Infinite,
			Components = [new GDScriptEffectComponent { Component = component }],
		};
	}

	private static ForgeEffectData Calculated()
	{
		return new ForgeEffectData
		{
			Name = "Calculated",
			DurationType = DurationType.Infinite,
			Modifiers =
			[
				new ForgeModifier
				{
					Attribute = "TestScriptAttributes.Health",
					Operation = ModifierOperation.FlatBonus,
					CalculationType = MagnitudeCalculationType.CustomCalculatorClass,
					CustomCalculatorClass =
						new GDScriptCustomCalculator { Calculator = New("recording_calculator.gd") },
				},
			],
		};
	}

	private static ForgeEntity Entity()
	{
		var entity = new ForgeEntity();
		Root.AddChild(entity);
		entity.Attributes.AddAttributeSet(new TestScriptAttributes());
		return entity;
	}

	private static Resource New(string fixture)
	{
		return (Resource)GD.Load<GDScript>($"res://tests/Scripting/{fixture}").New().AsGodotObject();
	}

	private static string[] Log(ForgeEntity entity)
	{
		return [.. entity.GetMeta("log").AsGodotArray().Select(x => x.AsString())];
	}

	private sealed class TestScriptAttributes : AttributeSet
	{
		public EntityAttribute Health { get; }

		public EntityAttribute Strength { get; }

		public TestScriptAttributes()
		{
			Health = InitializeAttribute(nameof(Health), 100, 0, 1000);
			Strength = InitializeAttribute(nameof(Strength), 10, 0, 100);
		}
	}
}
