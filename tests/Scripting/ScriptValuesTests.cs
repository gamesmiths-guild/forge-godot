// Copyright © Gamesmiths Guild.

using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using Gamesmiths.Forge.Abilities;
using Gamesmiths.Forge.Attributes;
using Gamesmiths.Forge.Core;
using Gamesmiths.Forge.Effects.Duration;
using Gamesmiths.Forge.Events;
using Gamesmiths.Forge.Godot.Core;
using Gamesmiths.Forge.Godot.Core.Statescript.Providers;
using Gamesmiths.Forge.Godot.Nodes;
using Gamesmiths.Forge.Godot.Resources;
using Gamesmiths.Forge.Godot.Resources.Abilities;
using Gamesmiths.Forge.Godot.Resources.Components;
using Gamesmiths.Forge.Godot.Scripting;
using Gamesmiths.Forge.Godot.Tests.Helpers;
using Gamesmiths.Forge.Tags;
using GdUnit4;
using Godot;
using GodotDictionary = Godot.Collections.Dictionary;

namespace Gamesmiths.Forge.Godot.Tests.Scripting;

/// <summary>
/// What C# hands to GDScript arrives converted for it, whatever its type, and an entity that is not a
/// <see cref="ForgeEntity"/> arrives as a <see cref="ForgeEntityRef"/> with the same members.
/// </summary>
[TestSuite]
public class ScriptValuesTests
{
	private enum Element
	{
		Fire = 0,
		Ice = 1,
	}

	private enum Bits : ulong
	{
		None = 0,
		Last = 1UL << 63,
	}

	private static Window Root => ((SceneTree)Engine.GetMainLoop()).Root;

	[TestCase]
	[RequireGodotRuntime]
	public void Values_of_any_type_convert_for_gdscript()
	{
		var aim = new AimActivationData2D(Vector2.Zero, Vector2.Right, new Vector2(3, 0));
		var shot = new Shot("bolt", 2, Element.Ice, [1.5f, 2.5f], new Dictionary<string, int> { ["crit"] = 2 }, aim);

		GodotDictionary data = ScriptValues.ToVariant(shot).AsGodotDictionary();

		data["name"].AsString().Should().Be("bolt");
		data["hit_count"].AsInt32().Should().Be(2);
		data["element"].AsInt32().Should().Be((int)Element.Ice);
		data["spread"].AsGodotArray().Select(x => x.AsSingle()).Should().Equal(1.5f, 2.5f);
		data["bonuses"].AsGodotDictionary()["crit"].AsInt32().Should().Be(2);
		data["aim"].AsGodotDictionary()["target_point"].AsVector2().Should().Be(new Vector2(3, 0));
		ScriptValues.ToVariant(Vector3.Up).AsVector3().Should().Be(Vector3.Up);
		ScriptValues.ToVariant(null).VariantType.Should().Be(Variant.Type.Nil);
	}

	[TestCase]
	[RequireGodotRuntime]
	public void Any_number_a_generic_dictionary_and_an_object_holding_itself_convert()
	{
		var first = new Link { Name = "first" };
		first.Next = new Link { Name = "second", Next = first };

		GodotDictionary chain = ScriptValues.ToVariant(first).AsGodotDictionary();
		GodotDictionary second = chain["next"].AsGodotDictionary();

		second["name"].AsString().Should().Be("second");
		second["next"].VariantType.Should().Be(Variant.Type.Nil, "the first link is already being converted");
		ScriptValues.ToVariant(42u).AsInt64().Should().Be(42);
		ScriptValues.ToVariant((byte)7).AsInt64().Should().Be(7);
		ScriptValues.ToVariant(1.5m).AsDouble().Should().Be(1.5);
		ScriptValues.ToVariant(new global::Godot.Collections.Dictionary<string, int> { ["crit"] = 2 })
			.AsGodotDictionary()["crit"].AsInt32().Should().Be(2);
	}

	[TestCase]
	[RequireGodotRuntime]
	public void A_freed_entity_reaches_scripts_as_null()
	{
		ForgeEntity entity = Entity();
		entity.Free();
		var other = new TestAbilityEntity();
		other.Free();

		ScriptValues.ToObject(entity).Should().BeNull();
		ScriptValues.ToObject(other).Should().BeNull();
	}

	[TestCase]
	[RequireGodotRuntime]
	public void An_entity_that_is_not_a_ForgeEntity_node_reaches_gdscript_as_one_ref_with_its_members()
	{
		var other = new TestAbilityEntity();
		other.Attributes.AddAttributeSet(new ScriptValuesStats());
		ForgeEntity entity = Entity();
		GodotObject listener = Inline("""
			extends RefCounted

			var heard: Array = []

			func listen(entity: ForgeEntity) -> void:
				entity.SubscribeEvent("event.damage.taken", _on_event)

			func _on_event(source, _target, _magnitude: float, payload) -> void:
				heard.append(source.GetAttributeValue("ScriptValuesStats.Health"))
				heard.append(payload.element)
				heard.append(payload.attacker == source)
			""").New().AsGodotObject();

		try
		{
			GodotObject? reference = ScriptValues.ToObject(other);
			reference.Should().BeOfType<ForgeEntityRef>().And.BeSameAs(ScriptValues.ToObject(other));
			((ForgeEntityRef)reference).Node.Should().BeSameAs(other);
			ScriptValues.ToEntity(reference).Should().BeSameAs(other);
			ScriptValues.ToObject(entity).Should().BeSameAs(entity);

			listener.Call("listen", entity);
			entity.Events.Raise(new EventData<Hit>
			{
				EventTags = Tag.RequestTag(ForgeManagers.Instance.TagsManager, "event.damage.taken")
					.GetSingleTagContainer()!,
				Source = other,
				Payload = new Hit("fire", other),
			});

			listener.Get("heard").AsGodotArray().Select(x => x.ToString()).Should().Equal("50", "fire", "true");

			var lasting = new ForgeEffectData { Name = "Lasting", DurationType = DurationType.Infinite };
			entity.ApplyEffect(lasting, reference)!.Owner.Should().BeSameAs(reference);
		}
		finally
		{
			entity.Free();
			other.Free();
		}
	}

	[TestCase]
	[RequireGodotRuntime]
	public void A_collection_holding_itself_and_a_big_unsigned_enum_convert()
	{
		var list = new List<object?> { 1 };
		list.Add(list);
		var dictionary = new Dictionary<string, object?>();
		dictionary["self"] = dictionary;
		var shared = new List<int> { 5 };

		Variant looped = ScriptValues.ToVariant(list).AsGodotArray()[1];
		Variant self = ScriptValues.ToVariant(dictionary).AsGodotDictionary()["self"];
		string twice = ScriptValues.ToVariant(new List<object?> { shared, shared }).ToString();

		looped.VariantType.Should().Be(Variant.Type.Nil, "the list is already being converted");
		self.VariantType.Should().Be(Variant.Type.Nil, "the dictionary is already being converted");
		twice.Should().Be("[[5], [5]]", "the same list twice side by side holds no cycle");
		ScriptValues.ToVariant(Bits.Last).AsInt64().Should().Be(long.MinValue, "as the same ulong converts");
	}

	[TestCase]
	[RequireGodotRuntime]
	public void An_entity_that_is_not_a_ForgeEntity_node_goes_through_component_and_cue_scripts()
	{
		var other = new TestAbilityEntity();
		var component = (Resource)Inline("""
			extends ForgeEffectComponentScript

			func _on_effect_applied(target, _effect: ForgeEffectSpec) -> void:
				target.Node.set_meta("applied", true)
			""").New().AsGodotObject();
		var cue = (Resource)Inline("""
			extends ForgeCueScript

			func _on_apply(handler: Node, target, _parameters: ForgeCueParameters) -> void:
				handler.set_meta("applied", target.Node)
			""").New().AsGodotObject();
		var effect = new ForgeEffectData
		{
			Name = "Lasting",
			DurationType = DurationType.Infinite,
			Components = [new GDScriptEffectComponent { Component = component }],
		};
		var handler = new GDScriptCueHandler { Handler = cue };
		Root.AddChild(handler);

		try
		{
			EntityScripting.ApplyEffect(other, effect, null)
				.Should().NotBeNull("the callbacks the script leaves out take the entity too");
			other.HasMeta("applied").Should().BeTrue();

			handler._CueOnApply(other, null);
			handler.GetMeta("applied").AsGodotObject().Should().BeSameAs(other);
		}
		finally
		{
			handler.Free();
			other.Free();
		}
	}

	[TestCase]
	[RequireGodotRuntime]
	public void Typed_activation_data_from_csharp_reaches_the_script_converted()
	{
		var script = (Resource)Inline("""
			extends ForgeAbilityScript

			func _on_started(context: ForgeAbilityContext) -> void:
				var owner: ForgeEntity = context.Owner
				owner.set_meta("element", context.Data.element)
			""").New().AsGodotObject();
		var ability = new ForgeAbilityData
		{
			Name = "Scripted",
			AbilityBehavior = new GDScriptAbilityBehavior { Behavior = script },
		};
		ForgeEntity entity = Entity();

		try
		{
			AbilityHandle handle = entity.Abilities.GrantAbilityPermanently(
				ability.GetAbilityData(), 1, LevelComparison.None, null);

			handle.TryActivate(new Hit("ice", null), out _).Should().BeTrue();

			entity.GetMeta("element").AsString().Should().Be("ice");
		}
		finally
		{
			entity.Free();
		}
	}

	[TestCase]
	[RequireGodotRuntime]
	public void An_object_that_is_not_an_entity_is_refused_where_one_is_expected()
	{
		var body = new Node();

		try
		{
			Action convert = () => ScriptValues.ToEntity(body);

			convert.Should().Throw<ArgumentException>("an effect would otherwise be credited to nobody or its target");
			ScriptValues.ToEntity(null).Should().BeNull();
		}
		finally
		{
			body.Free();
		}
	}

	private static GDScript Inline(string source)
	{
		var script = new GDScript { SourceCode = source };
		script.Reload();
		return script;
	}

	private static ForgeEntity Entity()
	{
		var entity = new ForgeEntity();
		Root.AddChild(entity);
		entity.Attributes.AddAttributeSet(new ScriptValuesStats());
		return entity;
	}

	private sealed record Shot(
		string Name,
		int HitCount,
		Element Element,
		List<float> Spread,
		Dictionary<string, int> Bonuses,
		AimActivationData2D Aim);

	private sealed record Hit(string Element, IForgeEntity? Attacker);

	private sealed class Link
	{
		public string Name { get; init; } = string.Empty;

		public Link? Next { get; set; }
	}

	private sealed class ScriptValuesStats : AttributeSet
	{
		public EntityAttribute Health { get; }

		public ScriptValuesStats()
		{
			Health = InitializeAttribute(nameof(Health), 50, 0, 100);
		}
	}
}
