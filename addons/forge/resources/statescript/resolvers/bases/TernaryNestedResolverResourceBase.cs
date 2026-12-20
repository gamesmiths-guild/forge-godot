// Copyright © Gamesmiths Guild.

using Gamesmiths.Forge.Statescript;
using Gamesmiths.Forge.Statescript.Properties;
using Godot;

using ForgeNode = Gamesmiths.Forge.Statescript.Node;

namespace Gamesmiths.Forge.Godot.Resources.Statescript.Resolvers.Bases;

public abstract partial class TernaryNestedResolverResourceBase : StatescriptResolverResource
{
	protected abstract string PropertyNamePrefix { get; }

	protected abstract IPropertyResolver CreateResolver(
		IPropertyResolver firstResolver,
		IPropertyResolver secondResolver,
		IPropertyResolver thirdResolver,
		Graph graph);

	[Export]
#pragma warning disable SA1202 // Elements should be ordered by access
	public StatescriptResolverResource? First { get; set; }
#pragma warning restore SA1202 // Elements should be ordered by access

	[Export]
	public StatescriptResolverResource? Second { get; set; }

	[Export]
	public StatescriptResolverResource? Third { get; set; }

	[Export]
	public bool FirstFolded { get; set; }

	[Export]
	public bool SecondFolded { get; set; }

	[Export]
	public bool ThirdFolded { get; set; }

#pragma warning disable SA1202 // Elements should be ordered by access
	public override void BindInput(Graph graph, ForgeNode runtimeNode, string nodeId, byte index)
#pragma warning restore SA1202 // Elements should be ordered by access
	{
		IPropertyResolver resolver = BuildResolver(graph);
		DefineAndBindInputProperty(graph, runtimeNode, $"{PropertyNamePrefix}_{nodeId}_{index}", index, resolver);
	}

	public override IPropertyResolver BuildResolver(Graph graph)
	{
		IPropertyResolver firstResolver = First?.BuildResolver(graph) ?? CreateDefaultOperandResolver();
		IPropertyResolver secondResolver = Second?.BuildResolver(graph) ?? CreateDefaultOperandResolver();
		IPropertyResolver thirdResolver = Third?.BuildResolver(graph) ?? CreateDefaultOperandResolver();
		return CreateResolver(firstResolver, secondResolver, thirdResolver, graph);
	}

	protected virtual IPropertyResolver CreateDefaultOperandResolver()
	{
		return new VariantResolver(default, typeof(int));
	}
}
