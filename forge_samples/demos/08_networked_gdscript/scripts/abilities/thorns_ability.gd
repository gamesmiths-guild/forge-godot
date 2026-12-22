extends ForgeAbilityScript
## Hits back at everyone around the player with twice the damage it took, less the farther they are. Server Only: it
## reads the enemies around the player, which a client shows a moment behind. The thorns relay activates it with the
## damage as its data.

@export var damage_effect: ForgeEffectData


func _on_started(context: ForgeAbilityContext) -> void:
	if not context.CommitAbility():
		context.End()
		return

	var owner: ForgeEntity = context.Owner
	var body := owner.get_parent() as Node3D
	var damage: float = context.Data
	var effect := damage_effect.CreateEffect(owner, owner, context.Level)
	effect.SetSetByCallerMagnitude("set_by_caller.damage", damage * 2)

	for other: Node3D in (body.get_node("ReflectArea") as Area3D).get_overlapping_bodies():
		var entity := other.get_node_or_null("%Forge Entity") as ForgeEntity
		if entity == null or entity == owner:
			continue
		var distance := body.global_position.distance_to(other.global_position) - 1.0
		effect.ApplyTo(entity, clampf(1.0 - distance / 3.5, 0.1, 1.0))

	owner.ExecuteCue("cue.vfx.reflect")
	owner.ExecuteCue("cue.sfx.reflect")
	owner.ExecuteCue("cue.screen.shake")
	context.End()
