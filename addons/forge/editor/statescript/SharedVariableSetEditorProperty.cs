// Copyright © Gamesmiths Guild.

#if TOOLS
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Gamesmiths.Forge.Godot.Resources;
using Gamesmiths.Forge.Godot.Resources.Statescript;
using Godot;
using Godot.Collections;

namespace Gamesmiths.Forge.Godot.Editor.Statescript;

/// <summary>
/// Custom <see cref="EditorProperty"/> that renders the <see cref="ForgeSharedVariableSet.Variables"/> array using the
/// same polished value-editor controls as the graph variable panel.
/// </summary>
[Tool]
internal sealed partial class SharedVariableSetEditorProperty : EditorProperty, ISerializationListener
{
	private const string BackgroundPanelNodeName = "BackgroundPanel";
	private const string RootNodeName = "Root";
	private const string HeaderRowNodeName = "HeaderRow";
	private const string AddButtonNodeName = "AddButton";
	private const string VariableListNodeName = "VariableList";
	private const string VariableNameButtonMetaKey = "_shared_variable_name_button";
	private const string VariableIndexMetaKey = "_shared_variable_index";
	private const string ArrayVariableMetaKey = "_shared_array_variable";
	private const string ArrayElementsMetaKey = "_shared_array_elements";
	private const string ArrayElementIndexMetaKey = "_shared_array_element_index";

	private static readonly Color _variableColor = new(0xe5c07bff);

	private readonly HashSet<string> _expandedArrays = [];

	private SharedVariableSetEditingController? _controller;

	private VBoxContainer? _root;
	private VBoxContainer? _variableList;
	private Button? _addButton;

	private AcceptDialog? _creationDialog;
	private LineEdit? _newNameEdit;
	private OptionButton? _newTypeDropdown;
	private OptionButton? _newValueShapeDropdown;

	private Texture2D? _addIcon;
	private Texture2D? _removeIcon;
	private string? _selectedVariableName;
	private bool _signalsConnected;

	/// <summary>
	/// Sets the controller that hosts this editor's undo/redo replays.
	/// </summary>
	/// <remarks>
	/// The controller outlives this editor, which the inspector frees and rebuilds on every refresh. Recorded actions
	/// target it rather than this instance so they still replay after a refresh.
	/// </remarks>
	/// <param name="controller">The shared editing controller from the editor plugin.</param>
	public void SetEditingController(SharedVariableSetEditingController? controller)
	{
		_controller = controller;
	}

	public override void _Ready()
	{
		base._Ready();

		_controller?.RegisterEditor(this);

		_addIcon = EditorInterface.Singleton.GetEditorTheme().GetIcon("Add", "EditorIcons");
		_removeIcon = EditorInterface.Singleton.GetEditorTheme().GetIcon("Remove", "EditorIcons");

		if (GetEditedObject() is ForgeSharedVariableSet sharedVariableSet)
		{
			SharedVariableHighlightState.SetInspectorContext(sharedVariableSet.ResourcePath);
			SharedVariableHighlightState.SetSelection(sharedVariableSet.ResourcePath, _selectedVariableName);
		}

		var backgroundPanel = new PanelContainer
		{
			Name = BackgroundPanelNodeName,
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
		};

		var panelStyle = new StyleBoxFlat
		{
			BgColor = EditorInterface.Singleton.GetEditorTheme().GetColor("base_color", "Editor"),
			ContentMarginLeft = EditorScale.Apply(6),
			ContentMarginRight = EditorScale.Apply(6),
			ContentMarginTop = EditorScale.Apply(4),
			ContentMarginBottom = EditorScale.Apply(4),
			CornerRadiusTopLeft = EditorScale.Apply(3),
			CornerRadiusTopRight = EditorScale.Apply(3),
			CornerRadiusBottomLeft = EditorScale.Apply(3),
			CornerRadiusBottomRight = EditorScale.Apply(3),
		};

		backgroundPanel.AddThemeStyleboxOverride("panel", panelStyle);
		AddChild(backgroundPanel);
		SetBottomEditor(backgroundPanel);

		_root = new VBoxContainer
		{
			Name = RootNodeName,
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
		};
		backgroundPanel.AddChild(_root);

		var headerHBox = new HBoxContainer { Name = HeaderRowNodeName };
		_root.AddChild(headerHBox);

		_addButton = new Button
		{
			Name = AddButtonNodeName,
			Text = "Add Variable",
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
		};

		headerHBox.AddChild(_addButton);

		_root.AddChild(new HSeparator());

		_variableList = new VBoxContainer
		{
			Name = VariableListNodeName,
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
		};
		_root.AddChild(_variableList);

		ConnectSignals();
	}

	public override void _UpdateProperty()
	{
		EnsureControlsCached();

		if (GetEditedObject() is ForgeSharedVariableSet sharedVariableSet)
		{
			SharedVariableHighlightState.SetInspectorContext(sharedVariableSet.ResourcePath);
		}

		SyncSelectedVariableFromHighlightState();
		RebuildList();
	}

	public override void _Notification(int what)
	{
		base._Notification(what);

		// Released when the editor is freed rather than when it leaves the tree: moving the Inspector dock takes it out
		// and puts it back, and _Ready does not run again to rebuild or re-register it.
		if (what != NotificationPredelete)
		{
			return;
		}

		_controller?.UnregisterEditor(this);

		DisconnectSignals();

		if (GetEditedObject() is ForgeSharedVariableSet sharedVariableSet)
		{
			SharedVariableHighlightState.ClearInspectorContext(sharedVariableSet.ResourcePath);
		}

		ReleaseUiState();
	}

	public void OnBeforeSerialize()
	{
		ReleaseUiState();
	}

	public void OnAfterDeserialize()
	{
		EnsureControlsCached();
		_signalsConnected = false;
		ConnectSignals();
		SyncSelectedVariableFromHighlightState();

		RebuildList();
	}

	/// <summary>
	/// Reports whether this editor is showing the given set, so a replay can refresh only the editors that matter.
	/// </summary>
	/// <param name="set">The set being replayed.</param>
	/// <returns><see langword="true"/> when this editor edits that set.</returns>
	internal bool EditsSetInternal(ForgeSharedVariableSet set)
	{
		return GetEditedObject() is ForgeSharedVariableSet edited && edited == set;
	}

	/// <summary>
	/// Refreshes this editor after the controller replayed a change to the underlying set.
	/// </summary>
	internal void NotifyReplayedChangeInternal()
	{
		NotifyChanged();
		RebuildList();
	}

	/// <summary>
	/// Sets a variable's array row expanded state during a replay, so a restored element is not hidden in a collapsed
	/// row. This is view state and is never recorded on its own.
	/// </summary>
	/// <param name="variableName">The variable whose row to expand or collapse.</param>
	/// <param name="expanded">The expanded state to apply.</param>
	internal void SetArrayExpandedInternal(string variableName, bool expanded)
	{
		if (expanded)
		{
			_expandedArrays.Add(variableName);
		}
		else
		{
			_expandedArrays.Remove(variableName);
		}
	}

	private static void UpdateVariableNameButtonAppearance(Button button, bool isSelected)
	{
		Color highlightColor = StatescriptEditorControls.GetHighlightColor();
		Color buttonColor = isSelected ? highlightColor : _variableColor;
		button.AddThemeColorOverride("font_color", buttonColor);
		button.AddThemeColorOverride("font_pressed_color", buttonColor);
		button.AddThemeColorOverride("font_hover_color", buttonColor.Lightened(0.2f));
		button.AddThemeColorOverride("font_hover_pressed_color", buttonColor.Lightened(0.2f));
	}

	private Array<ForgeSharedVariableDefinition> GetDefinitions()
	{
		GodotObject obj = GetEditedObject();
		string propertyName = GetEditedProperty();
		Variant value = obj.Get(propertyName);

		return value.AsGodotArray<ForgeSharedVariableDefinition>() ?? [];
	}

	private void NotifyChanged()
	{
		GodotObject obj = GetEditedObject();
		string propertyName = GetEditedProperty();

		if (obj is not ForgeSharedVariableSet sharedVariableSet)
		{
			return;
		}

		obj.Set(propertyName, sharedVariableSet.Variables);
		EmitChanged(propertyName, sharedVariableSet.Variables);

		if (obj is Resource resource)
		{
			resource.EmitChanged();
		}
	}

	private void RebuildList()
	{
		EnsureControlsCached();

		if (_variableList is null)
		{
			return;
		}

		SyncSelectedVariableFromHighlightState();

		ClearVariableList();

		Array<ForgeSharedVariableDefinition> definitions = GetDefinitions();

		for (int i = 0; i < definitions.Count; i++)
		{
			AddVariableRow(definitions, i);
		}

		RefreshVariableSelectionVisuals();
	}

	private void ClearVariableList()
	{
		EnsureControlsCached();

		if (_variableList is null)
		{
			return;
		}

		foreach (Node child in _variableList.GetChildren())
		{
			_variableList.RemoveChild(child);
			child.QueueFree();
		}
	}

	private void EnsureControlsCached()
	{
		_root ??= GetNodeOrNull<VBoxContainer>(
			$"{BackgroundPanelNodeName}/{RootNodeName}");
		_addButton ??= GetNodeOrNull<Button>(
			$"{BackgroundPanelNodeName}/{RootNodeName}/{HeaderRowNodeName}/{AddButtonNodeName}");
		_variableList ??= GetNodeOrNull<VBoxContainer>(
			$"{BackgroundPanelNodeName}/{RootNodeName}/{VariableListNodeName}");
	}

	private void ReleaseUiState()
	{
		DisconnectSignals();

		ClearVariableList();

		if (_creationDialog is not null && IsInstanceValid(_creationDialog))
		{
			_creationDialog.Confirmed -= OnCreationConfirmed;
			_creationDialog.Canceled -= OnCreationCanceled;
			_creationDialog.Free();
		}

		_creationDialog = null;
		_newNameEdit = null;
		_newTypeDropdown = null;
		_newValueShapeDropdown = null;
		_root = null;
		_variableList = null;
		_addButton = null;
	}

	private void ConnectSignals()
	{
		if (_signalsConnected)
		{
			return;
		}

		SharedVariableHighlightState.Changed += OnSharedVariableHighlightChanged;

		if (_addButton is not null && IsInstanceValid(_addButton))
		{
			_addButton.Pressed += OnAddPressed;
		}

		_signalsConnected = true;
	}

	private void DisconnectSignals()
	{
		if (!_signalsConnected)
		{
			return;
		}

		SharedVariableHighlightState.Changed -= OnSharedVariableHighlightChanged;

		if (_addButton is not null && IsInstanceValid(_addButton))
		{
			_addButton.Pressed -= OnAddPressed;
		}

		_signalsConnected = false;
	}

	private void OnSharedVariableHighlightChanged()
	{
		SyncSelectedVariableFromHighlightState();
		RefreshVariableSelectionVisuals();
	}

	private void SyncSelectedVariableFromHighlightState()
	{
		if (GetEditedObject() is not ForgeSharedVariableSet sharedVariableSet)
		{
			_selectedVariableName = null;
			return;
		}

		if (SharedVariableHighlightState.TryGetActiveSelection(out string selectedSetPath, out string variableName)
			&& string.Equals(selectedSetPath, sharedVariableSet.ResourcePath, System.StringComparison.Ordinal))
		{
			_selectedVariableName = variableName;
			return;
		}

		_selectedVariableName = null;
	}

	private void AddVariableRow(Array<ForgeSharedVariableDefinition> definitions, int index)
	{
		if (_variableList is null || index < 0 || index >= definitions.Count)
		{
			return;
		}

		ForgeSharedVariableDefinition def = definitions[index];

		var rowContainer = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		_variableList.AddChild(rowContainer);

		var headerRow = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		rowContainer.AddChild(headerRow);

		bool isSelected = _selectedVariableName == def.VariableName;

		var nameButton = new Button
		{
			Text = def.VariableName,
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			Flat = true,
			ToggleMode = true,
			ButtonPressed = isSelected,
			Alignment = HorizontalAlignment.Left,
		};

		nameButton.SetMeta(VariableNameButtonMetaKey, def.VariableName);
		UpdateVariableNameButtonAppearance(nameButton, isSelected);
		nameButton.AddThemeFontOverride(
			"font",
			EditorInterface.Singleton.GetEditorTheme().GetFont("bold", "EditorFonts"));

		// Method callables reading the row's data off the emitting button, not lambdas: an assembly reload restores the
		// objects a lambda captured as copies.
		nameButton.Connect(
			BaseButton.SignalName.Toggled,
			new Callable(this, MethodName.OnVariableNameToggled),
			(uint)ConnectFlags.AppendSourceObject);
		headerRow.AddChild(nameButton);

		var typeLabel = new Label
		{
			Text = $"({StatescriptVariableTypeConverter.GetDisplayName(def.VariableType)}"
				+ (def.IsArray ? "[])" : ")"),
		};

		typeLabel.AddThemeColorOverride("font_color", new Color(0.6f, 0.6f, 0.6f));
		headerRow.AddChild(typeLabel);

		var deleteButton = new Button
		{
			Icon = _removeIcon,
			Flat = true,
			TooltipText = "Remove Variable",
			CustomMinimumSize = EditorScale.Apply(new Vector2(28, 28)),
		};

		deleteButton.SetMeta(VariableIndexMetaKey, index);
		deleteButton.Connect(
			BaseButton.SignalName.Pressed,
			new Callable(this, MethodName.OnDeletePressed),
			(uint)ConnectFlags.AppendSourceObject);
		headerRow.AddChild(deleteButton);

		if (!def.IsArray)
		{
			Control valueEditor = CreateValueEditor(def);
			rowContainer.AddChild(valueEditor);
		}
		else
		{
			VBoxContainer arrayEditor = CreateArrayValueEditor(def);
			rowContainer.AddChild(arrayEditor);
		}

		rowContainer.AddChild(new HSeparator());
	}

	private void SetSelectedVariable(string variableName, bool selected)
	{
		if (selected)
		{
			_selectedVariableName = variableName;
		}
		else if (_selectedVariableName == variableName)
		{
			_selectedVariableName = null;
		}

		if (GetEditedObject() is ForgeSharedVariableSet sharedVariableSet)
		{
			SharedVariableHighlightState.SetInspectorContext(sharedVariableSet.ResourcePath);
			SharedVariableHighlightState.SetSelection(sharedVariableSet.ResourcePath, _selectedVariableName);
		}
		else
		{
			SharedVariableHighlightState.SetSelection(null, null);
		}

		RefreshVariableSelectionVisuals();
	}

	private void RefreshVariableSelectionVisuals()
	{
		if (_variableList is null)
		{
			return;
		}

		RefreshVariableSelectionVisualsRecursive(_variableList);
	}

	private void RefreshVariableSelectionVisualsRecursive(Node parent)
	{
		foreach (Node child in parent.GetChildren())
		{
			if (child is Button button && button.HasMeta(VariableNameButtonMetaKey))
			{
				string variableName = button.GetMeta(VariableNameButtonMetaKey).AsString();
				bool isSelected = _selectedVariableName == variableName;
				button.SetPressedNoSignal(isSelected);
				UpdateVariableNameButtonAppearance(button, isSelected);
			}

			RefreshVariableSelectionVisualsRecursive(child);
		}
	}

	private Control CreateValueEditor(ForgeSharedVariableDefinition def)
	{
		if (!string.IsNullOrEmpty(def.ObjectTypeId))
		{
			var info = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
			info.AddChild(new Label { Text = "Runtime-assigned reference." });
			return info;
		}

		if (def.VariableType == StatescriptVariableType.Bool)
		{
			var hBox = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };

			hBox.AddChild(StatescriptEditorControls.CreateBoolEditor(
				def.InitialValue.AsBool(),
				x => SetVariableValue(def, Variant.From(x))));

			return hBox;
		}

		if (StatescriptEditorControls.IsIntegerType(def.VariableType)
			|| StatescriptEditorControls.IsFloatType(def.VariableType))
		{
			var hBox = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };

			EditorSpinSlider spin = StatescriptEditorControls.CreateNumericSpinSlider(
				def.VariableType,
				def.InitialValue.AsDouble(),
				onChanged: x =>
				{
					Variant newValue = StatescriptEditorControls.IsIntegerType(def.VariableType)
						? Variant.From((long)x)
						: Variant.From(x);
					SetVariableValue(def, newValue);
				});

			hBox.AddChild(spin);
			return hBox;
		}

		if (StatescriptEditorControls.IsVectorType(def.VariableType))
		{
			return StatescriptEditorControls.CreateVectorEditor(
				def.VariableType,
				x => StatescriptEditorControls.GetVectorComponent(
					def.InitialValue,
					def.VariableType,
					x),
				onChanged: x =>
				{
					Variant newValue = StatescriptEditorControls.BuildVectorVariant(
						def.VariableType,
						x);
					SetVariableValue(def, newValue);
				});
		}

		var fallback = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		fallback.AddChild(new Label { Text = def.VariableType.ToString() });
		return fallback;
	}

	private VBoxContainer CreateArrayValueEditor(ForgeSharedVariableDefinition def)
	{
		var vBox = new VBoxContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
		};

		if (!string.IsNullOrEmpty(def.ObjectTypeId))
		{
			vBox.AddChild(new Label { Text = "Runtime-assigned references." });
			return vBox;
		}

		var headerRow = new HBoxContainer();
		vBox.AddChild(headerRow);

		bool isExpanded = _expandedArrays.Contains(def.VariableName);

		var elementsContainer = new VBoxContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			Visible = isExpanded,
		};

		var toggleButton = new Button
		{
			Text = $"Array (size {def.InitialArrayValues.Count})",
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			ToggleMode = true,
			ButtonPressed = isExpanded,
		};

		toggleButton.SetMeta(ArrayVariableMetaKey, def);
		toggleButton.SetMeta(ArrayElementsMetaKey, elementsContainer);
		toggleButton.Connect(
			BaseButton.SignalName.Toggled,
			new Callable(this, MethodName.OnArrayToggled),
			(uint)ConnectFlags.AppendSourceObject);

		headerRow.AddChild(toggleButton);

		var addElementButton = new Button
		{
			Icon = _addIcon,
			Flat = true,
			TooltipText = "Add Element",
			CustomMinimumSize = EditorScale.Apply(new Vector2(24, 24)),
		};

		addElementButton.SetMeta(ArrayVariableMetaKey, def);
		addElementButton.Connect(
			BaseButton.SignalName.Pressed,
			new Callable(this, MethodName.OnAddArrayElementPressed),
			(uint)ConnectFlags.AppendSourceObject);

		headerRow.AddChild(addElementButton);

		vBox.AddChild(elementsContainer);

		for (int i = 0; i < def.InitialArrayValues.Count; i++)
		{
			int capturedIndex = i;

			if (def.VariableType == StatescriptVariableType.Bool)
			{
				var elementRow = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
				elementsContainer.AddChild(elementRow);
				elementRow.AddChild(new Label { Text = $"[{i}]" });

				elementRow.AddChild(StatescriptEditorControls.CreateBoolEditor(
					def.InitialArrayValues[i].AsBool(),
					x => SetArrayElementValue(def, capturedIndex, Variant.From(x))));

				AddArrayElementRemoveButton(elementRow, def, capturedIndex);
			}
			else if (StatescriptEditorControls.IsVectorType(def.VariableType))
			{
				var elementVBox = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
				elementsContainer.AddChild(elementVBox);

				var labelRow = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
				elementVBox.AddChild(labelRow);
				labelRow.AddChild(new Label
				{
					Text = $"[{i}]",
					SizeFlagsHorizontal = SizeFlags.ExpandFill,
				});

				AddArrayElementRemoveButton(labelRow, def, capturedIndex);

				VBoxContainer vectorEditor = StatescriptEditorControls.CreateVectorEditor(
					def.VariableType,
					x => StatescriptEditorControls.GetVectorComponent(
						def.InitialArrayValues[capturedIndex],
						def.VariableType,
						x),
					x =>
					{
						Variant newValue = StatescriptEditorControls.BuildVectorVariant(
							def.VariableType,
							x);
						SetArrayElementValue(def, capturedIndex, newValue);
					});

				elementVBox.AddChild(vectorEditor);
			}
			else
			{
				var elementRow = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
				elementsContainer.AddChild(elementRow);
				elementRow.AddChild(new Label { Text = $"[{i}]" });

				EditorSpinSlider elementSpin = StatescriptEditorControls.CreateNumericSpinSlider(
					def.VariableType,
					def.InitialArrayValues[i].AsDouble(),
					onChanged: x =>
					{
						Variant newValue = StatescriptEditorControls.IsIntegerType(def.VariableType)
							? Variant.From((long)x)
							: Variant.From(x);
						SetArrayElementValue(def, capturedIndex, newValue);
					});

				elementRow.AddChild(elementSpin);
				AddArrayElementRemoveButton(elementRow, def, capturedIndex);
			}
		}

		return vBox;
	}

	private void AddArrayElementRemoveButton(
		HBoxContainer row,
		ForgeSharedVariableDefinition def,
		int elementIndex)
	{
		var removeElementButton = new Button
		{
			Icon = _removeIcon,
			Flat = true,
			CustomMinimumSize = EditorScale.Apply(new Vector2(24, 24)),
		};

		removeElementButton.SetMeta(ArrayVariableMetaKey, def);
		removeElementButton.SetMeta(ArrayElementIndexMetaKey, elementIndex);
		removeElementButton.Connect(
			BaseButton.SignalName.Pressed,
			new Callable(this, MethodName.OnRemoveArrayElementPressed),
			(uint)ConnectFlags.AppendSourceObject);

		row.AddChild(removeElementButton);
	}

	private void OnVariableNameToggled(bool pressed, Button nameButton)
	{
		SetSelectedVariable(nameButton.GetMeta(VariableNameButtonMetaKey).AsString(), pressed);
	}

	private void OnArrayToggled(bool expanded, Button toggleButton)
	{
		toggleButton.GetMeta(ArrayElementsMetaKey).As<VBoxContainer>().Visible = expanded;
		string variableName =
			toggleButton.GetMeta(ArrayVariableMetaKey).As<ForgeSharedVariableDefinition>().VariableName;

		if (expanded)
		{
			_expandedArrays.Add(variableName);
		}
		else
		{
			_expandedArrays.Remove(variableName);
		}

		// Not recorded: expanding a row is view state, same as a collapsed foldable.
	}

	private void OnAddArrayElementPressed(Button addElementButton)
	{
		ForgeSharedVariableDefinition def =
			addElementButton.GetMeta(ArrayVariableMetaKey).As<ForgeSharedVariableDefinition>();
		AddArrayElement(def, StatescriptVariableTypeConverter.CreateDefaultGodotVariant(def.VariableType));
	}

	private void OnRemoveArrayElementPressed(Button removeElementButton)
	{
		RemoveArrayElement(
			removeElementButton.GetMeta(ArrayVariableMetaKey).As<ForgeSharedVariableDefinition>(),
			removeElementButton.GetMeta(ArrayElementIndexMetaKey).AsInt32());
	}

	private void SetVariableValue(ForgeSharedVariableDefinition def, Variant newValue)
	{
		if (!TryGetReplayContext(out SharedVariableSetEditingController? controller, out ForgeSharedVariableSet? set))
		{
			return;
		}

		Variant oldValue = def.InitialValue;

		def.InitialValue = newValue;
		NotifyChanged();

		EditorUndoRedoUtils.Record(
			controller.GetUndoRedo(),
			$"Change Shared Variable '{def.VariableName}'",
			set,
			undo =>
			{
				undo.AddDoMethod(
					controller,
					SharedVariableSetEditingController.MethodName.ReplayVariableValue,
					set,
					def,
					newValue);
				undo.AddUndoMethod(
					controller,
					SharedVariableSetEditingController.MethodName.ReplayVariableValue,
					set,
					def,
					oldValue);
			});
	}

	private void SetArrayElementValue(ForgeSharedVariableDefinition def, int index, Variant newValue)
	{
		if (!TryGetReplayContext(out SharedVariableSetEditingController? controller, out ForgeSharedVariableSet? set))
		{
			return;
		}

		Variant oldValue = def.InitialArrayValues[index];

		def.InitialArrayValues[index] = newValue;
		NotifyChanged();

		EditorUndoRedoUtils.Record(
			controller.GetUndoRedo(),
			$"Change Shared Variable '{def.VariableName}' Element [{index}]",
			set,
			undo =>
			{
				undo.AddDoMethod(
					controller,
					SharedVariableSetEditingController.MethodName.ReplayArrayElementValue,
					set,
					def,
					index,
					newValue);
				undo.AddUndoMethod(
					controller,
					SharedVariableSetEditingController.MethodName.ReplayArrayElementValue,
					set,
					def,
					index,
					oldValue);
			});
	}

	private void AddArrayElement(ForgeSharedVariableDefinition def, Variant value)
	{
		if (!TryGetReplayContext(out SharedVariableSetEditingController? controller, out ForgeSharedVariableSet? set))
		{
			return;
		}

		bool wasExpanded = _expandedArrays.Contains(def.VariableName);

		EditorUndoRedoUtils.Record(
			controller.GetUndoRedo(),
			$"Add Element to '{def.VariableName}'",
			set,
			undo =>
			{
				undo.AddDoMethod(
					controller,
					SharedVariableSetEditingController.MethodName.ReplayAddArrayElement,
					set,
					def,
					value);
				undo.AddUndoMethod(
					controller,
					SharedVariableSetEditingController.MethodName.ReplayRemoveLastArrayElement,
					set,
					def,
					wasExpanded);
			},
			execute: true,
			fallback: () => controller.ReplayAddArrayElement(set, def, value));
	}

	private void RemoveArrayElement(ForgeSharedVariableDefinition def, int index)
	{
		if (index < 0 || index >= def.InitialArrayValues.Count)
		{
			return;
		}

		if (!TryGetReplayContext(out SharedVariableSetEditingController? controller, out ForgeSharedVariableSet? set))
		{
			return;
		}

		Variant oldValue = def.InitialArrayValues[index];

		EditorUndoRedoUtils.Record(
			controller.GetUndoRedo(),
			$"Remove Element [{index}] from '{def.VariableName}'",
			set,
			undo =>
			{
				undo.AddDoMethod(
					controller,
					SharedVariableSetEditingController.MethodName.ReplayRemoveArrayElementAt,
					set,
					def,
					index);
				undo.AddUndoMethod(
					controller,
					SharedVariableSetEditingController.MethodName.ReplayInsertArrayElement,
					set,
					def,
					index,
					oldValue);
			},
			execute: true,
			fallback: () => controller.ReplayRemoveArrayElementAt(set, def, index));
	}

	private void OnAddPressed()
	{
		ShowCreationDialog();
	}

	private void ShowCreationDialog()
	{
		_creationDialog?.QueueFree();

		_creationDialog = new AcceptDialog
		{
			Title = "Add Shared Variable",
			Size = EditorScale.Apply(new Vector2I(300, 130)),
			Exclusive = true,
		};

		var vBox = new VBoxContainer();
		_creationDialog.AddChild(vBox);

		var nameRow = new HBoxContainer();
		vBox.AddChild(nameRow);
		nameRow.AddChild(new Label { Text = "Name:", CustomMinimumSize = EditorScale.Apply(new Vector2(60, 0)) });

		_newNameEdit = new LineEdit
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			PlaceholderText = "variable name",
		};

		nameRow.AddChild(_newNameEdit);

		var typeRow = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		typeRow.AddThemeConstantOverride("separation", EditorScale.Apply(5));
		vBox.AddChild(typeRow);
		typeRow.AddChild(new Label { Text = "Type:", CustomMinimumSize = EditorScale.Apply(new Vector2(60, 0)) });

		_newTypeDropdown = StatescriptEditorControls.CreateVariableTypeDropdown(
			VariableTypeSelection.Primitive(StatescriptVariableType.Int));

		typeRow.AddChild(_newTypeDropdown);
		_newValueShapeDropdown = StatescriptEditorControls.CreateValueShapeDropdown(false);
		typeRow.AddChild(_newValueShapeDropdown);

		_creationDialog.Confirmed += OnCreationConfirmed;
		_creationDialog.Canceled += OnCreationCanceled;

		EditorInterface.Singleton.PopupDialogCentered(_creationDialog);
	}

	private void OnCreationConfirmed()
	{
		if (_newNameEdit is null || _newTypeDropdown is null || _newValueShapeDropdown is null)
		{
			return;
		}

		string name = _newNameEdit.Text.Trim();

		if (string.IsNullOrEmpty(name))
		{
			return;
		}

		VariableTypeSelection selection =
			StatescriptEditorControls.GetVariableTypeSelection(_newTypeDropdown, _newTypeDropdown.Selected);

		var newDef = new ForgeSharedVariableDefinition
		{
			VariableName = name,
			VariableType = selection.IsObject ? StatescriptVariableType.Int : selection.PrimitiveType,
			ObjectTypeId = selection.ObjectTypeId,
			IsArray = _newValueShapeDropdown.GetSelectedId() == 1,
			InitialValue = selection.IsObject
				? default
				: StatescriptVariableTypeConverter.CreateDefaultGodotVariant(selection.PrimitiveType),
		};

		if (!TryGetReplayContext(out SharedVariableSetEditingController? controller, out ForgeSharedVariableSet? set))
		{
			CleanupCreationDialog();
			return;
		}

		EditorUndoRedoUtils.Record(
			controller.GetUndoRedo(),
			"Add Shared Variable",
			set,
			undo =>
			{
				undo.AddDoMethod(
					controller,
					SharedVariableSetEditingController.MethodName.ReplayAddVariable,
					set,
					newDef);
				undo.AddUndoMethod(
					controller,
					SharedVariableSetEditingController.MethodName.ReplayRemoveVariable,
					set,
					newDef);
			},
			execute: true,
			fallback: () => controller.ReplayAddVariable(set, newDef));

		CleanupCreationDialog();
	}

	private void OnCreationCanceled()
	{
		CleanupCreationDialog();
	}

	private void CleanupCreationDialog()
	{
		_creationDialog?.QueueFree();
		_creationDialog = null;
		_newNameEdit = null;
		_newTypeDropdown = null;
		_newValueShapeDropdown = null;
	}

	private void OnDeletePressed(Button deleteButton)
	{
		int index = deleteButton.GetMeta(VariableIndexMetaKey).AsInt32();
		Array<ForgeSharedVariableDefinition> definitions = GetDefinitions();

		if (index < 0 || index >= definitions.Count)
		{
			return;
		}

		ForgeSharedVariableDefinition variable = definitions[index];

		if (!TryGetReplayContext(out SharedVariableSetEditingController? controller, out ForgeSharedVariableSet? set))
		{
			return;
		}

		EditorUndoRedoUtils.Record(
			controller.GetUndoRedo(),
			"Remove Shared Variable",
			set,
			undo =>
			{
				undo.AddDoMethod(
					controller,
					SharedVariableSetEditingController.MethodName.ReplayRemoveVariable,
					set,
					variable);
				undo.AddUndoMethod(
					controller,
					SharedVariableSetEditingController.MethodName.ReplayInsertVariable,
					set,
					variable,
					index);
			},
			execute: true,
			fallback: () => controller.ReplayRemoveVariable(set, variable));
	}

	/// <summary>
	/// Resolves the controller that hosts undo/redo replays and the set being edited.
	/// </summary>
	/// <param name="controller">The editing controller, when available.</param>
	/// <param name="set">The set being edited, when available.</param>
	/// <returns><see langword="true"/> when both are available.</returns>
	private bool TryGetReplayContext(
		[NotNullWhen(true)] out SharedVariableSetEditingController? controller,
		[NotNullWhen(true)] out ForgeSharedVariableSet? set)
	{
		controller = _controller;
		set = GetEditedObject() as ForgeSharedVariableSet;

		return controller is not null && IsInstanceValid(controller) && set is not null;
	}
}
#endif
