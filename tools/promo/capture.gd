extends SceneTree

# Record the shipping scene via standard save slots and UI input only.
# XDG_DATA_HOME and AFTERHOURS_FRAMES point into a disposable directory.
var main
var words
var frame := 0
var directory := OS.get_environment("AFTERHOURS_FRAMES")
var dry := DisplayServer.get_name()=="headless"
var saves := "user://saves/"
var guest := "ロンイ"

func _initialize():
    if directory.is_empty() or OS.get_environment("XDG_DATA_HOME").is_empty() or DirAccess.dir_exists_absolute(saves):
        push_error("Recording needs an isolated user data directory")
        quit(2)
        return
    DirAccess.make_dir_recursive_absolute(saves)
    words = JSON.parse_string(FileAccess.get_file_as_string("res://content/languages/zh-CN/ui.json"))
    run.call_deferred()

func check(ok, label):
    if not ok:
        push_error("Capture failed at %s frame %s" % [label,frame])
        quit(1)

func ticks(count):
    for i in count:
        await process_frame

func shoot(count, label="", still=-1):
    print("SHOT ",frame," ",label," ",count)
    for i in count:
        await process_frame
        if not dry:
            await RenderingServer.frame_post_draw
            var image=root.get_texture().get_image()
            check(image.get_width()==1280 and image.get_height()==720, "viewport")
            check(image.save_jpg(directory+"/%05d.jpg"%frame,0.98)==OK, "jpg")
            if i==still:
                check(image.save_webp(directory+"/"+label+".webp",false,0.95)==OK, label)
        frame+=1

func key(code, rune=0):
    for down in [true,false]:
        var event=InputEventKey.new()
        event.keycode=code
        event.pressed=down
        event.unicode=rune if down else 0
        root.push_input(event)

func tap(name):
    for b in main.find_children("*","Button",true,false):
        if b.is_visible_in_tree() and b.text==words[name] and not b.disabled:
            b.pressed.emit()
            return
    check(false,name)

func fresh(node="", line=0):
    if is_instance_valid(main):
        main.queue_free()
        await ticks(2)
    if node!="":
        var data={"current":{"node":node,"line":line},"past":[],"saved":"2026-12-01T00:00:00","hero":guest}
        var save=FileAccess.open(saves+"slot-0.json",FileAccess.WRITE)
        save.store_string(JSON.stringify(data))
        save.close()
    main=load("res://Main.tscn").instantiate()
    root.add_child(main)
    await ticks(2)
    if node!="":
        tap("continue")
        await ticks(2)

func has_label(fragment):
    for l in main.find_children("*","Label",true,false):
        if l.is_visible_in_tree() and fragment in l.text:
            return true
    return false

func line_at(node,line,frames,label="dialogue-shot",still=-1):
    await fresh(node,line-1)
    key(KEY_ENTER)
    await shoot(frames,label,still)

func run():
    Input.mouse_mode=Input.MOUSE_MODE_HIDDEN
    await fresh()
    await shoot(60,"hero",32)
    tap("new")
    await shoot(70,"door")
    for i in 15:
        if main.find_child("BadgeName",true,false)!=null: break
        key(KEY_ENTER)
        await ticks(2)
    var field=main.find_child("BadgeName",true,false)
    check(field!=null and field.has_focus(),"signature")
    await shoot(12,"sign")
    for c in guest:
        key(KEY_UNKNOWN,c.unicode_at(0))
        await shoot(9)
    check(field.text==guest,"name")
    await shoot(13)
    key(KEY_ENTER)
    await shoot(37,"hello",32)
    check(has_label(guest),"greeting")
    await line_at("door_reply",5,63,"dialogue",52)
    await line_at("start",10,88,"midnight",78)
    await line_at("grok_1",1,72,"grok",52)
    await line_at("deepseek_after_06",21,72,"deepseek",60)
    await line_at("gemini_1",7,62,"gemini",52)
    await line_at("meet",5,72,"gpt",62)
    await fresh("inside",1)
    key(KEY_ENTER)
    await shoot(69,"choice",43)
    await line_at("claude_before_07",73,50,"claude",44)
    await fresh("cable",3)
    key(KEY_ENTER)
    await ticks(2)
    tap("run")
    await ticks(3)
    key(KEY_ENTER)
    # Follow the active wire through the first half of the board.
    for c in [KEY_RIGHT,KEY_SPACE,KEY_DOWN,KEY_SPACE,KEY_RIGHT,KEY_SPACE,KEY_SPACE,KEY_UP,KEY_SPACE,KEY_SPACE,KEY_SPACE,KEY_RIGHT,KEY_RIGHT,KEY_SPACE,KEY_SPACE,KEY_DOWN,KEY_SPACE,KEY_SPACE,KEY_SPACE,KEY_LEFT,KEY_SPACE]:
        key(c)
        await shoot(5)
    key(KEY_Q)
    await ticks(3)
    await fresh("gpt_game",5)
    key(KEY_ENTER)
    await ticks(2)
    tap("run")
    await ticks(3)
    key(KEY_ENTER)
    await ticks(48)
    for i in range(8):
        if i>0:
            key(KEY_LEFT if i in [1,2,7] else KEY_RIGHT)
            if i==7: key(KEY_LEFT)
        if i==2:
            await shoot(28,"arcade",11)
        else:
            await shoot(28)
    await shoot(21,"score")
    key(KEY_ENTER)
    await ticks(3)
    check(main.find_children("*","VideoStreamPlayer",true,false).size()==1,"score to CG")
    await shoot(146,"paper-plane")
    await ticks(20)
    check(has_label(words["who."]),"reaction")
    await shoot(58,"reaction")
    # Replay authentic footage from the gallery, without touching the player's profile.
    var profile=FileAccess.open(saves+"profile.json",FileAccess.WRITE)
    profile.store_string(JSON.stringify({"movies":["gemini_1","claude_1","deepseek_1","grok_1"]}))
    profile.close()
    await fresh()
    tap("gallery")
    tap("movies")
    for clip in ["deepseek_1","grok_1","claude_1","gemini_1"]:
        tap("movie."+clip)
        await ticks(82)
        await shoot(66,clip)
        key(KEY_ESCAPE)
        await ticks(3)
    tap("back")
    tap("jukebox")
    tap("track.dawn")
    await shoot(58,"jukebox",35)
    await line_at("meet",3,86,"customer",71)
    await fresh()
    await shoot(100,"title")
    print("CAPTURE_OK ",frame)
    main.queue_free()
    await ticks(9)
    quit()
