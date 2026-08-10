# Jurassic Tower Defense — Unity Port

This folder contains a Unity port of the Godot prototype in the parent folder. It uses only Unity primitives and has no external art or package dependencies.

## Open and run

1. In Unity Hub, choose **Add project from disk** and select this `UnityProject` folder.
2. Open it with Unity **2022.3 LTS or newer**. If Unity asks to upgrade the project, accept.
3. Open `Assets/Main.unity` and press **Play**.

The game bootstraps itself at runtime, so the intentionally empty scene is expected.

## Controls

- Click inside the green map to place towers.
- Press **R** to restart.
- Press **Esc** to quit a build (it has no effect on stopping Play Mode in the editor).

The Unity version preserves the original wave size, spawn timing, movement speed, tower range, damage, health, target locking, base attacks, currency rewards, and procedural presentation.
