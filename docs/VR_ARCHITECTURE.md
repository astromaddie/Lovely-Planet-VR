# How I Hooked Up SteamVR

The GOG player is 32-bit Unity 4.5.3f3. I followed the OpenVR path from my Drunken Robot Pornography mod. Most of Lovely Planet lives in `Assembly-UnityScript.dll`. I use Mono.Cecil on a copy and start `FrameVR` from `GameManagerScript.Awake`. The original installation stays flat.

## A Frame

The first input query or update calls `Poll`. I use Unity's frame number to share one OpenVR pose sample across scripts and both eyes. Recentre takes the position and horizontal heading of the next valid headset pose. The bridge uses seated space for the right hand too.

The original character controller is two units tall, so I used one unit per metre. Each eye gets its own eye-to-head transform and projection from SteamVR. Unity converts the depth range. I reverse the vertical texture bounds for D3D11.

I use `-force-gfx-direct` so the render calls and submission run in order. I check the native texture pointers on each pair because Unity can replace them during startup. I pass the textures to OpenVR and call `PostPresentHandoff`. Unity still runs its own simulation and fixed updates.

## Drawing Both Eyes Together

Unity used to draw the world for the desktop before I drew it again for each eye. In the menu and levels I clear the desktop cameras' layer masks in LateUpdate. I restore them at the end of the frame and mirror a crop of the left eye to the window. That keeps Camera.main available to the game.

I adapted the instanced renderer from my Drunken Robot Pornography mod. Unity loads some vertex shaders before the first script starts. My local d3d11.dll forwards device creation to Proton's copy and lets LPStereo save the bytecode on those shaders. I cache a second version on each shader the first time I need it.

I put the camera halfway between the eyes. I widen its frustum enough to include both eyes at the near plane. Unity culls once for the world and once for the foreground. Each draw has two instances. The vertex shader uses the instance ID to apply the eye offset and projection. A clip distance keeps triangles from crossing the middle of the texture.

The target is 3456 × 1728. I send SteamVR the left and right halves directly. I still use separate cameras for the intro and fly views. If I can't convert a draw, I render that pair again with separate cameras and stay on that path. I log the switch in lp-unity.log.

I also batch the fixed scenery around the islands. I leave animated pieces alone. The grass used to look up Camera.main once per blade per update. Now I turn the blades together when the camera moves.

## What Goes Where

| Game object | VR treatment |
| --- | --- |
| World and weather | Two views from the game's camera anchor. The original scripts still update the planet and weather once. |
| Main menu | The level islands stay in the world. I keep the heading and let the headset supply the pitch. I move the options board farther away while drawing it. |
| Intro and fly cameras | Follow the game's camera path with tracking added. The intro also uses Unity's GUI layer. |
| Scorecard and transitions | Draw the game's layer 12 after clearing depth. Camera children follow the middle of the view with roll removed. |
| Timer | I use the same start time as the game's result calculation. The text sits 1.55 m forward and 0.56 m up from the centre of the view. |
| Gun | The right aim pose overrides the camera parent. I scale the model to 18% and use the same scale for the original 2.25-unit shot offset. |

## Input

I replace the game's button queries and feed the left stick to the original motor where it takes the movement vector. Headset yaw and snap turn set the direction. Each flick turns 45°. The stick has to come back through neutral before another turn. Pausing stops game time and audio. I skip the motor while time is stopped because it divides displacement by the frame interval.

`Gun.pullTrigger` reads its transform once for the spawn and again for the velocity. I set the transform before the first read. The game still picks a pooled bullet and assigns its velocity. I log the first shot after that assignment. The [device results](STEAM_FRAME.md#frame-checks-on-2026-12-14) include the distance and direction checks.

## Menu Pointing

I kept the aim pose and stick handoff from my AaAaAA mod. Here the menu lives in the scene. I test the ray against each active island label in the current menu and against the individual rotated rows on the options board. The hit test includes the same offset I use to draw the board. The nearest hit wins.

Hovering only lights the dot. Moving the selection would scroll the camera or the board under your hand. On a click I call the game's cursorMoveBy before it reads the trigger. For options I pass the selected index by reference at the start of Update so the game handles its own toggles and exit confirmation.

I test the ready and result prompts relative to the camera's centre pose. The card itself advances. Pause is part of the mod, so I added a Resume target. The beam and disc use the same world coordinates in both eyes. I hide them during play.
