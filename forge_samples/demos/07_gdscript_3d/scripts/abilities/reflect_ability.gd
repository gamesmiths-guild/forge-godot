extends ForgeAbilityScript
## Triggered by physical damage taken: hits back at everyone nearby with twice the damage, less the farther they are.

const DamageExecution := preload("res://forge_samples/demos/07_gdscript_3d/scripts/damage_execution.gd")

@export var damage_effect: ForgeEffectData


func _on_started(context: ForgeAbilityContext) -> void:
	# The triggering event's payload: the type of the damage taken.
	if context.Data != DamageExecution.DamageType.PHYSICAL or not context.CommitAbility():
		context.End()
		return

	var owner: ForgeEntity = context.Owner
	var body := owner.get_parent() as Node3D
	var effect := damage_effect.CreateEffect(owner, context.Source, context.Level)
	effect.SetSetByCallerMagnitude("set_by_caller.damage", context.Magnitude * 2)

	for other: Node3D in (owner.get_node("%ReflectArea") as Area3D).get_overlapping_bodies():
		var entity := other.get_node_or_null("%Forge Entity") as ForgeEntity
		if entity == null or entity == owner:
			continue
		var distance := body.global_position.distance_to(other.global_position) - 1.0
		effect.ApplyTo(entity, clampf(1.0 - distance / 3.5, 0.1, 1.0))

	owner.ExecuteCue("cue.vfx.reflect")
	context.End()
