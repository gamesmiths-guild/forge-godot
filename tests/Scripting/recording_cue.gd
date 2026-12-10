extends ForgeCueScript
## Logs the callbacks a GDScriptCueHandler forwards into the handler's "log" meta.


func _on_apply(handler: Node, target: ForgeEntity, parameters: ForgeCueParameters) -> void:
	_log(handler, "apply target=%s magnitude=%d" % [target != null, parameters.Magnitude])


func _on_execute(handler: Node, _target: ForgeEntity, parameters: ForgeCueParameters) -> void:
	_log(handler, "execute normalized=%s" % parameters.NormalizedMagnitude)


func _on_update(handler: Node, _target: ForgeEntity, parameters: ForgeCueParameters) -> void:
	_log(handler, "update parameters=%s" % (parameters != null))


func _on_remove(handler: Node, _target: ForgeEntity, interrupted: bool) -> void:
	_log(handler, "remove interrupted=%s" % interrupted)


func _log(handler: Node, entry: String) -> void:
	var entries: Array = handler.get_meta("log", [])
	entries.append(entry)
	handler.set_meta("log", entries)
