# How I Hooked Up SteamVR

The GOG player is 32-bit Unity 4.5.3f3. I followed the OpenVR path from my Drunken Robot Pornography mod. Most of Lovely Planet lives in `Assembly-UnityScript.dll`. I use Mono.Cecil on a copy and start `FrameVR` from `GameManagerScript.Awake`. The original installation stays flat.

## A Frame

The first input query or update calls `Poll`. I use Unity's frame number to share one OpenVR pose sample across scripts and both eyes. Recentre takes the position and horizontal heading of the next valid headset pose. The bridge uses seated space for the right hand too.

At the end of the frame I draw twice with a separate camera. The original character controller is two units tall, so I used one unit per metre. Each eye gets its own eye-to-head transform and projection from SteamVR. Unity converts the depth range. I reverse the vertical texture bounds for D3D11.

I use `-force-gfx-direct` so the render calls and submission run in order. I check the native texture pointers on each pair because Unity can replace them during startup. I pass the textures to OpenVR and call `PostPresentHandoff`. Unity still runs its own simulation and fixed updates.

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

I replace the game's button queries and feed the left stick to the original motor where it takes the movement vector. Headset yaw and snap turn set the direction. The stick has to come back through neutral before another turn. Pausing stops game time and audio. I skip the motor while time is stopped because it divides displacement by the frame interval.

`Gun.pullTrigger` reads its transform once for the spawn and again for the velocity. I set the transform before the first read. The game still picks a pooled bullet and assigns its velocity. I log the first shot after that assignment. The [device results](STEAM_FRAME.md#frame-checks-on-2026-12-14) include the distance and direction checks.
