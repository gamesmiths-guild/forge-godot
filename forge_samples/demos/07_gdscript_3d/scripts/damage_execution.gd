extends ForgeExecutionScript
## Turns incoming damage into health loss, and tells both sides how much was dealt and of what type.

enum DamageType { PHYSICAL, MAGICAL, ELEMENTAL }

const HEALTH := "CharacterAttributes.Health"

@export var damage_type := DamageType.PHYSICAL

var _health := capture_attribute(HEALTH, CaptureSource.TARGET, false)
var _incoming_damage := capture_attribute("MetaAttributes.IncomingDamage", CaptureSource.TARGET, true)


func _execute(context: ForgeExecutionContext) -> void:
	var damage := float(context.GetCapturedValue(_incoming_damage))
	if damage <= 0:
		return

	# Projectiles and thorns apply the effect with a falloff multiplier.
	var multiplier: Variant = context.GetContextData()
	if multiplier is float:
		damage *= multiplier

	context.AddModifier(HEALTH, Operation.FLAT_BONUS, -damage)

	var target: ForgeEntity = context.Target
	var dealt := minf(damage, context.GetCapturedValue(_health) - target.GetAttributeMin(HEALTH))
	target.RaiseEvent("event.damage.taken", context.Owner, target, dealt, damage_type)
	if context.Source != null:
		context.Source.RaiseEvent("event.damage.dealt", context.Owner, target, dealt, damage_type)
