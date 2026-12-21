// Copyright © Gamesmiths Guild.

using FluentAssertions;
using Gamesmiths.Forge.Effects.Duration;
using Gamesmiths.Forge.Effects.Magnitudes;
using Gamesmiths.Forge.Effects.Modifiers;
using Gamesmiths.Forge.Godot.Editor.Attributes;
using Gamesmiths.Forge.Godot.Nodes;
using Gamesmiths.Forge.Godot.Resources;
using Gamesmiths.Forge.Godot.Resources.Attributes;
using Gamesmiths.Forge.Godot.Resources.Magnitudes;
using GdUnit4;
using Godot;

namespace Gamesmiths.Forge.Godot.Tests.Scripting;

/// <summary>
/// A <see cref="ForgeAttributeSet"/> builds its set from a <see cref="ForgeAttributeSetDefinition"/> at runtime, with
/// no generated class, and runs its hooks in GDScript.
/// </summary>
[TestSuite]
public class DefinedAttributeSetTests
{
	private static Window Root => ((SceneTree)Engine.GetMainLoop()).Root;

	[TestCase]
	[RequireGodotRuntime]
	public void A_set_built_from_a_definition_takes_its_attributes_and_the_node_s_initial_values()
	{
		ForgeEntity entity = Entity(new ForgeAttributeSet
		{
			Definition = Definition(),
			InitialAttributeValues = new() { ["Health"] = new AttributeValues(80, 0, 150) },
		});

		try
		{
			entity.GetAttributeValue("RuntimeStats.Health").Should().Be(80);
			entity.GetAttributeMax("RuntimeStats.Health").Should().Be(150);
			entity.GetAttributeValue("RuntimeStats.Armor").Should().Be(5, "the definition's default stands");
		}
		finally
		{
			entity.Free();
		}
	}

	[TestCase]
	[RequireGodotRuntime]
	public void Initial_bounds_beyond_the_definition_s_range_apply()
	{
		ForgeEntity entity = Entity(new ForgeAttributeSet
		{
			Definition = Definition(),
			InitialAttributeValues = new() { ["Armor"] = new AttributeValues(250, 200, 300) },
		});

		try
		{
			entity.GetAttributeMin("RuntimeStats.Armor").Should().Be(200, "the minimum is above the definition's 50");
			entity.GetAttributeMax("RuntimeStats.Armor").Should().Be(300);
			entity.GetAttributeValue("RuntimeStats.Armor").Should().Be(250);
		}
		finally
		{
			entity.Free();
		}
	}

	[TestCase]
	[RequireGodotRuntime]
	public void The_node_s_initial_values_reach_the_hooks_as_no_change()
	{
		var script = new GDScript
		{
			SourceCode = """
				extends ForgeAttributeSetScript

				func _on_attribute_changed(attributes: ForgeAttributes, attribute: String, change: int) -> void:
					if attribute == "Health":
						attributes.SetBaseValue("Armor", -change)
				""",
		};
		script.Reload();
		ForgeEntity entity = Entity(new ForgeAttributeSet
		{
			Definition = Definition(),
			InitialAttributeValues = new() { ["Health"] = new AttributeValues(80, 0, 150) },
			Hooks = (Resource)script.New().AsGodotObject(),
		});
		var hit = new ForgeEffectData
		{
			Name = "Hit",
			DurationType = DurationType.Instant,
			Modifiers =
			[
				new ForgeModifier
				{
					Attribute = "RuntimeStats.Health",
					Operation = ModifierOperation.FlatBonus,
					CalculationType = MagnitudeCalculationType.ScalableFloat,
					ScalableFloat = new ForgeScalableFloat(-15),
				},
			],
		};

		try
		{
			entity.ApplyEffect(hit, null);

			entity.GetAttributeValue("RuntimeStats.Health").Should().Be(65);
			entity.GetAttributeValue("RuntimeStats.Armor").Should().Be(15, "the hook hears the hit's change alone");
		}
		finally
		{
			entity.Free();
		}
	}

	[TestCase]
	[RequireGodotRuntime]
	public void A_definition_still_being_filled_in_builds_no_set()
	{
		ForgeAttributeSetDefinition unnamed = Definition();
		unnamed.AttributeSetName = string.Empty;
		ForgeAttributeSetDefinition repeated = Definition();
		repeated.Attributes.Add(new ForgeAttributeDefinition { AttributeName = "health" });
		ForgeAttributeSetDefinition blank = Definition();
		blank.Attributes.Add(new ForgeAttributeDefinition());
		ForgeAttributeSetDefinition dotted = Definition();
		dotted.AttributeSetName = "Runtime.Stats";

		foreach (ForgeAttributeSetDefinition definition in new[] { unnamed, repeated, blank, dotted })
		{
			var set = new ForgeAttributeSet { Definition = definition, InitialAttributeValues = [] };
			set.GetAttributeSet().Should().BeNull();
			set.Free();
		}
	}

	[TestCase]
	[RequireGodotRuntime]
	public void The_hooks_script_hears_its_attributes_change()
	{
		var script = new GDScript
		{
			SourceCode = """
				extends ForgeAttributeSetScript

				func _on_attribute_changed(attributes: ForgeAttributes, attribute: String, _change: int) -> void:
					if attribute == "Health":
						attributes.SetBaseValue("Armor", attributes.GetValue("health") / 10)
				""",
		};
		script.Reload();
		ForgeEntity entity = Entity(new ForgeAttributeSet
		{
			Definition = Definition(),
			Hooks = (Resource)script.New().AsGodotObject(),
		});
		var hit = new ForgeEffectData
		{
			Name = "Hit",
			DurationType = DurationType.Instant,
			Modifiers =
			[
				new ForgeModifier
				{
					Attribute = "RuntimeStats.Health",
					Operation = ModifierOperation.FlatBonus,
					CalculationType = MagnitudeCalculationType.ScalableFloat,
					ScalableFloat = new ForgeScalableFloat(-20),
				},
			],
		};

		try
		{
			entity.ApplyEffect(hit, null);

			entity.GetAttributeValue("RuntimeStats.Health").Should().Be(80);
			entity.GetAttributeValue("RuntimeStats.Armor").Should().Be(8, "the hook set it from the new health");
		}
		finally
		{
			entity.Free();
		}
	}

	[TestCase]
	[RequireGodotRuntime]
	public void The_hooks_script_runs_around_each_effect_execution()
	{
		var script = new GDScript
		{
			SourceCode = """
				extends ForgeAttributeSetScript

				func _on_effect_executing(attributes: ForgeAttributes) -> void:
					attributes.SetBaseValue("Armor", 0)

				func _on_effect_executed(attributes: ForgeAttributes) -> void:
					attributes.AddToBaseValue("Health", -attributes.GetBaseValue("Armor"))
					attributes.SetBaseValue("Armor", 0)
				""",
		};
		script.Reload();
		ForgeEntity entity = Entity(new ForgeAttributeSet
		{
			Definition = Definition(),
			Hooks = (Resource)script.New().AsGodotObject(),
		});
		var hit = new ForgeEffectData
		{
			Name = "Hit",
			DurationType = DurationType.Instant,
			Modifiers =
			[
				new ForgeModifier
				{
					Attribute = "RuntimeStats.Armor",
					Operation = ModifierOperation.FlatBonus,
					CalculationType = MagnitudeCalculationType.ScalableFloat,
					ScalableFloat = new ForgeScalableFloat(25),
				},
			],
		};

		try
		{
			entity.ApplyEffect(hit, null);

			entity.GetAttributeValue("RuntimeStats.Health")
				.Should().Be(75, "the hooks cleared the armor of 5 first, then moved the hit's 25 into health");
			entity.GetAttributeValue("RuntimeStats.Armor")
				.Should().Be(0);
		}
		finally
		{
			entity.Free();
		}
	}

	[TestCase]
	[RequireGodotRuntime]
	public void The_inspector_offers_hooks_with_a_definition_and_the_class_without_one()
	{
		var set = new ForgeAttributeSet();

		try
		{
			Shown(set, nameof(ForgeAttributeSet.AttributeSetClass)).Should().BeTrue();
			Shown(set, nameof(ForgeAttributeSet.Hooks)).Should().BeFalse();

			set.Definition = Definition();

			Shown(set, nameof(ForgeAttributeSet.AttributeSetClass)).Should().BeFalse();
			Shown(set, nameof(ForgeAttributeSet.Hooks)).Should().BeTrue();
		}
		finally
		{
			set.Free();
		}
	}

	private static bool Shown(GodotObject node, string property)
	{
		foreach (global::Godot.Collections.Dictionary entry in node.GetPropertyList())
		{
			if (entry["name"].AsString() == property)
			{
				return (entry["usage"].AsInt32() & (int)PropertyUsageFlags.Editor) != 0;
			}
		}

		return false;
	}

	private static ForgeAttributeSetDefinition Definition()
	{
		return new ForgeAttributeSetDefinition
		{
			AttributeSetName = "RuntimeStats",
			Attributes =
			[
				new ForgeAttributeDefinition { AttributeName = "Health", DefaultValue = 100, MaxValue = 100 },
				new ForgeAttributeDefinition { AttributeName = "Armor", DefaultValue = 5, MaxValue = 50 },
			],
		};
	}

	private static ForgeEntity Entity(ForgeAttributeSet set)
	{
		var entity = new ForgeEntity();
		entity.AddChild(set);
		Root.AddChild(entity);
		return entity;
	}
}
