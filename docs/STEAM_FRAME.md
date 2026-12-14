# Lovely Planet on Steam Frame

I used the GOG Windows build with Unity 4.5.3f3 and 32-bit Mono. I launched a copy of the unmodified player through Proton Experimental (ARM64) first. Unity reported Direct3D 11.0, feature level 11.0, on the Adreno 750. It logged `Steam DISABLED!` and then `GameManager Initialized`. The CSteamworks loader messages and `DX11: Failed to load compiled library: 0x80004001` also show up in that flat run.

## Build

I built in Ubuntu 24.04 with Clang 18 and LLD. I used Mono 6.8 with Mono.Cecil 0.11 from Ubuntu. The scripts download the [OpenVR C header and Win32 loader](https://github.com/ValveSoftware/openvr/tree/ae46a8dd0172580648c8922658a100439115d3eb) and check both SHA-256 hashes. Valve's [OpenVR licence](https://github.com/ValveSoftware/openvr/blob/ae46a8dd0172580648c8922658a100439115d3eb/LICENSE) covers those files.

I set `GOG` to the directory containing `LovelyPlanet.exe` and `OUT` to a scratch directory. I use a new destination for each copy.

```sh
sudo apt install clang llvm lld mono-devel curl python3
mkdir -p "$OUT/tmp"
export TMPDIR="$OUT/tmp"
sh stage.sh "$GOG" "$OUT/LovelyPlanetVR"
rsync -a "$OUT/LovelyPlanetVR/" frame:Games/LovelyPlanetVR/
```

The patcher expects this SHA-256 for `LovelyPlanet_Data/Managed/Assembly-UnityScript.dll`.

```text
8d0ca050c386abc7ba4746de49c1ecd3062f268a2c4d9b1d803b2d88200b1b3b
```

I used [these launch options](../LaunchOptions.txt) and the [shortcut setup](../README.md#add-it-to-the-frame). I disabled winepulse for this shortcut and left the Steam app ID alone. My shortcut ID is 3368253544. Substitute yours in both commands on the Frame with the game closed.

```sh
vr=/opt/steamvr/bin/linuxarm64/vrcmd
"$vr" --set-settings-float steam.app.3368253544.preferredRefreshRate 90
"$vr" --settings-float steam.app.3368253544.preferredRefreshRate
```

## Host Checks

```sh
sh build.sh "$OUT/native"
clang -Wall -Werror test_pose.c -lm -o "$OUT/test_pose"
"$OUT/test_pose"
clang -O2 -I"$OUT/native" test_input.c -o "$OUT/test_input"
"$OUT/test_input"
mcs -out:"$OUT/controls.exe" Controls.cs tests/ControlsTest.cs
mono "$OUT/controls.exe"
```

I checked all four edges of each frustum and both depth limits. The pose test covers 361 yaw angles including the half turns. The input test calls the production poll with simulated actions and checks the seated aim transform, wrist roll, loss of tracking and rearming after focus changes.

## Capture a Pair

I put an empty `capture.once` beside the executable before launch. The bridge consumes it on the first pair. I wait at the main menu for 180 updates. The menu files are `menu-left.ppm` and `menu-right.ppm`. After 120 updates in play I get `left.ppm` and `right.ppm`. I copy those files off the Frame along with `lp-vr.log` and `lp-unity.log`. The PPM readback samples the exact texture bounds submitted to SteamVR. It stalls rendering, so I exclude it from timing.

I convert the captures in their own folder with Pillow, keeping their original orientation.

```sh
python3 - <<'PY'
from pathlib import Path
from PIL import Image
for name in ("menu-left", "menu-right", "left", "right"):
    image = Image.open(Path(name + ".ppm"))
    assert image.size == (1728, 1728)
    image.save(name + ".png")
PY
```

For the scripted run I used `sh stage.sh "$GOG" "$OUT/smoke" --smoke`. This compiles [the test input](../tests/Smoke.cs) into a disposable copy. I used a fresh profile with `test.once` and `capture.once` beside the executable. Only use that build unattended. It presses buttons and exits on its own. In the current smoke build I also skip the UnityScript calls that write PlayerPrefs.

For the pointer check I put `pointer` in `test.once` and touched `capture.once`. The second pair (`left.ppm` and `right.ppm`) shows options in this run. I used live head tracking and a simulated right hand. I enabled the first two City entries in memory. The ray landed at (15.323, 0, 0), matching City item 1, and the game loaded `shooting`. The options log showed `LPVR selected option 3 vsync`. Holding the stick for 13 updates turned 45°. I also saw pause change from true to false after the Resume hit. SteamVR accepted all 1,075 pairs.

## Frame Checks on 2026-12-14

I also launched the ordinary copy with no test input. It went through the full intro and captured both menu images. The last periodic log entry before I stopped the test showed 2,400 pairs with zero failures. I compared the installed files with my staged copy using `rsync -rcni`. They matched.

I kept the headset pose live. SteamVR returned eye offsets of −34.78 and +34.78 mm. The Frame was resting at 18.6° of roll. The lettering follows that tilt in both captures and reads upright. I checked the two 1728 × 1728 images in each scene.

The raw tangents differ by eye. I converted each feature's horizontal pixel centre to `left + (x + 0.5) * (right - left) / 1728` with the signed values in the log. I subtracted the right result from the left and multiplied by 600 for a common pixel scale. I used colour centroids, so the figures are approximate.

| Feature | Horizontal shift |
| --- | ---: |
| Menu title | 1.76 px |
| City 1 sign | 1.60 px |
| Timer and level | 27.92 px |
| Pink star on the gun | 84.85 px |

The title and sign had less than 0.3 px of vertical shift after correcting for the frusta. The positive shift increases for closer objects. The HUD shift works out to about 1.5 m.

SteamVR loaded one source for each of the ten stick and button actions. Both focus checks returned 1 and the active mask was `3ff`. The right aim action was active but had no valid physical pose. I supplied a simulated hand at (0.24, −0.24, 0.36) m with 12° of yaw and 3° of downward pitch. I used the same game input and shot code as the normal build.

The first shot spawned at (−29.5596, −9.6930, 30.6338), 0.405 m from the hand. The game's rigidbody velocity was (−6.2288, −1.5701, −29.3042). That matches 30 times the aim direction and differs from the headset direction by 15.16°.

The test went through the main menu and World 1 intro to `jumping`. Holding the right stick for 13 updates gave one 30° turn. Forward movement covered 4.372 units along that heading. A raised the player from Y −10.571 to −7.580. The clock stayed at 2.904054 and the position stayed fixed between updates 250 and 290 while paused. Menu resumed play. After a restart the left trigger raised the player from Y −10.339 to −6.336.

I also checked the options board and the ready screen in `restaurant`. I moved the board 1.4 units farther away because the original close-up cut off the top and bottom. X switched to the preview camera and the trigger stepped through views 0 to 2 and back to the player.

## Timing and Shutdown

I measured submission timestamps in `lp-vr.log` with the display set to 90 Hz. The scripted run finished with 1,155 tracked pairs and zero failed submissions.

| City 1 pairs | Elapsed | Mean interval | Application rate | Presents | Dropped | Reprojected |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| 750 to 1050 | 3.338 s | 11.13 ms | 89.87 fps | 301 | 0 | 1 |

The sample includes the pause. The last 150 intervals, after resuming, also averaged 89.87 fps. Across startup and the scene changes through pair 1050, SteamVR counted 174 reprojected presents out of 1,252. The short City 1 sample doesn't predict a busy level.

I saw two crashes on exit. The Proton trace showed a worker returning to an address inside D3D11 after Unity had unloaded it. I pinned D3D11 and DXGI until process exit. The following scripted runs shut down cleanly. I also saw an occasional SteamVR present wait warning during the refresh change after the player disconnected.

## Repeating the Frame Timing Run

I use a disposable `--smoke` build with `bench` in `test.once` and an empty `timing.once`. I leave `capture.once` out. I set the refresh rate before each Steam launch with the command above. I copy `timing.csv` and the logs out after the game exits. For pictures I put `capture` in `test.once` and use `capture.once` instead of `timing.once`.

The script points at City, then loads `plato` in Village. I turn left at update 100 to face down the course. I stay at the start and fire every 40 updates with all ten enemies in the scene. I use the same hand and live headset tracking throughout. I measure from update 180 to 480 in each scene. I subtract SteamVR's cumulative counts at those boundaries. I time the intervals between handoffs with QueryPerformanceCounter.

For a separate profile I use `profile` in `test.once` and touch both `timing.once` and `gpu.once`. While the player is starting I run `python3 timing.py --sample "$pid"` in the test folder on the Frame with the Linux PID of LovelyPlanet.exe. It samples thread CPU time from schedstat and saves `threads.csv`. I keep it next to the matching timing CSV. Back on the host I run `python3 tests/timing.py "$OUT/bench" "$OUT/profile"`.

I use direct rendering. The same thread runs Unity's game and render calls. The game column includes input and everything between submissions outside pose wait and VR rendering, including the desktop present. The two eye columns time Unity's camera calls on that thread. DXVK's workers run in parallel. I can't separate Proton translation inside the main thread from the game itself.

I bracket the eyes with D3D11 timestamps every tenth pair and read them at least five frames later without flushing. I skip disjoint or incomplete samples. These are elapsed GPU timeline spans. The first eye in particular can include idle time while the CPU feeds the queue. I don't add them to the thread times.
