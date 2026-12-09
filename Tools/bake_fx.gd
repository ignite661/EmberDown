extends SceneTree

func _init() -> void:
	var Px := load("res://addons/pixelfx/core/px.gd")
	var Baker := load("res://addons/pixelfx/bake/baker.gd")
	var mod := load("res://addons/pixelfx/fx/fire/brazier.gd")
	var baked: Dictionary = Baker.bake(mod, {"palette": Px.PAL.fire})
	var out_path := "res://Assets/Sprites/Environment/Cemetery/brazier_flame.res"
	var err: Error = Baker.save_sprite_frames(baked, out_path)
	print("BAKED brazier -> ", out_path, " err=", err, " n=", baked.n, " fps=", baked.fps, " size=", baked.size, " origin=", baked.origin)
	quit(0 if err == OK else 1)
