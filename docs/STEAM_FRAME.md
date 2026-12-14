# Lovely Planet on Steam Frame

I used the GOG Windows build with Unity 4.5.3f3 and 32-bit Mono. I launched a copy of the unmodified player through Proton Experimental (ARM64) first. Unity reported Direct3D 11.0, feature level 11.0, on the Adreno 750. It logged `Steam DISABLED!` and then `GameManager Initialized`. The CSteamworks loader messages and `DX11: Failed to load compiled library: 0x80004001` also show up in that flat run.

## Build

I built in Ubuntu 24.04 with Clang 18 and LLD. I used 32-bit MinGW GCC for the stereo DLLs. I used Mono 6.8 with Mono.Cecil 0.11 from Ubuntu. The scripts download the [OpenVR C header and Win32 loader](https://github.com/ValveSoftware/openvr/tree/ae46a8dd0172580648c8922658a100439115d3eb) and check both SHA-256 hashes. Valve's [OpenVR licence](https://github.com/ValveSoftware/openvr/blob/ae46a8dd0172580648c8922658a100439115d3eb/LICENSE) covers those files.

I set `GOG` to the directory containing `LovelyPlanet.exe` and `OUT` to a scratch directory. I use a new destination for each copy.

```sh
sudo apt install clang llvm lld gcc gcc-mingw-w64-i686 mono-devel curl python3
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
gcc -std=c11 -O1 -Wall -Werror -fsanitize=address,undefined stereo/test_instanced.c -o "$OUT/test_instanced"
"$OUT/test_instanced"
```

The controls test checks a held 45° turn and the neutral threshold. It also checks the nearest menu hit and rejects rays outside the label, behind it or parallel to it. The stereo test rewrites a small vertex shader and checks both eye transforms and the clip plane.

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

For the pointer check I put `pointer` in `test.once` and touched `capture.once`. The second pair (`left.ppm` and `right.ppm`) shows options in this run. I used live head tracking and a simulated right hand. I enabled the first two City entries in memory. The ray landed at (15.323, 0, 0), matching City item 1, and the game loaded `shooting`. The options log showed `LPVR selected option 3 vsync`.

I clicked the lower arrow. The board moved to music and the value stayed the same. I clicked Credits and used the Back link to leave it. Holding the stick for 13 updates in the level turned 45°. I saw pause change from true to false after the Resume hit. SteamVR accepted all 1,195 pairs.

## Frame Checks on 2026-12-14

These are my original two-camera results, before I changed the turn angle and added the pointer.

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

I copy [timing.py](../tests/timing.py) into the test folder for the profile. I use `profile` in `test.once` and touch both `timing.once` and `gpu.once`. While the player is starting I run `python3 timing.py --sample "$pid"` in the test folder on the Frame with the Linux PID of LovelyPlanet.exe. It samples thread CPU time from schedstat and saves `threads.csv`. I keep it next to the matching timing CSV. Back on the host I run `python3 tests/timing.py "$OUT/bench" "$OUT/profile"`.

I use direct rendering. The same thread runs Unity's game and render calls. The game column includes input and everything between submissions outside pose wait and VR rendering, including the desktop present. The two pass columns time Unity's camera calls on that thread. With separate cameras they're left and right. With instancing they're world and foreground, each covering both eyes. DXVK's workers run in parallel. I can't separate Proton translation inside the main thread from the game itself.

I bracket the same passes with D3D11 timestamps every tenth pair and read them at least five frames later without flushing. I skip disjoint or incomplete samples. These are elapsed GPU timeline spans. The first pass in particular can include idle time while the CPU feeds the queue. I don't add them to the thread times.

## 90 and 120 Hz in Village 18

I kept 1728 × 1728 per eye throughout. I used the same shortcut and input sequence for each row. The separate-camera numbers are from `23c0eed`, with the 45° turn and pointer already in. The instanced numbers include the desktop mirror and scenery changes. I left profiling off for this table.

| Scene | Hz | Renderer | ms/frame | fps | Presents | Dropped | Reprojected |
| --- | ---: | --- | ---: | ---: | ---: | ---: | ---: |
| menu | 90 | Separate | 11.271 | 88.72 | 305 | 0 | 112 |
| plato | 90 | Separate | 12.035 | 83.09 | 326 | 0 | 149 |
| menu | 90 | Instanced | 11.120 | 89.93 | 300 | 0 | 0 |
| plato | 90 | Instanced | 11.125 | 89.89 | 300 | 0 | 0 |
| menu | 120 | Separate | 15.230 | 65.66 | 549 | 0 | 254 |
| plato | 120 | Separate | 16.679 | 59.96 | 600 | 0 | 300 |
| menu | 120 | Instanced | 8.340 | 119.90 | 300 | 0 | 5 |
| plato | 120 | Instanced | 8.448 | 118.37 | 304 | 0 | 53 |

I got 75.56 fps in `plato` at 120 Hz by replacing the extra desktop render with a mirror. Instancing just the world got me to 114.97. Instancing the foreground too and submitting the two halves directly got me to 116.86. With the scenery changes I saw 119.54 in one run. It still had 15 reprojections.

I tried setting framesToThrottle to 0 with one extra predicted frame. SteamVR reprojected 270 of 304 presents. With automatic pacing and a temporary dxvk.conf setting dxgi.syncInterval to 0 and dxgi.maxFrameLatency to 1, I got 31 of 302. I left both overrides out. I kept `-force-gfx-direct` because I change the immediate context around the camera calls. Threaded rendering would need to move those changes onto Unity's render thread.

The final `plato` sample took 8.448 ms per frame on average. The 120 Hz budget is 8.333 ms. The difference looks small, but 53 of 304 presents needed reprojection. I left the shortcut at 90 Hz. [The 120 Hz command](../README.md#add-it-to-the-frame) changes just this shortcut.

### Where the time went

These are separate profile runs. All figures are in ms per frame. Main and DXVK are CPU time. Wait through Submit are elapsed time on the Unity thread. GPU 1 and 2 are the mean of 30 timestamp pairs per pass. The first and second passes are left and right in the old build, world and foreground in the new one. The new GPU timings include both eyes together.

| Scene | Hz | Renderer | Main | DXVK | Wait | Game | Setup | Pass 1 | Pass 2 | Submit | GPU 1 | GPU 2 |
| --- | ---: | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| menu | 90 | Separate | 9.58 | 2.99 | 0.17 | 5.08 | 0.07 | 1.64 | 3.79 | 0.55 | 5.24 | 0.58 |
| plato | 90 | Separate | 10.62 | 2.55 | 0.15 | 6.25 | 0.20 | 2.47 | 2.39 | 0.55 | 4.16 | 1.00 |
| menu | 90 | Instanced | 5.86 | 1.88 | 2.31 | 5.40 | 0.06 | 2.63 | 0.12 | 0.59 | 0.83 | 0.15 |
| plato | 90 | Instanced | 6.07 | 1.68 | 0.66 | 7.25 | 0.19 | 2.36 | 0.26 | 0.40 | 1.66 | 0.18 |
| menu | 120 | Separate | 10.74 | 3.12 | 2.76 | 5.24 | 0.06 | 1.82 | 4.41 | 0.58 | 5.64 | 0.49 |
| plato | 120 | Separate | 11.92 | 2.76 | 3.54 | 6.72 | 0.23 | 2.87 | 2.75 | 0.57 | 5.16 | 1.19 |
| menu | 120 | Instanced | 5.55 | 1.88 | 0.16 | 4.57 | 0.06 | 2.84 | 0.11 | 0.59 | 1.77 | 0.16 |
| plato | 120 | Instanced | 5.49 | 1.70 | 0.18 | 4.96 | 0.17 | 2.32 | 0.27 | 0.50 | 2.23 | 0.18 |

At 90 Hz in Village 18 the main thread went from 10.62 ms of CPU time to 6.07. The two camera passes together went from 4.86 ms to 2.62. The Game column includes time blocked on the desktop present, so it can go up while CPU time falls.

### Moving through the levels

I used `motion` in test.once and touched timing.once. I pushed forward and fired while jumping and turning. I used the same update numbers for input at both rates. The 90 Hz run covers more ground because those 300 intervals last longer.

| Level | Hz | ms/frame | fps | Presents | Dropped | Reprojected |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| plato | 90 | 11.126 | 89.88 | 300 | 0 | 2 |
| bombsquad | 90 | 11.113 | 89.98 | 300 | 0 | 0 |
| hetro | 90 | 11.117 | 89.96 | 300 | 0 | 0 |
| plato | 120 | 8.422 | 118.74 | 303 | 0 | 17 |
| bombsquad | 120 | 8.417 | 118.81 | 304 | 0 | 21 |
| hetro | 120 | 8.649 | 115.62 | 311 | 0 | 78 |

The 120 Hz `hetro` run includes a reset. It was back at the ready screen at update 420. An earlier run with a slightly different culling frustum stayed in play at all three checkpoints and still reprojected 51 of 306 presents.

### Checking the new projection

With `capture` or `pointer` in test.once and capture.once present, the smoke build also renders a separate-camera reference for each capture. I compare each submitted eye with its `ref-` image from the same update. They share the pose and scene animation. I check for a peak at zero shift in both axes and look at the absolute difference in each colour channel.

I compared twelve 1728 × 1728 images, including the options board and Village 18. All twelve peaked at zero shift. The largest mean absolute difference was 0.0056 on a 0 to 255 scale. At most 0.0061% of pixels differed by more than 20 in any channel.

I used the same frustum correction as above and measured left minus right at a scale of 600. For the dots I used the top 16 rows of cyan pixels to keep most of the beam out of the measurement.

| Feature | Separate cameras, horizontal px | Instanced, horizontal px | Instanced, vertical px |
| --- | ---: | ---: | ---: |
| City dot | 3.78 | 3.78 | 0.10 |
| VSync dot | 18.58 | 18.58 | 0.19 |
| Timer and level | 27.74 | 27.77 | −0.47 |
| Star on the gun | 88.36 | 88.36 | 0.70 |

I also launched the release build through Steam with capture.once and no scripted input. It went through the intro and captured both eyes in the menu. The last log entry before I stopped it showed 2,550 tracked pairs and zero submission failures. At pair 240 in the menu I counted 251 instanced draws and no missed draws.
