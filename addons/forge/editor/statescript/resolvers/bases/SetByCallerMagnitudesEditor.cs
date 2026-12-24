// Copyright © Gamesmiths Guild.

#if TOOLS
using System;
using System.Collections.Generic;
using System.Linq;
using Gamesmiths.Forge.Godot.Editor.Tags;
using Gamesmiths.Forge.Godot.Resources.Statescript;
using Gamesmiths.Forge.Godot.Resources.Statescript.Resolvers;
using Godot;

namespace Gamesmiths.Forge.Godot.Editor.Statescript.Resolvers.Bases;

/// <summary>
/// Control that authors the SetByCaller magnitudes an effect is built with: one row per magnitude, each with its
/// identifier tag and a nested resolver for the value.
/// </summary>
[Tool]
internal sealed partial class SetByCallerMagnitudesEditor : VBoxContainer
{
	private static readonly Type[] _magnitudeExpectedTypes = [typeof(double)];

	private readonly List<Row> _rows = [];

	private StatescriptGraph? _graph;
	private Action? _onChanged;
	private Action? _layoutSizeChanged;
	private bool _iterationScope;

	public void Initialize(
		StatescriptGraph graph,
		EffectResolverResource? existingResolver,
		Action onChanged,
		Action layoutSizeChanged,
		bool iterationScope)
	{
		_graph = graph;
		_onChanged = onChanged;
		_layoutSizeChanged = layoutSizeChanged;
		_iterationScope = iterationScope;

		SizeFlagsHorizontal = SizeFlags.ExpandFill;

		AddChild(CreateTitleRow("Magnitudes", "Add", out _, out Button addButton));
		addButton.Pressed += OnAddPressed;

		if (existingResolver is null)
		{
			return;
		}

		for (int i = 0;
			i < existingResolver.SetByCallerTags.Count && i < existingResolver.SetByCallerMagnitudes.Count;
			i++)
		{
			AddRow(existingResolver.SetByCallerTags[i], existingResolver.SetByCallerMagnitudes[i]);
		}
	}

	public void SaveTo(EffectResolverResource resolver)
	{
		foreach (Row row in _rows)
		{
			if (row.Magnitude.BuildResource() is StatescriptResolverResource magnitude)
			{
				resolver.SetByCallerTags.Add(row.Tag);
				resolver.SetByCallerMagnitudes.Add(magnitude);
			}
		}
	}

	public string GetSummary()
	{
		return _rows.Count switch
		{
			0 => "(None)",
			1 => GetTagSummary(_rows[0]),
			_ => $"{_rows.Count} magnitudes",
		};
	}

	public void ClearCallbacks()
	{
		_onChanged = null;
		_layoutSizeChanged = null;

		foreach (Row row in _rows)
		{
			row.Magnitude.ClearCallbacks();
		}

		_rows.Clear();
	}

	private static HBoxContainer CreateTitleRow(string text, string buttonText, out Label label, out Button button)
	{
		var row = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };

		label = new Label
		{
			Text = text,
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
		};
		row.AddChild(label);

		button = new Button
		{
			Text = buttonText,
			SizeFlagsHorizontal = SizeFlags.ShrinkEnd,
		};
		row.AddChild(button);

		return row;
	}

	private static string GetRowTitle(int index)
	{
		return $"[{index}]";
	}

	private static string GetTagSummary(Row row)
	{
		return string.IsNullOrEmpty(row.Tag) ? "(None)" : row.Tag;
	}

	private static void UpdateTagTitle(Row row)
	{
		InlineConstantSummaryFormatter.ApplyFoldableTitle(
			"Tag:",
			row.TagFoldable,
			GetTagSummary(row),
			InlineSummaryBadgeKind.Resolver);
	}

	private void AddRow(string tag, StatescriptResolverResource? magnitude)
	{
		if (_graph is null)
		{
			return;
		}

		var root = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		AddChild(root);

		root.AddChild(CreateTitleRow(GetRowTitle(_rows.Count), "Remove", out Label title, out Button removeButton));

		// A row that is already filled in opens folded, showing its tag and its value.
		FoldableContainer tagFoldable = InlineConstantSummaryFormatter.BuildColumnedFoldable(
			root,
			"Tag:",
			!string.IsNullOrEmpty(tag));

		var tagControl = new TagContainerSelectionControl { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		tagFoldable.AddChild(tagControl);
		tagControl.SetValue(string.IsNullOrEmpty(tag) ? [] : [tag]);

		var row = new Row(root, title, tagFoldable, tag);
		removeButton.Pressed += () => OnRemovePressed(row);
		tagFoldable.FoldingChanged += _ => OnTagFoldingChanged(row);
		tagControl.ValueChanged += tags => OnTagsChanged(row, tagControl, tags);

		row.Magnitude.Initialize(
			_graph,
			magnitude,
			"Magnitude:",
			_magnitudeExpectedTypes,
			isArray: false,
			folded: magnitude is not null,
			() => _onChanged?.Invoke(),
			() => _layoutSizeChanged?.Invoke(),
			_iterationScope);
		root.AddChild(row.Magnitude);

		_rows.Add(row);
		UpdateTagTitle(row);
	}

	private void OnAddPressed()
	{
		AddRow(string.Empty, null);
		_onChanged?.Invoke();
		_layoutSizeChanged?.Invoke();
	}

	private void OnRemovePressed(Row row)
	{
		_rows.Remove(row);
		RemoveChild(row.Root);
		row.Root.QueueFree();

		for (int i = 0; i < _rows.Count; i++)
		{
			_rows[i].Title.Text = GetRowTitle(i);
		}

		_onChanged?.Invoke();
		_layoutSizeChanged?.Invoke();
	}

	private void OnTagFoldingChanged(Row row)
	{
		UpdateTagTitle(row);
		_layoutSizeChanged?.Invoke();
	}

	private void OnTagsChanged(
		Row row,
		TagContainerSelectionControl tagControl,
		global::Godot.Collections.Array<string> tags)
	{
		row.Tag = tags.LastOrDefault() ?? string.Empty;

		// A magnitude has a single tag, so picking another one replaces it.
		if (tags.Count > 1)
		{
			tagControl.SetValue([row.Tag]);
		}

		UpdateTagTitle(row);
		_onChanged?.Invoke();
	}

	private sealed class Row(VBoxContainer root, Label title, FoldableContainer tagFoldable, string tag)
	{
		public VBoxContainer Root { get; } = root;

		public Label Title { get; } = title;

		public FoldableContainer TagFoldable { get; } = tagFoldable;

		public NestedResolverPicker Magnitude { get; } = new();

		public string Tag { get; set; } = tag;
	}
}
#endif
