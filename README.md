# Interactive Engine Audio Sandbox (Unity + FMOD)

A playable spaceship prototype where player input drives engine sound in real time. A C# controller turns throttle into **RPM** and **Load** values and streams them to FMOD, which blends engine layers, bends pitch, and fades in mechanical strain as the ship accelerates.

**▶ Play it in the browser:** [deniztugluaudio.com/demo](https://deniztugluaudio.com/demo/) (hold **W** to accelerate, **← / →** to switch ships, scroll to zoom, headphones recommended)

![Spaceship audio sandbox in action](https://deniztugluaudio.com/wp-content/uploads/2026/01/trimmedGifForWeb-ezgif.com-video-to-gif-converter.gif)

## Signal flow

```
Player input (throttle) → SpaceshipController.cs → Engine_RPM + Engine_Load → FMOD event → layered engine sound
```

## How it works

**C# controller** — [`Assets/Scripts/SpaceshipController.cs`](Assets/Scripts/SpaceshipController.cs)

- Maps throttle input to a target RPM between `idleRPM` and `maxRPM`.
- Smooths RPM with `Mathf.SmoothDamp`, using separate spool-up (`timeToReachMax`) and spool-down (`timeToDropToIdle`) times, so engines rev and settle believably.
- Derives **Load** from how fast RPM is rising compared with the ship's maximum expected acceleration (0–1), so hard acceleration reads as strain.
- Sends both values to FMOD every frame with `setParameterByName`, and keeps the event's 3D position in sync with the ship.
- All tuning values are exposed in the Inspector, so one script can power different ships: a heavy transport that revs slowly, or a fighter that responds instantly.

**FMOD event** — [`TechDemoFMOD/`](TechDemoFMOD/)

- **RPM** drives pitch (AutoPitch) and crossfades between idle, mid, and high recordings without audible seams.
- **Load** fades in layers of mechanical strain and exhaust rumble when the ship accelerates hard.
- Swapping the source recordings creates a new ship profile while the mixing logic stays the same.

## Mobile

The same page runs on phones, with touch controls that feed the same RPM and Load code as the keyboard.

- **Controls:** hold the throttle to accelerate, drag to orbit the ship, pinch to zoom. The engine fades with distance as you zoom out. On-screen buttons switch ships.
- **Layout:** the HUD and camera refit for portrait and landscape ([`PhoneLayout.cs`](Assets/Scripts/PhoneLayout.cs)). Touch controls only appear on touch devices ([`TouchControls.cs`](Assets/Scripts/TouchControls.cs)).
- **Memory:** phones can't read desktop texture formats, so the first version unpacked every texture to full size, about 1.3 GB in total. The build now has a second data file with smaller ASTC textures, and unused effect images are gone. That brings textures down to about 40 MB on a phone.
- **Sound:** mobile browsers block audio until the first touch, so the page starts it on a tap and starts it again after a call or an app switch.

**Build** menu in Unity: *Web for GitHub Pages* makes the release build, which goes on the `gh-pages` branch, and *Web for local testing* makes an uncompressed one. Both contain the desktop and phone versions ([`WebBuild.cs`](Assets/Editor/WebBuild.cs)).

## Opening the project

- Unity **6000.3.0f1** (Unity 6) with the FMOD for Unity integration (included under `Assets/Plugins/FMOD`).
- The FMOD Studio project lives in `TechDemoFMOD/`; built banks are in `Assets/StreamingAssets/`.
- Open `Assets/Scenes/Main.unity` and press Play.

## Credits

- Design, programming, implementation and sound design: **Deniz Tuglu**
- Shaders and UI: Onur Şahin Şentürk
- 360° skybox image: José Francisco
- Spaceship models: [Niko-3D-Models](https://niko-3d-models.itch.io/free-sc-fi-spaceships-pack)

## License

My code in this repository is MIT licensed (see [LICENSE](LICENSE)). Third-party assets keep their own licenses: the FMOD for Unity integration, TextMesh Pro, the spaceship models, the skybox image, and the shaders/UI credited above.

---

More of my work: [deniztugluaudio.com](https://deniztugluaudio.com) · [LinkedIn](https://www.linkedin.com/in/deniz-tuglu/)
