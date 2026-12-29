@abstract
@icon("uid://c78cte75gqea0")
class_name ForgeAttributeSetScript
extends Resource
## Code for an attribute set built from a [ForgeAttributeSetDefinition], written in GDScript.
##
## Extend it, override the callbacks it needs, and assign an instance to the [code]Hooks[/code] of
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


## Called just before an effect executes on the entity: an instant effect's application, or one period of a
## periodic effect.
func _on_effect_executing(_attributes: ForgeAttributes) -> void:
	pass


## Called just after an effect executes on the entity, once its modifiers have changed the base values and before
## its components and cues hear of it, such as to move an incoming damage meta attribute into health.
func _on_effect_executed(_attributes: ForgeAttributes) -> void:
	pass
