// Copyright © Gamesmiths Guild.

using System.Linq;
using FluentAssertions;
using Gamesmiths.Forge.Attributes;
using Gamesmiths.Forge.Cues;
using Gamesmiths.Forge.Effects.Duration;
using Gamesmiths.Forge.Godot.Nodes;
using Gamesmiths.Forge.Godot.Resources;
using Gamesmiths.Forge.Godot.Resources.Calculators;
using GdUnit4;
using Godot;

namespace Gamesmiths.Forge.Godot.Tests.Scripting;

/// <summary>
/// Custom executions and cue handlers written in GDScript run through <see cref="GDScriptCustomExecution"/> and
/// <see cref="GDScriptCueHandler"/>.
/// </summary>
[TestSuite]
public class GDScriptExecutionAndCueTests
{
	private static Window Root => ((SceneTree)Engine.GetMainLoop()).Root;

	[TestCase]
	[RequireGodotRuntime]
	public void An_execution_reads_its_captures_and_context_data_and_modifies_the_target()
	{
		var effect = new ForgeEffectData
		{
			Name = "Scripted",
			DurationType = DurationType.Instant,
			Executions = [new GDScriptCustomExecution { Execution = New("recording_execution.gd") }],
		};

		var entity = new ForgeEntity();
		Root.AddChild(entity);
		entity.Attributes.AddAttributeSet(new TestScriptAttributes());

		try
		{
			effect.CreateEffect(entity, entity, 2).ApplyTo(entity, 2.0f);

			Log(entity).Should().Equal("health=100 data=2.0 level=2 owner=true");
			entity.GetAttributeValue("TestScriptAttributes.Health").Should().Be(80);
		}
		finally
		{
			entity.Free();
		}
	}

	[TestCase]
	[RequireGodotRuntime]
	public void A_cue_handler_forwards_each_callback_to_its_script()
	{
		var handler = new GDScriptCueHandler { Handler = New("recording_cue.gd") };
		var entity = new ForgeEntity();
		Root.AddChild(handler);
		Root.AddChild(entity);

		try
		{
			handler.OnApply(entity, new CueParameters(7, 0.5f));
			handler.OnExecute(entity, new CueParameters(7, 0.5f));
			handler.OnUpdate(entity, null);
			handler.OnRemove(entity, true);

			Log(handler).Should().Equal(
				"apply target=true magnitude=7",
				"execute normalized=0.5",
				"update parameters=false",
				"remove interrupted=true");
		}
		finally
		{
			entity.Free();
			handler.Free();
		}
	}

	private static Resource New(string fixture)
	{
		return (Resource)GD.Load<GDScript>($"res://tests/Scripting/{fixture}").New().AsGodotObject();
	}

	private static string[] Log(Node node)
	{
		return [.. node.GetMeta("log").AsGodotArray().Select(x => x.AsString())];
	}

	private sealed class TestScriptAttributes : AttributeSet
	{
		public EntityAttribute Health { get; }

		public TestScriptAttributes()
		{
			Health = InitializeAttribute(nameof(Health), 100, 0, 1000);
		}
	}
}
