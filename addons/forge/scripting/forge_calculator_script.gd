@abstract
@icon("uid://be2odjc4yw3h6")
class_name ForgeCalculatorScript
extends Resource
## A custom calculator written in GDScript: it works out a modifier's magnitude.
##
## Extend it, implement [method _calculate], and assign an instance to a [GDScriptCustomCalculator] as a modifier's
## custom calculator. Declare the attributes it reads with [method capture_attribute] in member initializers, and
## read them back in [method _calculate] through the index it returned:
## [codeblock]
## var _strength := capture_attribute("CharacterAttributes.Strength", CaptureSource.SOURCE, false)
##
## func _calculate(context: ForgeCalculatorContext) -> float:
##     return context.GetCapturedValue(_strength) * 1.5
## [/codeblock]

## Whose attribute a capture reads.
enum CaptureSource { TARGET, SOURCE, OWNER }

var _captures: Array[Dictionary] = []


## Declares an attribute the calculator reads, and returns the index to read it with. A [param snapshot] capture
## keeps the value from when the effect was applied; any other is read live, and an active effect updates when it
## changes.
func capture_attribute(attribute: String, source: CaptureSource, snapshot: bool) -> int:
	_captures.append({"attribute": attribute, "source": source, "snapshot": snapshot})
	return _captures.size() - 1


## Called whenever the modifier's magnitude is worked out: return the base magnitude, before the modifier's
## coefficient and additive values.
@abstract func _calculate(context: ForgeCalculatorContext) -> float
