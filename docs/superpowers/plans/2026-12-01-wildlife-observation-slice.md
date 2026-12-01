# Wildlife Observation Slice Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build a first-person Unity slice with a clickable lab, a forest travel flow, and one anonymous glowing animal to find.

**Architecture:** Keep the lab and forest in separate Unity scenes. An Editor scene builder composes each scene from the imported asset packs and writes the scenes/build settings; small runtime components handle arrow-key movement, mouse-click interactions, the book/computer panels, scene travel, and the glowing orb.

**Tech Stack:** Unity 6000.6.8f1, C#, Unity Input System 1.20.1, URP 17.6.0, uGUI 2.6.0.

**Spec:** `docs/superpowers/specs/2026-12-01-wildlife-observation-slice-design.md`

## Global Constraints

- Preserve the imported sample and demo scenes.
- Use the existing Sci-Fi Office and Fantasy Forest assets; add no external packages.
- Use arrow keys for movement: Up/Down move forward/back; Left/Right turn in place.
- Mouse movement does not control the view; mouse clicks activate objects and UI.
- The forest contains one glowing, anonymous orb with no clues or observation interaction.
- Ocean and Lakeside stay unavailable; only Forest travels to a scene.
- The encyclopedia is a visual open-book placeholder, with no search behavior.
- Do not implement capture, cures, or reveal/failure effects.
- Computer UI is activated by mouse clicks only; disable keyboard and gamepad navigation.
- Use URP-compatible material overrides for imported asset instances when their original shaders do not support the project's URP renderer.

## Review Focus

- Missing source prefabs or materials must be reported before replacing scenes; failed scene saves must stop the build-settings update and success message.
- Mouse clicks should reach the book and monitor while mouse motion does not rotate the camera; keyboard movement must not activate UI buttons.
- Ocean and Lakeside must remain unavailable, while selecting the active Forest sector reveals the report on the right.
- Forest travel must load the enabled Forest scene, and Editor Play Mode must start in Lab.
- URP-compatible forest materials, scene boundaries, and a soft transparent orb halo must render without revealing species clues.

---

### Task 1: Build the dedicated lab and forest scenes

**Files:**
- Create: `Assets/Editor/WildlifeSliceSceneBuilder.cs`
- Create: `Assets/Editor/WildlifeSlicePlayModeSetup.cs`
- Create via the editor builder: `Assets/Scenes/Game/Lab.unity`
- Create via the editor builder: `Assets/Scenes/Game/Forest.unity`
- Create via the editor builder: `Assets/Materials/WildlifeSlice/*.mat`

**Interfaces:**
- Produces an idempotent Unity menu command at `Tools/Wildlife Slice/Build Scenes` that creates both scenes, registers them in build settings with Lab first, and leaves source sample scenes untouched.
- The builder validates all required prefab and source material paths before replacing either generated scene.
- It applies URP-compatible material overrides only to generated scene instances, preserving imported sample assets.

- [x] **Step 1: Add the editor scene builder**

Implement `WildlifeSliceSceneBuilder.BuildScenes()` using UnityEditor scene and prefab APIs. Use the office pack's `TVs/Tv 32 Inch.prefab`, `Tech Accessories/PC 2.prefab`, a table prefab, wall/floor pieces and chair to make the lab recognizable. Use `Fantasy Forest Environment Free Sample/Meshes/Prefabs/tree_1.prefab` and `grass01.prefab` in the forest. Convert incompatible imported materials on generated instances to URP-compatible material assets while preserving their source textures. Arrange a compact bounded footprint, add colliders as needed, and create a player start in each scene. Check `SaveScene` results before updating build settings; on success, set the Editor Play Mode start scene to Lab and leave Lab open.

- [ ] **Step 2: Generate and inspect the scene assets**

Run the menu command in Unity. Confirm `Lab.unity` and `Forest.unity` exist, Lab is first in build settings, and the vendor demo scenes are still present. Check hierarchy, floor, camera start, desk props, trees, and ground for accidental overlap.

### Task 2: Add arrow movement and click-only interaction

**Files:**
- Create: `Assets/Scripts/WildlifeSlice/ArrowKeyFirstPersonController.cs`
- Create: `Assets/Scripts/WildlifeSlice/MouseClickInteractor.cs`
- Create: `Assets/Scripts/WildlifeSlice/WorldClickable.cs`
- Create: `Assets/Scripts/WildlifeSlice/WildlifeUI.cs`
- Modify via scene builder: player objects in both generated scenes

**Interfaces:**
- `WorldClickable.Interact()` is the base interaction hook for the book and computer props.
- `MouseClickInteractor` casts from the current mouse screen position through the scene camera and calls the first hit `WorldClickable`.
- `ArrowKeyFirstPersonController` reads the existing Input System keyboard and moves/turns the CharacterController without mouse look.

- [x] **Step 1: Add the movement controller**

Use `Keyboard.current` arrow keys. Up/Down move along the player's facing direction; Left/Right rotate the player at a steady rate. Add a CharacterController, gravity, and a spawn reset if the player falls below the scene floor.

- [x] **Step 2: Add click interaction**

Use `Mouse.current.leftButton.wasPressedThisFrame` and the cursor screen position to raycast from the main camera. Do not capture or hide the cursor and do not read mouse delta for view movement. Have clickable props expose colliders and `WorldClickable` components.

- [ ] **Step 3: Attach controllers through the scene builder**

Update `WildlifeSliceSceneBuilder.BuildScenes()` to attach/configure both components and save the scene assets. Check in Unity that arrow movement and turning work, the mouse pointer stays available, and a click invokes a temporary visible interaction response.

### Task 3: Add the desk book and computer flow

**Files:**
- Create: `Assets/Scripts/WildlifeSlice/LabBookInteraction.cs`
- Create: `Assets/Scripts/WildlifeSlice/LabComputerInteraction.cs`
- Create: `Assets/Scripts/WildlifeSlice/LabComputerPanel.cs`
- Create: `Assets/Scripts/WildlifeSlice/ObservationClock.cs`
- Modify via scene builder: lab desk, book, monitor, Canvas, and EventSystem

**Interfaces:**
- `LabBookInteraction.Interact()` opens the static open-book panel.
- `LabComputerInteraction.Interact()` opens the computer panel, initially powered off.
- `LabComputerPanel` owns the Off, Area Map, and Forest Map states; the selected sector report appears on the map's right side and provides the forest travel action.
- `ObservationClock` exposes the current display string for the computer panel.

- [x] **Step 1: Add the open-book placeholder**

Build a uGUI open-book graphic with a title and empty page content. Add a visible close control. Do not add a search field or animal entries.

- [x] **Step 2: Add the computer panel states**

Start with a central power button. Once powered, show Ocean, Forest, and Lakeside; keep Ocean and Lakeside visibly inactive. Forest opens a segmented subarea map with one active selectable region. Selecting it shows an information card on the right with anonymous observation details: near a tree; a sound is heard before arrival. Do not show an animal name or image.

- [x] **Step 3: Add the clock and travel action**

Show a digital clock in the panel's lower-right corner. Use a readable in-game clock that advances while playing; choose a calm default time and pace. Selecting the active forest location loads `Forest` by name. Include a close control to return to the lab view before travel.

- [ ] **Step 4: Wire the book/computer props in the builder**

Attach their interaction components and create the needed uGUI Canvas and EventSystem. Confirm clicking the book opens/closes the book panel, clicking the monitor opens the powered-off computer, and the power/map/info/travel buttons work.

### Task 4: Add the anonymous glowing animal

**Files:**
- Create: `Assets/Scripts/WildlifeSlice/GlowingAnimalOrb.cs`
- Modify via scene builder: forest animal object

**Interfaces:**
- `GlowingAnimalOrb` creates and animates only the luminous fuzzy orb visual; it has no identification or observation behavior.

- [x] **Step 1: Create the orb visual**

Use a soft white emissive core and a particle halo with a radial alpha texture and transparent or additive URP material to suggest a fuzzy glowing ball. Keep the form anonymous; do not use a bird mesh, beak, species label, or clue particles.

- [x] **Step 2: Place the orb in the generated forest**

Place one orb near a readable landmark, at a discoverable distance from the forest start. Save the forest scene and confirm the asset package demo scene remains unchanged.

### Task 5: Set the playable startup and perform an editor walkthrough

**Files:**
- Modify via scene builder: `EditorBuildSettings.scenes`
- Generated: `Assets/Scenes/Game/Lab.unity`, `Assets/Scenes/Game/Forest.unity`

**Interfaces:**
- Lab is the first enabled scene; Forest is the second enabled scene. Lab is also the Editor Play Mode start scene.
- Forest travel is initiated by the active location button and works in Play Mode.

- [x] **Step 1: Save the final scenes and build settings**

Rerun the menu builder after all runtime components are complete. Ensure the generated scenes are enabled in build settings in the correct order and Lab is configured as the Editor Play Mode start scene.

- [ ] **Step 2: Walk through the first-play flow in Unity**

Open Lab and enter Play Mode. Move and turn with arrows; click the book; close it; click the monitor; power it on; select Forest, its active subarea, and travel. In Forest, walk to the glowing orb. Confirm there are no clues, no species reveal, and no unintended mouse look. Return to edit mode and verify both scenes persist.

