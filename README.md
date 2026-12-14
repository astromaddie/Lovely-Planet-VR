# Lovely Planet VR

I added SteamVR support to the GOG Windows version of Lovely Planet. The gun follows your right hand, even at your hip. You'll see the cube leave the tip. If you're holding the gun close, the game starts checking for hits farther along the same line so you don't shoot yourself straight away.

The blue arms stretch from your shoulders to the yellow hands on the gun. You can look down at them without tipping your shoulders forward.

The timer and level number follow your view. I kept the game's movement speed and left the edges of the picture clear.

This repo has no game files. You need your own GOG copy, and the script builds a patched copy beside it.

## Make the VR Copy

You'll need the GOG game and a Linux shell. I use Ubuntu 24.04 in WSL. From the repo, pick a new output folder outside the game.

```sh
sudo apt install clang llvm lld gcc-mingw-w64-i686 mono-devel python3 curl
sh stage.sh "/path/to/Lovely Planet" "$HOME/LovelyPlanetVR"
```

The script checks the game's UnityScript DLL and builds a separate copy. I also set 35 short sound effects to decode on load in the VR copy. The original stays untouched. If Mono.Cecil lives somewhere else on your machine, set `CECIL` to the full path to its 0.11 DLL.

I use the instanced renderer by default. It adds a local `d3d11.dll` next to the game and `LPStereo.dll` in Plugins. To build with separate cameras instead, run the same command with `LP_DUAL=1` in front of `sh`. That version doesn't need MinGW.

## Add It to the Frame

1. Copy the whole output folder to the Frame. I use `~/Games/LovelyPlanetVR`.
2. Add `LovelyPlanet.exe` from there as a non-Steam game. Set **Start In** to its folder and tick **Include in VR Library**.
3. Force **Proton Experimental (ARM64)** under Compatibility.
4. Paste the first line from [LaunchOptions.txt](LaunchOptions.txt) into **Launch Options**.

```text
WINEDLLOVERRIDES=winepulse.drv=d %command% -force-d3d11 -force-gfx-direct -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -adapter 0 -logFile lp-unity.log
```

I use 120 Hz. I got fewer reprojected frames with throttling and extra prediction set to zero for this shortcut. Run this once on the Frame with the game closed. Replace 3368253544 with your shortcut ID.

```sh
vr=/opt/steamvr/bin/linuxarm64/vrcmd
app=steam.app.3368253544
"$vr" --set-settings-int "$app.framesToThrottle" 0
"$vr" --set-settings-int "$app.additionalFramesToPredict" 0
"$vr" --set-settings-float "$app.preferredRefreshRate" 120
```

To go back to 90 Hz, change 120 to 90 and run the block again.

Launch the shortcut from Steam. Press A or the right trigger to skip the intro. The 1280 × 720 setting is for the desktop mirror. It updates every other frame in the menu and levels. Both eyes get 1728 × 1728 on every frame. The GOG build starts with Steamworks disabled.

## Controls

| Frame control | Menu | In a level |
| --- | --- | --- |
| Right controller | Point | Aim |
| Right trigger | Select | Fire once per press or advance the scorecard |
| Left stick | Change selection | Move relative to where you're looking |
| Right stick | | Turn 90° left or right |
| A | Select | Jump or advance the scorecard |
| Left trigger | | Jump |
| B | Back | |
| X | Options | Restart, or look ahead at the ready screen |
| Right Menu | Resume from pause | Pause or resume |
| Left View, tap | Back | Back. Tap twice during a run to return to the main menu |
| Left View, hold for 1 second | Recentre | Recentre |
| Left bumper | Unassigned | Unassigned |

Lovely Planet doesn't have a pause menu. I added Resume. While paused, you can also go back to the game with B or a tap on View. To leave a run, resume first and tap View twice. That's the game's own Back shortcut.

Hold View until both controllers buzz. Letting go after the buzz won't send Back.

Point at the island name and press A or the right trigger when the blue dot shows up. I move the selection on the click so the islands stay put while you aim. Move the left stick to switch back to the game's cursor. Move your right hand to get the ray back.

On the options board, click the left or right half of a setting to step it down or up. Click the middle of the resolution to apply it. Point at the “more options” arrow to go down to the music controls. You can point at Resume while paused.

If SteamVR loses the right hand, I hide the gun and hold fire until tracking returns. Squeeze the trigger again to shoot.

## Measurements

At 120 Hz SteamVR reprojected 37 of 4,505 presents (0.82%) across five moving runs. I used scripted controls with live headset tracking.

| Level | Reprojected | Presents |
| --- | ---: | ---: |
| Village 18 (`plato`) | 6 | 1,501 |
| `bombsquad` | 0 | 1,500 |
| `hetro` | 31 | 1,504 |

The worst sample was 13 out of 302 in `hetro`. At 90 Hz I saw zero reprojections across 1,500 presents including the menu and stationary Village 18.

See [the Frame notes](docs/STEAM_FRAME.md) for the build commands and eye checks. [How it works](docs/VR_ARCHITECTURE.md) covers the Unity hooks.

## Credits and Licence

Lovely Planet is by QuickTequila and tinyBuild. This mod isn't affiliated with them. I build against Valve's OpenVR headers, which the build downloads, and Mono.Cecil for patching.

My code is under the [MIT licence](LICENSE).
