@abstract
class_name ForgeCueScript
extends Resource
## A cue handler written in GDScript.
##
## Extend it, override the callbacks you need, and assign an instance to a [GDScriptCueHandler] node, whose
## [code]CueTag[/code] says which cue it plays. Each handler node runs its own copy. [param handler] is that node, for
## adding instances to the scene; [param target] is the entity the cue plays on.


## Called when a persistent effect carrying the cue is applied.
func _on_apply(_handler: Node, _target: ForgeEntity, _parameters: ForgeCueParameters) -> void:
	pass


## Called when the cue is executed: an instant effect, a periodic tick, or an explicit execute.
func _on_execute(_handler: Node, _target: ForgeEntity, _parameters: ForgeCueParameters) -> void:
	pass


## Called when the values behind an applied cue change.
func _on_update(_handler: Node, _target: ForgeEntity, _parameters: ForgeCueParameters) -> void:
	pass


## Called when the effect carrying the cue is removed.
func _on_remove(_handler: Node, _target: ForgeEntity, _interrupted: bool) -> void:
	pass
