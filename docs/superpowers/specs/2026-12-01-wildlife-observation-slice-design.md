# Wildlife Observation Slice Design

## Intent

Create the first playable slice of a first-person animal observation game. The player can explore a laboratory, consult its book and computer, select a forest destination, and arrive in a forest where a mysterious glowing animal can be found. The slice should make it easy to continue developing the game in this Unity project.

The intended emotional direction is quiet curiosity and the satisfaction of finding a rare animal. The player is not asked to identify or treat it in this slice.

## Goals

- Start in a walkable first-person laboratory using the included Sci-Fi Office Pack assets.
- Let the player move with the arrow keys and interact with the computer and book by mouse.
- Make the computer power on from its central power control and show an area map with Ocean, Forest, and Lakeside. Forest is the only active destination.
- Let the player choose a forest area, see a short observation information card, and travel to the forest.
- Show a digital clock in the computer display's bottom-right corner.
- Use the included Fantasy Forest Environment Free Sample assets for a walkable forest.
- Place a fuzzy, glowing white animal in the forest. It has no clue-revealing details or observation interactions in this slice.
- Keep the existing vendor demo and sample scenes intact.

## Non-goals

- Animal identification, encyclopedia search, clue collection, capture, cures, the cabinet, success or failure animations, and progression.
- Playable Ocean or Lakeside areas.
- Additional animal species, warnings, or a production-ready content authoring system.
- Publishing or building a standalone game.

## Anti-goals

- Revealing the animal's species in the forest or on the computer.
- Making Ocean or Lakeside appear selectable when they have no destination.
- Replacing or editing the imported asset packs' demo scenes as the game scenes.
- Adding unnecessary packages or replacing the project's current Unity render pipeline.

## Current project and constraints

- Unity version: 6000.6.8f1.
- The project has URP and the Input System package.
- Assets already include `ScifiOfficeLite`, with office furniture, a PC prefab, and a 32-inch TV prefab, and `Fantasy Forest Environment Free Sample`, with a demo forest scene, tree and grass prefabs, and textures.
- The existing scenes are `Assets/Scenes/SampleScene.unity` and asset-pack demos. No game-specific scene flow or gameplay systems were found.
- Create dedicated scenes under `Assets/Scenes/Game/` and preserve imported demos.
- The player controls are arrow keys for movement and mouse clicks for object interaction. Up/down move forward/back; left/right turn in place. Mouse movement does not control camera look in this first pass.

## Player flow

1. Launch into the laboratory scene.
2. Walk around with the arrow keys. Clicking the encyclopedia opens a graphic of an open book as a future search surface; search and clue lookup are not active yet.
3. Click the computer's central power control to turn it on. Its display shows the three-area map and clock.
4. Select Forest. The map shows a closer forest map with selectable subareas. Selecting the currently supported forest subarea shows an observation card, with anonymous location and timing information and no species name or animal image.
5. Confirm travel to load the forest scene.
6. Walk around and find the luminous fuzzy animal. No clues or animal observation interactions are available yet.

## Scene and interaction design

### Laboratory scene

- Compose a compact main room from the office pack's included room assets, with a desk, computer display, and visible book on the desk.
- Use a first-person player setup. Up/down arrow keys move forward/back and left/right turn in place. Mouse clicks select the book and computer controls. Mouse movement does not control camera look.
- The computer begins off. Its central power control turns on the display.
- The active map route is: top-level three-area map → Forest submap → select a forest sector → an observation information card appears on the right → travel.
- Ocean and Lakeside remain visibly unavailable or inactive.
- The information card describes where and when the unknown animal can be encountered, without naming or picturing it. The initial sample content may say it is often found near a tree and that a sound can be heard before it arrives, matching the original brief.
- A digital clock is visible at the lower right of the computer display. Clock speed and whether the initial slice enforces arrival windows are left to the builder unless the review determines they need user input.

### Forest scene

- Build a dedicated game scene using the supplied Fantasy Forest assets, rather than loading its vendor demo scene as the playable level.
- Provide enough connected ground and landmarks for basic walking and finding the animal.
- Place one bright, fuzzy white orb-like animal in the forest. Do not show a shoebill model, species name, or identity clues.
- The player's first visit is exploratory: no clues, capture, cure, or observation UI.

### Scene transition and persistence

- Travel from the computer changes from the lab scene to the forest scene.
- Return travel is not part of this slice unless needed for a reliable editor demonstration; if provided, it returns to the lab without adding progression systems.
- Keep scene-specific controls and UI understandable and easy to extend.
- Set Lab as the Editor Play Mode start scene and first enabled build scene; the scene builder should leave Lab open after generating the scenes.

## Approaches considered

1. **Two dedicated scenes, selected:** a lab scene and a forest scene, connected by a scene transition. This matches the two different spaces, keeps each easier to edit, and preserves imported demos.
2. **One scene with both areas:** simpler transition logic, but both environments and their controls live together and make later expansion harder. Not selected.

## Decisions from the user

- Build the first pass around lab and forest exploration.
- Include the open-book encyclopedia graphic.
- Include the glowing animal in the forest, but no clues there yet.
- Use two scenes.
- Use the specified office and forest assets already present in the project.
- Keep mouse input click-only for now; do not implement mouse look.
- Use left/right arrow keys to turn the first-person view, since mouse movement is reserved for clicking.
- Keep the computer's selected-sector information panel on the right side of its forest submap.

## Calls left to the builder

- Select the best matching included room, desk, computer, and screen prefabs and compose a coherent room.
- Choose practical map and book UI treatment that reads clearly in first person and works with mouse clicks.
- Determine an appropriate forest layout and orb placement from the available sample assets.
- Use an initial view aimed toward the lab desk; preserve click-only mouse behavior and arrow-key movement/turning.
- Choose sensible starting clock time and pace. Keep clock presentation clear; observation-window gating is not required unless needed to satisfy the described slice.
- Keep the implementation modular enough to add more regions, clues, animals, and cure interactions later without designing a generalized content framework now.

## Success criteria

- The project opens into the playable laboratory scene.
- The player can walk with arrow keys and use mouse clicks on the book and computer controls.
- The computer can be turned on, displays the three destinations and clock, and routes the player through the Forest selection to the forest scene.
- Pressing Play starts in Lab, and the active forest sector shows its report on the right side of the submap.
- The forest uses the included assets, is walkable, and contains the anonymous glowing animal.
- Existing imported demo scenes remain available and unchanged.
