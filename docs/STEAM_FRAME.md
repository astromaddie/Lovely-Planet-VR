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
# FRAME is the Frame's SSH address, like steamos@ followed by its address on your network
rsync -a "$OUT/LovelyPlanetVR/" "$FRAME":Games/LovelyPlanetVR/
```

The patcher expects this SHA-256 for `LovelyPlanet_Data/Managed/Assembly-UnityScript.dll`.

```text
8d0ca050c386abc7ba4746de49c1ecd3062f268a2c4d9b1d803b2d88200b1b3b
```

I used [these launch options](../LaunchOptions.txt) and the [shortcut setup](../README.md#add-it-to-the-frame). I disabled winepulse for this shortcut and left the Steam app ID alone. My shortcut ID is 3368253544. I run this on the Frame with the game closed. Replace 3368253544 with your shortcut ID. Change 120 to 90 to go back.

```sh
vr=/opt/steamvr/bin/linuxarm64/vrcmd
app=steam.app.3368253544
"$vr" --set-settings-int "$app.framesToThrottle" 0
"$vr" --set-settings-int "$app.additionalFramesToPredict" 0
"$vr" --set-settings-float "$app.preferredRefreshRate" 120
"$vr" --settings-float "$app.preferredRefreshRate"
```

## Host Checks

```sh
ssh "$FRAME" 'cat /opt/steamvr/drivers/frame_controller/resources/input/frame_controller_profile.json' > "$OUT/profile.json"
python3 tests/bindings.py "$OUT/LovelyPlanetVR" "$OUT/profile.json"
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

I check every source against the Frame profile and check for duplicate labels. The controls test covers a View tap, the one second boundary and release after a hold. I also check focus loss during a hold and B during a run.

The controls test checks a held 90° turn and the neutral threshold. It also checks the nearest menu hit and rejects rays outside the label, behind it or parallel to it. The stereo test rewrites a small vertex shader and checks both eye transforms and the clip plane.

I checked all four edges of each frustum and both depth limits. The pose test covers 361 yaw angles including the half turns. The input test calls the production poll with simulated actions and checks the seated aim transform, wrist roll, loss of tracking and rearming after focus changes.

## Frame Controls

I used `controls` in `test.once` with the smoke build. For the stereo check I added `capture.once`. I launched from Steam at 120 Hz. I checked the binding table in `lp-vr.log` at poll 300. Both sticks and all seven buttons were active (`1ff`). Each had one source. I got the right aim pose binding and one output per hand. The left bumper had no binding.

I scripted button states after the SteamVR poll. X opened Options twice. B closed it the first time. The second time it stayed open while I held View for ten updates and closed when I let go.

In City 1, B left the clock running. Menu stopped it at 2.572174. I held View through the one second mark. I got one recentre and SteamVR returned 0 for both buzzes. The Back count stayed at two through release and the clock stayed put until Menu resumed the run. Two short taps on View took me back to the main menu.

City 1 goes straight into play on restart. I ran the script again without captures and checked the game's start time on either side of X. It changed from 0 to 2.364316 seconds.

In the capture run I got 1,292 tracked pairs with no failed submissions. I compared each eye with the separate camera on the same update in the menu and City 1. All four matched at zero pixel shift. The largest mean absolute channel difference was 0.000351 on a 0 to 255 scale. I exclude readback runs from timing.

## Arm Checks

I used the smoke build with `sweep` in `test.once`. In City 1 I moved the hand from 69 cm right of centre to 69 cm left and back again. I turned 45° on update 160 and recentred on 280. I looked for `Arm sweep finished at 340` in `lp-unity.log` with no `Arm sweep failed` lines. The check reads the mesh back after each stretch.

I also checked every arm vertex on the Frame in a test copy of `05b9e81`. I used live head tracking and a simulated hand. The distances below are relative to the head with yaw applied. I measured each length in a straight line from shoulder to hand.

| Reach | Updates | Left length (m) | Right length (m) | Largest vertex step (mm) |
| --- | ---: | ---: | ---: | ---: |
| Across the body | 241 | 0.639 to 1.321 | 0.442 to 1.123 | 24.95 |
| Overhead | 241 | 0.877 to 1.073 | 0.677 to 0.915 | 16.43 |
| High and crossed | 181 | 0.745 to 0.885 | 0.771 to 1.052 | 16.11 |

The ends stayed within 0.003 mm of their targets. I tracked a point on the shoulder rim. Its radius stayed between 15.886 and 15.888 mm and its direction changed by at most 3.11° per update. The nearest vertex on those paths came within 15.3 cm of the head centre. I also tried 401 head rotations with pitch running through vertical in both directions. The right shoulder stayed within 0.001 mm of its target.

I drew extra left-eye views offscreen so I could see the low hand and the reach behind my back. I checked the hand right on the shoulder and 2 mm away. Losing tracking hid both arms with the gun. I compared the live stereo pair with separate cameras on the same update in City 1 and the menu. All four images matched at zero pixel shift. The largest mean absolute channel difference was 0.00093 on a 0 to 255 scale.

I repeated the [shot checks](#shot-clearance). I got no self-hits in 16 downhill shots at the hip or in 96 shots across the six poses below. That includes the 16 with my hand inside the capsule. The smallest gap stayed at 1.711 m.

I ran `motion` at 120 Hz on `3aaf776` and `05b9e81`. I used the same 300 intervals per level on both builds. The paths differed in `bombsquad`. Both runs reset in `hetro`. Setup took about 0.24 ms longer per frame with the arms. I saw no dropped presents in either run.

| Level | Before (ms) | With arms (ms) | Reprojected before | Reprojected with arms |
| --- | ---: | ---: | ---: | ---: |
| plato | 8.326 | 8.330 | 4/300 | 0/300 |
| bombsquad | 8.332 | 8.360 | 0/300 | 3/301 |
| hetro | 8.330 | 8.324 | 6/300 | 0/300 |

I updated just `FrameVR.dll` and checked all 252 installed files. I launched a copy of that installation through Steam without test input. At the intro I counted 300 tracked pairs with no submission failures.

## Shot Clearance

I ran City 1 (`jumping`) on the PC with the GOG executable and game scripts unchanged. I used a copy with a Unity input adapter for W and mouse clicks. I jumped at 0.70 s and held Jump for 0.15 s. I fired once while accelerating, then every 0.12 s from 0.20 to 2.00 s. The player reached 12 units/s horizontally. The shots travelled at 30. None of the 17 hit me.

I measured 2.25 units from the gun to the shot. At full speed the gap between the box and the capsule varied from 1.423 to 1.678 as the gun moved. I kept [the full offset for the VR limit](VR_ARCHITECTURE.md#shot-clearance).

On the Frame I put the simulated hand at (0.10, −0.68, −0.14) relative to the camera anchor. In `de6776d` the shot overlapped the player by 0.276 units along the aim line. The first hit took 5.7 ms. All 16 shots killed me.

I repeated the 16 full-speed shots at 120 Hz with the gun in my hand (`8c8f635`). I kept the headset tracking live and adjusted the stick for head yaw to follow the same path each time. Each run included a shot on the downhill part of the path and 11 in the air. I got no self-hits in 96 shots. The first drawing of the cube matched the rendered tip within 0.00001 m. I measured each gap at the actual physics spawn.

| Pose | Hand relative to camera anchor (m) | Smallest gap along aim (m) |
| --- | --- | ---: |
| Inside | (0.10, −0.68, −0.14) | 1.721 |
| Hip | (0.24, −0.83, 0.09) | 1.721 |
| Chest | (0.12, −0.32, 0.12) | 1.721 |
| Arm extended | (0.23, −0.24, 0.72) | 1.721 |
| 9° down | (0.16, −0.39, 0.21) | 1.711 |
| 22° right | (0.20, −0.36, 0.17) | 1.721 |

I also tried the hip position with 7° of downward aim. I held forward and stayed on the ground all the way downhill. In `de6776d` I got 16 self-hits in 16 shots. The first took 6.2 ms. In `1936f0e` the grip was 1.84 m ahead of the hand along the aim line. Now the grip stayed within 0.004 mm of the hand. I got no self-hits in 16 shots. The gap stayed at 1.711.

I tried scales from 0.18 to 0.60 with the hand 0.40 m forward and 0.23 m to the right, 0.24 m below eye level. At 0.30 the barrel measured about 81 cm end to end. The gun and arms took up about 4.4% of the left eye and left the middle clear. I checked the mesh bounds against the 35 mm near plane in both eyes. I found no overlap in the poses above or the launch captures.

I saved eight consecutive left-eye frames per launch, starting one frame before firing. I angled the low hand up 10° relative to the view so I could see the tip. I measured 1.463 m between the drawing and the physical shot at launch and 0.828 m with my arm extended. Both matched the game's position four frames later. With the hand 2 m forward the tip already cleared the limit. I got the game's own renderer from the first frame.

I moved the hand out and back across the limit in 5 mm steps over 150 frames. The gun moved at most 5 mm per frame. At matching hand positions the two passes agreed within 0.001 mm. I also compared the menu and City 1 with the separate cameras in the same update. All four eye images lined up at zero pixel shift.

In `shooting` I fired once at the nearest DudeGuy. Its collider switched off and it shrank to zero. In `spiraldrop2` I jumped off the left edge and fired down as I passed 25 units/s on the way down. I caught my own shot after 0.526 s on the Frame. I logged the same bullet ID at spawn and at the controller hit. The game reset with `codBullet`. My earlier flat run took 0.310 s at 67.5° down. I aimed about 70° down in VR.

I ran `motion` at 120 Hz on the standard smoke builds of `1936f0e` and `8c8f635`. Over 300 intervals per level I counted 13 reprojections in 900 presents before and none in 900 after. Neither run dropped a present. The new averages ranged from 8.330 to 8.332 ms per frame. The inputs matched but the paths varied. In `hetro` the old run reset and the new one stayed in play. A separate run with the collision probes on had 14 reprojections in 909 presents.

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

In that earlier build at 0.18 scale, the first shot spawned at (−29.5596, −9.6930, 30.6338), 0.405 m from the hand. The game's rigidbody velocity was (−6.2288, −1.5701, −29.3042). That matches 30 times the aim direction and differs from the headset direction by 15.16°.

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

In scripted tests I only use the hand when the script places it. Otherwise a hand pointing away from Skip can swallow the click. The headset pose stays live.

The script points at City, then loads `plato` in Village. I turn left at update 100 to face down the course. I stay at the start and fire every 40 updates with all ten enemies in the scene. I use the same hand and live headset tracking throughout. I measure from update 180 to 480 in each scene. I subtract SteamVR's cumulative counts at those boundaries. I time the intervals between handoffs with QueryPerformanceCounter.

I copy [timing.py](../tests/timing.py) into the test folder for the profile. I use `profile` in `test.once` and touch both `timing.once` and `gpu.once`. While the player is starting I run `python3 timing.py --sample "$pid"` in the test folder on the Frame with the Linux PID of LovelyPlanet.exe. It samples thread CPU time from schedstat and saves `threads.csv`. I keep it next to the matching timing CSV. Back on the host I run `python3 tests/timing.py "$OUT/bench" "$OUT/profile"`.

I use direct rendering. The same thread runs Unity's game and render calls. The game column includes input and everything between submissions outside pose wait and VR rendering, including the desktop present. The two pass columns time Unity's camera calls on that thread. With separate cameras they're left and right. With instancing they're world and foreground, each covering both eyes. DXVK's workers run in parallel. I can't separate Proton translation inside the main thread from the game itself.

I bracket the same passes with D3D11 timestamps every tenth pair and read them at least five frames later without flushing. I skip disjoint or incomplete samples. These are elapsed GPU timeline spans. The first pass in particular can include idle time while the CPU feeds the queue. I don't add them to the thread times.

## First instanced build at 90 and 120 Hz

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

I tried setting framesToThrottle to 0 with one extra predicted frame. SteamVR reprojected 270 of 304 presents. With automatic pacing and a temporary dxvk.conf setting dxgi.syncInterval to 0 and dxgi.maxFrameLatency to 1, I got 31 of 302. I left both overrides out of that build. I kept `-force-gfx-direct` because I change the immediate context around the camera calls. Threaded rendering would need to move those changes onto Unity's render thread.

The final `plato` sample took 8.448 ms per frame on average. The 120 Hz budget is 8.333 ms. The difference looks small, but 53 of 304 presents needed reprojection. I left that build at 90 Hz. [The next tests](#holding-120-hz) are why I switched to 120.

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

I also launched that first instanced build through Steam with capture.once and no scripted input. It went through the intro and captured both eyes in the menu. The last log entry before I stopped it showed 2,550 tracked pairs and zero submission failures. At pair 240 in the menu I counted 251 instanced draws and no missed draws.

## Holding 120 Hz

I switched my shortcut to 120 Hz. I measured 37 reprojected presents out of 4,505 in five moving runs. That's 0.82%. I saw no dropped presents in those windows. At 90 Hz the menu and all four level samples had zero drops and zero reprojections in 1,500 presents. I kept 1728 × 1728 per eye and `-force-gfx-direct`.

I used the same settings on both builds for the tables below. I set `framesToThrottle` and `additionalFramesToPredict` to zero for this shortcut. I didn't change the compositor's global settings. One extra predicted frame had made things worse in the earlier test.

Before is the renderer from `5c2f910` with the scripted input fix in `03e3623`. After is `cf19c21`. I launched both through Steam. I used the same 300 intervals per scene as above. The moving rows use the first run of each build so I can compare equal windows. The five runs below include that first one. I also tried the original 90 Hz settings with automatic pacing. Each build had one reprojected present across the five samples.

I took a separate profile with `gpu.once` and the thread sampler. In the moving levels I used `motion` in `test.once` for both passes. The GPU columns each cover both eyes. I don't add them to the CPU times. I counted 21 reprojections in 903 presents during the new 120 Hz moving profile, including 20 in `hetro`. I kept those figures separate from the timing runs.

### Handoffs and SteamVR counts

| Scene | Hz | Build | ms/frame | Presents | Dropped | Reprojected | Share |
| --- | ---: | --- | ---: | ---: | ---: | ---: | ---: |
| Menu | 120 | Before | 8.446 | 305 | 0 | 79 | 25.90% |
| Menu | 120 | After | 8.360 | 301 | 0 | 3 | 1.00% |
| Village 18 | 120 | Before | 8.540 | 307 | 0 | 54 | 17.59% |
| Village 18 | 120 | After | 8.328 | 300 | 0 | 0 | 0.00% |
| plato (moving) | 120 | Before | 8.476 | 305 | 0 | 39 | 12.79% |
| plato (moving) | 120 | After | 8.323 | 300 | 0 | 1 | 0.33% |
| bombsquad | 120 | Before | 8.403 | 304 | 0 | 21 | 6.91% |
| bombsquad | 120 | After | 8.336 | 300 | 0 | 0 | 0.00% |
| hetro | 120 | Before | 8.679 | 312 | 0 | 51 | 16.35% |
| hetro | 120 | After | 8.382 | 302 | 0 | 7 | 2.32% |
| Menu | 90 | Before | 11.104 | 300 | 0 | 0 | 0.00% |
| Menu | 90 | After | 11.118 | 300 | 0 | 0 | 0.00% |
| Village 18 | 90 | Before | 11.123 | 300 | 0 | 0 | 0.00% |
| Village 18 | 90 | After | 11.111 | 300 | 0 | 0 | 0.00% |
| plato (moving) | 90 | Before | 11.170 | 301 | 0 | 2 | 0.66% |
| plato (moving) | 90 | After | 11.122 | 300 | 0 | 0 | 0.00% |
| bombsquad | 90 | Before | 11.122 | 300 | 0 | 0 | 0.00% |
| bombsquad | 90 | After | 11.109 | 300 | 0 | 0 | 0.00% |
| hetro | 90 | Before | 11.116 | 300 | 0 | 0 | 0.00% |
| hetro | 90 | After | 11.111 | 300 | 0 | 0 | 0.00% |

### Profile in milliseconds per frame

| Scene | Hz | Build | Main | DXVK | Wait | Game | Setup | World | Front | Submit | GPU world | GPU front | Samples |
| --- | ---: | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Menu | 120 | Before | 6.58 | 1.93 | 0.20 | 3.81 | 0.07 | 3.67 | 0.11 | 0.65 | 3.45 | 0.15 | 30 |
| Menu | 120 | After | 5.55 | 1.70 | 2.05 | 1.93 | 0.06 | 3.51 | 0.12 | 0.67 | 1.75 | 0.15 | 30 |
| Village 18 | 120 | Before | 6.08 | 1.80 | 0.20 | 4.74 | 0.20 | 2.63 | 0.27 | 0.50 | 2.92 | 0.18 | 30 |
| Village 18 | 120 | After | 5.45 | 1.29 | 2.25 | 2.69 | 0.18 | 2.41 | 0.30 | 0.52 | 1.59 | 0.17 | 30 |
| plato (moving) | 120 | Before | 5.37 | 1.50 | 0.37 | 5.49 | 0.20 | 1.50 | 0.33 | 0.58 | 1.99 | 0.29 | 30 |
| plato (moving) | 120 | After | 4.90 | 1.13 | 2.71 | 3.22 | 0.19 | 1.30 | 0.34 | 0.57 | 1.05 | 0.24 | 30 |
| bombsquad | 120 | Before | 5.31 | 1.62 | 0.25 | 5.06 | 0.19 | 2.08 | 0.27 | 0.54 | 2.34 | 0.18 | 30 |
| bombsquad | 120 | After | 4.67 | 1.23 | 3.03 | 2.66 | 0.18 | 1.68 | 0.28 | 0.49 | 1.25 | 0.17 | 30 |
| hetro | 120 | Before | 5.91 | 1.65 | 0.38 | 5.02 | 0.17 | 2.34 | 0.30 | 0.57 | 2.66 | 0.19 | 30 |
| hetro | 120 | After | 5.46 | 1.36 | 2.12 | 3.12 | 0.17 | 2.10 | 0.31 | 0.59 | 1.77 | 0.18 | 30 |
| Menu | 90 | Before | 6.48 | 1.91 | 1.41 | 5.64 | 0.06 | 3.21 | 0.12 | 0.66 | 0.88 | 0.15 | 30 |
| Menu | 90 | After | 5.27 | 1.69 | 5.27 | 1.85 | 0.06 | 3.17 | 0.12 | 0.64 | 0.92 | 0.15 | 30 |
| Village 18 | 90 | Before | 6.17 | 1.62 | 0.68 | 7.16 | 0.20 | 2.45 | 0.26 | 0.38 | 1.71 | 0.18 | 30 |
| Village 18 | 90 | After | 5.36 | 1.29 | 4.87 | 3.12 | 0.20 | 2.12 | 0.27 | 0.52 | 1.31 | 0.18 | 30 |
| plato (moving) | 90 | Before | 5.68 | 1.46 | 0.71 | 8.16 | 0.20 | 1.31 | 0.28 | 0.49 | 1.10 | 0.25 | 30 |
| plato (moving) | 90 | After | 5.08 | 1.14 | 5.20 | 3.70 | 0.21 | 1.17 | 0.30 | 0.53 | 0.93 | 0.25 | 30 |
| bombsquad | 90 | Before | 5.36 | 1.54 | 1.06 | 7.52 | 0.19 | 1.59 | 0.25 | 0.52 | 1.43 | 0.21 | 30 |
| bombsquad | 90 | After | 5.01 | 1.27 | 5.16 | 3.36 | 0.21 | 1.51 | 0.29 | 0.59 | 1.19 | 0.21 | 30 |
| hetro | 90 | Before | 5.72 | 1.48 | 0.77 | 7.69 | 0.19 | 1.77 | 0.23 | 0.47 | 1.42 | 0.18 | 30 |
| hetro | 90 | After | 5.37 | 1.30 | 4.88 | 3.45 | 0.20 | 1.80 | 0.28 | 0.51 | 1.06 | 0.18 | 30 |

### How much the runs varied

| Run | plato | bombsquad | hetro | Total |
| --- | ---: | ---: | ---: | ---: |
| 1 | 1/300 | 0/300 | 7/302 | 8/902 |
| 2 | 2/301 | 0/300 | 3/300 | 5/901 |
| 3 | 2/300 | 0/300 | 4/300 | 6/900 |
| 4 | 0/300 | 0/300 | 4/300 | 4/900 |
| 5 | 1/300 | 0/300 | 13/302 | 14/902 |

Each cell is reprojected presents over total presents. Across all five runs I got 31 of 1,504 (2.06%) in `hetro`. The worst stretch was in the fifth run. It had 13 reprojections in 302 presents. I saw a reset in that level in all five runs. The windows don't include the loading screens.

With automatic pacing I got 122 reprojections out of 4,534 on the same build. One run in `hetro` accounted for 67. I saw SteamVR switch to extra prediction during that burst. The old build with automatic pacing had 690 out of 2,859 in three runs.

### What cost time

In stationary Village 18 at 120 Hz, Game fell from 4.74 to 2.69 ms. Wait rose from 0.20 to 2.25 ms. I got to the next pose wait earlier. Main thread CPU time went from 6.08 to 5.45 ms.

The options board said vsync was on. I measured a sync interval of zero on the actual desktop window. Present still took 2.22 ms on average in moving `plato`. When I presented once in four frames, I measured 1.98 ms in Unity's GPU query wait. Giving Unity two frame slots brought that down to about 0.01 ms. I ended up presenting every other frame. I still hand off both eyes every frame. Moving the handoff just before the next pose wait didn't help.

I measured 3.79 ms on average in AudioSource.Play across 33 shots. After I set the short effects to decode on load I measured 0.067 ms across 33 calls. I compared the 71,424 decoded samples of one effect with an independent decode. Both peaked at sample 8,209.

In `hetro` I measured about 37 ms just writing the same scale back to 27 snow tiles during a reset. Checking all 27 scales took under 1 ms. In a separate trace of the new build I measured 4.09 ms inside resetLevel. I also saw a 5.05 ms trigger callback in `bombsquad` that included the particle burst. I didn't see a collection at every spike.

### Checking the picture

I compared the submitted eyes with separate cameras on the same update, including Village 18 and the options board. All 16 pairs of images peaked at zero shift in both axes. The largest mean absolute channel difference was 0.00439 on a 0 to 255 scale.

I also captured both eyes twice at update 200 in each moving level. I batched the fixed meshes between those draws. All six comparisons peaked at zero shift. At most 35 of 2,985,984 pixels differed by more than 20 in any channel. At pair 1,440 in `hetro` I counted 88 draws instead of 124.

### Release build

I launched the new release through Steam at 120 Hz with `capture.once` and no scripted input. I got both menu captures. The last log entry before I stopped it showed 3,300 tracked pairs with no failed submissions. The cumulative counts included startup and the capture. I saw 41 reprojections in 3,462 presents and no drops.
