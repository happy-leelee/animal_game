# First Day Nuthatcher Observation Design

## Intent

Extend the current Unity prototype into the first day of a three-day animal-observation game. Day 1 teaches the player to notice an anonymous, fast-moving animal, infer that it needs recording equipment, retrieve that equipment from the laboratory, and set it up in the forest. The player should feel curious and observant; they should not be able to identify the animal from the first-day sighting.

Create an editable low-poly Eurasian nuthatcher model from the supplied image. Keep that clear model available for the later successful cure/reveal. During Day 1, the animal remains a blurred glowing form.

## Goals

- Keep the existing two-scene structure: Laboratory and Forest.
- In the lab, remove the chair and wall-facing large display. Keep one computer monitor on the table, facing the player.
- Show a 24-hour digital clock at the upper-right of the computer interface. Advance game time by 20 minutes per two real minutes (six real seconds per game minute).
- Keep the same 24-hour clock visible at the upper-right of the Forest HUD so the player can time the observation window while exploring.
- Present this exact Korean field note before forest travel: `09:00-13:00 사이, 나무 사이에 출몰. 움직임이 특이함.` Include whether the animal can be caught; for Day 1, mark it as not catchable.
- Keep the animal anonymous and blurred throughout Day 1. During the 09:00–13:00 observation window, schedule a bird call every 20–40 game minutes and a fast, high-in-view blurred flyby every 30–40 game minutes.
- After the player notices the flyby, provide a return-to-lab button. In the laboratory, let them open a toolbox inventory and take a camera and an audio recorder.
- Let the player return to the forest and choose locations to mount each device. Location does not affect whether the recording succeeds. After setup, playback always contains the bird.
- Save an editable Blender source file and a Unity-ready FBX for the clear low-poly nuthatcher. Use the supplied image for the bird’s color blocks and proportions. Keep wings as separate parts for future animation and the perch separate from the bird.
- Keep mouse input click-only and retain arrow-key movement/turning.
- Implement Day 1 only. Keep the flow easy to extend for later days without inventing their objectives.

## Non-goals

- Implementing Day 2 or Day 3 objectives.
- Showing a clear nuthatcher model during first-day play.
- Implementing the later capture-and-cure workflow; this design only creates the reveal asset for that future system.
- Making camera placement accuracy affect the guaranteed playback.
- Adding mouse-look, new Unity packages, or replacing the existing render pipeline.

## Anti-goals

- Revealing the species through the computer card, sound, or first-day flyby.
- Requiring the player to guess an exact tree or placement coordinate to receive the recording.
- Resetting the clock or Day 1 progress when changing scenes.
- Replacing the imported asset packs or their demo scenes.

## Current project and constraints

- Unity 6000.6.8f1, URP, Input System; existing game scenes are `Assets/Scenes/Game/Lab.unity` and `Forest.unity`.
- Current clock lives in the Lab scene, starts at 05:45, advances one game minute per five real seconds, and is not carried into the Forest scene.
- The current forest visitor is a stationary bobbing white orb. There is no current bird-call clip, inventory, forest-to-lab travel, or device placement flow.
- The player's camera does not pitch; mouse movement is reserved for clicking. The flyby must cross within the visible forward/upper field of view.
- The attached image is visual reference for the bird only. Its Blender interface and background are not part of the asset.
- The project currently has no bundled Korean font. Use Noto Sans KR from the Google Fonts repository, include its SIL Open Font License file, and load it for portable Hangul UI text.
- The repository is on `main` and already pushed to GitHub. Before implementation, preserve the existing uncommitted changes to `Assets/Materials/WildlifeSlice/Office_*.mat`; do not include them in this feature's commit unless the user asks.

## Player flow

1. Start Day 1 in the Laboratory. The computer clock reads 09:00 in 24-hour format.
2. Power on the monitor and select Forest. The Korean field note and catchability status appear before travel.
3. Travel to the Forest. A shared Day 1 clock continues across scene changes and remains visible at the upper-right of the Forest HUD. Between 09:00 and 13:00, the player hears occasional calls and sees brief, fast blurred passes. No pass exposes the clear model.
4. After the first flyby, show a short Korean observation note that the pass was too fast to study and that a camera and recorder are needed. Also show a clear `연구실로 돌아가기` control in the Forest HUD.
5. In the Laboratory, the player clicks the toolbox and takes the camera and audio recorder from inventory.
6. The player returns to the Forest with both tools. A Forest HUD lets them select a device, then click any valid tree to mount it. They may mount the two devices on different trees. Each installation appears visibly on the chosen tree and persists if the player revisits the Forest; the chosen spots are visual choices only.
7. After both devices are mounted, the player clicks the camera and chooses playback. The file always shows the blurred bird and includes its call, regardless of mounting location. The species remains unknown. Playback completes the Day 1 goal, and the player stays in the Forest; no Day 2 content is added.
8. Later, when a successful cure/reveal system is implemented, it may instantiate the clear nuthatcher FBX. That later system is outside this implementation.

## Design and implementation approach

### Selected approach

Extend the existing Lab and Forest scenes with a small C# Day 1 flow controller that persists clock, event scheduling, selected inventory items, device installation, and playback state across scene loads. Use the existing click interaction pattern and forest tree colliders. Keep the implementation explicit and limited to the first-day loop.

This approach supports the randomized encounters and player-chosen installation while preserving state between the existing scenes. A fixed cutscene sequence would conflict with random event intervals and free placement. A larger gameplay framework or new package is not needed for the current two-scene prototype.

### Time and event scheduling

- Convert the requested pace to six real seconds per game minute.
- Use a 24-hour clock and keep time/progression through Lab/Forest transitions.
- Default Day 1 start time to 09:00 so the first playable trip begins within the observation window; this avoids a long real-time wait from the current 05:45 start.
- Random intervals are measured in game minutes and events are only emitted within 09:00–13:00.
- Use the user's supplied `동고비.mp3` as the nuthatcher call, copied into `Assets/Resources/WildlifeSlice/NuthatcherCall.mp3` for runtime loading.
- Use a brief white/gray glow streak or proxy for flybys, not the clear low-poly bird model.

### Inventory and placements

- Add one clickable Lab toolbox and a small inventory screen containing Camera and Audio Recorder.
- Add a player-facing Forest HUD return button.
- Add a Forest HUD device selector for tools the player retrieved from the Lab. Selecting an item enters placement mode; clicking a tree mounts that item at a stable point on its trunk. Placements persist when changing scenes and do not affect playback success.
- Clicking the installed camera opens a playback panel after both devices are mounted. The recording always presents a captured blurred pass and call. No performance score or location-based success chance is added. Show a Korean note after the first flyby that motivates the player to retrieve recording equipment.

### Nuthatcher asset

- Build a low-poly, perched Eurasian nuthatcher in Blender, guided by the attachment: blue-gray cap/back/wings, dark eye stripe, pale throat, warm buff/rust underparts, pointed bill, dark eye, compact body, and feet on a separate branch.
- Save both the editable `.blend` and Unity-importable `.fbx` under `Assets/Models/Nuthatcher/`.
- Keep left/right wings separate and named for later animation. Do not put species labels in the game UI.
- The new model is not placed in the Day 1 Forest scene. Day 1 remains anonymous until a future cure/reveal system uses the asset.

### Lab presentation and Korean text

- Keep one PC monitor prefab on the desk/table, rotated to face the player; remove the separate TV/display and chair.
- Place the digital clock at the upper-right of the monitor interface, formatted `HH:mm`.
- Show the same live clock in the upper-right of the Forest HUD while observing.
- Use Korean for all new in-game UI. Use the provided field note verbatim and add a concise `포획 가능 여부: 불가` status for Day 1.
- Use the bundled Noto Sans KR font for existing and new in-game UI so Hangul does not depend on the developer's operating-system fonts.
- Keep existing book behavior unless a new interaction is strictly needed for this flow.

## Decisions from the user

- Selected the small C# flow controller approach across the existing two scenes.
- First-day sightings remain blurred until the player eventually gets the proper animal; the clear nuthatcher is for the later reveal.
- The first-day objective is to return to the lab, get the camera and audio recorder from the toolbox inventory, return to the forest, and mount both devices.
- Use a return button for Forest-to-Lab travel.
- The player chooses where to mount devices; locations do not affect the guaranteed recording.
- The attached image is the reference for a low-poly nuthatcher asset.
- Use an editable Blender source and Unity FBX, with separate wings and branch.
- Use the supplied `동고비.mp3` recording for the nuthatcher call.
- Use Noto Sans KR from Google Fonts with its OFL license file for Korean UI.
- After the first flyby, show a Korean observation note that the pass was too fast and the player needs recording equipment.
- Day 1 completes after guaranteed playback; the player remains in the Forest.

## Calls left to the builder

- Add minimal Korean labels for power, area selection, toolbox inventory, device selection, placement, return, and playback.
- Make the return button visible and clickable without obscuring the first-person view.
- When returning to the Lab, keep current clock and device-inventory state.
- After playback, mark the Day 1 objective complete and leave the player in the Forest; do not add unspecified Day 2 content.
- Use the supplied MP3 recording and a blurred visual proxy during Day 1. Do not show a species label in the game UI.
- Preserve all unrelated local changes and keep implementation commits scoped to the feature.

## Success criteria

- The Lab contains one player-facing desk monitor, no chair, and no second wall-facing screen.
- The computer UI clock is upper-right, 24-hour, and advances at 20 game minutes per two real minutes across scene travel.
- The Korean observation note and Day 1 catchability status appear before entering the Forest.
- During the activity window, calls and blurred flybys occur at the requested random game-time intervals.
- The player can use the Forest return button, retrieve both devices in the Lab inventory, place them on chosen trees, and play a guaranteed captured file.
- The clear model remains unused in Day 1 and imports correctly in Unity from the supplied editable Blender/FBX assets.
- Unspecified Day 2/Day 3 gameplay is not invented.
