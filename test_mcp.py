"""Local regression test. Uses disposable workspaces and the real stdio executable."""
import base64
import json
from pathlib import Path
from queue import Queue
import subprocess
import sys
from tempfile import TemporaryDirectory
from threading import Thread


def test(server, root):
    lines = Queue()

    def reader():
        for line in server.stdout:
            lines.put(line)
        lines.put(None)

    Thread(target=reader, daemon=True).start()
    seq = 0

    def rpc(method, params=None):
        nonlocal seq
        seq += 1
        request = dict(jsonrpc="2.0", method=method, params=params or {})
        if not method.startswith("notifications/"):
            request["id"] = seq
        server.stdin.write((json.dumps(request, ensure_ascii=False) + "\n").encode())
        server.stdin.flush()
        if "id" in request:
            line = lines.get(timeout=40)
            assert line, request
            answer = json.loads(line)
            assert answer["id"] == seq and "result" in answer, answer
            return answer["result"]

    seen = set()
    actions = set()

    def call(tool, action=None, fail=False, image=False, **args):
        if action:
            args["action"] = action
        seen.add(tool)
        result = rpc("tools/call", dict(name=tool, arguments=args))
        text = result["content"][0]["text"]
        assert result["isError"] == fail, (tool, args, text[:500])
        if not fail:
            actions.add((tool, action or args.get("format")))
            if image:
                assert base64.b64decode(result["content"][1]["data"]).startswith(b"\x89PNG")
            assert result["structuredContent"] == json.loads(text)
            return result["structuredContent"]

    init = rpc("initialize", dict(protocolVersion="2025-11-25", capabilities={},
                                  clientInfo=dict(name="test", version="1")))
    assert init["protocolVersion"] == "2025-11-25"
    assert init["serverInfo"]["name"] == "cardboard-designer"
    rpc("notifications/initialized")
    assert rpc("ping") == {}
    tools = rpc("tools/list")["tools"]
    try:
        from jsonschema import Draft202012Validator
    except ImportError:
        pass
    else:
        for tool in tools:
            Draft202012Validator.check_schema(tool["inputSchema"])
    assert not call("state")["opened"]
    assert "MZMurder" in call("view","help")["instructions"]
    settings = call("fonts", "settings")
    assert settings["title"] and settings["body"] and settings["free"]
    choices = call("fonts", "list", limit=32)["fonts"]
    chosen = next((f for f in choices if f["family"] not in settings["standard"]), choices[0])
    assert call("fonts", "list", query=chosen["name"])["total"] > 0
    call("fonts", "preview", family=chosen["family"], sample="見本 ABC", image=True)
    call("fonts", "select", target="free", family="Missing-Font-99999888", fail=True)
    updated = call("fonts", "select", target="free", family=chosen["family"])
    assert updated["free"] == chosen["family"] and not updated["persisted"]
    if chosen["family"] not in settings["standard"]:
        assert updated["recent"][0] == chosen and len(updated["recent"]) <= 5
    assert len(call("catalog", section="all")["choices"]["style"]) >= 20
    cards = root / "制作"
    cards.mkdir()
    assert call("workspace", "open", path=str(cards), mode="folder")["standalone"]
    assert not call("state")["showMurderSettings"]
    assert call("design", "preview", patch=dict(title="非表示"))["caption"] == ""
    view = call("view", "settings", showMurderSettings=True, pictureRangeExpanded=False,
                cardSettingsExpanded=False, captionExpanded=False)
    assert view["showMurderSettings"] and not any(view[k] for k in ("pictureRangeExpanded","cardSettingsExpanded","captionExpanded"))
    assert call("view", "settings", pictureRangeExpanded=True, cardSettingsExpanded=True, captionExpanded=True)["captionExpanded"]
    call("workspace", "new", name="Tests")
    assert call("workspace", "set_name", name="新規セット")["set"] == "新規セット"
    assert not list(cards.glob("*.cardwork"))
    call("workspace", "set_name", name="Tests")
    direct = call("design", "create",cardTemplate="直接作成",patch=dict(title="文書", body="封印"))["template"]
    assert direct["args"]["frontCaption"] == "【文書】\n封印" and call("state")["cards"] == 0
    call("design","apply",cardTemplate="直接作成",side="back",patch=dict(title="裏面"),fail=True)
    call("design","apply",cardTemplate="直接作成",side="back",patch=dict(title="裏面"),overwrite=True)
    call("templates","rename",name="直接作成",newName="整理済")
    assert call("design","read",cardTemplate="整理済",side="back")["design"]["title"] == "裏面"
    call("templates","delete",name="整理済")
    assert not call("state")["cards"]
    if "--windows" in sys.argv:
        assert call("view", "show")["visible"]
        assert not call("view", "hide")["visible"]
    call("export", format="mzmurder", fail=True)
    call("workspace", "range", start=20, end=80)
    assert len(call("design", "samples", image=True)["themes"]) == 70
    runs = [dict(start=2, length=1, size=42, color="FF0044", bold=True, underline=True, strikethrough=True),
            dict(start=3, length=1, color="00AAEE")]
    design = dict(title="青い鍵", body="🌙\n重要な証拠", titleRuns=[dict(start=2, length=1, size=46, underline=True)],
                  bodyRuns=runs, bodyFinish=dict(width=1, fill=3, glow=25, ramp=dict(kind=2)))
    call("design", "preview", patch=design, image=True)
    field = call("design","text_preview",patch=design,dark=True,image=True)
    assert field["text"] == design["body"] and field["runs"][0] == runs[0] and field["dark"]
    edits = [dict(target="body", start=2, length=2, toggle="underline"),
             dict(target="body", start=2, length=1, bold=False, text="重大"),
             dict(target="title", start=2, length=1, clear=True)]
    result = call("design", "preview", patch=design, textEdits=edits, image=True)
    assert result["caption"] == "【青い鍵】\n🌙\n重大要な証拠"
    assert not result["design"]["titleRuns"]
    first_run, second_run = result["design"]["bodyRuns"]
    assert first_run == dict(runs[0], length=2, bold=False)
    assert second_run["start"] == 4 and second_run["color"] == "00AAEE" and second_run["underline"]
    call("design", "preview", patch=design, textEdits=[dict(target="body",start=99)], fail=True)
    call("design", "preview", patch=design, textEdits=[dict(target="title",size=4)], fail=True)
    call("design", "preview", patch=dict(body="a", bodyRuns=runs), fail=True)
    call("design", "preview", patch=dict(bady="aa"), fail=True)
    # Compare the full range of ornamentation in the usual component controls.
    fixed = dict(seed=42, title="夜明け", frame=9, motif=10, pattern=12, surface=4, color="477183")
    for section, field, choices in [(3, "frame", {1, 2, 3, 4, 5, 7, *range(9, 39)}),
                                    (4, "motif", {*range(1, 7), *range(8, 56)}),
                                    (5, "pattern", set(range(2, 62)))]:
        seen_values = set()
        for page in range(len(choices) // 6):
            result = call("design", "suggest", section=section, offset=page, patch=fixed, image=True)
            for option in result["options"]:
                recipe = option["recipe"]
                seen_values.add(recipe[field])
                assert all(recipe[k] == v for k, v in fixed.items() if k != field)
        assert seen_values == choices, (field, seen_values ^ choices)
    gradients = call("design", "suggest", section=12, patch=fixed, image=True)["options"]
    assert [o["recipe"]["ramp"]["kind"] for o in gradients] == list(range(3, 9))
    palette = call("design", "suggest", section=13, patch=fixed, image=True)["options"]
    assert len({o["recipe"]["color"] for o in palette}) == 6
    assert all(o["recipe"]["frame"] == 9 and o["recipe"]["title"] == "夜明け" for o in palette)
    call("design", "preview", patch=dict(titleFinish=dict(ramp=dict(kind=3))), fail=True)
    for option in gradients:
        preset = option["recipe"]["ramp"]
        design_with_light = call("design", "preview", patch=dict(ramp=dict(kind=preset["kind"])), image=True)["design"]
        assert design_with_light["ramp"] == preset
    call("design", "save_template", name="LightTest", patch=dict(ramp=dict(kind=7, angle=175, y=23, reach=95)))
    assert call("design", "read", template="LightTest")["design"]["ramp"] == dict(kind=7, angle=175, x=50, y=23, reach=95)
    card = call("design", "create", patch=design, theme=1, pair="cover", backName="証拠品")["cards"][0]
    key = card["key"]
    def html_data(file):
        return json.JSONDecoder().raw_decode(Path(file).read_text(encoding="utf8").split("const data=", 1)[1])[0]

    # An unplaced, one-sided card must have an entry of its own in the catalog.
    single = call("card", "create", name="Only</script>", args=dict(frontImage=card["front"]))["card"]
    previews = root / "catalog"
    gallery = call("export", format="folder", scope="cards", path=str(previews), front=True)
    data = html_data(gallery["path"])
    assert gallery["count"] == 3 and len(data["cards"]) == 2
    assert "layers" not in data and all((previews / f).is_file() for f in data["pictures"])
    assert data["cards"][1]["front"]["name"] == "Only</script>" and data["cards"][1]["back"] is None
    assert "Only</script>" not in Path(gallery["path"]).read_text(encoding="utf8")
    call("export", format="folder", scope="board", path=str(root / "empty"), fail=True)
    call("export", format="png", scope="cards", keys=[key], path=str(root / "bad"), fail=True)
    call("card","delete",key=single["key"])
    def captions(k):
        args = call("card", "get", key=k)["card"]["args"]
        return args["frontCaption"], args["backCaption"]

    assert captions(key) == ("【青い鍵】\n" + design["body"], "【証拠品】")
    call("design", "apply", key=key, textEdits=[dict(target="body",start=0,length=0,text="追加")], autoCaption=False)
    assert captions(key)[0] == "【青い鍵】\n" + design["body"]
    call("workspace", "undo")
    call("design", "apply", key=key, autoCaption=False, forceCaption=True, fail=True)
    palette = call("design", "read", key=key, resetPalette=True)["design"]
    assert palette["color"] == "1D695D"
    assert call("design", "read", key=key, side="back")["design"]["bodyRuns"] == []
    assert call("design", "read", key=key, side="back")["design"]["title"] == "証拠品"
    call("card", "update", key=key, backName="未調査")
    assert captions(key)[1] == "【未調査】"
    assert call("design", "read", key=key, side="back")["design"]["title"] == "未調査"
    data = call("design", "read", key=key)["design"]
    assert data["bodyRuns"][0] == runs[0]
    assert data["titleRuns"][0]["underline"] and not data["bodyRuns"][1]["bold"]
    call("design", "preview", patch=data, image=True)
    call("assets", "preview", key=card["front"], image=True)
    assert call("assets", "fonts", limit=3)["total"] > 0
    template = Path(call("design", "save_template", key=key, name="鍵")["path"])
    assert template.name.isascii() and "鍵" in call("templates", "list")["designs"]
    call("design", "save_template", key=key, name="鍵", fail=True)
    assert Path(call("design", "save_template", key=key, name="鍵", overwrite=True)["path"]) == template
    legacy = template.parent.parent / "旧書式.json"
    legacy.write_text(json.dumps(data), encoding="utf8")
    assert call("templates", "get", type="design", name="旧書式")["design"]["title"] == "青い鍵"
    assert Path(call("design", "save_template", key=key, name="Key_01-Test")["path"]).name == "Key_01-Test.json"
    assert call("templates", "get", type="design", name="鍵")["design"]["bodyRuns"][0] == runs[0]
    call("templates", "save", key=key, name="雛形")
    other = call("card", "create", template="雛形", name="予備")["card"]["key"]
    copy = call("card", "duplicate", key=other)["card"]["key"]
    before_swap = call("card", "get", key=copy)["card"]
    swapped = call("card", "swap", key=copy)["card"]
    assert swapped["name"] == "未調査" and swapped["backName"] == before_swap["name"]
    assert captions(copy) == (before_swap["args"]["backCaption"], before_swap["args"]["frontCaption"])
    call("card", "update", key=copy, args=dict(frontCaption="手入力", backCaption="裏の注記"))
    call("design", "apply", key=copy, patch=dict(title="鍵", body="初稿", captionStyle=1))
    assert captions(copy) == ("手入力\n「鍵」\n初稿", "裏の注記")
    call("design", "apply", key=copy, patch=dict(body="修正", captionStyle=2))
    call("design", "apply", key=copy, patch=dict(body="修正"))
    assert captions(copy) == ("手入力\n『鍵』\n修正", "裏の注記")
    call("design", "apply", key=copy, patch=dict(captionStyle=6))
    assert captions(copy) == ("手入力\n修正", "裏の注記")
    call("design", "apply", key=copy, side="back", forceCaption=True, patch=dict(title="封筒", body="未開封", captionStyle=5))
    assert captions(copy) == ("手入力\n修正", "封筒\n未開封")
    call("workspace", "undo")
    assert captions(copy) == ("手入力\n修正", "裏の注記")
    call("card", "delete", key=copy)
    call("templates", "save", key=other, name="Temp")
    call("templates", "delete", name="Temp")
    call("templates", "delete", type="design", name="LightTest")
    choices = call("catalog", section="choices")["choices"]
    assert [len(choices[k]) for k in ("effect","route","tone","orientation","layout")] == [10,6,8,8,10]
    assert sorted(i for group in call("catalog", section="defaults")["defaults"]["groups"] for i in group["ids"]) == list(range(70))
    assert len(call("design", "preview", keys=[key,other], side="both", image=True)["faces"]) == 4
    src = root / "motif.png"
    call("design", "export", key=other, path=str(src))
    for source in (2, 49, 50, 119, 120, 179, 180, 191):
        call("design", "preview",patch=dict(stamp=dict(source=source)),image=True)
    check = dict(layout=1, orientation=0, angle=15, cols=5, rows=4, jitter=12, variation=24)
    saved = call("design", "save_template", motifPath=str(src), patch=dict(stamp=check), name="粒子")["design"]["stamp"]
    assert saved["source"] == 1 and len(saved["asset"]) == 32
    src.unlink()
    for i in range(10):
        preview = call("design", "preview", template="粒子", patch=dict(stamp=dict(layout=i,orientation=i%8)),image=True)
        assert preview["design"]["stamp"]["asset"] == saved["asset"]
    call("design", "preview", motifKey=card["front"], image=True)
    call("design", "preview", patch=dict(stamp=dict(cols=33)), fail=True)
    call("design", "preview", patch=dict(stamp=dict(source=1)), fail=True)
    call("design", "apply", keys=[key,other], template="粒子", templateGroups=["stamp"])
    assert call("design", "read", key=other)["design"]["stamp"] == saved
    call("workspace", "undo")
    assert not call("design", "read", key=other)["design"]["stamp"]["source"]
    call("design", "preview", template="粒子", clearMotif=True, image=True)
    for effect in range(1,10):
        fx = dict(effect=effect,route=effect%6,tone=effect%8,seconds=4)
        for ext, marker in [("png",b"acTL"),("webp",b"ANMF")]:
            target = root / f"fx{effect}.{ext}"
            info = call("design", "export", theme=65, patch=dict(motion=fx), path=str(target))
            assert info["frames"] > 1 and info["bytes"] <= 5000000 and marker in target.read_bytes()
    assert call("design", "preview", key=other, sourceKey=key, templateGroups=["body"])["design"]["bodyRuns"][0] == runs[0]
    call("card", "update", key=key, args=dict(flipLocked=False, seToFront=dict(volume=55)))
    record = call("card", "get", key=key)
    assert record["card"]["args"]["flipLocked"] == "false"
    assert record["editableArgs"]["seToFront"]["volume"] == 55
    call("card", "update", key=key, args=record["editableArgs"])
    assert call("piece", "background", fields=dict(image=card["back"]))["piece"]["id"] == 20
    for k in [key, other]:
        call("piece", "add", fields=dict(card=k, x=210.5, y=120, scaleX=24.25))
    call("piece", "update", id=21, fields=dict(opacity=236))
    call("piece", "update", id=21, newId=22, fail=True)
    call("design", "apply", keys=[key, other], patch=dict(color="123456", titleFinish=dict(width=1.5)))
    assert call("design", "read", key=other)["design"]["bodyRuns"][0] == runs[0]
    call("design", "apply", key=key, patch=dict(body="今🌙\n重要な証拠"))
    assert call("design", "read", key=key)["design"]["bodyRuns"][0]["start"] == 3
    assert call("view", "settings", step=25, grid=True, snap=True)["step"] == 25
    call("arrange", "select", ids=[21,22])
    call("arrange", "move", ids=[22], dx=454)
    call("arrange", "resize", ids=[21], handleX=1, handleY=1, dx=30, dy=30)
    call("arrange", "align", ids=[21, 22], edge="top")
    call("arrange", "match")
    call("arrange", "rows", columns=2, gap=16)
    call("arrange", "snap")
    call("arrange", "copy", ids=[21])
    pasted = call("arrange", "paste", x=930, y=330)["selected"][0]
    assert pasted["id"] == 23 and pasted["card"] != key
    call("arrange", "duplicate")
    call("arrange", "remove")
    call("workspace", "undo")
    call("workspace", "redo")
    assert len(call("coordinates", width=100, height=50, origin="center")["rows"]) == 4
    call("view", "preview", image=True, front=True, maxPixels=640)
    call("workspace", "new", name="test", fail=True)
    call("workspace", "validate")
    work = Path(call("workspace", "save", name="見本")["path"])
    call("workspace", "open", path=str(work))
    assert call("design", "read", key=key)["design"]["bodyRuns"][0]["start"] == 3
    work.write_bytes(work.read_bytes() + b"\n")
    call("workspace", "save", fail=True)
    assert call("workspace", "save", overwrite=True)["state"]["dirty"] is False
    for fmt, magic in [("png", b"\x89PNG"), ("webp", b"RIFF")]:
        files = call("export", format=fmt, keys=[key], path=str(root / "out"))["files"]
        assert len(files) == 2 and all(Path(f).read_bytes().startswith(magic) for f in files)
        assert [Path(f).name for f in files] == [f"Card001_Front.{fmt}", f"Card001_Back.{fmt}"]
    extra = call("export", format="png", keys=[key], side="front", path=str(root / "out"))["files"]
    assert Path(extra[0]).name == "Card001_Front_2.png"
    call("card", "update", key=key, name="Blue_Key-01", backName="Ｌｏｃｋ ２")
    english = call("export", format="png", keys=[key], path=str(root / "out"))["files"]
    assert [Path(f).name for f in english] == ["Card001_Blue_Key-01_Front.png", "Card001_Lock_2_Back.png"]
    call("workspace", "undo")
    html = root / "盤面.html"
    call("export", format="html", path=str(html))
    assert html.stat().st_size > 10000
    back = root / "back.html"
    call("export", format="html", front=False, path=str(back))
    assert "未調査" in back.read_text(encoding="utf8") and "青い鍵" not in back.read_text(encoding="utf8")
    # Animation is a per-face recipe. Project images stay static and exports
    # mix looping and ordinary images without changing the inactive side.
    motion = dict(effect=3, route=2, seconds=6, tone=3, intensity=48)
    call("design", "apply", keys=[key, other], patch=dict(motion=motion))
    call("design", "preview", key=key, phase=.1, image=True)
    call("design", "preview", patch=dict(motion=dict(seconds=1)), fail=True)
    call("design", "save_template", key=key, name="光")
    assert call("design", "read", template="光")["design"]["motion"] == motion
    call("workspace", "save")
    call("workspace", "open", path=str(work))
    assert call("design", "read", key=other)["design"]["motion"] == motion
    assert call("design", "read", key=key, side="back")["design"]["motion"]["effect"] == 0
    for fmt, tag in [("png", b"acTL"), ("webp", b"ANMF")]:
        out = call("export", format=fmt, keys=[key], path=str(root / "光"))
        front, rear = [Path(f) for f in out["files"]]
        details = out["details"][0]
        assert details["bytes"] == front.stat().st_size <= 5_000_000
        assert details["frames"] > 1 and out["details"][1]["frames"] == 1
        assert tag in front.read_bytes()[:100] and tag not in rear.read_bytes()[:100]
        try:
            from PIL import Image
        except ImportError:
            continue
        with Image.open(front) as sequence:
            assert sequence.n_frames == details["frames"] and sequence.info["loop"] == 0
            first_frame = sequence.convert("RGBA")
            center = first_frame.crop((120, 120, 340, 320)).tobytes()
            elapsed, changes = 0, 0
            for i in range(sequence.n_frames):
                sequence.seek(i)
                frame = sequence.convert("RGBA")
                elapsed += sequence.info["duration"]
                assert frame.crop((120, 120, 340, 320)).tobytes() == center
                changes += frame.tobytes() != first_frame.tobytes()
            assert changes > 10 and elapsed == 6000 and frame.tobytes() == first_frame.tobytes()
    info = call("design", "export", key=key, path=str(root / "light.webp"))
    assert info["frames"] > 1 and info["bytes"] <= 5_000_000
    call("export", format="html", path=str(root / "light.html"), front=True)
    encoded = (root / "light.html").read_text(encoding="utf8").split("data:image/png;base64,")[1:]
    assert any(b"acTL" in base64.b64decode(s[:120]) for s in encoded)
    call("design", "apply", key=key, patch=dict(motion=dict(effect=0)))
    labels = [dict(text="資料室", x=20.5, y=26, pointSize=36, finish=dict(width=1.25)),
              dict(text="調査済み", x=70, y=75, angle=-8,
                   runs=[dict(start=1, length=1, color="FF0044", size=42, bold=False, underline=False, strikethrough=True)])]
    obj = call("design", "create", target="object", name="資料室", theme=1, patch=dict(labels=labels))["piece"]
    oid = obj["id"]
    ops = [dict(action="add", fields=dict(text="移動", x=11, y=22), preset=1),
           dict(action="duplicate", index=2), dict(action="move", index=3, dx=-2, dy=3),
           dict(action="update",index=3,fields=dict(angle=16), copyFinish="title"), dict(action="delete",index=2)]
    call("design","apply",objectId=oid,labelEdits=ops,textEdits=[dict(target="label",index=2,underline=True)])
    label = call("design","read",objectId=oid)["design"]["labels"][2]
    assert label["typeface"] == chosen["family"] and label["angle"] == 16
    assert (label["x"], label["y"]) == (13,34) and label["runs"][0]["underline"]
    call("design","apply",objectId=oid,labelEdits=[dict(action="delete",index=55)],fail=True)
    call("workspace","undo")
    assert len(call("design","read",objectId=oid)["design"]["labels"]) == 2
    assert obj["kind"] == "picture" and obj["objectName"] == "資料室"
    data = call("design", "preview", objectId=oid, image=True)["design"]["labels"]
    assert data[0]["x"] == 20.5 and data[0]["finish"]["width"] == 1.25 and data[1]["runs"] == labels[1]["runs"]
    call("design", "save_template", objectId=oid, name="場所札")
    assert call("design", "read", target="object", template="場所札", includeText=True)["design"]["labels"] == data
    assert call("design", "read", objectId=oid, patch=dict(labels=[]))["design"]["labels"] == []
    animated = call("design", "export", objectId=oid, patch=dict(motion=motion), path=str(root / "場所札.png"))
    assert animated["frames"] > 1 and animated["bytes"] <= 5_000_000
    call("design", "preview", objectId=oid, patch=dict(labels=[dict(x=101)]), fail=True)
    dup = call("arrange", "duplicate", ids=[oid])["selected"][0]["id"]
    edited = call("design", "apply", objectId=oid, patch=dict(labels=labels[:1]))["piece"]
    assert edited["image"] != obj["image"] and call("design", "read", objectId=dup)["image"] == obj["image"]
    call("workspace", "undo")
    assert call("design", "read", objectId=oid)["design"]["labels"][1]["angle"] == -8
    call("workspace", "redo")
    call("workspace", "save")
    assert json.loads(work.read_bytes())["designs"][obj["image"]]["labels"][0]["x"] == 20.5
    assert (cards / "Designer" / (obj["image"] + ".png")).is_file()
    assert not (cards / "MurderCards").exists() and not (cards / "CardAssets").exists()
    call("workspace", "open", path=str(work))
    assert len(call("design", "read", objectId=oid)["design"]["labels"]) == 1
    assert len(call("design", "read", objectId=dup)["design"]["labels"]) == 2
    files = call("export", format="png", objectIds=[oid], path=str(root / "out"))["files"]
    assert len(files) == 1 and Path(files[0]).name == f"Object{oid:03}.png" and Path(files[0]).read_bytes().startswith(b"\x89PNG")
    assert call("export", format="webp", keys=[key], side="front", objectIds=[dup], path=str(root / "out"))["count"] == 2
    standalone = call("export", format="folder", path=str(root / "standalonePreview"))
    assert Path(standalone["path"]).is_file() and any("Background" in Path(p).name for p in standalone["files"])
    # Reopen a pre-Designer layout, including both forms of saved template.
    (cards / "Designer/MurderCards").rename(cards / "MurderCards")
    (cards / "Designer").rename(cards / "CardAssets")
    call("workspace", "open", path=str(work))
    assert "鍵" in call("templates", "list")["designs"]
    assert call("templates", "get", type="design", name="鍵")["design"]["title"] == "青い鍵"
    assert call("templates", "get", type="design", name="Key_01-Test")["design"]["title"] == "青い鍵"
    call("design", "preview", objectId=oid, image=True)
    mz = root / "MZ"
    first = mz / "img/pictures/seq01.png"
    call("design", "export", key=key, path=str(first))
    call("design", "export", key=key, path=str(first.with_name("seq02.png")))
    call("design", "preview", imagePath=str(first), image=True)
    for proposal in ["reference", "fantasy", "compare"]:
        r = call("design", "suggest", key=key, proposal=proposal, referencePath=str(first), offset=5, image=True)
        assert len(r["options"]) == 6
    (mz / "data").mkdir()
    (mz / "js").mkdir()
    (mz / "js/plugins.js").write_text("var $plugins = [];")
    (mz / "data/System.json").write_text(json.dumps(dict(advanced=dict(screenWidth=816, screenHeight=624))))
    (mz / "data/MapInfos.json").write_text('[null,{"id":1,"name":"Map"}]')
    cmd = dict(code=231, parameters=[1, "seq01", 0, 0, 0, 0, 100, 100, 255, 0])
    event = dict(id=2, name="EV", pages=[dict(list=[cmd])])
    (mz / "data/Map001.json").write_text(json.dumps(dict(events=[None, event])))
    assert not call("workspace", "open", path=str(mz))["standalone"]
    assert call("events", "maps")["maps"][0]["id"] == 1
    assert call("events", "pages", map=1)["pages"][0]["count"] == 1
    assert call("events", "import", map=1, event=2, page=1)["items"] == 1
    assert call("assets", "frames", key="seq01")["total"] == 2
    assert call("assets","sequence_preview",key="seq01",tick=2,sequence=dict(defaultWait=2),image=True)["index"] == 1
    call("piece", "update", id=1, fields=dict(opacity=10), fail=True)
    call("piece", "update", id=1, force=True, fields=dict(sequence=dict(defaultWait=3, customWaits="4,3", maxFrames=2)))
    assert call("assets", "sequence_preview", id=1, tick=3, image=True)["index"] == 0
    assert call("assets", "sequence_preview", id=1, tick=4, image=True)["index"] == 1
    assert call("assets", "sequence_preview", id=1, tick=7, image=True)["index"] == 0
    for a in ("images","folders","sounds"):
        call("assets", a)
    assert call("view", "settings", tab="images", folder=".",search="seq")["folder"] == "."
    assert call("view", "settings", folder="",search="")["search"] == ""
    call("piece", "add", fields=dict(kind="floating", image="seq01", args=dict(caption="caption")))
    call("piece", "add", fields=dict(kind="token", image="seq01", args=dict(usedImage="seq02", movable=True)))
    assert call("view", "settings", tab="images", imageKind="token")["imageKind"] == "token"
    mzcard = call("design", "create", patch=design, backName="裏面")["cards"][0]
    assert call("state")["showMurderSettings"]
    call("view","settings",showMurderSettings=False,fail=True)
    raw = call("card","create",name="元画像",back="seq02",args=dict(frontImage="seq01"))["card"]
    partial = call("design","preview",keys=[mzcard["key"],raw["key"]],skipUneditable=True,image=True)
    assert len(partial["faces"]) == 1 and partial["skipped"] == [dict(key=raw["key"],side="front")]
    call("card","delete",key=raw["key"])
    assert captions(mzcard["key"]) == ("【青い鍵】\n" + design["body"], "")
    previous = mzcard["front"]
    call("templates", "save", key=mzcard["key"], name="初稿")
    mzcard = call("design", "apply", key=mzcard["key"], patch=dict(title="改訂"))["cards"][0]
    call("piece", "add", fields=dict(card=mzcard["key"]))
    discarded = call("design", "create", target="object", name="下書き")["piece"]
    call("piece", "delete", id=discarded["id"])
    runtime = first.parent / "MurderCards"
    assert not runtime.exists() and (mz / "Designer" / (previous + ".png")).is_file()
    assert not (mz / "MurderBoardEditor").exists()
    call("view", "preview", image=True)
    call("export", format="png", keys=[mzcard["key"]], path=str(root / "testOutput"))
    assert not runtime.exists()
    path = call("workspace", "save")["path"]
    assert Path(path).parent == mz / "Designer" and path.endswith(".cardwork")
    assert not runtime.exists() and not (mz / "data/CardPictures").exists()
    assert call("workspace", "list")["sets"] == [Path(path).stem]
    assert not call("workspace", "open", path=path)["standalone"]
    assert not call("workspace", "open", path=str(mz), name=Path(path).stem)["standalone"]
    call("view", "preview", image=True)
    bundle = root / "Bundle"
    output = call("export", format="folder", imageFormat="webp", path=str(bundle))
    assert Path(output["path"]) == bundle / "index.html" and output["count"] == 7
    assert all(Path(f).read_bytes().startswith(b"RIFF") for f in output["files"])
    content = Path(output["path"]).read_text(encoding="utf8")
    meta = json.JSONDecoder().raw_decode(content.split("const data=")[1])[0]
    assert all((bundle / f).is_file() for f in meta["pictures"]) and len(meta["layers"]) == 4
    assert any(p["alt"] for p in meta["layers"]) and not runtime.exists()
    assert Path(call("export", format="folder", path=str(bundle))["path"]).name == "index_2.html"
    # A failed JSON commit must not leave newly copied PNGs in the game.
    (mz / "data/CardPictures/Blocked.json").mkdir(parents=True)
    call("export", format="mzmurder", name="Blocked", fail=True)
    assert not list(runtime.glob("*.png"))
    unused = call("design", "create", name="未配置")["cards"][0]
    same = call("piece", "add", fields=dict(card=mzcard["key"], x=334, y=213))["piece"]
    placed = call("export", format="folder", scope="board", path=str(root / "placed"))
    assert placed["count"] == 7 and len(html_data(placed["path"])["layers"]) == 5
    assert all("Card002" not in f for f in placed["files"])
    all_cards = call("export", format="folder", scope="cards", imageFormat="webp", path=str(root / "cardsOnly"))
    catalog = html_data(all_cards["path"])
    assert len(catalog["cards"]) == 2 and catalog["cards"][1]["front"]["name"] == "未配置"
    assert all(Path(f).name.startswith("Card") and Path(f).read_bytes().startswith(b"RIFF") for f in all_cards["files"])
    embed = call("export", format="html", scope="cards", front=False, path=str(root / "secret.html"))
    private = html_data(embed["path"])
    assert all(c["front"] is None for c in private["cards"]) and "改訂" not in Path(embed["path"]).read_text(encoding="utf8")
    assert all(url.startswith("data:image/png;base64,") for url in private["pictures"])
    assert call("export", format="png", scope="board", path=str(root / "imagesOnly"))["count"] == 7
    assert call("export", format="png", scope="cards", side="front", path=str(root / "facesOnly"))["count"] == 2
    call("piece", "delete", id=same["id"])
    game = call("export", format="mzmurder")
    assert game["dirty"] and Path(game["path"]) == mz / "data/CardPictures" / (Path(path).stem + ".json")
    assert len(json.loads(Path(game["path"]).read_bytes())["cards"]) == 1
    exported = json.loads(Path(game["path"]).read_bytes())["cards"][0]["args"]
    assert exported["frontCaption"] == "【改訂】\n" + design["body"] and exported["backCaption"] == ""
    call("card", "delete", key=unused["key"])
    expected = {first.parent / (mzcard[side] + ".png") for side in ("front", "back")}
    assert set(runtime.glob("*.png")) == expected and "Designer" not in Path(game["path"]).read_text(encoding="utf8")
    call("workspace", "open", path=path)
    prior_card = call("card", "create", template="初稿", name="前版")["card"]
    assert prior_card["args"]["frontImage"] == previous
    call("design", "preview", key=prior_card["key"], image=True)
    call("card", "delete", key=prior_card["key"])
    items = call("state", detail="board")["board"]["items"]
    assert items[0]["sequence"]["defaultWait"] == 3
    assert items[1]["args"]["caption"]=="caption" and items[2]["args"]["usedImage"]=="seq02"
    original = first.read_bytes()
    call("design", "apply", objectId=1, patch=dict(labels=labels), fail=True)
    floating = items[1]["id"]
    floating_key = call("design", "apply", objectId=floating, patch=dict(labels=labels))["piece"]["image"]
    token = call("design", "apply", objectId=items[2]["id"], patch=dict(labels=labels))["piece"]
    assert token["kind"] == "token" and token["args"]["usedImage"] == "seq02"
    assert set(runtime.glob("*.png")) == expected
    call("piece", "update", id=token["id"], fields=dict(args=dict(usedImage=previous)))
    before = Path(game["path"]).read_bytes()
    call("workspace", "save")
    assert Path(game["path"]).read_bytes() == before and set(runtime.glob("*.png")) == expected
    call("export", format="mzmurder", fail=True)
    call("export", format="mzmurder", overwrite=True)
    expected.update(first.parent / (k + ".png") for k in [token["image"], floating_key, previous])
    assert set(runtime.glob("*.png")) == expected
    assert not call("workspace", "open", path=path)["standalone"]
    call("design", "preview", objectId=floating, image=True)
    (mz / "Designer").rename(mz / "MurderBoardEditor")
    assert call("workspace", "open", path=game["path"])["dirty"]
    call("design", "preview", objectId=floating, image=True)
    assert call("templates", "get", type="card", name="初稿")["template"]["args"]["frontImage"] == previous
    data = call("design", "read", objectId=floating)["design"]
    assert data["plain"] and data["labels"][1]["angle"] == -8 and first.read_bytes() == original
    assert call("state", detail="board")["board"]["items"][1]["args"]["caption"] == "caption"
    assert call("state", detail="cards")["cards"][0]["backName"] == "裏面"
    old = mz / "data/MurderBoards/Legacy.json"
    old.parent.mkdir()
    old.write_bytes(Path(game["path"]).read_bytes())
    assert call("workspace", "open", path=str(old), discard=True)["dirty"]
    assert Path(call("workspace", "save")["path"]) == mz / "Designer/Legacy.cardwork"
    assert old.read_bytes() == Path(game["path"]).read_bytes()
    expected = {(t["name"], a) for t in tools for a in t["inputSchema"]["properties"].get("action", {}).get("enum", [])}
    if "--windows" not in sys.argv:
        expected -= {("view", "show"), ("view", "hide")}
    assert expected <= actions, expected - actions
    assert all(("export", f) in actions for f in ("folder","png","webp","html","mzmurder"))
    assert seen == {t["name"] for t in tools}
    print("PASS", len(tools), "tools,", len(expected), "actions, 5 export formats,", seq, "requests")


if __name__ == "__main__":
    exe = Path(sys.argv[1]) if len(sys.argv)>1 else Path(__file__).resolve().parents[1] / "CardBoardDesignerMcp.exe"
    with TemporaryDirectory() as temp, subprocess.Popen([str(exe)], stdin=subprocess.PIPE, stdout=subprocess.PIPE,
                                                         creationflags=subprocess.CREATE_NO_WINDOW) as proc:
        try:
            test(proc, Path(temp))
        finally:
            proc.stdin.close()
            try:
                proc.wait(timeout=5)
            except subprocess.TimeoutExpired:
                proc.kill()
                raise
        assert proc.returncode == 0
