@abstract
class_name ForgeAttributeSetScript
extends Resource
## Code for an attribute set built from a [ForgeAttributeSetDefinition], written in GDScript.
##
## Extend it, override [method _on_attribute_changed], and assign an instance to the [code]Hooks[/code] of
## the [ForgeAttributeSet] node whose [code]Definition[/code] is the set's. Each set runs its own copy.
## [param attributes] reads and changes the set's attributes by their names in the definition:
## [codeblock]
## func _on_attribute_changed(attributes: ForgeAttributes, attribute: String, _change: int) -> void:
##     if attribute == "MaxHealth":
##         attributes.SetMaxValue("Health", attributes.GetValue("MaxHealth"))
## [/codeblock]


## Called when one of the set's attributes changes value, with how much it changed by.
func _on_attribute_changed(_attributes: ForgeAttributes, _attribute: String, _change: int) -> void:
	pass
