# Animal Game — AI Handoff

This document is the working brief for the next person or AI agent. Read it before changing scenes, scripts, or imported models. Treat the Unity project as the source of truth; screenshots and old chat requests describe intent/history but can be stale.

## Project

- Unity project: `animal_match/`
- Unity editor version: `6000.6.8f1` (see `ProjectSettings/ProjectVersion.txt`)
- Main play scene: `Assets/Scenes/Game/Forest.unity`
- Build scenes: `Forest`, `CheckMatch`, `Results_correct`, `Results_failed`, `Ending` (see `ProjectSettings/EditorBuildSettings.asset`)
- The game is a first-person forest exploration and animal-identification game. The forest begins pixelated; players observe and photograph animals, compare evidence, identify species, and reveal the animals and world.

## Current intended four-animal game

The completion/progress objective is exactly these four species (the list is currently explicit in `RevealManager` and `EndingSequenceSettings`):

| Display name | Stable ID | Main model / behavior |
| --- | --- | --- |
| 너구리 (raccoon dog) | `raccoon_dog_01` | Existing raccoon-dog model; `RaccoonDogRoamer` |
| 족제비 (weasel) | `weasel_01` | `Assets/Resolution/Models/Weasel/`; `WildlifeAnimalRoamer` and burrow hooks |
| 동고비 (nuthatch) | `nuthatch_01` | `Assets/Models/Donggo/Donggo_Animated.fbx`; `NuthatchController` |
| 청딱다구리 (grey-headed woodpecker) | `woodpecker_01` | `Assets/Models/Woodpecker/Woodpecker_Animated.fbx`; `BirdController` |

Do not use the legacy `robin_01` or `badger_01` as progress objectives. The Forest scene still contains legacy bird/badger-related objects and test markers; at least the `Resolution • Eurasian Badger` object is serialized inactive. Verify activity in the live scene before removing anything. The presentation registry and encyclopedia may retain legacy entries for compatibility.

## Gameplay flow and systems

### Exploration, camera, and controls

- `ExplorerCamera.cs`, `ExplorerMover.cs`, and `Assets/Scripts/WildlifeSlice/ArrowKeyFirstPersonController.cs` manage first-person movement and view control.
- `BinocularObservation.cs` handles binocular zoom, aiming at animals, the capture countdown/frame, and photo capture. Mouse look remains available while using binoculars.
- `OpeningCutscene.IsPlaying` is the shared gate used by gameplay systems while the intro is active. `IntroSequenceController` pauses world simulation and keeps gameplay UI/input hidden until the sequence completes.
- `ExplorerHud.cs` contains the field guide/search interaction and species candidate selection; `P` opens the 도감. The HUD also handles reopening/reset interactions.

### Photos, evidence book, and matching

- `FieldEvidenceBook.cs` owns the 증거 수첩 UI, photo grid/detail view, editable notes/titles, photo deletion, and saved entries. The visible tab set was changed from the earlier index layout; inspect its current `Section` enum and `CreateTabs()` before adding tabs.
- `AnimalPhotoPickerUI.cs` lets players choose from captured photos when submitting a species guess. It intentionally allows a photo without a species tag: the player supplies the hypothesis by selecting an animal candidate.
- `AnimalPhotoCoverage.cs` qualifies an animal when at least 70% of its projected bounds fall inside the photo frame. It favors the animal closest to frame center and then larger subjects. It tests projected bounds, not occlusion, so foliage crossing the animal does not automatically disqualify a centered shot.
- `AnimalIdentificationSession.cs` carries the guessed ID, photo ID, actual photo species, display name, and correctness between result scenes. The preview species comes from the selected photo, not the guessed name. It canonicalizes common raccoon-dog aliases and the Korean bird names.
- `AnimalIdentificationSceneFlow.cs` runs the reusable `CheckMatch`, `Results_correct`, and `Results_failed` screens. A correct result persists the identified species and returns to Forest. The progress flow starts the ending only after the four configured target animals are all revealed.

### Pixelation and progress

- `RevealManager.cs` tracks saved discoveries in `PlayerPrefs` (`NatureReveal.RevealedIds`), raises progress events, and controls the environment shader global `_EnvironmentPixelationScale`.
- The four target animals are the only species counted by `CompletedAnimalCount` / `TotalAnimalCount`. At 0, 1, 2, 3, and 4 correct IDs the environment scale is 1, .75, .5, .25, and 0. The fullscreen shader clamps its pixel block to at least 1 pixel, so scale 0 is clear/unpixelated.
- Forest scene `RevealManager.environmentPixelationEnabled` is enabled. The intro temporarily controls pixelation; once `OpeningCutscene.IsPlaying` becomes false, `RevealManager` resumes enforcing the discovery-based value.
- `DiscoveryProgressBar.cs` builds a separate empty outline, animated cyan fill, and editable percentage label. It hides while the 도감 or 증거 수첩 is open. On 4/4 in Forest it loads `Ending`.
- `Revealable.cs`, `AnimalPixelationController.cs`, and `RevealFullscreenBlur.shader` also implement a separate pixelation pass for unidentified animals. Do not conflate the animal pass with the forest-wide pass.
- `RevealManager.ResetProgressForNewRun()` clears saved reveals and resets the progress display. Check reset behavior when changing persistence.

### Intro and ending

- `IntroSequenceController.cs` constructs the title, quote, arrival, file/error panel, and notebook beats from the editable `IntroSequenceSettings` asset under `Assets/Resources/IntroSequence/`. The start artwork and `start_buzz.mp3` are also assets there.
- `EndingSequenceSettings.cs` and `Assets/Resources/EndingSequence/EndingSequenceSettings.asset` hold editable text, timings, animal order, lineup spacing, and camera distances.
- `GameCompletionScene.cs` owns the black/progress prelude and final title screen. `EndingSequenceState` communicates which ending stage is active.
- `EndingForestCinematicController.cs` uses the Forest scene for the finale, gates normal gameplay UI/input, stages and presents the four animals, asks whether to take a final photo, supports a final-photo mode/save, then loads the final title screen.
- The final photo is exported outside the running game (configured folder name: `FinalPhotos`; inspect `SaveFinalPhoto()` for the exact platform path).

### Animals, birds, terrain, and burrows

- `RaccoonDogRoamer.cs` and `WildlifeAnimalRoamer.cs` provide random roaming and occasional non-walk animations. `AnimalBurrowBehavior.cs` and `AnimalBurrowEntrance.cs` handle burrow entry/emergence; `Revealable.canUseBurrows` is the per-animal permission switch.
- Bird integration is editor-driven by `Assets/Editor/BirdSpeciesInstaller.cs`. On Unity editor refresh it imports/configures the FBXs, creates animator controllers and presentation prefabs, updates `AnimalPresentationRegistry.asset`, and updates the Forest scene. The setup is guarded by EditorPrefs key `WildlifeSlice.BirdSpecies.Setup.20261216.v5`.
- Bird models are imported under `Assets/Models/Donggo/` and `Assets/Models/Woodpecker/`; preview prefabs live under `Assets/Resolution/Models/AnimalPreviews/`. `BirdActivityAnimator.cs` schedules activity and resting; the installer sets activity intervals to 5–15 seconds and rest to 10 seconds. The installer currently leaves these birds unpixelated for visual checking (`startUnpixelated = true`).
- `BirdController.cs` bounds flight to the forest/tree area and currently uses a 1.2 model scale; the requested tree-height cap is 70%. Confirm these values in Play Mode because model import scale and scene tree heights affect the visible result.
- Terrain/material and burrow setup have editor installers under `Assets/Editor/`; forest terrain data is `Assets/Scenes/Game/NatureStarterKit2_MainGround.asset`. Inspect the scene and installer before making destructive scene changes.

## What has gone wrong before / what still needs verification

1. **Birds were hard to see.** They were reported missing or tiny after import. The current branch includes the Donggo and Woodpecker FBXs, generated controllers/prefabs, 20% scale increase, and a 70%-of-tree-height flight cap. The user also asked to inspect them unpixelated; that is set in the installer. These changes compile, but their visibility and animation timing still need a live Play Mode check from several forest camera positions. If the installer already ran in an editor, inspect its resulting scene/prefabs rather than assuming a rerun changed them; bump its completion key only when a genuine re-install is needed.
2. **Ending flow previously showed the playable Forest or remained controllable.** The current approach uses an ending state and a cinematic controller that hides/gates ordinary gameplay while the finale runs. Test the full 4/4 route in Play Mode, including the no-photo and save-photo branches.
3. **Pixelation progression had been disabled.** The forest shader/global already existed, but the Forest scene toggle was off. It is now enabled and scaled linearly across the four completion animals. Verify it visually in Play Mode and ensure the fullscreen renderer feature is enabled for the active render pipeline.
4. **Editor-installer changes do not happen just from compiling C#.** Open the project in Unity and let script compilation/import finish to run `[InitializeOnLoad]` installers. Some installers use a one-time EditorPrefs key; if an install did not happen, inspect Unity Console and the key before changing/re-running it.
5. **Earlier compile/UI errors occurred.** One reported error was a generated “Folder Icon” missing `CanvasRenderer`; other compile errors were fixed during iteration. A recent `Assembly-CSharp.csproj` build completed with 0 errors and 100 warnings. This is a code compile check, not proof that scenes render correctly.
6. **Legacy objects remain in Forest.** Old bird/badger assets, markers, or database entries may remain inactive or visible. Check the `m_IsActive` state and runtime hierarchy before interpreting an asset’s presence as a live animal.

## Working safely with this project

- Prefer editing an existing system rather than creating a second controller for the same feature. Search for existing event/global state before adding another one.
- Preserve Unity `.meta` files and GUIDs. When moving or adding assets, include their `.meta` files.
- Many UI elements are built dynamically in scripts; the intro, ending, and identification screens also have settings/assets to keep editable. Put player-facing text/timings in those assets where practical.
- Do not trust a screenshot alone for current state. Open the relevant scene/prefab and inspect active/inactive objects, serialized values, renderer layers, and Canvas sorting.
- After code changes, compile `Assembly-CSharp.csproj`. After scene/installer/model changes, open Unity and verify in Play Mode: intro input gating, binocular capture, all four candidate matches, 0/4→4/4 pixelation/progress, full ending, and photo saving.
- Current work is on branch `feature/field-guide-visual-refresh`; push/commit only the requested project work and this handoff, not generated planning scratch files under `docs/superpowers/`.

## Useful entry points

- Four-animal progress and forest pixelation: `Assets/Resolution/Scripts/RevealManager.cs`
- Progress UI and ending trigger: `Assets/Resolution/Scripts/DiscoveryProgressBar.cs`
- Photo qualification: `Assets/Resolution/Scripts/AnimalPhotoCoverage.cs`
- Match state and reusable result scenes: `Assets/Resolution/Scripts/AnimalIdentificationSession.cs`, `AnimalIdentificationSceneFlow.cs`
- 도감: `Assets/Resolution/Scripts/ExplorerHud.cs`, `FieldGuideExperienceUI.cs`
- 증거 수첩/photos: `Assets/Resolution/Scripts/FieldEvidenceBook.cs`, `AnimalPhotoPickerUI.cs`
- Intro: `Assets/Resolution/Scripts/IntroSequenceController.cs`, `Assets/Resources/IntroSequence/`
- Finale: `Assets/Resolution/Scripts/GameCompletionScene.cs`, `EndingForestCinematicController.cs`, `Assets/Resources/EndingSequence/`
- Bird import and setup: `Assets/Editor/BirdSpeciesInstaller.cs`, `Assets/Scripts/WildlifeSlice/BirdController.cs`, `Assets/Resolution/Scripts/BirdActivityAnimator.cs`
- Forest pixelation shader: `Assets/Resolution/Shaders/RevealFullscreenBlur.shader`
