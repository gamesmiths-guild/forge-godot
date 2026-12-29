@abstract
@icon("uid://cawt3og3m2gh4")
class_name ForgeExecutionScript
extends Resource
## A custom execution written in GDScript.
##
## Extend it, implement [method _execute], and assign an instance to a [GDScriptCustomExecution] in an effect's
## executions. Declare the attributes it reads with [method capture_attribute] in member initializers, and read them
## back in [method _execute] through the index it returned:
## [codeblock]
## var _incoming := capture_attribute("MetaAttributes.IncomingDamage", CaptureSource.TARGET, true)
##
## func _execute(context: ForgeExecutionContext) -> void:
##     var damage := context.GetCapturedValue(_incoming)
##     context.AddModifier("CharacterAttributes.Health", Operation.FLAT_BONUS, -damage)
## [/codeblock]

## Whose attribute a capture reads.
enum CaptureSource { TARGET, SOURCE, OWNER }

## How a modifier changes its attribute.
enum Operation { FLAT_BONUS, PERCENT_BONUS, OVERRIDE }

var _captures: Array[Dictionary] = []


## Declares an attribute the execution reads, and returns the index to read it with. A [param snapshot] capture
## keeps the value from when the effect was applied.
func capture_attribute(attribute: String, source: CaptureSource, snapshot: bool) -> int:
	_captures.append({"attribute": attribute, "source": source, "snapshot": snapshot})
	return _captures.size() - 1


## Called for each application of the effect: read captures and context data, and add modifiers.
@abstract func _execute(context: ForgeExecutionContext) -> void
