extends Button

@export_file("*.tscn") var target_scene: String


func _ready() -> void:
	pressed.connect(_change_scene)

## changes the current scene to target scene if set
func _change_scene() -> void:
	if target_scene != "":
		get_tree().change_scene_to_file(target_scene)
