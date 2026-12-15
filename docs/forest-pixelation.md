# Forest and animal pixelation

## Forest-wide progression

The forest uses the environment pass in `Assets/Resolution/Shaders/RevealFullscreenBlur.shader`. It samples the hidden-environment layer and uses `_EnvironmentPixelationScale` to scale the material's `_BlurRadius` (currently about 11.4 pixels). The shader clamps the final block to at least one pixel, so scale `0` renders the forest clear.

`RevealManager` owns the progression. Its four objective IDs are raccoon dog, weasel, nuthatch, and woodpecker. Correct identifications reduce the environment scale linearly:

| Correct animals | Scale | Approx. block width |
| ---: | ---: | ---: |
| 0 / 4 | 1.00 | 11.4 px |
| 1 / 4 | 0.75 | 8.6 px |
| 2 / 4 | 0.50 | 5.7 px |
| 3 / 4 | 0.25 | 2.9 px |
| 4 / 4 | 0.00 | 1 px (clear) |

The environment toggle is enabled on the Forest scene's `RevealManager`. The intro sequence temporarily controls this same shader global while it is active. After `OpeningCutscene.IsPlaying` becomes false, `RevealManager` reapplies the value derived from saved discoveries. A new run clears the saved IDs and resets the scale/progress.

## Animal-specific pixelation

Unidentified animals use a separate stencil pass and `_AnimalPixelationBlockSize`. `AnimalPixelationController` adjusts its size independently of the forest. Revealing an animal switches its render layer but does not make other animals progressively clearer. The two effects must remain distinct.

## Important implementation files

- `Assets/Resolution/Scripts/RevealManager.cs` — four objective IDs, persistence, progress events, and environment scale.
- `Assets/Resolution/Scripts/DiscoveryProgressBar.cs` — percentage/fill UI and the 4/4 ending trigger.
- `Assets/Resolution/Scripts/AnimalPixelationController.cs` — unidentified-animal pixel size.
- `Assets/Resolution/Shaders/RevealFullscreenBlur.shader` — environment and animal sampling passes.
- `Assets/Resolution/Materials/M_RevealBlur_Hidden.mat` — base blur radius and environment stencil reference.
- `Assets/Scenes/Game/Forest.unity` — environment toggle and scene wiring.

The behavior was compiled, but still needs a Play Mode visual check at each progress step and in the final forest cinematic.
