// Copyright © Gamesmiths Guild.

using System;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using Gamesmiths.Forge.Attributes;
using Gamesmiths.Forge.Godot.Editor.Attributes;
using Gamesmiths.Forge.Godot.Resources.Attributes;
using Godot;
using Godot.Collections;

namespace Gamesmiths.Forge.Godot.Nodes;

[Tool]
[GlobalClass]
[Icon("uid://dnqaqpc02lx3p")]
public partial class ForgeAttributeSet : Node
{
	[Export]
	public string AttributeSetClass { get; set; } = string.Empty;

	/// <summary>
	/// Gets or sets the definition to build the set from at runtime, with no generated class, in place of
	/// <see cref="AttributeSetClass"/>.
	/// </summary>
	[Export]
	public ForgeAttributeSetDefinition? Definition
	{
		get;
		set
		{
			// Values set for the last definition, or for a class, would carry over to attributes of the same name.
			if (Engine.IsEditorHint() && IsNodeReady() && field != value)
			{
				InitialAttributeValues = [];
			}

			field = value;
			NotifyPropertyListChanged();
		}
	}

	/// <summary>
	/// Gets or sets a resource whose script extends <c>ForgeAttributeSetScript</c>, which hears the hooks of the set
	/// built from <see cref="Definition"/>. Each set runs its own copy.
	/// </summary>
	[Export(PropertyHint.ResourceType, "ForgeAttributeSetScript")]
	public Resource? Hooks { get; set; }

	[Export]
	public Dictionary<string, AttributeValues>? InitialAttributeValues { get; set; }

	public override void _Ready()
	{
		base._Ready();

		InitialAttributeValues ??= [];
	}

	public override void _ValidateProperty(Dictionary property)
	{
		string name = property["name"].AsString();

		if ((name == nameof(AttributeSetClass) && Definition is not null)
			|| (name == nameof(Hooks) && Definition is null))
		{
			property["usage"] = (int)PropertyUsageFlags.Storage;
		}
	}

	public AttributeSet? GetAttributeSet()
	{
		Debug.Assert(
			InitialAttributeValues is not null,
			$"{nameof(InitialAttributeValues)} should have been initialized on _Ready.");

		if (Definition is not null)
		{
			return BuildFromDefinition(Definition);
		}

		if (string.IsNullOrEmpty(AttributeSetClass))
		{
			return null;
		}

		Type? type = AppDomain.CurrentDomain.GetAssemblies()
			.SelectMany(x => x.GetTypes())
			.FirstOrDefault(x => x.Name == AttributeSetClass);

		if (type is null || !typeof(AttributeSet).IsAssignableFrom(type))
		{
			return null;
		}

		var instance = (AttributeSet?)Activator.CreateInstance(type);
		if (instance is null)
		{
			return null;
		}

		foreach (PropertyInfo prop in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
		{
			if (prop.PropertyType == typeof(EntityAttribute))
			{
				string name = prop.Name;
				if (InitialAttributeValues.TryGetValue(name, out AttributeValues? value))
				{
					// The bounds go first, so the class's own don't clamp the value, and whichever goes first must
					// not cross the other as it still is.
					bool maxFirst = value.Min > ((EntityAttribute)prop.GetValue(instance)!).Max;

					if (maxFirst)
					{
						SetAttributeValue("SetAttributeMaxValue", instance, prop, value.Max);
					}

					SetAttributeValue("SetAttributeMinValue", instance, prop, value.Min);

					if (!maxFirst)
					{
						SetAttributeValue("SetAttributeMaxValue", instance, prop, value.Max);
					}

					SetAttributeValue("SetAttributeBaseValue", instance, prop, value.Default);
				}
			}
		}

		return instance;
	}

	private static void SetAttributeValue(string methodName, AttributeSet instance, PropertyInfo prop, int value)
	{
		// Do not attempt this in production environments without adult supervision.
		MethodInfo? method = typeof(AttributeSet).GetMethod(
			methodName,
			BindingFlags.Static | BindingFlags.NonPublic);

		method?.Invoke(null, [(EntityAttribute?)prop.GetValue(instance), value]);
	}

	private DefinedAttributeSet? BuildFromDefinition(ForgeAttributeSetDefinition definition)
	{
		// One still being filled in in the inspector builds nothing until it's complete.
		if (DefinedAttributeSet.Problem(definition) is string problem)
		{
			if (!Engine.IsEditorHint())
			{
				GD.PushError($"{Name} can't build its attribute set: {problem}");
			}

			return null;
		}

		// The editor builds the set only to show its attributes, and the hooks' script doesn't run there.
		var set = new DefinedAttributeSet(
			definition,
			Engine.IsEditorHint() ? null : Hooks?.DuplicateDeep(Resource.DeepDuplicateMode.None));

		foreach ((EntityAttribute attribute, string name) in set.Attributes)
		{
			if (InitialAttributeValues!.TryGetValue(name, out AttributeValues? value))
			{
				// Whichever bound goes first must not cross the other as it still is.
				if (value.Min > attribute.Max)
				{
					DefinedAttributeSet.SetMaxValue(attribute, value.Max);
					DefinedAttributeSet.SetMinValue(attribute, value.Min);
				}
				else
				{
					DefinedAttributeSet.SetMinValue(attribute, value.Min);
					DefinedAttributeSet.SetMaxValue(attribute, value.Max);
				}

				DefinedAttributeSet.SetBaseValue(attribute, value.Default);
			}
		}

		return set;
	}
}
