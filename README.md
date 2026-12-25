# The Hunted

A first-person psychological survival horror game set in an abandoned hospital. Restore power, recover an access card and get through the emergency exit while The Patient tracks your movements.

![The Hunted title screen](Docs/Screenshots/The-Hunted-Menu.png)

[Project documentation in Macedonian (PDF)](Docs/The%20Hunted.pdf) · [Hospital scene](Assets/Scenes/Hospital.unity) · [Gameplay screenshots](Docs/Screenshots)

## Project overview

| Component | Details |
| --- | --- |
| Engine | Unity 6, 6000.6.0f1 |
| Language | C# |
| Rendering and input | Universal Render Pipeline and Unity Input System |
| Enemy AI | Finite state machine, line-of-sight checks, simulated hearing and NavMesh navigation |
| Main scene | [Assets/Scenes/Hospital.unity](Assets/Scenes/Hospital.unity) |
| Packages | [Manifest](Packages/manifest.json) |

**This public repository is for source review.** It includes the gameplay scripts, editor tools, scene layout, selected Unity settings and documentation. The full project uses third-party hospital models, a Tripo character and Mixamo animations. The original models, textures, animations, prefabs, baked navigation data and audio files are excluded. Opening the scene without those dependencies will show missing references. This checkout cannot be played as a standalone game.

## Source code

[All scripts](Assets/Scripts) · [The Patient](Assets/Scripts/EnemyAI/ThePatient) · [Player](Assets/Scripts/Player) · [Editor tools](Assets/Scripts/Editor)

## How The Patient makes decisions

The Patient patrols the hospital until it sees the player or hears a disturbance. A visible player takes priority over an ordinary noise. When the player slips around a corner, the enemy searches the last position it saw. A thrown bottle can draw it toward the impact point.

The hearing model works with position and range events even when audio playback is disabled. Sprinting produces a footstep event with a 12 m radius. A closed door reduces that range to 6.6 m.

| Main scripts | Responsibility |
| --- | --- |
| [PatientBrain](Assets/Scripts/EnemyAI/ThePatient/PatientBrain.cs) | State transitions, vision, pursuit and navigation |
| [PatientHearing](Assets/Scripts/EnemyAI/ThePatient/PatientHearing.cs) and [NoiseBus](Assets/Scripts/Audio/NoiseBus.cs) | Sound events, obstruction and investigation targets |
| [HospitalWalker](Assets/Scripts/Player/HospitalWalker.cs) and [StaminaFeedback](Assets/Scripts/Player/StaminaFeedback.cs) | First-person movement, exhaustion and camera feedback |
| [DistractionHands](Assets/Scripts/Interaction/DistractionHands.cs) and [NoiseProp](Assets/Scripts/Interaction/NoiseProp.cs) | Interaction, throwing and impacts |
| [PowerManager](Assets/Scripts/Managers/PowerManager.cs) and [EscapeTarget](Assets/Scripts/Interaction/EscapeTarget.cs) | Key items, electrical puzzle and escape conditions |
| [WardDoor](Assets/Scripts/Interaction/WardDoor.cs) and [WardLighting](Assets/Scripts/Managers/WardLighting.cs) | Doors, locks and emergency lighting |
| [HospitalMenu](Assets/Scripts/UI/HospitalMenu.cs) and [PatientEnding](Assets/Scripts/EnemyAI/ThePatient/PatientEnding.cs) | Start menu, capture, victory and restart |

## Gameplay

| Emergency lighting | The Patient in pursuit |
| --- | --- |
| ![Emergency corridor](Docs/Screenshots/Progression-dark.png) | ![The Patient](Docs/Screenshots/Patient-detection.png) |
| **Starting the generator** | **Emergency exit** |
| ![Generator](Docs/Screenshots/Stamina-Generator.png) | ![Exit at Reception](Docs/Screenshots/Reception-Exit.png) |

In the full game, open the Hospital scene and select **Start Game**. Find the maintenance key and fuse in either order. Install the fuse, activate the breaker, then hold E for four seconds to start the generator. The resulting noise can attract The Patient. Retrieve the card from Security and survive the five seconds it takes for the exit to open.

## Controls

| Input | Action |
| --- | --- |
| WASD / mouse | Move / look |
| Left Shift / Left Ctrl | Sprint / crouch |
| E / hold E | Interact / start the generator |
| Left / right mouse button | Throw / drop quietly |
| F | Toggle flashlight |

## Play Mode observations

In a controlled chase, the player ran at 6.5 m/s against The Patient at 5 m/s. After exhaustion the player slowed to 3.5 m/s and the enemy closed the gap. In a separate test, a sprint from rest lasted 7.45 seconds. Full recovery took 12 seconds including a two-second delay. The [report](Docs/The%20Hunted.pdf) describes the test setup and limitations.
