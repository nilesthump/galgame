extends Control

signal finished(score: int)

const WALLS := Rect2(80, 146, 1000, 674)
const LAUNCH := Vector2(580, 780)
const SPEED := 1150.0
const SHOTS := 5
const STARS := [
	Vector2(580, 210), Vector2(580, 395), Vector2(580, 580),
	Vector2(460, 572), Vector2(344, 371), Vector2(158, 243), Vector2(160, 516),
	Vector2(700, 572), Vector2(816, 371), Vector2(1002, 243), Vector2(1000, 516)
]
# Distances along a reflected ray, clear of the other four keyboard trajectories.
# The left and right shots share the same stops by mirror symmetry.
const STOPS := {
	0: [201, 298, 395, 492],
	30: [310, 416, 661, 853, 1315, 1425],
	60: [155, 258, 779, 990, 1400, 1975]
}
const GOLD := Color("ffbc60")
const MINT := Color("58dfca")
const LILAC := Color("b6abff")
const PALE := Color("e8f3f7")
const DIM := Color("a1bfce")
const RIM := Color("23455c")

var words: Dictionary
var tips: Array
var stars: Array
var remaining: Array
var ammo := SHOTS
var angle := 0.0
var ball := LAUNCH
var path := PackedVector2Array()
var segment := 0
var trail: Array[Vector2] = []
var flashes: Array[Dictionary] = []
var dragging := false
var time := 0.0
var score := -1
var submitted := false


func start(info: Dictionary) -> void:
	words = info.strings.duplicate()
	tips = info.instructions.duplicate()
	var free_seed := int(info.get("free_seed", 0))
	if free_seed > 0:
		words.heading = words.free_heading
		tips[2] = words.free_tip
		stars = constellation(free_seed)
	else:
		stars = STARS
	remaining = stars.duplicate()
	aim(0.0)


# Assign a distinct playable ray to each colour. Reuse aim() so even the
# crystals beyond a second reflection are reachable in three shots total.
func constellation(free_seed: int) -> Array:
	var rng := RandomNumberGenerator.new()
	rng.seed = free_seed
	var angles := [0, -60, -30, 30, 60]
	var rays: Array[int] = []
	for i in 3:
		rays.append(angles.pop_at(rng.randi_range(0, angles.size() - 1)))
	var result: Array[Vector2] = []
	for ray in rays:
		aim(ray)
		var stops: Array = STOPS[absi(ray)].duplicate()
		for i in (3 if result.is_empty() else 4):
			var distance := float(stops.pop_at(rng.randi_range(0, stops.size() - 1))) + rng.randf_range(-12, 12)
			for j in range(1, path.size()):
				var length := path[j - 1].distance_to(path[j])
				if distance <= length:
					result.append(path[j - 1].move_toward(path[j], distance))
					break
				distance -= length
	return result


# Trace the same mirror intersections for the aiming guide and the live ball.
func aim(degrees: float) -> void:
	angle = clampf(degrees, -60.0, 60.0)
	var direction := Vector2.UP.rotated(deg_to_rad(angle))
	var point := LAUNCH
	path = PackedVector2Array([point])
	while true:
		var side := WALLS.end.x if direction.x > 0.0 else WALLS.position.x
		var cap := WALLS.end.y if direction.y > 0.0 else WALLS.position.y
		var dx := (side - point.x) / direction.x if direction.x != 0.0 else INF
		var dy := (cap - point.y) / direction.y
		point += direction * minf(dx, dy)
		path.append(point)
		if dx <= dy:
			direction.x *= -1.0
		if dy <= dx:
			if direction.y > 0.0:
				break
			direction.y *= -1.0


func point_at(p: Vector2) -> void:
	var a := rad_to_deg(atan2(p.x - LAUNCH.x, maxf(1.0, LAUNCH.y - p.y)))
	var snap := snappedf(a, 30.0)
	aim(snap if absf(snap - a) < 2.0 else a)


func fire() -> void:
	dragging = false
	ammo -= 1
	segment = 1


func _input(event: InputEvent) -> void:
	if submitted or segment > 0 or words.is_empty() or not is_visible_in_tree():
		return
	if event is InputEventKey and event.pressed and not event.echo:
		if event.keycode in [KEY_SPACE, KEY_ENTER, KEY_KP_ENTER]:
			if score >= 0:
				submit()
				return
			else:
				fire()
		elif score < 0 and event.keycode in [KEY_LEFT, KEY_RIGHT]:
			aim(snappedf(angle, 30.0) + (30.0 if event.keycode == KEY_RIGHT else -30.0))
		else:
			return
	elif event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT:
		var p: Vector2 = make_input_local(event).position
		var inside := WALLS.grow(16.0).has_point(p)
		if event.pressed:
			dragging = inside
			if inside and score < 0:
				point_at(p)
		elif dragging:
			dragging = false
			if inside and score >= 0:
				submit()
				return
			elif inside:
				point_at(p)
				fire()
		if not inside:
			return
	elif event is InputEventMouseMotion and dragging and score < 0:
		point_at(make_input_local(event).position)
	else:
		return
	get_viewport().set_input_as_handled()


func submit() -> void:
	submitted = true
	get_viewport().set_input_as_handled()
	finished.emit(score)


func _physics_process(delta: float) -> void:
	time += delta
	while not flashes.is_empty() and time - flashes[0].at > 0.45:
		flashes.pop_front()
	if segment > 0:
		trail.push_front(ball)
		var travel := SPEED * delta
		while travel > 0.0 and segment > 0:
			var distance := ball.distance_to(path[segment])
			var next := ball.move_toward(path[segment], travel)
			for i in range(remaining.size() - 1, -1, -1):
				var crystal: Vector2 = remaining[i]
				var closest := Geometry2D.get_closest_point_to_segment(crystal, ball, next)
				if closest.distance_to(crystal) <= 36.0:
					remaining.remove_at(i)
					flashes.append({"pos": crystal, "at": time})
			ball = next
			travel -= distance
			if travel >= 0.0:
				segment += 1
				if segment == path.size():
					land()
	if trail.size() > 9 or (segment == 0 and not trail.is_empty()):
		trail.pop_back()
	queue_redraw()


func land() -> void:
	segment = 0
	ball = LAUNCH
	trail.clear()
	if remaining.is_empty():
		score = mini(100, 60 + ammo * 20)
	elif ammo == 0:
		score = 0
	else:
		aim(0.0)


func caption(value: String, x: float, y: float, size: int, color: Color, width := -1.0) -> void:
	var align := HORIZONTAL_ALIGNMENT_CENTER if width > 0 else HORIZONTAL_ALIGNMENT_LEFT
	draw_string(get_theme_default_font(), Vector2(x, y), value, align, width, size, color)


func glow(p: Vector2, radius: float, color: Color) -> void:
	draw_circle(p, radius * 2.3, Color(color, 0.05))
	draw_circle(p, radius * 1.6, Color(color, 0.09))
	draw_circle(p, radius * 1.2, Color(color, 0.16))
	draw_circle(p, radius, color, true, -1, true)


func crystal_at(p: Vector2, index: int) -> void:
	var color := GOLD if index < 3 else (MINT if index < 7 else LILAC)
	if not remaining.has(p):
		draw_circle(p, 9, Color(color, 0.26), false, 2.0, true)
		draw_circle(p, 2, color)
		return
	var r := 24.0 + 1.4 * sin(time * 3 + index)
	draw_circle(p, r * 1.7, Color(color, 0.055))
	draw_circle(p, r * 1.25, Color(color, 0.17))
	var top := p + Vector2.UP * r
	var bottom := p + Vector2.DOWN * r
	var left := p + Vector2(-r * 0.77, -4.0)
	var right := p + Vector2(r * 0.77, -4.0)
	var mid := p + Vector2(-4.0, 2.0)
	draw_colored_polygon([top, right, bottom, left], color)
	draw_colored_polygon([top, mid, left], PALE)
	draw_colored_polygon([mid, bottom, right], color.darkened(0.34))
	draw_polyline([left, top, right, bottom, left], Color(PALE, 0.8), 1.4, true)


func chart() -> void:
	draw_rect(WALLS.grow(28), Color("0c1d34"))
	draw_rect(WALLS.grow(28), RIM, false, 2)
	var center := WALLS.get_center()
	for radius in [103, 215, 313]:
		draw_arc(center, radius, 0, TAU, 112, Color("1b3450"), 1.2, true)
	for i in range(152):
		var p := WALLS.position + Vector2((i * 247) % 997, (i * i * 19) % 673)
		draw_circle(p, 1.0 + i % 3 * 0.42, Color(PALE, 0.28 + 0.19 * sin(time * 1.5 + i)))
	var wall := WALLS.grow(11)
	var mirrors := PackedVector2Array([
		Vector2(wall.position.x, wall.end.y), wall.position,
		Vector2(wall.end.x, wall.position.y), wall.end
	])
	draw_polyline(mirrors, Color(MINT, 0.1), 12.0)
	draw_polyline(mirrors, Color(MINT, 0.8), 2.5, true)
	draw_dashed_line(mirrors[0], mirrors[3], RIM, 2.0, 12.0)
	if segment == 0 and score < 0:
		draw_dashed_line(ball, path[1], Color(GOLD, 0.8), 2.0, 8.0)
		draw_dashed_line(path[1], path[1].move_toward(path[2], 160), Color(GOLD, 0.45), 2.0, 8.0)
		draw_circle(path[1], 6.0, GOLD)
		draw_arc(ball, 69, -PI * 5 / 6, -PI / 6, 50, RIM, 3, true)
		for i in range(-2, 3):
			var dir := Vector2.UP.rotated(deg_to_rad(i * 30))
			draw_line(ball + dir * 60, ball + dir * 76, DIM, 3, true)
		draw_line(ball, ball.move_toward(path[1], 88), GOLD, 5, true)
	for i in stars.size():
		crystal_at(stars[i], i)
	for item in flashes:
		var t: float = (time - item.at) / 0.45
		var ink := Color(PALE, 1.0 - t)
		draw_circle(item.pos, 24 + 33 * t, ink, false, 2, true)
		for i in 8:
			var dir := Vector2.RIGHT.rotated(i * TAU / 8)
			draw_line(item.pos + dir * (12 + 60 * t), item.pos + dir * (25 + 60 * t), ink, 3, true)
	for i in trail.size():
		draw_circle(trail[i], 10 - i, Color(GOLD, 0.6 - i * 0.06))
	if score < 0:
		draw_arc(LAUNCH, 28, -0.1, PI + 0.1, 32, GOLD, 5.0, true)
		glow(ball, 12, GOLD)
		draw_circle(ball, 8, PALE)


func dashboard() -> void:
	var panel := Rect2(1140, 118, 408, 730)
	draw_rect(panel, Color("0f2436"))
	draw_rect(panel, RIM, false, 2)
	caption(words.heading, 1170, 184, 36, PALE)
	caption(words.hits, 1170, 244, 23, DIM)
	caption(words.fraction % [stars.size() - remaining.size(), stars.size()], 1167, 318, 58, MINT)
	caption(words.ammo, 1170, 386, 23, DIM)
	for i in SHOTS:
		var p := Vector2(1320 + 44 * i, 377)
		if i < ammo:
			glow(p, 10, GOLD)
		else:
			draw_circle(p, 10, RIM, false, 3, true)
	caption(words.angle, 1170, 449, 23, DIM)
	caption(words.degree % int(round(angle)), 1396, 452, 30, PALE, 120)
	draw_line(Vector2(1170, 494), Vector2(1518, 494), RIM, 2)
	caption(words.guide, 1170, 545, 23, GOLD)
	for i in tips.size():
		caption(tips[i], 1170, 593 + 41 * i, 21, PALE)
	if score < 0:
		draw_rect(Rect2(1170, 753, 348, 63), Color("173c49"))
		caption(words.ready if segment == 0 else words.flying, 1170, 793, 23, MINT, 348)


func _draw() -> void:
	if words.is_empty():
		return
	draw_rect(Rect2(0, 78, 1600, 822), Color("071324"))
	chart()
	dashboard()
	if score >= 0:
		draw_rect(WALLS, Color("06111dbf"))
		var panel := Rect2(296, 292, 568, 366)
		var accent := GOLD if score > 0 else LILAC
		draw_rect(panel, Color("102538"))
		draw_rect(panel, accent, false, 2.0)
		caption(words.won if score > 0 else words.lost, 296, 374, 40, PALE, 568)
		caption(words.points % score, 296, 475, 63, accent, 568)
		caption(words["return"], 296, 558, 26, MINT, 568)
		caption(words.retry, 296, 609, 21, DIM, 568)
