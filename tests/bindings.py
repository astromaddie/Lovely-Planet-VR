"""Check staged SteamVR files against the Frame's installed profile."""
import json
from pathlib import Path
import sys

folder = Path(sys.argv[1])
profile = json.loads(Path(sys.argv[2]).read_text())["input_source"]
manifest = json.loads((folder / "lp_actions.json").read_text())
group = "/actions/game"
binding = json.loads((folder / "lp_frame.json").read_text())["bindings"][group]
names = [a["name"] for a in manifest["actions"]]
assert len(names) == len(set(names))
for locale in manifest["localization"]:
    assert len({locale[name] for name in names}) == len(names)

expected = {
    "move": "left/input/thumbstick", "turn": "right/input/thumbstick",
    "select": "right/input/a", "cancel": "right/input/b", "restart": "right/input/x",
    "jump": "left/input/trigger", "fire": "right/input/trigger",
    "start": "right/input/menu", "back": "left/input/view", "aim": "right/pose/openxr_aim",
    "left": "left/output/haptic", "right": "right/output/haptic",
}
remaining = set(names)
for entry in binding["sources"] + binding["poses"] + binding["haptics"]:
    path = entry["path"]
    _, user, hand, side, kind, control = path.split("/")
    component = profile[f"/{kind}/{control}"]
    assert side == component.get("side", side)
    if kind == "input":
        slot = "position" if control == "thumbstick" else "click"
        if slot == "click":
            assert component[slot]
        output = entry["inputs"][slot]["output"]
    else:
        output = entry["output"]
    remaining.remove(output)
    action = output.split("/")[-1]
    assert path == "/user/hand/" + expected.pop(action)
    if action == "fire":
        assert float(entry["parameters"]["click_activate_threshold"]) == .6
        assert float(entry["parameters"]["click_deactivate_threshold"]) == .45
assert not remaining and not expected
print("Frame paths, action names, labels and trigger thresholds passed. Left bumper unbound.")
