# First Day Nuthatcher Observation Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task in the current session. The user previously asked for direct editing in the project. Steps use checkbox (`- [x]`) syntax for tracking.

**Goal:** Build Day 1 of the nuthatcher observation loop and create the reusable low-poly nuthatcher reveal asset.

**Architecture:** Keep the existing Lab and Forest scenes. A persistent `DayOneFlowController` owns the 24-hour clock, encounter schedule, inventory, installed devices, and guaranteed playback state across scene changes. Scene-local panels and clickables call that controller. The supplied MP3 provides the bird call; the clear Blender/FBX bird is an asset for a future cure reveal, while Day 1 uses a separate blurred proxy.

**Tech Stack:** Unity 6000.6.8f1, C#, URP, Input System, Blender, Unity FBX importer, supplied MP3 audio.

**Spec:** `docs/superpowers/specs/2026-12-02-first-day-nuthatcher-observation-design.md`

## Global Constraints

- Use only the existing two game scenes: `Assets/Scenes/Game/Lab.unity` and `Assets/Scenes/Game/Forest.unity`.
- Keep arrow-key movement and click-only mouse interaction; do not add mouse look or Unity packages.
- Advance game time by 20 game minutes per 2 real minutes (6 real seconds per game minute), display `HH:mm`, and carry time through scene changes.
- Show the live `HH:mm` clock at the upper-right of both the computer interface and Forest HUD.
- Use the exact field note `09:00-13:00 사이, 나무 사이에 출몰. 움직임이 특이함.` and add `포획 가능 여부: 불가` for Day 1.
- Schedule calls every 20–40 game minutes and blurred flybys every 30–40 game minutes, only from 09:00 through 13:00.
- Use the supplied `동고비.mp3` recording at `Assets/Resources/WildlifeSlice/NuthatcherCall.mp3`.
- Use a bundled SIL Open Font License Korean font for all in-game text; do not rely on OS-installed fonts for Hangul glyphs.
- Keep the clear nuthatcher FBX out of Day 1 gameplay; use it only as a later reveal asset.
- Player-selected tree placement must not affect the guaranteed recorded playback.
- Preserve the existing uncommitted `Assets/Materials/WildlifeSlice/Office_*.mat` changes; do not stage or commit them.
- Do not add or run automated tests unless the user asks. Unity scene generation/import is part of implementation; the user can inspect Play Mode.

## Review Focus

- Scene transitions must preserve game time, flyby-seen state, inventory, installations, and playback eligibility; verify state ownership and persistence in the controller.
- Encounter timers must not emit events before 09:00 or at/after 13:00; keep the active-window predicate in one named method.
- Invalid placements (no selected item or a non-tree click) must not consume an inventory item; validate before mutating flow state.
- Playback must remain unavailable until both devices are installed and must not depend on their tree positions.
- Device installations must be visible on the chosen trees; invalid placements leave inventory intact.
- The FBX must import at usable scale/orientation, while no reference to its clear model is added to the Day 1 Forest scene.
- All Korean UI strings must render Hangul with the bundled font on a machine without Korean system fonts.

---

### Task 1: Persistent Day 1 flow and clock

**Files:**
- Create: `Assets/Scripts/WildlifeSlice/DayOneFlowController.cs`
- Create: `Assets/Scripts/WildlifeSlice/DayOneFlowController.cs.meta`
- Modify: `Assets/Scripts/WildlifeSlice/ObservationClock.cs`

**Interfaces:**
- `DayOneFlowController.Instance` is the single persistent service.
- `DayOneFlowController.MinuteOfDay` returns the current minute in the 24-hour day; initialize Day 1 at 09:00 and advance using unscaled elapsed time at six real seconds per game minute.
- `DayOneFlowController.TotalGameMinutes` returns a non-wrapping elapsed game-minute count for random deadlines.
- `DayOneFlowController.TimeText` returns `HH:mm`.
- Expose `HasSeenFlyby`, `HasCamera`, `HasRecorder`, `CameraInstalled`, `RecorderInstalled`, and `CanPlayRecording` as read-only state.
- Expose `event Action BirdCallDue`, `event Action BlurredFlybyDue`, `event Action StateChanged`, and `event Action FirstFlybySeen` for scene components and UI.
- Add `MarkFlybySeen()`, `TakeDevice(FieldDevice device)`, `SelectDevice(FieldDevice device)`, `TryInstallSelectedDevice(string treeId, out FieldDevice installedDevice)`, `TryGetInstalledDevice(string treeId, out FieldDevice installedDevice)`, `ClearSelectedDevice()`, `LoadScene(string sceneName)`, and `MarkPlaybackCompleted()` methods. Installation succeeds only when a device is selected and `treeId` is valid; it consumes that item and records the stable tree ID, so the mount can be recreated after scene reload.
- Expose `PlaybackCompleted` as read-only Day 1 completion state.
- Define `FieldDevice` with `Camera` and `AudioRecorder` values.
- `ObservationClock.Register(Text)` becomes a display binding to the persistent service; it shows `TimeText` and places the clock at the upper-right of the computer overlay.

- [x] **Step 1: Create the persistent flow state and time source**

Create the singleton once at runtime, persist it with `DontDestroyOnLoad`, initialize at minute 540, and expose the exact read-only properties and events above. Advance using `Time.unscaledDeltaTime` and six seconds per game minute so scene UI does not alter clock rate. Keep `ObservationClock` as a Lab-scene display that reads the persistent controller rather than owning time itself.

- [x] **Step 2: Add game-time encounter scheduling**

Maintain next-call and next-flyby deadlines using `TotalGameMinutes`. Choose the next call with a 20–40 minute random interval and the next flyby with a 30–40 minute interval. Emit each event only while the active scene is `Forest` and time is in `[09:00, 13:00)`. Keep deadlines in the persistent controller so returning from the Lab does not restart the schedule.

- [x] **Step 3: Bind the Lab clock display**

Change `ObservationClock` to register its `Text` with the flow controller and refresh from `TimeText`. Update `LabComputerPanel` clock anchors in Task 3 to the top-right.

### Task 2: Import audio and Korean font; create the reveal model

**Files:**
- Create: `Assets/Resources/WildlifeSlice/NuthatcherCall.mp3` (copy from the user's supplied Downloads file)
- Create: Unity-generated `.meta` for the MP3 after import
- Create: `Assets/Resources/WildlifeSlice/NotoSansKR.ttf`
- Create: `Assets/Resources/WildlifeSlice/OFL.txt`
- Create: `Assets/Models/Nuthatcher/Nuthatcher_Reveal.blend`
- Create: `Assets/Models/Nuthatcher/Nuthatcher_Reveal.fbx`
- Create: Unity-generated `.meta` files for the model folder and FBX after import

**Interfaces:**
- Load the clip through `Resources.Load<AudioClip>("WildlifeSlice/NuthatcherCall")`.
- Load the font through `Resources.Load<Font>("WildlifeSlice/NotoSansKR")` and use it for `WildlifeUI.CreateText`.
- The FBX root is named `Nuthatcher_Reveal`, faces local `+Z`, uses Unity units/meters, and has the bird body as its origin.
- Keep the left and right wings as separate named mesh objects; keep the branch as a separate object.

- [x] **Step 1: Import the supplied MP3 and an OFL Korean font**

Copy the user-provided `동고비.mp3` file to `Assets/Resources/WildlifeSlice/NuthatcherCall.mp3` without recompression. Add the variable font `NotoSansKR[wght].ttf` from [Google Fonts `notosanskr`](https://github.com/google/fonts/tree/main/ofl/notosanskr), rename the local copy `NotoSansKR.ttf`, and include its `OFL.txt`; keep the font file and license together under Resources.

- [x] **Step 2: Model the low-poly bird in Blender**

Use the attached image as visual reference for a compact perched bird: blue-gray crown/back/wings, dark eye stripe, pale throat, warm buff/rust chest, pointed bill, dark eyes, and feet. Make the branch separate, retain separate wing meshes for future animation, and save the editable `.blend` source.

- [x] **Step 3: Export the Unity FBX**

Export the bird and branch to `Nuthatcher_Reveal.fbx` with transforms applied, local `+Z` forward, and scale suitable for a small bird. Do not add it to either Day 1 scene.

### Task 3: Korean Lab computer and toolbox inventory

**Files:**
- Modify: `Assets/Scripts/WildlifeSlice/LabComputerPanel.cs`
- Create: `Assets/Scripts/WildlifeSlice/ToolboxInteraction.cs`
- Create: `Assets/Scripts/WildlifeSlice/DeviceInventoryPanel.cs`
- Create: Unity `.meta` files for the new scripts after import
- Modify: `Assets/Scripts/WildlifeSlice/LabBookInteraction.cs`
- Modify: `Assets/Scripts/WildlifeSlice/WildlifeUI.cs`
- Modify: `Assets/Editor/WildlifeSliceSceneBuilder.cs`

**Interfaces:**
- `ToolboxInteraction : WorldClickable` opens `DeviceInventoryPanel` only after `HasSeenFlyby` is true.
- `DeviceInventoryPanel.Open()` shows Korean item choices and calls `TakeDevice` on the shared flow controller.
- Inventory choices are Camera and Audio Recorder; do not add other tools.

- [x] **Step 1: Use the bundled Korean font in the UI helper**

Update `WildlifeUI.CreateText` to load the bundled font from Resources, falling back to `LegacyRuntime.ttf` only if the resource cannot load. This provides Hangul glyphs on collaborators' machines.

- [x] **Step 2: Localize the Lab and encyclopedia UI**

Replace all player-facing Lab computer and book labels with Korean. Show the exact field note and a Day 1 `포획 가능 여부: 불가` field before Forest travel. Move `HH:mm` to the upper-right. Keep existing map progression and mouse-click behavior.

- [x] **Step 3: Create toolbox interaction and inventory panel**

Implement a clickable toolbox and inventory overlay. Gate taking the two devices until the player has seen a flyby. Keep player movement paused while the inventory is open; the persistent clock continues at its real-time rate.

- [x] **Step 4: Set up the one-monitor Lab**

In `WildlifeSliceSceneBuilder`, remove the separate TV display and chair from Lab generation. Keep the PC 2 desk monitor on the tabletop, face it toward the player, and move/resize the click target to match that monitor. Add a simple clickable toolbox to the Lab. Preserve the existing encyclopedia and window scenery.

### Task 4: Forest encounters, device installation, return, and playback

**Files:**
- Create: `Assets/Scripts/WildlifeSlice/ForestAnimalEncounterController.cs`
- Create: `Assets/Scripts/WildlifeSlice/BlurryBirdFlyby.cs`
- Create: `Assets/Scripts/WildlifeSlice/ForestTreeDeviceMount.cs`
- Create: `Assets/Scripts/WildlifeSlice/ForestDeviceSelector.cs`
- Create: `Assets/Scripts/WildlifeSlice/ForestReturnButton.cs`
- Create: `Assets/Scripts/WildlifeSlice/ForestInstalledCameraInteraction.cs`
- Create: `Assets/Scripts/WildlifeSlice/RecordingPlaybackPanel.cs`
- Create: Unity `.meta` files for the new scripts after import
- Modify: `Assets/Scripts/WildlifeSlice/WildlifeUI.cs` only if a focused HUD helper is needed
- Modify: `Assets/Editor/WildlifeSliceSceneBuilder.cs`

**Interfaces:**
- `ForestAnimalEncounterController` subscribes to the flow controller's call and flyby events and loads the supplied clip from Resources.
- `BlurryBirdFlyby.Play(Camera viewCamera, System.Action onSeen)` renders a brief anonymous white/gray streak across the upper forward view, then calls `MarkFlybySeen()`; it never loads the clear FBX.
- `ForestTreeDeviceMount : WorldClickable` has a serialized stable tree ID, passes it to `TryInstallSelectedDevice`, and recreates any existing installation at a stable trunk mount point when Forest loads.
- `ForestDeviceSelector` shows the carried, uninstalled devices and calls `SelectDevice(FieldDevice)` to enter placement mode.
- `ForestDeviceSelector` also displays the persistent `HH:mm` clock at the upper-right of the Forest HUD.
- `ForestReturnButton` calls `LoadScene("Lab")` and appears in the Forest HUD after the first flyby.
- `ForestInstalledCameraInteraction : WorldClickable` opens playback from the installed camera only when both devices are installed; otherwise it shows a short Korean status message.
- `RecordingPlaybackPanel.Open()` is available when `CanPlayRecording`; its play control shows the blurred pass and plays the supplied call clip, then calls `MarkPlaybackCompleted()` without changing scenes.

- [x] **Step 1: Add the blurred call and flyby events**

Subscribe to the scheduled events on entering Forest. Play the user's MP3 through an `AudioSource` for each call. Make each flyby short and fast in the camera's upper forward view; mark it seen only after a flyby is displayed. On the first flyby, show a Korean note that the pass was too quick to study and motivates taking a camera and recorder back to the forest. Keep the existing anonymous orb and do not instantiate the reveal FBX.

- [x] **Step 2: Add free-choice tree device installation**

Attach `ForestTreeDeviceMount` to each generated Forest tree. Selecting an inventory device enters placement mode; clicking any tree installs it at a stable point on that tree and displays a simple 3D placeholder for the mounted device. The player may choose separate trees. Invalid clicks leave inventory unchanged.

- [x] **Step 3: Add return and guaranteed playback UI**

Create a Korean Forest HUD return button after the first flyby, plus a selector for carried devices and a live upper-right clock. After both devices are installed, the player clicks the installed camera to open playback. Show the captured blurred pass and play the supplied bird call regardless of chosen tree positions. Keep the species unnamed and blurry. Mark the Day 1 objective complete and leave the player in the Forest after playback.

### Task 5: Assemble and save both scenes

**Files:**
- Modify: `Assets/Editor/WildlifeSliceSceneBuilder.cs`
- Regenerate: `Assets/Scenes/Game/Lab.unity` and `.meta`
- Regenerate: `Assets/Scenes/Game/Forest.unity` and `.meta`
- Modify if needed: `ProjectSettings/EditorBuildSettings.asset`

**Interfaces:**
- The existing `Tools > Wildlife Slice > Build Scenes` menu remains the scene-generation entry point.
- The Lab scene contains one player-facing desk monitor, toolbox, persistent flow service, and Korean UI wiring.
- The Forest scene contains the anonymous orb, event controller, clickable tree mount points, and return/playback HUD; it does not reference the clear bird FBX.

- [x] **Step 1: Wire the flow and new interactions into scene generation**

Update the scene builder to add the persistent manager in Lab, event and HUD components in Forest, and clickable toolbox/tree components. Remove the TV and chair instantiation. Keep the active Lab scene and build order.

- [x] **Step 2: Generate the Lab and Forest scene files**

Run the existing Unity scene builder from a safe project copy so it compiles the new scripts and writes the generated scenes. Copy only intended scene/model/audio/source changes back to the project; leave all pre-existing office material modifications untouched.

- [x] **Step 3: Record the implementation in Git**

Create a feature branch in the existing checkout so the Unity project the user is editing remains in place. Stage only the design, plan, MP3, Korean font/license, Blender/FBX assets, new/modified scripts, and generated scenes. Do not stage `Assets/Materials/WildlifeSlice/Office_*.mat`. Commit and push the feature branch for collaboration; do not rewrite or force-push `main`.

## Implementation Notes

- Automated tests are not part of this plan. Unity script compilation and scene generation are required implementation steps; leave interactive Play Mode acceptance to the user unless they later ask for verification.
- Keep Day 2 and Day 3 out of scope. Preserve first-day state and data in a way that can be extended later without inventing their activities.
- Push only the feature branch to GitHub; leave `main` unchanged for review and collaboration.
