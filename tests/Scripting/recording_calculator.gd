extends ForgeCalculatorScript
## Works out twice the target's strength, plus the effect's level and the data it was applied with.

var _strength := capture_attribute("TestScriptAttributes.Strength", CaptureSource.TARGET, false)


func _calculate(context: ForgeCalculatorContext) -> float:
	var data: Variant = context.GetContextData()
	return context.GetCapturedValue(_strength) * 2.0 + context.Level + (data if data != null else 0.0)
