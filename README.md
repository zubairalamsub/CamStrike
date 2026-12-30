# CamStrike: camera laser tag for Android

Two players, two Android phones on the same Wi-Fi or hotspot. You look through the phone camera, put the crosshair on the other player and pull the trigger. The phone finds people in the picture with an on-device AI model (YOLO). A shot that lands inside a person box is a hit, and the top 20% of the box counts as a headshot.

- **Weapons:** Pistol, Shotgun (8 pellets), Assault rifle (hold to fire), Sniper (3× scope)
- **Damage effects:** sparks and a shockwave where your shots land; cracked glass, a colour jolt and a fading picture when you are hit. In practice, use Pause ▸ Show being hit to see it.
- **Sound options:** master, effects and music volume, mute, hit-marker sound, vibration
- **Match:** 100 HP. First to 10 kills, or most kills after 5 minutes. You respawn 5 s after being hit out.
- **Practice mode:** play solo and shoot at anyone in view, with no damage, to test aim and detection.

## 1. Install Unity

1. Install **Unity Hub** from https://unity.com/download.
2. In Hub, under **Installs**, add **Unity 6 LTS** (6000.0.x) with **Android Build Support**. Tick both **OpenJDK** and **Android SDK & NDK Tools**.
3. In Hub, open **Projects ▸ Add ▸ Add project from disk** and pick the folder you cloned. The first import downloads packages and takes a few minutes.
   - If Package Manager says a version in `Packages/manifest.json` can't be found, open **Window ▸ Package Manager** and install the latest *Netcode for GameObjects* and *Inference Engine* (`com.unity.ai.inference`).

## 2. Add the person-detection model (required for hits)

Put a YOLO model at **`Assets/Resources/Models/yolo.onnx`**. Either of these works:

- **Unity's ready model:** download `yolov8n.onnx` (about 6.4 MB) from https://huggingface.co/unity/inference-engine-yolo/tree/main/models and rename it to `yolo.onnx`. That repo is GPL-3.0 licensed.
- **Export your own:** run `pip install ultralytics`, then `yolo export model=yolo11n.pt format=onnx opset=15`, and rename the result to `yolo.onnx`. Ultralytics models are AGPL-3.0, so check the license before you publish the game.

The game expects a raw YOLOv8/YOLO11 COCO export (output `[1, 84, N]`, no built-in NMS) and uses only class 0 (person). The picture size is read from the model.

The included model runs at 512 × 288, which is about 2.8 times less work than the original 640 × 640 and matches the camera's shape. The original is kept in `Tools/yolo-640.onnx`. To pick another size, run `python Tools/resize_model.py 640 384` (width, height, multiples of 32): bigger sees further, smaller is faster.

## 3. Set up and play in the editor

1. Run **Tools ▸ CamStrike ▸ Setup Project**. It creates `Assets/Scenes/Main.unity`, the 4 weapon assets in `Assets/Resources/Weapons` (edit them to rebalance) and the Android player settings. If Unity asks to restart because of input settings, restart it.
2. Press **Play**. The editor uses your webcam.
3. Choose **Practice alone** and stand in front of the webcam. White corner brackets should frame you, and the crosshair turns red when it's on you.
   - If the outline appears upside-down, tick **Flip Y** on the `PersonDetector` component (on the `CamStrike` object while playing).
4. To test two players without phones, add **Multiplayer Play Mode** (`com.unity.multiplayer.playmode`) from the Package Manager and enable one virtual player. One side clicks **Host game** and the other clicks **Join game**.

## 4. Build and install on the phones

1. Run **Tools ▸ CamStrike ▸ Build Android APK**. It writes `Builds/CamStrike.apk`.
2. On each phone, enable **Developer options ▸ USB debugging**, connect it by USB and run:

```powershell
adb install -r Builds/CamStrike.apk
```

   This file is signed with a test key. To share the game, run `Tools/sign_release.ps1` instead: it signs a copy with your own key as `Builds/CamStrike-release.apk`. A phone that has the test version must uninstall it first.

3. Put both phones on the same Wi-Fi, or turn on one phone's hotspot and connect the other to it.
4. On phone A, tap **Host game**. On phone B, tap **Join game**, and A's game appears in the list.
   - If it doesn't appear, type the IP shown in A's lobby and tap **CONNECT**.
5. Both players tap **Ready**. After a 3-2-1 countdown the match starts.

**Controls:** tap anywhere on the picture, or the big round trigger button, to shoot. Hold to fire the rifle continuously. The ring around the trigger shows how much ammo is left. Weapons are bottom-left. Reload and the scope (sniper only) are next to the trigger. The pause button is top-right.

## How it works

| Part | File |
|---|---|
| Builds the game at start-up, works in any scene | `Assets/Scripts/Core/GameRoot.cs` |
| Rear camera full-screen, zoom, shake, screen ↔ image mapping | `Assets/Scripts/AR/CameraFeed.cs` |
| YOLO person detection (~10×/s, spread over frames, Inference Engine, GPU) | `Assets/Scripts/AR/PersonDetector.cs` |
| Sparks and shockwaves on the person hit | `Assets/Scripts/UI/HitFx.cs` |
| Cracked glass when you are hit | `Assets/Scripts/UI/GlassCrack.cs`, `TakeHit` in `UI/HudUI.cs` |
| Keeps each box on its person between detections | `Assets/Scripts/AR/PersonTracker.cs` |
| Learns how the picture moves with the motion sensor | `Assets/Scripts/AR/CameraMotion.cs` |
| Person outlines and head line | `Assets/Scripts/AR/DetectionOverlay.cs` |
| Crosshair or pellets vs person boxes, head zone | `Assets/Scripts/Combat/HitResolver.cs` |
| Fire rate, ammo, reload, recoil, spread, scope | `Assets/Scripts/Combat/WeaponController.cs` |
| Weapon stats (ScriptableObject) | `Assets/Scripts/Combat/WeaponData.cs` |
| Host/join (Netcode for GameObjects + Unity Transport) | `Assets/Scripts/Net/ConnectionManager.cs` |
| Finds games on the LAN (UDP broadcast, port 47777) | `Assets/Scripts/Net/LanDiscovery.cs` |
| Referee on the host: health, kills, timer, respawn | `Assets/Scripts/Net/MatchManager.cs` |
| Sound playback (20 voices, several takes per sound) | `Assets/Scripts/Audio/AudioManager.cs` |
| Makes every sound file from scratch | `Tools/make_sounds.py` (needs numpy) |
| Lowers gun and detection load if a phone is slow | `Assets/Scripts/Core/Quality.cs` |
| Volumes, mute, vibration (saved) | `Assets/Scripts/Audio/SoundSettings.cs` |
| Screens: menu, join, lobby, HUD, results, settings, loadout | `Assets/Scripts/UI/` |
| Colours, fonts, buttons / drawn icons | `Assets/Scripts/Core/UIFactory.cs`, `Assets/Scripts/UI/Art.cs` |
| 3D weapon models / their animations | `Assets/Scripts/Guns/GunModels.cs`, `Assets/Scripts/Guns/GunView.cs` |
| Measure aim accuracy on a PC with a pretend moving phone | `CamStrikePreview.exe -aim <photo of a person>` (results in the log, `[Aim]`) |
| Record and edit the trailer on a PC | `CamStrikePreview.exe -trailer <folder> -fps 60 -screen-width 1920 -screen-height 1080 -screen-fullscreen 0 -popupwindow`, then `python Tools/make_trailer.py <folder> trailer.mp4` |
| Look at every screen on a PC, without a phone or webcam | `ProjectSetup.BatchPreview`, then `CamStrikePreview.exe -tour <folder>` |

- **Network:** the host phone is the referee. The other phone sends "I fired weapon X, N pellets hit the body, M hit the head". The host checks fire rate and that both players are alive, applies damage and sends back state 5 times a second. Game traffic uses port 7777 (UDP).
- **Aim calibration:** on a new phone the game needs a few seconds of looking around with the camera on before boxes follow fast turns. It then remembers this. The log line `[Motion]` shows what it found.
- **Hit detection:** only the shooter's phone sees its own camera, so it decides whether the crosshair was on a person. With 2 players, the person in view is the opponent. Anyone else in frame would also count, so play away from other people.
- **Your own sounds:** the files in `Assets/Resources/Sounds/` are generated. To use a recording, replace the file with the same name. Sounds with several takes are numbered (`fire_pistol_1.wav`, `fire_pistol_2.wav` …) and any number of takes works. Running `make_sounds.py` again overwrites the generated files.
- **Speed figures:** `adb shell am start -n com.camstrike.game/com.unity3d.player.appui.AppUIGameActivity --ez perf true` writes frame times to the log every 5 seconds (look for `[Perf]`).

## Troubleshooting

- **"No detection model"**: see step 2.
- **The join list stays empty**: some routers block broadcast between devices (client isolation). Type the host IP instead, or use a phone hotspot.
- **"Camera permission denied"**: go to Android **Settings ▸ Apps ▸ CamStrike ▸ Permissions ▸ Camera ▸ Allow**.
- **Low frame rate on older phones**: the game lowers its own load after a few slow seconds. If that is not enough, make the detection picture smaller: `python Tools/resize_model.py 384 224`, then build again.

## Play safely

Play only with people who agreed to play, in an open space, and aim only at the other player. Don't use props that look like real guns.

**Fonts:** Oswald and Inter, both under the SIL Open Font License. The licences are in `Assets/Resources/Fonts/`.

## Licence

CamStrike, two-player camera laser tag. Copyright (C) 2026 Zubair Alam.

This program is free software: you can redistribute it and/or modify it under the terms of the GNU Affero General Public License, version 3, as published by the Free Software Foundation. It comes with no warranty. The full text is in [LICENSE](LICENSE). If you share a changed version, you must share its source under the same licence.

Other people's work in this repository is listed in [THIRD-PARTY.md](THIRD-PARTY.md). The code, graphics and sounds were made with the help of an AI assistant.
