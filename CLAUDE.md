# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Team rules

There are 4 developers, and these rules apply to Claude too.

- Everything in English: chat answers, code, comments and commits (`<type>: <summary>`, with types `feat`/`fix`/`refactor`/`perf`/`chore`/`docs`).
- Quest 2 at a stable 72 FPS comes first.
  - Per-frame code must not allocate and must not call `GetComponent`, `Find` or `Camera.main`. Cache references instead.
  - Prefer events over polling in `Update`.
  - State the performance cost of anything that adds meshes, lights, particles or physics.
- VR comfort: never move the camera or XR Origin without user input. Locomotion isn't decided yet, so ask before implementing it. Input comes from controllers only (no hand tracking), through the Input System, never `UnityEngine.Input`.
- Do not hand-edit `.unity`/`.prefab`/`.asset`/`.meta` files, and do not move or rename assets outside the Editor. Describe the Editor steps for the user instead, including which GameObject a script goes on and which references to assign.
- Do not add packages, change project settings or refactor unrelated code without approval.
- Ask before push, merge, rebase, reset, checkout or stash. Work on `feature/<name>` or `fix/<name>` branches. Stop on any merge conflict in a `.unity` or `.prefab` file.
- Never claim code was compiled or tested unless it was. Say what must be checked in the Editor and what must be checked on the headset.

## Project

Vulg'elec is an educational VR game about electrical grids, built on Unity's **VR Template** (XR Interaction Toolkit). It is designed only for VR, on a standalone Meta Quest 2 (Android, IL2CPP, ARM64).

- Unity **6000.3.27f2** (from `ProjectSettings/ProjectVersion.txt`). Always open and build with this exact version.
- URP 17.3, Input System 1.20, XR Interaction Toolkit 3.5.1, OpenXR 1.17.1. XR loader config is in `Assets/XR/`, XRI settings are in `Assets/XRI/`.

## Commands

Use the `unity` CLI. Check options with `unity <cmd> --help` and don't invent flags.

- `unity open .`: opens the project with the correct editor.
- `unity recompile`: recompiles a running editor and reports compile errors. Add `--strict` to fail on warnings. This is the authoritative compile check.
- `unity status`: shows the state of the connected editors.
- Build: the project has no build profile and no build method.
  - An Android/Quest build requires a profile: first `unity build . --create-profile Android`, then `--profile <name>`. Creating a profile adds an asset, so it needs team approval.
  - Only Standalone targets build as-is, for example `unity build . --target StandaloneWindows64 --output-path Builds/Win/Vulg-elec.exe`. That is only useful as a smoke test.
  - `unity build --list-targets` lists the targets and their requirements.
- `unity test . --mode EditMode|PlayMode [--filter <name>]`. There are no project test assemblies (no `.asmdef` outside `Samples/`).
- `dotnet build Vulg-elec.sln` only works after Unity has generated the `.sln`/`.csproj` files, which are gitignored. Treat it as a quick check, not as the reference.

## Code and CodeGraph

- Project code goes in `Assets/Scripts/<Domain>/`, namespace `VulgElec.<Domain>`, default `Assembly-CSharp`. On `main`, this folder doesn't exist yet.
- Conventions:
  - One class per file, named after the class. Private fields are camelCase without an underscore.
  - Inspector fields are `[SerializeField] private`, with `[Header]`/`[Tooltip]`/`[RequireComponent]`.
  - Subscribe to events in `OnEnable` and unsubscribe in `OnDisable`.
  - Keep scripts small. Don't add DI frameworks, generic managers or service locators.
- Everything else in C# is template or sample code, which you must not modify: `Assets/VRTemplateAssets/` (`Unity.VRTemplate`, `m_` style that you should not copy), `Assets/Samples/XR Interaction Toolkit/3.5.1/` and `Assets/TextMesh Pro/`.
- CodeGraph indexes only the working tree. Without project code, its results are template code only. To read code from another branch, use `git show <branch>:<path>`.
- `SampleScene.unity` is the only scene in Build Settings.
- In XRI 3.x, `XRGrabInteractable` is in `UnityEngine.XR.Interaction.Toolkit.Interactables`.

### Snap placement (branch `feature/snapping-placement`, not merged)

Commit `d1e16e1` adds `Grid/PlacementAnchor`, `Interaction/EnergySource`, `Interaction/EnergySourcePlacementController` and the `SnappingTest.unity` test scene. Behaviour of that code:

- In `Awake`, the controller caches the anchors under `anchorsRoot` whose `allowPlacement` is true at that moment.
- On grab, it releases the occupied anchor.
- On release, it snaps to the nearest free anchor within `snapRadius`, or reverts to the pose it had when grabbed.
- If `EnergySource.canSnapToAnchor` is false, a release does nothing.
- `SnapRotation` is a world-space rotation that ignores the anchor's own rotation.

## Git hygiene

- Unity rewrites certain files on open, such as the `.png.meta` files under `Samples/` and `VRTemplateAssets/`, and `ProjectSettings/Packages/*/Settings.json`. Don't commit those changes unless they are intended.
- Local tooling files (`.codegraph/`, `.mcp.json`, `.vscode/mcp.json`, `.claude/`) are not gitignored. Stage files by name, not with `git add -A`.
