extends ForgeCalculatorScript
## How much of each hit the shield takes away: half with no mana left, up to 80% at full mana. Mana is read live, so
## the reduction follows it while the shield is up, on the server and on the player's client alike.

const MANA := "CharacterAttributes.Mana"

var _mana := capture_attribute(MANA, CaptureSource.TARGET, false)


func _calculate(context: ForgeCalculatorContext) -> float:
	var target: ForgeEntity = context.Target
	var full := float(target.GetAttributeMax(MANA))
	return -(0.5 + 0.3 * context.GetCapturedValue(_mana) / full)
