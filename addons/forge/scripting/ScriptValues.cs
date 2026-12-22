// Copyright © Gamesmiths Guild.

using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Gamesmiths.Forge.Core;
using Gamesmiths.Forge.Godot.Nodes;
using Gamesmiths.Forge.Tags;
using Godot;
using GodotArray = Godot.Collections.Array;
using GodotDictionary = Godot.Collections.Dictionary;

namespace Gamesmiths.Forge.Godot.Scripting;

/// <summary>
/// Converts what C# hands to GDScript, such as activation data, event payloads, effect context data and entities, into
/// values GDScript can read, whatever their C# type.
/// </summary>
internal static class ScriptValues
{
	private const int MaxDepth = 32;

	private static readonly ConcurrentDictionary<Type, (string Key, MemberInfo Member)[]> _members = new();
	private static readonly ConcurrentDictionary<Type, (PropertyInfo Key, PropertyInfo Value)?> _pairs = new();

	/// <summary>
	/// Converts any value. Godot types pass through. A <see cref="ForgeEntity"/> stays itself, and any other entity
	/// becomes its <see cref="ForgeEntityRef"/>. Tags and keys become strings, enums integers, dictionaries and other
	/// collections Godot dictionaries and arrays. Any other object becomes a dictionary of its public properties and
	/// fields, keyed by their names in snake_case. An object or collection met again inside itself, or more than 32
	/// deep, becomes <see langword="null"/> there.
	/// </summary>
	/// <param name="value">The value to convert.</param>
	/// <returns>The value as GDScript sees it.</returns>
	public static Variant ToVariant(object? value)
	{
		return ToVariant(value, null);
	}

	/// <summary>
	/// Gets the object GDScript holds for an entity: a <see cref="ForgeEntity"/> itself, or the
	/// <see cref="ForgeEntityRef"/> of any other entity.
	/// </summary>
	/// <param name="entity">The entity.</param>
	/// <returns>The object, or <see langword="null"/> for no entity or a freed one.</returns>
	public static GodotObject? ToObject(IForgeEntity? entity)
	{
		return entity switch
		{
			null => null,
			GodotObject x when !GodotObject.IsInstanceValid(x) => null,
			ForgeEntity x => x,
			_ => ForgeEntityRef.For(entity),
		};
	}

	/// <summary>
	/// Gets the entity behind an object GDScript passed: an entity node, or a <see cref="ForgeEntityRef"/>.
	/// </summary>
	/// <param name="value">The object.</param>
	/// <returns>The entity, or <see langword="null"/> for no object.</returns>
	/// <exception cref="ArgumentException">Thrown when the object is not an entity, such as an entity's body.
	/// </exception>
	public static IForgeEntity? ToEntity(GodotObject? value)
	{
		return value switch
		{
			null => null,
			IForgeEntity x => x,
			ForgeEntityRef x => x.Entity,
			_ => throw new ArgumentException(
				$"{value} is not an entity: pass a ForgeEntity or a ForgeEntityRef.",
				nameof(value)),
		};
	}

	// The objects being converted on the way down, so one that holds itself, at any depth, ends there.
	private static Variant ToVariant(object? value, HashSet<object>? path)
	{
		return value switch
		{
			null => default,
			Variant x => x,
			IForgeEntity x => Variant.From(ToObject(x)),
			GodotObject x => x,
			bool x => x,
			int x => x,
			long x => x,
			float x => x,
			double x => x,
			byte or sbyte or short or ushort or uint or char => Convert.ToInt64(value, CultureInfo.InvariantCulture),
			ulong x => unchecked((long)x),
			decimal x => (double)x,
			Enum x when x.GetTypeCode() == TypeCode.UInt64 =>
				unchecked((long)Convert.ToUInt64(x, CultureInfo.InvariantCulture)),
			Enum x => Convert.ToInt64(x, CultureInfo.InvariantCulture),
			string x => x,
			StringName x => x,
			NodePath x => x,
			Tag x => x.ToString(),
			StringKey x => x.ToString(),
			Vector2 x => x,
			Vector2I x => x,
			Vector3 x => x,
			Vector3I x => x,
			Vector4 x => x,
			Vector4I x => x,
			Quaternion x => x,
			Basis x => x,
			Transform2D x => x,
			Transform3D x => x,
			Rect2 x => x,
			Rect2I x => x,
			Aabb x => x,
			Plane x => x,
			Projection x => x,
			Color x => x,
			Rid x => x,
			Callable x => x,
			Signal x => x,
			Type x => x.FullName ?? x.Name,
			Delegate => default,
			GodotArray x => x,
			GodotDictionary x => x,
			_ => FromObject(value, path),
		};
	}

	private static Variant FromObject(object value, HashSet<object>? path)
	{
		path ??= new HashSet<object>(ReferenceEqualityComparer.Instance);

		if (path.Count >= MaxDepth || !path.Add(value))
		{
			return default;
		}

		Variant result = value switch
		{
			IDictionary x => ToDictionary(x, path),
			IEnumerable x when _pairs.GetOrAdd(x.GetType(), Pair) is { } pair => FromPairs(x, pair, path),
			IEnumerable x => new GodotArray(x.Cast<object?>().Select(item => ToVariant(item, path))),
			_ => FromMembers(value, path),
		};

		path.Remove(value);
		return result;
	}

	private static GodotDictionary ToDictionary(IDictionary dictionary, HashSet<object> path)
	{
		var result = new GodotDictionary();

		foreach (DictionaryEntry entry in dictionary)
		{
			result[ToVariant(entry.Key, path)] = ToVariant(entry.Value, path);
		}

		return result;
	}

	private static GodotDictionary FromPairs(
		IEnumerable pairs,
		(PropertyInfo Key, PropertyInfo Value) pair,
		HashSet<object> path)
	{
		var result = new GodotDictionary();

		foreach (object? item in pairs)
		{
			result[ToVariant(pair.Key.GetValue(item), path)] = ToVariant(pair.Value.GetValue(item), path);
		}

		return result;
	}

	private static GodotDictionary FromMembers(object value, HashSet<object> path)
	{
		var result = new GodotDictionary();

		foreach ((string key, MemberInfo member) in _members.GetOrAdd(value.GetType(), Members))
		{
			result[key] = ToVariant(
				member is PropertyInfo property ? property.GetValue(value) : ((FieldInfo)member).GetValue(value),
				path);
		}

		return result;
	}

	// What a collection of key-value pairs, such as a generic dictionary, holds, read through its pairs' Key and Value.
	private static (PropertyInfo Key, PropertyInfo Value)? Pair(Type type)
	{
		Type? pair = type.GetInterfaces()
			.Where(x => x.IsGenericType && x.GetGenericTypeDefinition() == typeof(IEnumerable<>))
			.Select(x => x.GetGenericArguments()[0])
			.FirstOrDefault(x => x.IsGenericType && x.GetGenericTypeDefinition() == typeof(KeyValuePair<,>));

		return pair is null ? null : (pair.GetProperty("Key")!, pair.GetProperty("Value")!);
	}

	private static (string Key, MemberInfo Member)[] Members(Type type)
	{
		return
		[
			.. type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
				.Where(x => x.CanRead && x.GetIndexParameters().Length == 0)
				.Concat<MemberInfo>(type.GetFields(BindingFlags.Public | BindingFlags.Instance))
				.Select(x => (x.Name.ToSnakeCase(), x)),
		];
	}
}
