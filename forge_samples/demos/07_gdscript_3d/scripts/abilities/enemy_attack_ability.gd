extends ForgeAbilityScript
## Damages the ability's target, once per cooldown.

@export var damage_effect: ForgeEffectData


func _on_started(context: ForgeAbilityContext) -> void:
	if context.CommitCooldown():
		context.ApplyEffect(damage_effect, context.Target)
	context.End()
