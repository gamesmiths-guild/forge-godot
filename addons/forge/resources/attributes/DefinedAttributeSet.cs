// Copyright © Gamesmiths Guild.

using System;
using System.Collections.Generic;
using Gamesmiths.Forge.Attributes;
using Gamesmiths.Forge.Effects;
using Gamesmiths.Forge.Godot.Editor.Attributes;
using Gamesmiths.Forge.Godot.Scripting;
using Godot;

namespace Gamesmiths.Forge.Godot.Resources.Attributes;

/// <summary>
/// An attribute set built at runtime from a <see cref="ForgeAttributeSetDefinition"/>, with no generated class: its
/// attributes carry the same keys a generated class's would. A hooks resource whose script extends
/// <c>ForgeAttributeSetScript</c> hears its attributes change.
/// </summary>
internal sealed class DefinedAttributeSet : AttributeSet
{
	private static readonly StringName _onAttributeChanged = "_on_attribute_changed";
	private static readonly StringName _onEffectExecuting = "_on_effect_executing";
	private static readonly StringName _onEffectExecuted = "_on_effect_executed";

	private readonly Dictionary<EntityAttribute, string> _names = [];
	private readonly Resource? _hooks;

	/// <summary>
	/// Gets the set's attributes by their names in the definition.
	/// </summary>
	public IEnumerable<KeyValuePair<EntityAttribute, string>> Attributes => _names;

	private ForgeAttributes Access => field ??= new ForgeAttributes { AttributeSet = this };

	public DefinedAttributeSet(
		ForgeAttributeSetDefinition definition,
		IDictionary<string, AttributeValues> initialValues,
		Resource? hooks)
		: base(definition.AttributeSetName)
	{
		foreach (ForgeAttributeDefinition attribute in definition.Attributes)
		{
			// Attributes start at the node's values: setting them afterwards would reach the hooks as a change.
			initialValues.TryGetValue(attribute.AttributeName, out AttributeValues? initial);
			int min = initial?.Min ?? attribute.MinValue;
			int max = initial?.Max ?? attribute.MaxValue;

			EntityAttribute entityAttribute = InitializeAttribute(
				attribute.AttributeName,
				Math.Clamp(initial?.Default ?? attribute.DefaultValue, min, max),
				min,
				max,
				attribute.Channels,
				attribute.DecimalPlaces);
			_names[entityAttribute] = attribute.AttributeName;
		}

		_hooks = hooks;
	}

	/// <summary>
	/// Finds what keeps a definition from building a set, such as a blank or repeated name.
	/// </summary>
	/// <param name="definition">The definition.</param>
	/// <returns>The problem, or <see langword="null"/> when the definition builds.</returns>
	public static string? Problem(ForgeAttributeSetDefinition definition)
	{
		if (string.IsNullOrWhiteSpace(definition.AttributeSetName))
		{
			return "the definition has no set name.";
		}

		if (definition.AttributeSetName.Contains('.'))
		{
			return $"the set name \"{definition.AttributeSetName}\" has a '.', which separates it from its attributes.";
		}

		var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

		foreach (ForgeAttributeDefinition? attribute in definition.Attributes)
		{
			if (attribute is null || string.IsNullOrWhiteSpace(attribute.AttributeName))
			{
				return $"{definition.AttributeSetName} has an attribute with no name.";
			}

			if (attribute.AttributeName.Contains('.'))
			{
				return $"{definition.AttributeSetName}'s attribute \"{attribute.AttributeName}\" has a '.' "
					+ "in its name.";
			}

			if (!names.Add(attribute.AttributeName))
			{
				return $"{definition.AttributeSetName} declares \"{attribute.AttributeName}\" more than once.";
			}

			if (attribute.MinValue > attribute.MaxValue
				|| attribute.DefaultValue < attribute.MinValue
				|| attribute.DefaultValue > attribute.MaxValue)
			{
				return $"{definition.AttributeSetName}.{attribute.AttributeName}'s minimum, maximum and default "
					+ "don't fit.";
			}
		}

		return null;
	}

	public static void SetBaseValue(EntityAttribute attribute, int value)
	{
		SetAttributeBaseValue(attribute, value);
	}

	public static void AddToBaseValue(EntityAttribute attribute, int value)
	{
		AddToAttributeBaseValue(attribute, value);
	}

	public static void SetMinValue(EntityAttribute attribute, int value)
	{
		SetAttributeMinValue(attribute, value);
	}

	public static void SetMaxValue(EntityAttribute attribute, int value)
	{
		SetAttributeMaxValue(attribute, value);
	}

	/// <summary>
	/// Finds an attribute by its name in the definition, in any case.
	/// </summary>
	/// <param name="name">The attribute's name.</param>
	/// <returns>The attribute.</returns>
	/// <exception cref="ArgumentException">Thrown when the set has no such attribute.</exception>
	public EntityAttribute Find(string name)
	{
		foreach (KeyValuePair<EntityAttribute, string> attribute in _names)
		{
			if (string.Equals(attribute.Value, name, StringComparison.OrdinalIgnoreCase))
			{
				return attribute.Key;
			}
		}

		throw new ArgumentException($"The attribute set has no attribute '{name}'.", nameof(name));
	}

	protected override void AttributeOnValueChanged(EntityAttribute attribute, int change)
	{
		_hooks?.Call(_onAttributeChanged, Access, _names[attribute], change);
	}

	protected override void PreEffectExecute(EffectEvaluatedData effectEvaluatedData)
	{
		_hooks?.Call(_onEffectExecuting, Access);
	}

	protected override void PostEffectExecute(EffectEvaluatedData effectEvaluatedData)
	{
		_hooks?.Call(_onEffectExecuted, Access);
	}
}
