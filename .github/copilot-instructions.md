# Project context

Educational VR game about electrical grids (science outreach).
Engine: Unity 6000.3.27f2, C#, URP. Target: Meta Quest 2, standalone Android build (IL2CPP, ARM64).
VR-only: no flat-screen/desktop fallback to design for.
Team of 4. Only one developer uses Rider; do not add IDE-specific files to the repo.

Gameplay loop, 3 phases:
1. Bedroom (intro, player discovers the topic)
2. Miniature city model (table-top, player manipulates the grid)
3. First-person city POV (player sees the consequences at human scale)

# Packages (do not add or replace any without asking)

- OpenXR (no Meta XR SDK unless explicitly decided)
- XR Interaction Toolkit (3.x, from the VR template)
- Input System (new). Never use UnityEngine.Input or the legacy Input Manager.
- XR Hands (only if hand tracking is enabled)
- TextMeshPro for all text
Use only APIs that exist in these versions. If unsure whether an API exists or is obsolete, say so instead of guessing.

# Language

- ALL output in English: chat answers, code, comments, commit messages, branch names.

# Top priority: performance (Quest 2, zero lag)

Target: stable 72 FPS (90 only if decided later). A dropped frame is a bug.
- No allocations in Update/FixedUpdate/LateUpdate: no LINQ, no string concatenation, no `new` collections, no boxing, no lambdas capturing variables, no `foreach` over non-array collections where it allocates.
- Never call GetComponent, Find, FindObjectOfType, Camera.main or SendMessage in per-frame code. Cache in Awake/Start or use [SerializeField] references.
- Prefer events/callbacks over polling in Update. Disable scripts that have nothing to do.
- Avoid per-frame coroutines that allocate; use pooling for spawned objects (Instantiate/Destroy at runtime is discouraged).
- Rendering: URP, prefer baked lighting, minimal realtime lights/shadows, SRP Batcher compatible shaders, GPU instancing or static batching for repeated geometry (the city model), no heavy post-processing, no transparency overdraw, no per-frame materials instantiation (use sharedMaterial / MaterialPropertyBlock).
- Keep draw calls, triangle counts and texture sizes mobile-appropriate. Mention the performance cost of any suggestion that adds meshes, lights, particles or physics.
- Physics: simple colliders, no MeshCollider on dynamic objects, avoid per-frame raycasts without LayerMask, use NonAlloc variants.
- Never suggest Debug.Log in hot paths.

# VR comfort

- Never move or rotate the camera/XR Origin without user input. No forced acceleration, no screen shake, no fullscreen flashing effects.
- Locomotion decisions: <TO BE FILLED: teleport / continuous / snap turn / vignette>.
- UI is world-space, readable at 1-2 m, never attached rigidly to the head.

# Code conventions

- One class per file, file name = class name, PascalCase for types/methods, camelCase for private fields (no underscore prefix), `[SerializeField] private` for Inspector fields.
- Prefer explicit serialized references over runtime lookups.
- Use `OnEnable`/`OnDisable` to subscribe/unsubscribe events symmetrically.
- Keep scripts small with one responsibility. No premature abstraction: no dependency injection frameworks, no generic managers or service locators unless asked.
- Use `[RequireComponent]`, `[Tooltip]` and `[Header]` for Inspector clarity.
- Place scripts in `Assets/Scripts/<Domain>/` (e.g. Core, Interaction, Grid, UI, Phases). Create this folder if missing; do not put scripts in the template folders (XR, XRI, VRTemplateAssets, Samples).
- Do not modify files inside `Assets/Samples`, `Assets/XRI`, `Assets/XR`, `Assets/VRTemplateAssets`, or `Packages/` unless explicitly asked.

# Unity-specific rules

- Do NOT edit .unity, .prefab, .asset or .meta files by hand or generate them as text. Scene/prefab/Inspector changes must be described as step-by-step editor instructions for the user.
- Never delete or rename assets or move files outside the Unity Editor (it would break .meta GUIDs and references).
- When adding a script that needs Inspector setup, always state: which GameObject to attach it to, and which references to assign.
- Remember that Copilot cannot see the scene, hierarchy, prefabs or Inspector values: ask the user to describe them when relevant.

# Workflow with the agent

- Work in small steps. Before modifying code, state which files will be changed and why, and wait for approval when more than one file is affected.
- Show a diff-style summary after every change. Never claim code was compiled or tested unless it actually was; list what the user must verify in the Editor or on the headset.
- Distinguish what can be validated in the Editor from what requires testing on Quest 2.
- Do not add packages, change project settings, change architecture or refactor unrelated code without explaining benefit, cost and risk and getting approval.

# Git rules

- Allowed without asking: git status, git diff, git log, git add of files related to the current task, creating a local commit with a clear message.
- Commit message format: `<type>: <short imperative summary>` (feat, fix, refactor, perf, chore, docs). One logical change per commit.
- ALWAYS ask for explicit confirmation before: git push, merge, rebase, reset, checkout of another branch, stash, force operations, deleting branches.
- Never commit directly to `main`. Work on a feature branch named `feature/<short-name>` or `fix/<short-name>`.
- Never commit: Library/, Temp/, Obj/, Logs/, UserSettings/, .idea/, build outputs.
- Never resolve a merge conflict in a .unity or .prefab file automatically: stop and tell the user.
- Scenes and prefabs are shared by 4 people: warn the user before suggesting any change that requires editing a scene.

# Current project state

- Base: Unity VR template (URP, OpenXR, XRI), unmodified apart from what is listed below.
- Done: <TO BE FILLED>
- In progress: <TO BE FILLED>
- Planned: bedroom scene, city model scene, city POV scene, grid simulation, educational UI.
