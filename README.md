# Lovely Planet VR

I added SteamVR support to the GOG Windows version of Lovely Planet. The right controller aims the gun. Each shot starts at the tip and travels along the direction you pointed. You can look somewhere else while it flies.

The timer and level number follow your view. I kept the game's movement speed and left the edges of the picture clear.

## Make the VR Copy

You'll need the GOG game and a Linux shell. I use Ubuntu 24.04 in WSL. From the repo, pick a new output folder outside the game.

```sh
sudo apt install clang llvm lld gcc-mingw-w64-i686 mono-devel python3 curl
sh stage.sh "/path/to/Lovely Planet" "$HOME/LovelyPlanetVR"
```

The script checks the game's UnityScript DLL and builds a separate copy. It leaves the original alone. If Mono.Cecil lives somewhere else on your machine, set `CECIL` to the full path to its 0.11 DLL.

I use the instanced renderer by default. It adds a local `d3d11.dll` next to the game and `LPStereo.dll` in Plugins. To build with separate cameras instead, run the same command with `LP_DUAL=1` in front of `sh`. That version doesn't need MinGW.

## Add It to the Frame

1. Copy the whole output folder to the Frame. I use `~/Games/LovelyPlanetVR`.
2. Add `LovelyPlanet.exe` from there as a non-Steam game. Set **Start In** to its folder and tick **Include in VR Library**.
3. Force **Proton Experimental (ARM64)** under Compatibility. I set the shortcut's refresh rate to 90 Hz.
4. Paste this line from [LaunchOptions.txt](LaunchOptions.txt) into **Launch Options**.

```text
WINEDLLOVERRIDES=winepulse.drv=d %command% -force-d3d11 -force-gfx-direct -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -adapter 0 -logFile lp-unity.log
```

Launch the shortcut from Steam. Press A or the right trigger to skip the intro. The 1280 × 720 setting is for the desktop window. Each eye gets 1728 × 1728. The GOG build starts with Steamworks disabled.

I leave my shortcut at 90 Hz. To try 120 Hz, close the game and run this on the Frame. Replace 3368253544 with your shortcut ID. Change 120 to 90 to switch back.

```sh
/opt/steamvr/bin/linuxarm64/vrcmd --set-settings-float steam.app.3368253544.preferredRefreshRate 120
```

## Controls

| Frame control | Menu | In a level |
| --- | --- | --- |
| Right controller | Point | Aim |
| Right trigger | Select | Fire once per press or advance the scorecard |
| Left stick | Change selection | Move relative to where you're looking |
| Right stick | | Turn 45° left or right |
| A | Select | Jump or advance the scorecard |
| Left trigger | | Jump |
| B or Menu | Back | Pause or resume |
| Left bumper | Recentre | Recentre |
| X | Options | Restart, or look ahead at the ready screen |
| View | Back | Return to the menu. Press twice during a run |

Point at the island name and press A or the right trigger when the blue dot shows up. I move the selection on the click so the islands stay put while you aim. Move the left stick to switch back to the game's cursor. Move your right hand to get the ray back.

On the options board, click the left or right half of a setting to step it down or up. Click the middle of the resolution to apply it. Point at the “more options” arrow to go down to the music controls. You can point at Resume while paused.

If SteamVR loses the right hand, I hide the gun and hold fire until tracking returns. Squeeze the trigger again to shoot.

## Measurements

I measured 89.93 fps in the menu and 89.89 fps in Village 18 at 90 Hz. SteamVR counted zero reprojected presents in both 300-interval samples. I used scripted controller input with live headset tracking.

At 120 Hz the new renderer took Village 18 from 59.96 to 118.37 fps. That's close, but SteamVR still reprojected 53 of 304 presents. That's why I kept 90 Hz.

See [the Frame notes](docs/STEAM_FRAME.md) for the build commands and eye checks. [How it works](docs/VR_ARCHITECTURE.md) covers the Unity hooks.
