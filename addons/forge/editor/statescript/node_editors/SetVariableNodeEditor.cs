// Copyright © Gamesmiths Guild.

#if TOOLS
using System;
using System.Collections.Generic;
using System.Linq;
using Gamesmiths.Forge.Godot.Core.Statescript;
using Gamesmiths.Forge.Godot.Editor.Statescript.Resolvers.Bases;
using Gamesmiths.Forge.Godot.Resources;
using Gamesmiths.Forge.Godot.Resources.Statescript;
using Gamesmiths.Forge.Godot.Resources.Statescript.Resolvers;
using Gamesmiths.Forge.Statescript;
using Godot;

namespace Gamesmiths.Forge.Godot.Editor.Statescript.NodeEditors;

/// <summary>
/// Custom node editor for the <c>SetVariableNode</c>. Dynamically filters the Input (value resolver) based on the
/// selected target variable's type. Supports both Graph and Shared variable scopes.
/// </summary>
[Tool]
internal sealed partial class SetVariableNodeEditor : CustomNodeEditor
{
	private const string FoldInputKey = "_fold_input";
	private const string FoldOutputKey = "_fold_output";
	private const string ScopeFoldKey = "_fold_output_scope";
	private const string TargetFoldKey = "_fold_output_target";
	private const string ScopeKey = "_output_scope";

	private readonly List<string> _setPaths = [];
	private readonly List<string> _variableNames = [];

	private StatescriptVariableType? _resolvedType;
	private string _resolvedObjectTypeId = string.Empty;
	private bool _resolvedIsArray;

	[NonSerialized]
	private StatescriptNodeDiscovery.NodeTypeInfo? _cachedTypeInfo;

	[NonSerialized]
	private VBoxContainer? _cachedInputEditorContainer;

	[NonSerialized]
	private VBoxContainer? _cachedTargetContainer;
	private int _cachedOutputIndex;

	[NonSerialized]
	private FoldableContainer? _scopeFoldable;

	[NonSerialized]
	private FoldableContainer? _targetFoldable;

	private bool _isSharedScope;

	[NonSerialized]
	private OptionButton? _setDropdown;

	[NonSerialized]
	private OptionButton? _sharedVarDropdown;
	private string _selectedSetPath = string.Empty;
	private string _selectedSharedVarName = string.Empty;
	private StatescriptVariableType _selectedSharedVarType = StatescriptVariableType.Int;
	private string _selectedSharedVarObjectTypeId = string.Empty;
	private bool _selectedSharedVarIsArray;

	/// <inheritdoc/>
	public override string HandledRuntimeTypeName => "Gamesmiths.Forge.Statescript.Nodes.Action.SetVariableNode";

	/// <inheritdoc/>
	public override void BuildPropertySections(StatescriptNodeDiscovery.NodeTypeInfo typeInfo)
	{
		_cachedTypeInfo = typeInfo;

		bool inputFolded = GetFoldState(FoldInputKey);
		FoldableContainer inputContainer = AddPropertySectionDivider(
			"Input Properties",
			InputPropertyColor,
			FoldInputKey,
			inputFolded);

		var inputEditorContainer = new VBoxContainer
		{
			SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
		};

		_cachedInputEditorContainer = inputEditorContainer;

		inputContainer.AddChild(inputEditorContainer);

		bool outputFolded = GetFoldState(FoldOutputKey);
		FoldableContainer outputContainer = AddPropertySectionDivider(
			"Output Variables",
			OutputVariableColor,
			FoldOutputKey,
			outputFolded);

		_resolvedType = null;
		_resolvedObjectTypeId = string.Empty;
		_resolvedIsArray = false;

		StatescriptNodeProperty? outputBinding = FindBinding(StatescriptPropertyDirection.Output, 0);
		_isSharedScope = GetResolverScope(outputBinding?.Resolver) == VariableScope.Shared;

		if (outputBinding is null
			&& NodeResource.CustomData.TryGetValue(ScopeKey, out Variant scopeValue))
		{
			_isSharedScope = scopeValue.AsInt32() == (int)VariableScope.Shared;
		}

		ResolveTypeFromBinding(outputBinding);

		if (typeInfo.OutputVariablesInfo.Length > 0)
		{
			AddTargetVariableRow(
				typeInfo.OutputVariablesInfo[0],
				0,
				outputContainer);
		}

		if (typeInfo.InputPropertiesInfo.Length > 0)
		{
			RebuildInputUI(typeInfo.InputPropertiesInfo[0], inputEditorContainer);
		}
	}

	/// <inheritdoc/>
	internal override void Unbind()
	{
		base.Unbind();
		_cachedTypeInfo = null;
		_cachedInputEditorContainer = null;
		_cachedTargetContainer = null;
		_scopeFoldable = null;
		_targetFoldable = null;
		_setDropdown = null;
		_sharedVarDropdown = null;
	}

	private static VariableScope GetResolverScope(StatescriptResolverResource? resolver)
	{
		return resolver switch
		{
			VariableResolverResource variableResolver => variableResolver.Scope,
			_ => VariableScope.Graph,
		};
	}

	private void ResolveTypeFromBinding(StatescriptNodeProperty? outputBinding)
	{
		_resolvedType = null;
		_resolvedObjectTypeId = string.Empty;
		_resolvedIsArray = false;

		if (outputBinding?.Resolver is VariableResolverResource varRes
			&& !string.IsNullOrEmpty(varRes.VariableName))
		{
			if (GetResolverScope(varRes) == VariableScope.Shared)
			{
				_selectedSetPath = varRes.SharedVariableSetPath;
				_selectedSharedVarName = varRes.VariableName;
				_selectedSharedVarType = varRes.VariableType;
				_selectedSharedVarObjectTypeId = varRes.ObjectTypeId;
				_selectedSharedVarIsArray = varRes.IsArray;
				ResolveSharedVariableType();
				_resolvedType = _selectedSharedVarType;
				_resolvedObjectTypeId = _selectedSharedVarObjectTypeId;
				_resolvedIsArray = _selectedSharedVarIsArray;
				return;
			}

			foreach (StatescriptGraphVariable v in Graph.Variables)
			{
				if (v.VariableName == varRes.VariableName)
				{
					_resolvedType = v.VariableType;
					_resolvedObjectTypeId = v.ObjectTypeId;
					_resolvedIsArray = v.IsArray;
					return;
				}
			}
		}
	}

	private void AddTargetVariableRow(
		StatescriptNodeDiscovery.OutputVariableInfo varInfo,
		int index,
		FoldableContainer sectionContainer)
	{
		_cachedOutputIndex = index;

		var outerVBox = new VBoxContainer
		{
			SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
		};

		sectionContainer.AddChild(outerVBox);

		_scopeFoldable = InlineConstantSummaryFormatter.BuildColumnedFoldable(
			outerVBox,
			"Scope:",
			GetFoldState(ScopeFoldKey, true));
		_scopeFoldable.FoldingChanged += OnScopeFoldableFoldingChanged;

		var scopeDropdown = new OptionButton
		{
			SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
		};
		scopeDropdown.AddItem("Graph");
		scopeDropdown.AddItem("Shared");
		scopeDropdown.Selected = _isSharedScope ? 1 : 0;
		_scopeFoldable.AddChild(scopeDropdown);

		_targetFoldable = InlineConstantSummaryFormatter.BuildColumnedFoldable(
			outerVBox,
			$"{varInfo.Label}:",
			GetFoldState(TargetFoldKey, true));
		_targetFoldable.FoldingChanged += OnTargetFoldableFoldingChanged;

		// Target variable container (rebuilt when scope changes).
		var targetContainer = new VBoxContainer
		{
			SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
		};

		_cachedTargetContainer = targetContainer;
		_targetFoldable.AddChild(targetContainer);

		RebuildTargetUI(varInfo, index, targetContainer);
		UpdateScopeFoldableTitle();
		UpdateTargetFoldableTitle(varInfo.Label);

		scopeDropdown.ItemSelected += selectedScope => OnScopeChanged(selectedScope == 1, varInfo, index);
	}

	private void OnScopeChanged(
		bool isShared,
		StatescriptNodeDiscovery.OutputVariableInfo varInfo,
		int index)
	{
		if (_isSharedScope == isShared)
		{
			return;
		}

		var oldResolver = FindBinding(StatescriptPropertyDirection.Output, index)?.Resolver?.Duplicate()
			as StatescriptResolverResource;
		var oldInputResolver = FindBinding(StatescriptPropertyDirection.Input, 0)?.Resolver?.Duplicate()
			as StatescriptResolverResource;

		_isSharedScope = isShared;
		NodeResource.CustomData[ScopeKey] = Variant.From(isShared
			? (int)VariableScope.Shared
			: (int)VariableScope.Graph);
		NotifyGraphResourceChanged();

		// Clear the output binding since scope changed.
		RemoveBinding(StatescriptPropertyDirection.Output, index);
		_resolvedType = null;
		_resolvedObjectTypeId = string.Empty;
		_resolvedIsArray = false;

		// Reset shared variable state when switching away.
		if (!isShared)
		{
			_selectedSetPath = string.Empty;
			_selectedSharedVarName = string.Empty;
			_selectedSharedVarType = StatescriptVariableType.Int;
			_selectedSharedVarIsArray = false;
		}

		if (_cachedTargetContainer is not null)
		{
			ClearContainer(_cachedTargetContainer);
			RebuildTargetUI(varInfo, index, _cachedTargetContainer);
		}

		// Clear and rebuild input since type changed.
		RemoveBinding(StatescriptPropertyDirection.Input, 0);
		ActiveResolverEditors.Remove(new PropertySlotKey(StatescriptPropertyDirection.Input, 0));

		if (_cachedTypeInfo is not null
			&& _cachedInputEditorContainer is not null
			&& _cachedTypeInfo.InputPropertiesInfo.Length > 0)
		{
			RebuildInputUI(_cachedTypeInfo.InputPropertiesInfo[0], _cachedInputEditorContainer);
		}

		var newResolver = FindBinding(StatescriptPropertyDirection.Output, index)?.Resolver?.Duplicate()
			as StatescriptResolverResource;
		var newInputResolver = FindBinding(StatescriptPropertyDirection.Input, 0)?.Resolver?.Duplicate()
			as StatescriptResolverResource;

		RecordResolverBindingChange(
			StatescriptPropertyDirection.Output,
			index,
			oldResolver,
			newResolver,
			"Change Variable Scope");

		RecordResolverBindingChange(
			StatescriptPropertyDirection.Input,
			0,
			oldInputResolver,
			newInputResolver,
			"Change Variable Scope Input");

		UpdateScopeFoldableTitle();
		UpdateTargetFoldableTitle(varInfo.Label);
		RaisePropertyBindingChanged();
		ResetSize();
	}

	private void RebuildTargetUI(
		StatescriptNodeDiscovery.OutputVariableInfo varInfo,
		int index,
		VBoxContainer container)
	{
		if (_isSharedScope)
		{
			BuildSharedVariableUI(varInfo, container);
		}
		else
		{
			BuildGraphVariableUI(varInfo, index, container);
		}
	}

	private void BuildGraphVariableUI(
		StatescriptNodeDiscovery.OutputVariableInfo varInfo,
		int index,
		VBoxContainer container)
	{
		var hBox = new HBoxContainer
		{
			SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
		};

		container.AddChild(hBox);

		var nameLabel = new Label
		{
			Text = varInfo.Label,
			CustomMinimumSize = EditorScale.Apply(new Vector2(60, 0)),
		};

		nameLabel.AddThemeColorOverride("font_color", OutputVariableColor);
		hBox.AddChild(nameLabel);

		OptionButton dropdown = new SearchableOptionButton
		{
			SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
		};

		dropdown.SetMeta("is_variable_dropdown", true);

		dropdown.AddItem("(None)");

		foreach (StatescriptGraphVariable v in Graph.Variables)
		{
			dropdown.AddItem(v.VariableName);
		}

		StatescriptNodeProperty? binding = FindBinding(StatescriptPropertyDirection.Output, index);
		int selectedIndex = 0;

		if (binding?.Resolver is VariableResolverResource varRes
			&& !string.IsNullOrEmpty(varRes.VariableName))
		{
			for (int i = 0; i < Graph.Variables.Count; i++)
			{
				if (Graph.Variables[i].VariableName == varRes.VariableName)
				{
					selectedIndex = i + 1;
					break;
				}
			}
		}

		dropdown.Selected = selectedIndex;

		if (selectedIndex == 0)
		{
			RemoveBinding(StatescriptPropertyDirection.Output, index);
		}

		dropdown.ItemSelected += OnTargetVariableDropdownItemSelected;

		hBox.AddChild(dropdown);
	}

	private void BuildSharedVariableUI(
		StatescriptNodeDiscovery.OutputVariableInfo varInfo,
		VBoxContainer container)
	{
		var nameLabel = new Label
		{
			Text = varInfo.Label,
			CustomMinimumSize = EditorScale.Apply(new Vector2(60, 0)),
		};

		nameLabel.AddThemeColorOverride("font_color", OutputVariableColor);
		container.AddChild(nameLabel);

		// Set dropdown row.
		var setRow = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
		container.AddChild(setRow);

		setRow.AddChild(new Label
		{
			Text = "Set:",
			CustomMinimumSize = EditorScale.Apply(new Vector2(60, 0)),
			HorizontalAlignment = HorizontalAlignment.Right,
		});

		_setDropdown = new SearchableOptionButton { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
		PopulateSetDropdown();
		setRow.AddChild(_setDropdown);

		// Variable dropdown row.
		var varRow = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
		container.AddChild(varRow);

		varRow.AddChild(new Label
		{
			Text = "Var:",
			CustomMinimumSize = EditorScale.Apply(new Vector2(60, 0)),
			HorizontalAlignment = HorizontalAlignment.Right,
		});

		_sharedVarDropdown = new SearchableOptionButton { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
		_sharedVarDropdown.SetMeta("is_shared_variable_dropdown", true);
		PopulateSharedVariableDropdown();
		varRow.AddChild(_sharedVarDropdown);

		_setDropdown.ItemSelected += OnSharedSetDropdownItemSelected;
		_setDropdown.GetPopup().AboutToPopup += PopulateSetDropdown;
		_sharedVarDropdown.ItemSelected += OnSharedVariableDropdownItemSelected;
	}

	private void PopulateSetDropdown()
	{
		if (_setDropdown is null)
		{
			return;
		}

		_setDropdown.Clear();
		_setPaths.Clear();

		_setDropdown.AddItem("(None)");
		_setPaths.Add(string.Empty);

		foreach (string path in VariableResolverEditorUtilities.FindAllSharedVariableSetPaths())
		{
			_setDropdown.AddItem(VariableResolverEditorUtilities.GetResourceDisplayName(path));
			_setPaths.Add(path);
		}

		// A bound set that was moved or deleted keeps an entry of its own, as a missing enum does, so refreshing the
		// list never clears the path the output binding is rewritten from.
		if (!string.IsNullOrEmpty(_selectedSetPath) && !_setPaths.Contains(_selectedSetPath))
		{
			string displayName = VariableResolverEditorUtilities.GetResourceDisplayName(_selectedSetPath);
			_setDropdown.AddItem($"{displayName} (missing)");
			_setPaths.Add(_selectedSetPath);
		}

		// Restore selection.
		for (int i = 0; i < _setPaths.Count; i++)
		{
			if (_setPaths[i] == _selectedSetPath)
			{
				_setDropdown.Selected = i;
				return;
			}
		}

		_setDropdown.Selected = 0;
		_selectedSetPath = string.Empty;
	}

	private void PopulateSharedVariableDropdown()
	{
		if (_sharedVarDropdown is null)
		{
			return;
		}

		_sharedVarDropdown.SetMeta("shared_variable_set_path", _selectedSetPath);

		_sharedVarDropdown.Clear();
		_variableNames.Clear();

		_sharedVarDropdown.AddItem("(None)");
		_variableNames.Add(string.Empty);

		if (!string.IsNullOrEmpty(_selectedSetPath) && ResourceLoader.Exists(_selectedSetPath))
		{
			ForgeSharedVariableSet? set = EditorResources.Load<ForgeSharedVariableSet>(_selectedSetPath);

			if (set is not null)
			{
				foreach (string? variableName in set.Variables.Select(x => x.VariableName))
				{
					if (string.IsNullOrEmpty(variableName))
					{
						continue;
					}

					_sharedVarDropdown.AddItem(variableName);
					_variableNames.Add(variableName);
				}
			}
		}

		// Restore selection.
		for (int i = 0; i < _variableNames.Count; i++)
		{
			if (_variableNames[i] == _selectedSharedVarName)
			{
				_sharedVarDropdown.Selected = i;
				return;
			}
		}

		_sharedVarDropdown.Selected = 0;
		_selectedSharedVarName = string.Empty;
	}

	private void OnSharedSetDropdownItemSelected(long x)
	{
		if (_setDropdown is null)
		{
			return;
		}

		int idx = _setDropdown.Selected;

		var oldResolver = FindBinding(StatescriptPropertyDirection.Output, _cachedOutputIndex)?.Resolver?.Duplicate()
			as StatescriptResolverResource;
		var oldInputResolver = FindBinding(StatescriptPropertyDirection.Input, 0)?.Resolver?.Duplicate()
			as StatescriptResolverResource;

		_selectedSetPath = idx >= 0 && idx < _setPaths.Count ? _setPaths[idx] : string.Empty;
		_selectedSharedVarName = string.Empty;
		_selectedSharedVarType = StatescriptVariableType.Int;

		PopulateSharedVariableDropdown();
		UpdateSharedOutputBinding();

		var newResolver = FindBinding(StatescriptPropertyDirection.Output, _cachedOutputIndex)?.Resolver?.Duplicate()
			as StatescriptResolverResource;

		StatescriptVariableType? previousType = _resolvedType;
		_resolvedType = null;
		_resolvedObjectTypeId = string.Empty;
		_resolvedIsArray = false;

		if (previousType != _resolvedType)
		{
			RemoveBinding(StatescriptPropertyDirection.Input, 0);
			ActiveResolverEditors.Remove(new PropertySlotKey(StatescriptPropertyDirection.Input, 0));
		}

		if (_cachedTypeInfo is not null
			&& _cachedInputEditorContainer is not null
			&& _cachedTypeInfo.InputPropertiesInfo.Length > 0)
		{
			RebuildInputUI(_cachedTypeInfo.InputPropertiesInfo[0], _cachedInputEditorContainer);
		}

		var newInputResolver = FindBinding(StatescriptPropertyDirection.Input, 0)?.Resolver?.Duplicate()
			as StatescriptResolverResource;

		RecordResolverBindingChange(
			StatescriptPropertyDirection.Output,
			_cachedOutputIndex,
			oldResolver,
			newResolver,
			"Change Shared Variable Set");

		if (previousType != _resolvedType)
		{
			RecordResolverBindingChange(
				StatescriptPropertyDirection.Input,
				0,
				oldInputResolver,
				newInputResolver,
				"Change Shared Variable Set Input");
		}

		RaisePropertyBindingChanged();
		ResetSize();
	}

	private void OnSharedVariableDropdownItemSelected(long x)
	{
		if (_sharedVarDropdown is null)
		{
			return;
		}

		int idx = _sharedVarDropdown.Selected;

		var oldResolver = FindBinding(StatescriptPropertyDirection.Output, _cachedOutputIndex)?.Resolver?.Duplicate()
			as StatescriptResolverResource;
		var oldInputResolver = FindBinding(StatescriptPropertyDirection.Input, 0)?.Resolver?.Duplicate()
			as StatescriptResolverResource;

		StatescriptVariableType? previousType = _resolvedType;
		string previousObjectTypeId = _resolvedObjectTypeId;
		bool previousIsArray = _resolvedIsArray;

		if (idx >= 0 && idx < _variableNames.Count)
		{
			_selectedSharedVarName = _variableNames[idx];
			ResolveSharedVariableType();
		}
		else
		{
			_selectedSharedVarName = string.Empty;
			_selectedSharedVarType = StatescriptVariableType.Int;
			_selectedSharedVarObjectTypeId = string.Empty;
			_selectedSharedVarIsArray = false;
		}

		UpdateSharedOutputBinding();

		if (!string.IsNullOrEmpty(_selectedSharedVarName))
		{
			_resolvedType = _selectedSharedVarType;
			_resolvedObjectTypeId = _selectedSharedVarObjectTypeId;
			_resolvedIsArray = _selectedSharedVarIsArray;
		}
		else
		{
			_resolvedType = null;
			_resolvedObjectTypeId = string.Empty;
			_resolvedIsArray = false;
		}

		bool typeChanged = previousType != _resolvedType
			|| previousObjectTypeId != _resolvedObjectTypeId
			|| previousIsArray != _resolvedIsArray;

		if (typeChanged)
		{
			RemoveBinding(StatescriptPropertyDirection.Input, 0);
			ActiveResolverEditors.Remove(new PropertySlotKey(StatescriptPropertyDirection.Input, 0));
		}

		if (_cachedTypeInfo is not null
			&& _cachedInputEditorContainer is not null
			&& _cachedTypeInfo.InputPropertiesInfo.Length > 0)
		{
			RebuildInputUI(_cachedTypeInfo.InputPropertiesInfo[0], _cachedInputEditorContainer);
		}

		var newResolver = FindBinding(StatescriptPropertyDirection.Output, _cachedOutputIndex)?.Resolver?.Duplicate()
			as StatescriptResolverResource;
		var newInputResolver = FindBinding(StatescriptPropertyDirection.Input, 0)?.Resolver?.Duplicate()
			as StatescriptResolverResource;

		RecordResolverBindingChange(
			StatescriptPropertyDirection.Output,
			_cachedOutputIndex,
			oldResolver,
			newResolver,
			"Change Shared Target Variable");

		if (typeChanged)
		{
			RecordResolverBindingChange(
				StatescriptPropertyDirection.Input,
				0,
				oldInputResolver,
				newInputResolver,
				"Change Shared Target Variable Input");
		}

		if (_cachedTypeInfo?.OutputVariablesInfo.Length > 0)
		{
			UpdateTargetFoldableTitle(_cachedTypeInfo.OutputVariablesInfo[0].Label);
		}

		RaisePropertyBindingChanged();
		ResetSize();
	}

	private void UpdateSharedOutputBinding()
	{
		if (string.IsNullOrEmpty(_selectedSharedVarName) || string.IsNullOrEmpty(_selectedSetPath))
		{
			RemoveBinding(StatescriptPropertyDirection.Output, _cachedOutputIndex);
			return;
		}

		EnsureBinding(StatescriptPropertyDirection.Output, _cachedOutputIndex).Resolver =
			new VariableResolverResource
			{
				Scope = VariableScope.Shared,
				SharedVariableSetPath = _selectedSetPath,
				VariableName = _selectedSharedVarName,
				VariableType = _selectedSharedVarType,
				ObjectTypeId = _selectedSharedVarObjectTypeId,
				IsArray = _selectedSharedVarIsArray,
			};
	}

	private void ResolveSharedVariableType()
	{
		if (string.IsNullOrEmpty(_selectedSetPath)
			|| string.IsNullOrEmpty(_selectedSharedVarName)
			|| !ResourceLoader.Exists(_selectedSetPath))
		{
			_selectedSharedVarType = StatescriptVariableType.Int;
			_selectedSharedVarObjectTypeId = string.Empty;
			_selectedSharedVarIsArray = false;
			return;
		}

		ForgeSharedVariableSet? set = EditorResources.Load<ForgeSharedVariableSet>(_selectedSetPath);

		if (set is null)
		{
			_selectedSharedVarType = StatescriptVariableType.Int;
			_selectedSharedVarObjectTypeId = string.Empty;
			_selectedSharedVarIsArray = false;
			return;
		}

		foreach (ForgeSharedVariableDefinition def in set.Variables)
		{
			if (def.VariableName == _selectedSharedVarName)
			{
				_selectedSharedVarType = def.VariableType;
				_selectedSharedVarObjectTypeId = def.ObjectTypeId;
				_selectedSharedVarIsArray = def.IsArray;
				return;
			}
		}

		_selectedSharedVarType = StatescriptVariableType.Int;
		_selectedSharedVarObjectTypeId = string.Empty;
		_selectedSharedVarIsArray = false;
	}

	private void OnTargetVariableDropdownItemSelected(long x)
	{
		if (_cachedTypeInfo is null || _cachedInputEditorContainer is null)
		{
			return;
		}

		int index = _cachedOutputIndex;
		int variableIndex = (int)x - 1;

		StatescriptVariableType? previousType = _resolvedType;
		string previousObjectTypeId = _resolvedObjectTypeId;
		bool previousIsArray = _resolvedIsArray;

		var oldOutputResolver = FindBinding(StatescriptPropertyDirection.Output, index)?.Resolver?.Duplicate()
			as StatescriptResolverResource;
		var oldInputResolver = FindBinding(StatescriptPropertyDirection.Input, 0)?.Resolver?.Duplicate()
			as StatescriptResolverResource;

		if (variableIndex < 0)
		{
			RemoveBinding(StatescriptPropertyDirection.Output, index);
			_resolvedType = null;
			_resolvedObjectTypeId = string.Empty;
			_resolvedIsArray = false;
		}
		else
		{
			StatescriptGraphVariable variable = Graph.Variables[variableIndex];
			EnsureBinding(StatescriptPropertyDirection.Output, index).Resolver =
				new VariableResolverResource
				{
					VariableName = variable.VariableName,
					Scope = VariableScope.Graph,
					VariableType = variable.VariableType,
					ObjectTypeId = variable.ObjectTypeId,
					IsArray = variable.IsArray,
				};

			_resolvedType = variable.VariableType;
			_resolvedObjectTypeId = variable.ObjectTypeId;
			_resolvedIsArray = variable.IsArray;
		}

		bool typeChanged = previousType != _resolvedType
			|| previousObjectTypeId != _resolvedObjectTypeId
			|| previousIsArray != _resolvedIsArray;

		if (typeChanged)
		{
			RemoveBinding(StatescriptPropertyDirection.Input, 0);

			var inputKey = new PropertySlotKey(StatescriptPropertyDirection.Input, 0);

			ActiveResolverEditors.Remove(inputKey);
		}

		if (_cachedTypeInfo.InputPropertiesInfo.Length > 0)
		{
			RebuildInputUI(_cachedTypeInfo.InputPropertiesInfo[0], _cachedInputEditorContainer);
		}

		var newOutputResolver = FindBinding(StatescriptPropertyDirection.Output, index)?.Resolver?.Duplicate()
			as StatescriptResolverResource;
		var newInputResolver = FindBinding(StatescriptPropertyDirection.Input, 0)?.Resolver?.Duplicate()
			as StatescriptResolverResource;

		RecordResolverBindingChange(
			StatescriptPropertyDirection.Output,
			index,
			oldOutputResolver,
			newOutputResolver,
			"Change Target Variable");

		if (typeChanged)
		{
			RecordResolverBindingChange(
				StatescriptPropertyDirection.Input,
				0,
				oldInputResolver,
				newInputResolver,
				"Change Target Variable Input");
		}

		if (_cachedTypeInfo?.OutputVariablesInfo.Length > 0)
		{
			UpdateTargetFoldableTitle(_cachedTypeInfo.OutputVariablesInfo[0].Label);
		}

		RaisePropertyBindingChanged();
		ResetSize();
	}

	private void OnScopeFoldableFoldingChanged(bool folded)
	{
		PersistFoldState(ScopeFoldKey, folded);
		UpdateScopeFoldableTitle();
		RaisePropertyBindingChanged();
		ResetSize();
	}

	private void OnTargetFoldableFoldingChanged(bool folded)
	{
		PersistFoldState(TargetFoldKey, folded);

		if (_cachedTypeInfo?.OutputVariablesInfo.Length > 0)
		{
			UpdateTargetFoldableTitle(_cachedTypeInfo.OutputVariablesInfo[0].Label);
		}

		RaisePropertyBindingChanged();
		ResetSize();
	}

	private void UpdateScopeFoldableTitle()
	{
		if (_scopeFoldable is null)
		{
			return;
		}

		InlineConstantSummaryFormatter.ApplyFoldableTitle(
			"Scope:",
			_scopeFoldable,
			_isSharedScope ? "Shared" : "Graph",
			InlineSummaryBadgeKind.Enum);
	}

	private void UpdateTargetFoldableTitle(string label)
	{
		if (_targetFoldable is null)
		{
			return;
		}

		string summary = _isSharedScope
			? _selectedSharedVarName
			: GetSelectedGraphVariableName();

		InlineSummaryBadgeKind badgeKind = _isSharedScope
			? InlineSummaryBadgeKind.SharedVariable
			: InlineSummaryBadgeKind.Variable;

		string highlightedVariableName = !_isSharedScope
			? summary
			: string.Empty;
		string highlightedSharedVariableSetPath = _isSharedScope ? _selectedSetPath : string.Empty;
		string highlightedSharedVariableName = _isSharedScope ? summary : string.Empty;

		InlineConstantSummaryFormatter.ApplyFoldableTitle(
			$"{label}:",
			_targetFoldable,
			string.IsNullOrWhiteSpace(summary) ? "(None)" : summary,
			badgeKind,
			highlightedVariableName: highlightedVariableName,
			highlightedSharedVariableSetPath: highlightedSharedVariableSetPath,
			highlightedSharedVariableName: highlightedSharedVariableName);
	}

	private string GetSelectedGraphVariableName()
	{
		if (_cachedOutputIndex < 0)
		{
			return string.Empty;
		}

		if (FindBinding(StatescriptPropertyDirection.Output, _cachedOutputIndex)?.Resolver
			is VariableResolverResource varRes)
		{
			return varRes.VariableName;
		}

		return string.Empty;
	}

	private void RebuildInputUI(
		StatescriptNodeDiscovery.InputPropertyInfo propInfo,
		VBoxContainer container)
	{
		ClearContainer(container);

		if (!TryGetResolvedClrType(out Type resolvedClrType))
		{
			var placeholder = new Label
			{
				Text = "Select target variable first",
				HorizontalAlignment = HorizontalAlignment.Center,
				SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
			};

			placeholder.AddThemeColorOverride("font_color", new Color(1, 1, 1, 0.4f));
			container.AddChild(placeholder);
			ResetSize();
			return;
		}

		AddInputPropertyRow(
			propInfo with { ExpectedType = resolvedClrType, IsArray = _resolvedIsArray },
			0,
			container);

		ResetSize();
	}

	private bool TryGetResolvedClrType(out Type clrType)
	{
		if (!string.IsNullOrEmpty(_resolvedObjectTypeId)
			&& StatescriptObjectVariableTypeRegistry.TryGet(
				_resolvedObjectTypeId,
				out StatescriptObjectVariableType? descriptor))
		{
			clrType = descriptor.ClrType;
			return true;
		}

		if (_resolvedType is not null)
		{
			clrType = StatescriptVariableTypeConverter.ToSystemType(_resolvedType.Value);
			return true;
		}

		clrType = null!;
		return false;
	}
}
#endif
