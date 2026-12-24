// Copyright © Gamesmiths Guild.

#if TOOLS
using System.Diagnostics.CodeAnalysis;
using Gamesmiths.Forge.Godot.Resources.Statescript;
using Gamesmiths.Forge.Godot.Resources.Statescript.Resolvers;
using Godot;

namespace Gamesmiths.Forge.Godot.Editor.Statescript;

/// <content>
/// Copy Value and Paste Value on input rows, through the Inspector's property clipboard. A scalar constant travels as
/// its plain value, so it pastes into any input or Inspector property of the same type. Any other binding travels as a
/// copy of its resolver and pastes only into an input of the same type and shape, since a resolver cannot say what it
/// produces.
/// </content>
public partial class StatescriptGraphNode
{
	private const string InputIndexMeta = "_forge_input_index";
	private const string ClipboardSignatureMeta = "_forge_input_signature";
	private const string InputContextMenuName = "InputContextMenu";
	private const int CopyValueId = 0;
	private const int PasteValueId = 1;

	private static string GetInputSignature(StatescriptNodeDiscovery.InputPropertyInfo propInfo)
	{
		return $"{propInfo.ExpectedType.FullName}|{propInfo.IsArray}";
	}

	private void AddInputPropertyContextMenu(FoldableContainer propertyFoldable, int index)
	{
		propertyFoldable.SetMeta(InputIndexMeta, index);
		propertyFoldable.Connect(
			Control.SignalName.GuiInput,
			new Callable(this, MethodName.OnInputPropertyGuiInput),
			(uint)ConnectFlags.AppendSourceObject);
	}

	private void OnInputPropertyGuiInput(InputEvent @event, FoldableContainer propertyFoldable)
	{
		if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true } click)
		{
			return;
		}

		int index = propertyFoldable.GetMeta(InputIndexMeta).AsInt32();
		PopupMenu menu = GetOrCreateInputContextMenu(propertyFoldable);

		menu.SetItemDisabled(
			menu.GetItemIndex(CopyValueId),
			FindBinding(StatescriptPropertyDirection.Input, index)?.Resolver is null);
		menu.SetItemDisabled(menu.GetItemIndex(PasteValueId), !TryGetPastedResolver(index, out _));

		menu.Position = (Vector2I)(propertyFoldable.GetScreenTransform() * click.Position);
		menu.ResetSize();
		menu.Popup();
		propertyFoldable.AcceptEvent();
	}

	// The menu lives on the row, so it goes when a rebuild frees the row, and is found again after a reload.
	private PopupMenu GetOrCreateInputContextMenu(FoldableContainer propertyFoldable)
	{
		PopupMenu? menu = propertyFoldable.GetNodeOrNull<PopupMenu>(InputContextMenuName);
		if (menu is not null)
		{
			return menu;
		}

		Theme theme = EditorInterface.Singleton.GetEditorTheme();
		menu = new PopupMenu { Name = InputContextMenuName };
		menu.AddIconItem(theme.GetIcon("ActionCopy", "EditorIcons"), "Copy Value", CopyValueId);
		menu.AddIconItem(theme.GetIcon("ActionPaste", "EditorIcons"), "Paste Value", PasteValueId);
		menu.SetMeta(InputIndexMeta, propertyFoldable.GetMeta(InputIndexMeta));
		menu.Connect(
			PopupMenu.SignalName.IdPressed,
			new Callable(this, MethodName.OnInputContextMenuIdPressed),
			(uint)ConnectFlags.AppendSourceObject);

		propertyFoldable.AddChild(menu);
		return menu;
	}

	private void OnInputContextMenuIdPressed(long id, PopupMenu menu)
	{
		int index = menu.GetMeta(InputIndexMeta).AsInt32();

		if (id == CopyValueId)
		{
			CopyInputValue(index);
		}
		else if (id == PasteValueId)
		{
			// Pasting rebuilds the node, which frees the row at once. Taking the menu out first keeps it alive until
			// it has finished emitting.
			menu.GetParent().RemoveChild(menu);
			menu.QueueFree();
			PasteInputValue(index);
		}
	}

	private void CopyInputValue(int index)
	{
		var key = new PropertySlotKey(StatescriptPropertyDirection.Input, index);
		StatescriptResolverResource? resolver = FindBinding(StatescriptPropertyDirection.Input, index)?.Resolver;

		if (resolver is null || !_inputPropertyContexts.TryGetValue(key, out InputPropertyContext? ctx))
		{
			return;
		}

		if (resolver is VariantResolverResource { IsArray: false } constant)
		{
			EditorInspector.SetPropertyClipboard(constant.Value);
			return;
		}

		var copy = (StatescriptResolverResource)resolver.Duplicate(true);
		copy.SetMeta(ClipboardSignatureMeta, GetInputSignature(ctx.PropInfo));
		EditorInspector.SetPropertyClipboard(copy);
	}

	private void PasteInputValue(int index)
	{
		if (!TryGetPastedResolver(index, out StatescriptResolverResource? resolver))
		{
			return;
		}

		var oldResolver = FindBinding(StatescriptPropertyDirection.Input, index)?.Resolver?.Duplicate(true)
			as StatescriptResolverResource;

		EnsureBinding(StatescriptPropertyDirection.Input, index).Resolver = resolver;
		NotifyGraphResourceChanged();

		RecordResolverBindingChangeInternal(
			StatescriptPropertyDirection.Input,
			index,
			oldResolver,
			resolver.Duplicate(true) as StatescriptResolverResource,
			"Paste Value");

		PropertyBindingChanged?.Invoke();
		RebuildNode();
	}

	private bool TryGetPastedResolver(int index, [NotNullWhen(true)] out StatescriptResolverResource? resolver)
	{
		resolver = null;

		if (!_inputPropertyContexts.TryGetValue(
			new PropertySlotKey(StatescriptPropertyDirection.Input, index),
			out InputPropertyContext? ctx))
		{
			return false;
		}

		Variant clipboard = EditorInspector.GetPropertyClipboard();

		if (clipboard.VariantType == Variant.Type.Object)
		{
			if (clipboard.AsGodotObject() is not StatescriptResolverResource copied
				|| copied.GetMeta(ClipboardSignatureMeta, string.Empty).AsString() != GetInputSignature(ctx.PropInfo))
			{
				return false;
			}

			resolver = (StatescriptResolverResource)copied.Duplicate(true);
			resolver.RemoveMeta(ClipboardSignatureMeta);
		}
		else if (!ctx.PropInfo.IsArray
			&& clipboard.VariantType != Variant.Type.Nil
			&& StatescriptVariableTypeConverter.TryFromSystemType(
				ctx.PropInfo.ExpectedType, out StatescriptVariableType valueType)
			&& StatescriptVariableTypeConverter.CreateDefaultGodotVariant(valueType).VariantType
				== clipboard.VariantType)
		{
			resolver = new VariantResolverResource { Value = clipboard, ValueType = valueType };
		}
		else
		{
			return false;
		}

		string resolverTypeId = GetResolverTypeId(resolver);
		return ctx.ResolverFactories.Exists(
			factory => StatescriptResolverRegistry.GetResolverTypeId(factory) == resolverTypeId);
	}
}
#endif
