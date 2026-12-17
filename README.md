# Unity Archery – One-Screen Game

A one-screen archery game for Android. Unity 2022.3 LTS (or newer).

## How to play
- Touch/click anywhere and **drag back**, then **release** to fire. The arrow flies in the direction opposite to your drag.
- Longer drag = more power, capped at a maximum (35% of screen height).
- Arrow sticks where it hits. Bullseye = **10**, middle ring = **5**, outer ring = **1**.
- 5 arrows per round, then a result popup shows your score with a **Retry** button.

## Project structure
- `Assets/Scripts/ArcheryGame.cs` – the whole game. It builds the scene at runtime
  (camera, ground, bow, 3-ring target, arrows, UI), so the scene file only needs to exist.
  Arrow flight uses simple custom projectile math (gravity + swept hit test on the target face).
- Shapes are plain sprites; UI uses IMGUI.

## Build
Android, landscape, any Minimum API 22+. File > Build Settings > Android > Build.

## APK
See the **Releases** page of this repo (`archery.apk`).

## AI usage disclosure
I used an AI assistant (Claude) to generate the initial version of `ArcheryGame.cs`
and this README. I set up the project, tested it, configured the Android build and
produced the APK myself.
