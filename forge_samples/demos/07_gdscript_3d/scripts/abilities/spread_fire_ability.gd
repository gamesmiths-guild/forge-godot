extends ForgeAbilityScript
## Granted by burning: physical damage dealt sets the target on fire too.

const DamageExecution := preload("res://forge_samples/demos/07_gdscript_3d/scripts/damage_execution.gd")

## The fire effect, by path: it grants this ability, so holding it directly would make the two load each other.
@export_file("*.tres") var fire_effect: String


func _on_started(context: ForgeAbilityContext) -> void:
	if context.Data == DamageExecution.DamageType.PHYSICAL and context.Target != null:
		context.ApplyEffect(load(fire_effect), context.Target)
	context.End()
