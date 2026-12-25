// Copyright © Gamesmiths Guild.

#if TOOLS
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Gamesmiths.Forge.Godot.Resources.Statescript;
using Gamesmiths.Forge.Godot.Resources.Statescript.Resolvers;
using Gamesmiths.Forge.Statescript;
using GodotCollections = Godot.Collections;

namespace Gamesmiths.Forge.Godot.Editor.Statescript;

/// <summary>
/// Finds, clears and restores the variables that a graph's nodes use, at any depth inside their resolvers.
/// </summary>
internal static class VariableReferences
{
	/// <summary>
	/// Returns whether a resolver, or any resolver nested in it, uses a graph variable.
	/// </summary>
	/// <param name="resolver">The resolver to look into.</param>
	/// <param name="variableName">The graph variable's name.</param>
	/// <returns><see langword="true"/> when the variable is used.</returns>
	public static bool UsesGraphVariable(StatescriptResolverResource? resolver, string variableName)
	{
		return GetSelfAndNested(resolver).Any(x => x switch
		{
			VariableResolverResource variable => IsGraphVariable(variable, variableName),
			EventPayloadOutputResolverResource outputs => outputs.VariableNames.Contains(variableName),
			_ => false,
		});
	}

	/// <summary>
	/// Returns whether a resolver, or any resolver nested in it, uses a shared variable.
	/// </summary>
	/// <param name="resolver">The resolver to look into.</param>
	/// <param name="sharedVariableSetPath">The path of the variable's shared set.</param>
	/// <param name="variableName">The shared variable's name.</param>
	/// <returns><see langword="true"/> when the variable is used.</returns>
	public static bool UsesSharedVariable(
		StatescriptResolverResource? resolver,
		string sharedVariableSetPath,
		string variableName)
	{
		return GetSelfAndNested(resolver).Any(x =>
			x is VariableResolverResource { Scope: VariableScope.Shared } variable
			&& variable.SharedVariableSetPath == sharedVariableSetPath
			&& variable.VariableName == variableName);
	}

	/// <summary>
	/// Returns the bindings that use a graph variable, by the id of their node.
	/// </summary>
	/// <param name="graph">The graph to look into.</param>
	/// <param name="variableName">The graph variable's name.</param>
	/// <returns>Copies of the bindings, for <see cref="Restore"/>.</returns>
	public static GodotCollections.Dictionary<string, GodotCollections.Array<StatescriptNodeProperty>> Find(
		StatescriptGraph graph,
		string variableName)
	{
		var bindings = new GodotCollections.Dictionary<string, GodotCollections.Array<StatescriptNodeProperty>>();

		foreach (StatescriptNode node in graph.Nodes)
		{
			GodotCollections.Array<StatescriptNodeProperty> uses =
			[
				.. node.PropertyBindings
					.Where(x => UsesGraphVariable(x.Resolver, variableName))
					.Select(x => (StatescriptNodeProperty)x.Duplicate()),
			];

			if (uses.Count > 0)
			{
				bindings[node.NodeId] = uses;
			}
		}

		return bindings;
	}

	/// <summary>
	/// Clears a graph variable from every binding that uses it.
	/// </summary>
	/// <remarks>
	/// The bindings get cleared copies of their resolvers, because undo steps share parts of the current ones.
	/// </remarks>
	/// <param name="graph">The graph to clear the variable from.</param>
	/// <param name="variableName">The graph variable's name.</param>
	public static void Clear(StatescriptGraph graph, string variableName)
	{
		foreach (StatescriptNodeProperty binding in graph.Nodes
			.SelectMany(x => x.PropertyBindings)
			.Where(x => UsesGraphVariable(x.Resolver, variableName)))
		{
			binding.Resolver = (StatescriptResolverResource)binding.Resolver!.Duplicate(true);

			foreach (StatescriptResolverResource resolver in GetSelfAndNested(binding.Resolver))
			{
				switch (resolver)
				{
					case VariableResolverResource variable when IsGraphVariable(variable, variableName):
						variable.VariableName = string.Empty;
						break;

					case EventPayloadOutputResolverResource outputs:
						outputs.VariableNames =
							[.. outputs.VariableNames.Select(x => x == variableName ? string.Empty : x)];
						break;
				}
			}
		}
	}

	/// <summary>
	/// Puts back bindings that <see cref="Find"/> returned.
	/// </summary>
	/// <param name="graph">The graph the bindings belong to.</param>
	/// <param name="bindings">The bindings, by the id of their node.</param>
	public static void Restore(
		StatescriptGraph graph,
		GodotCollections.Dictionary<string, GodotCollections.Array<StatescriptNodeProperty>> bindings)
	{
		foreach (StatescriptNode node in graph.Nodes.Where(x => bindings.ContainsKey(x.NodeId)))
		{
			foreach (StatescriptNodeProperty binding in bindings[node.NodeId])
			{
				StatescriptGraphEditorDock.SetBindingOnResource(
					node,
					binding.Direction,
					binding.PropertyIndex,
					binding.Resolver!);
			}
		}
	}

	private static bool IsGraphVariable(VariableResolverResource variable, string variableName)
	{
		return variable.Scope == VariableScope.Graph && variable.VariableName == variableName;
	}

	private static HashSet<StatescriptResolverResource> GetSelfAndNested(StatescriptResolverResource? resolver)
	{
		var resolvers = new HashSet<StatescriptResolverResource>();
		AddSelfAndNested(resolver, resolvers);
		return resolvers;
	}

	private static void AddSelfAndNested(
		StatescriptResolverResource? resolver,
		HashSet<StatescriptResolverResource> resolvers)
	{
		if (resolver is null || !resolvers.Add(resolver))
		{
			return;
		}

		foreach (PropertyInfo property in resolver.GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public))
		{
			if (!property.CanRead)
			{
				continue;
			}

			if (typeof(StatescriptResolverResource).IsAssignableFrom(property.PropertyType))
			{
				AddSelfAndNested((StatescriptResolverResource?)property.GetValue(resolver), resolvers);
			}
			else if (typeof(IEnumerable<StatescriptResolverResource>).IsAssignableFrom(property.PropertyType))
			{
				foreach (StatescriptResolverResource? nested in
					(IEnumerable<StatescriptResolverResource?>)property.GetValue(resolver)!)
				{
					AddSelfAndNested(nested, resolvers);
				}
			}
		}
	}
}
#endif
