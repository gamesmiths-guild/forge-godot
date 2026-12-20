// Copyright © Gamesmiths Guild.

using FluentAssertions;
using Gamesmiths.Forge.Attributes;
using Gamesmiths.Forge.Godot.Editor.Attributes;
using Gamesmiths.Forge.Godot.Nodes;
using GdUnit4;

namespace Gamesmiths.Forge.Godot.Tests.Nodes;

/// <summary>
/// A <see cref="ForgeAttributeSet"/> starts its class's attributes at the values set on the node, even past the
/// class's own range.
/// </summary>
[TestSuite]
public class ForgeAttributeSetTests
{
	[TestCase]
	[RequireGodotRuntime]
	public void Initial_values_beyond_the_class_s_range_apply()
	{
		var node = new ForgeAttributeSet
		{
			AttributeSetClass = nameof(InitialValueStats),
			InitialAttributeValues = new()
			{
				["Health"] = new AttributeValues(300, 0, 500),
				["Armor"] = new AttributeValues(250, 200, 300),
			},
		};

		try
		{
			var set = (InitialValueStats)node.GetAttributeSet()!;

			set.Health.CurrentValue.Should().Be(300, "the maximum is raised before the value is set");
			set.Armor.Min.Should().Be(200, "the minimum is above the class's maximum of 100");
			set.Armor.CurrentValue.Should().Be(250);
		}
		finally
		{
			node.Free();
		}
	}

	internal sealed class InitialValueStats : AttributeSet
	{
		public EntityAttribute Health { get; }

		public EntityAttribute Armor { get; }

		public InitialValueStats()
		{
			Health = InitializeAttribute(nameof(Health), 50, 0, 100);
			Armor = InitializeAttribute(nameof(Armor), 10, 0, 100);
		}
	}
}
