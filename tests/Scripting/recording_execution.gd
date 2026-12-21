extends ForgeExecutionScript
## Logs what a GDScriptCustomExecution reads into its target's "log" meta, and deals ten times the context data as
## damage.

const HEALTH := "TestScriptAttributes.Health"

var _health := capture_attribute(HEALTH, CaptureSource.TARGET, false)


func _execute(context: ForgeExecutionContext) -> void:
	var data: float = context.GetContextData()
	var target: ForgeEntity = context.Target
	target.set_meta("log", ["health=%d data=%s level=%d owner=%s" % [
		context.GetCapturedValue(_health), data, context.Level, context.Owner == target,
	]])
	context.AddModifier(HEALTH, Operation.FLAT_BONUS, -10.0 * data)
