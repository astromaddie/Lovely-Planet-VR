# How I Hooked Up SteamVR

The GOG player is 32-bit Unity 4.5.3f3. I followed the OpenVR path from my Drunken Robot Pornography mod. Most of Lovely Planet lives in `Assembly-UnityScript.dll`. I use Mono.Cecil on a copy and start `FrameVR` from `GameManagerScript.Awake`. The original installation stays flat.

## A Frame

The first input query or update calls `Poll`. I use Unity's frame number to share one OpenVR pose sample across scripts and both eyes. Recentre takes the position and horizontal heading of the next valid headset pose. The bridge uses seated space for the right hand too.

The original character controller is two units tall, so I used one unit per metre. Each eye gets its own eye-to-head transform and projection from SteamVR. Unity converts the depth range. I reverse the vertical texture bounds for D3D11.

I use `-force-gfx-direct` so the render calls and submission run in order. I check the native texture pointers on each pair because Unity can replace them during startup. I pass the textures to OpenVR and call `PostPresentHandoff`. Unity still runs its own simulation and fixed updates.

The levels use the game's 10 ms physics step. I found no rigidbodies or character controllers in the main menu. Its islands animate in Update, so I let Unity run the empty physics step every 100 ms there. I restore the saved step as soon as the next scene loads.

On a reset I skip writes to the scale of snow tiles and friendly characters if all three components already match. Unity's Vector3 equality has a tolerance, so I compare each float directly. That keeps the small changes when a tile sinks.

I also changed how the VR copy loads sound effects. The game keeps short Vorbis clips compressed in memory. I measured about 3.8 ms inside AudioSource.Play on each shot. In [preload.py](../preload.py) I change the load flag on 35 clips in the staged assets. Unity decodes them at load time. The audio data stays the same and the music still streams.

## Drawing Both Eyes Together

Unity used to draw the world for the desktop before I drew it again for each eye. In the menu and levels I clear the desktop cameras' layer masks in LateUpdate. I restore them at the end of the frame and mirror a crop of the left eye to the window. That keeps Camera.main available to the game.

SteamVR gets both eyes before Unity presents the desktop window. I give Unity two queued frames so it can reach the next pose wait without polling the previous GPU query. In [mirror.h](../stereo/mirror.h) I catch the window Unity creates for the D3D11 device. I skip every other ordinary unsynchronised Present after a successful instanced pair. At 120 Hz that gives me a 60 Hz mirror. The intro and the separate-camera fallback keep their normal presents. If DXGI doesn't expose the interfaces I know, I leave the window alone.

I adapted the instanced renderer from my Drunken Robot Pornography mod. Unity loads some vertex shaders before the first script starts. My local d3d11.dll forwards device creation to Proton's copy and lets LPStereo save the bytecode on those shaders. I cache a second version on each shader the first time I need it.

I put the camera halfway between the eyes. I widen its frustum enough to include both eyes at the near plane. Unity culls once for the world and once for the foreground. Each draw has two instances. The vertex shader uses the instance ID to apply the eye offset and projection. A clip distance keeps triangles from crossing the middle of the texture.

The target is 3456 × 1728. I send SteamVR the left and right halves directly. I still use separate cameras for the intro and fly views. If I can't convert a draw, I render that pair again with separate cameras and stay on that path. I log the switch in lp-unity.log.

I batch the fixed scenery around the islands. In a level I only batch meshes under Architecture if all their materials use Self-Illumin/Diffuse. I skip anything with a script, animation or rigidbody on it or a parent. That leaves the sky and moving pieces alone. The grass used to look up Camera.main once per blade per update. Now I turn the blades together when the camera moves.

## What Goes Where

| Game object | VR treatment |
| --- | --- |
| World and weather | Two views from the game's camera anchor. The original scripts still update the planet and weather once. |
| Main menu | The level islands stay in the world. I keep the heading and let the headset supply the pitch. I move the options board farther away while drawing it. |
| Intro and fly cameras | Follow the game's camera path with tracking added. The intro also uses Unity's GUI layer. |
| Scorecard and transitions | Draw the game's layer 12 after clearing depth. Camera children follow the middle of the view with roll removed. |
| Timer | I use the same start time as the game's result calculation. The text sits 1.55 m forward and 0.56 m up from the centre of the view. |
| Gun | I put the grip at the right controller's aim pose and keep the model at 30% scale. |
| Arms | I move the shoulder ends of the blue sticks. Both hands stay on the gun. |

## Arms

I found both sticks in `Gun/sunshineGun/arms`. It's one ordinary mesh with 513 vertices and no bones. The yellow hands share a separate mesh called `hands` under the same parent. I measured each hand's centre in that mesh and use its transform to find the two ends on the gun.

The left elbow is baked into the model. I use the straight right stick twice in [a private copy of the mesh](../Arms.cs). Its vertices run from 193 through 361 in the GOG build. I leave the last eight vertices alone. They're two little quads on the gun.

I put the shoulders 42 cm apart, 24 cm below the middle of the eyes and 6 cm back. They follow the head position and yaw. I keep the last heading when I'm looking straight up or down. I update the mesh once after placing the gun, before I draw either eye.

Each stick has eleven rings. I keep their shape and move them along the line to the hand. If the line comes within 17 cm of the middle of the eyes, I bow the middle of the stick away from my head. Below 1 mm I tuck the whole stick inside the hand. Losing tracking hides the arms with the rest of the gun. Only the drawing changes.

## Input

I replace the game's button queries and feed the left stick to the original motor where it takes the movement vector. Headset yaw and snap turn set the direction. Each flick turns 90°. Lovely Planet has lots of sharp corners. The stick has to come back through neutral before another turn. Pausing stops game time and audio. I skip the motor while time is stopped because it divides displacement by the frame interval.

## Shot Clearance

I used to move the gun away from the player to give the shot room. At hip height that left it floating out in front of me. Now `SetGun` puts it in my hand for both eyes and when I pull the trigger. The game's 2.25-unit shot offset puts the tip 0.675 m along the aim line at this scale.

The game checks the `bullet` tag in `CharacterMotor.OnControllerColliderHit` and `FPSInputController.OnCollisionEnter`. Both call `LevelManagerScript.restartAfterFailure(codBullet)`. If `attemptRefund` recognises my shot, I get `ACH_HARAKIRI` too. `Bullet.OnCollisionEnter` handles the impact and returns the bullet to the pool.

I measured a height of 2 and a radius of 0.4 on the player controller on layer 14. It collides with bullets on layer 9. After `Gun.pullTrigger` scales the pooled bullet, its box has half extents of (0.2398, 0.2277, 0.141).

The 2.25 offset starts at the animated gun, so the actual gap changes as I run. I used the full offset for the limit. That gives me 2.25 − 0.4 − 0.141 = 1.709 units along the shot. At camera height the bottom of the box would be 0.0794 units above the centre of the top cap. That puts the nearest corner of its side profile about 1.7105 units from the capsule. I rounded up to 1.711.

In `Aim` I project the live capsule's centre line onto the aim direction. I keep the rounded change between the two ends as I aim through horizontal. That adds up to 1 cm to the gap. `Reach` gives `Gun.pullTrigger` the distance to the first point where the back of the box clears that limit. If the tip's already clear, I use it as is.

When there's a gap I draw the cube at the tip first. I ease it towards the moving shot over four frames. I count frames because one slow update could skip the whole thing. I use a spare renderer with the shot's mesh and material while drawing both eyes. I restore the game's renderer right afterwards. Each shot keeps its own starting point, even if I move my hand or fire again.

The rigidbody stays where the game put it. The game sets the velocity and handles every hit, including [catching my own shot in a fall](STEAM_FRAME.md#shot-clearance). Enemy shots never go through `Gun.pullTrigger`.

## Menu and View

I use Menu to toggle pause. B only goes back in menus. On the pause screen, Back resumes the game. The scorecard's Main Menu link sends Back directly.

I time View with Unity's real time so it still works while the game clock's stopped. A short press sends Back on release. At one second I recentre and send an 80 ms pulse at 0.6 amplitude to each hand. I drop the pending tap if SteamVR loses focus or the View action goes inactive. The bridge waits for a release before it'll accept another press.

I kept the game's double press because the pause screen only offers Resume. During a run, `FPSInputController.Update` asks `Gun.backButtonPressed` before it calls `LevelManagerScript.toMainMenu`. The first tap sets the timer to 6. It counts down by 4 per second and the second tap has to land above 1. That gives you about 1.25 seconds. On the ready and result screens the game goes straight back.

## Menu Pointing

I kept the aim pose and stick handoff from my AaAaAA mod. Here the menu lives in the scene. I test the ray against each active island label in the current menu and against the individual rotated rows on the options board. The hit test includes the same offset I use to draw the board. The nearest hit wins.

Hovering only lights the dot. Moving the selection would scroll the camera or the board under your hand. On a click I call the game's cursorMoveBy before it reads the trigger. For options I pass the selected index by reference at the start of Update so the game handles its own toggles and exit confirmation.

I test the ready and result prompts relative to the camera's centre pose. The card itself advances. Pause is part of the mod, so I added a Resume target. The beam and disc use the same world coordinates in both eyes. I hide them during play.
