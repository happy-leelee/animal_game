using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using WildlifeSlice;

/// <summary>Plays the editable final forest montage, choice, and one-photo export.</summary>
public sealed class EndingForestCinematicController : MonoBehaviour
{
    private EndingSequenceSettings settings;
    private Canvas canvas;
    private RectTransform canvasRect;
    private Image blackScreen;
    private CanvasGroup choiceGroup;
    private CanvasGroup photoGroup;
    private RawImage photoImage;
    private Text photoStatus;
    private Text photoPrompt;
    private Text photoPromptHint;
    private Text photoClosingLine;
    private Image shutterFlash;
    private InputField photoMemo;
    private Button saveButton;
    private Button retakeButton;
    private Button finishButton;
    private EndingSequencePrefabView uiView;
    private Camera viewCamera;
    private Transform player;
    private ExplorerCamera explorerCamera;
    private ExplorerMover explorerMover;
    private readonly List<KeyValuePair<Canvas, bool>> gatedCanvases = new List<KeyValuePair<Canvas, bool>>();
    private readonly Dictionary<Behaviour, bool> previousAnimalBehaviourStates = new Dictionary<Behaviour, bool>();
    private readonly List<GameObject> hiddenAnimals = new List<GameObject>();
    private readonly Dictionary<string, Vector3> lineupPositions = new Dictionary<string, Vector3>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<Animator, float> animatorSpeed = new Dictionary<Animator, float>();
    private readonly Dictionary<Animator, AnimatorUpdateMode> animatorUpdateModes = new Dictionary<Animator, AnimatorUpdateMode>();
    private Texture2D finalPhoto;
    private Quaternion cameraStartRotation;
    private Vector3 playerStartPosition;
    private bool photoTaken;
    private bool saving;
    private bool explorerCameraWasEnabled;
    private bool explorerMoverWasEnabled;
    private float previousMoveSpeed = 3.15f;
    private bool photoModeEnabled;
    private float previousTimeScale = 1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void RegisterSceneLoadHandler()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != "Forest" || !EndingSequenceState.IsForestCinematic) return;
        if (FindAnyObjectByType<EndingForestCinematicController>() != null)
            return;
        new GameObject("Ending Forest Cinematic").AddComponent<EndingForestCinematicController>();
    }

    private void Awake()
    {
        if (!EndingSequenceState.IsForestCinematic)
        {
            Destroy(gameObject);
            return;
        }
        settings = Resources.Load<EndingSequenceSettings>("EndingSequence/EndingSequenceSettings");
        if (settings == null) settings = ScriptableObject.CreateInstance<EndingSequenceSettings>();
        viewCamera = Camera.main;
        previousTimeScale = Time.timeScale;
        GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
        player = playerObject != null ? playerObject.transform : null;
        explorerCamera = viewCamera != null ? viewCamera.GetComponent<ExplorerCamera>() : null;
        explorerMover = player != null ? player.GetComponent<ExplorerMover>() : null;
        explorerCameraWasEnabled = explorerCamera != null && explorerCamera.enabled;
        explorerMoverWasEnabled = explorerMover != null && explorerMover.enabled;
        if (player != null) playerStartPosition = player.position;
        if (viewCamera != null)
        {
            cameraStartRotation = viewCamera.transform.rotation;
        }
        OpeningCutscene.IsPlaying = false;
        FieldEvidenceBook.SetOpenButtonVisible(false);
        BuildCanvas();
        GateGameplayCanvases();
    }

    private void Start() => StartCoroutine(PlaySequence());

    private void LateUpdate()
    {
        if (EndingSequenceState.IsActive)
            GateGameplayCanvases();
    }

    private void Update()
    {
        if (!EndingSequenceState.IsPhotoMode || photoTaken || saving || Keyboard.current == null)
            return;
        if (Keyboard.current.spaceKey.wasPressedThisFrame)
            StartCoroutine(CaptureFinalPhoto());
    }

    private void OnDestroy()
    {
        foreach (KeyValuePair<Canvas, bool> pair in gatedCanvases)
            if (pair.Key != null) pair.Key.enabled = pair.Value;
        foreach (KeyValuePair<Animator, float> pair in animatorSpeed)
            if (pair.Key != null) pair.Key.speed = pair.Value;
        foreach (KeyValuePair<Animator, AnimatorUpdateMode> pair in animatorUpdateModes)
            if (pair.Key != null) pair.Key.updateMode = pair.Value;
        foreach (KeyValuePair<Behaviour, bool> pair in previousAnimalBehaviourStates)
            if (pair.Key != null) pair.Key.enabled = pair.Value;
        foreach (GameObject animal in hiddenAnimals)
            if (animal != null) animal.SetActive(true);
        if (explorerCamera != null) explorerCamera.enabled = explorerCameraWasEnabled;
        if (explorerMover != null)
        {
            if (photoModeEnabled) explorerMover.MoveSpeed = previousMoveSpeed;
            explorerMover.enabled = explorerMoverWasEnabled;
        }
        if (finalPhoto != null) Destroy(finalPhoto);
        Time.timeScale = previousTimeScale;
        if (OpeningCutscene.IsPlaying && EndingSequenceState.IsActive)
            OpeningCutscene.IsPlaying = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private IEnumerator PlaySequence()
    {
        yield return FadeBlack(1f, 0f, settings.fadeDuration);
        // Start directly in the living forest. The old presentation staged and
        // froze the animals before entering the free-roam photo mode.
        Time.timeScale = previousTimeScale;
        OpeningCutscene.IsPlaying = false;
        EndingSequenceState.BeginPhotoMode();
        foreach (Revealable animal in FindObjectsByType<Revealable>())
            SetAnimalWalk(animal, true);
        if (explorerMover != null)
        {
            previousMoveSpeed = explorerMover.MoveSpeed;
            explorerMover.MoveSpeed = Mathf.Min(previousMoveSpeed, 1.35f);
            explorerMover.enabled = explorerMoverWasEnabled;
        }
        if (explorerCamera != null) explorerCamera.enabled = explorerCameraWasEnabled;
        photoModeEnabled = true;
        SetPhotoPromptVisible(true);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private IEnumerator LookAround()
    {
        if (viewCamera == null) { yield return new WaitForSecondsRealtime(settings.arrivalLookDuration); yield break; }
        float elapsed = 0f;
        while (elapsed < settings.arrivalLookDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float wave = Mathf.Sin(Mathf.Clamp01(elapsed / Mathf.Max(.01f, settings.arrivalLookDuration)) * Mathf.PI * 2f);
            Quaternion offset = Quaternion.Euler(0f, wave * settings.lookAroundYawDegrees, 0f);
            viewCamera.transform.rotation = cameraStartRotation * offset;
            yield return null;
        }
        viewCamera.transform.rotation = cameraStartRotation;
    }

    private IEnumerator WalkForwardAndLookDown()
    {
        if (viewCamera == null) yield break;
        Vector3 start = viewCamera.transform.position;
        Vector3 forward = cameraStartRotation * Vector3.forward;
        Vector3 end = start + cameraStartRotation * settings.walkOffset;
        Vector3 playerFrom = player != null ? player.position : Vector3.zero;
        Vector3 playerTo = playerFrom + cameraStartRotation * settings.walkOffset;
        bool cameraFollowsPlayer = player != null && viewCamera.transform.IsChildOf(player);
        float elapsed = 0f;
        while (elapsed < settings.cameraWalkDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / Mathf.Max(.01f, settings.cameraWalkDuration)));
            if (cameraFollowsPlayer) player.position = Vector3.Lerp(playerFrom, playerTo, t);
            else viewCamera.transform.position = Vector3.Lerp(start, end, t);
            viewCamera.transform.rotation = Quaternion.Slerp(cameraStartRotation, Quaternion.LookRotation(forward, Vector3.up), t);
            yield return null;
        }
        Vector3 lookDown = (viewCamera.transform.rotation * Quaternion.Euler(settings.lookDownPitchDegrees, 0f, 0f)) * Vector3.forward;
        yield return AimCameraAtDirection(lookDown, settings.lookDownDuration);
        if (player != null)
        {
            player.position = playerTo;
            playerStartPosition = player.position;
        }
        cameraStartRotation = viewCamera.transform.rotation;
    }

    private IEnumerator PresentAnimals()
    {
        if (settings.animalIds == null) yield break;
        for (int i = 0; i < settings.animalIds.Length; i++)
        {
            Revealable animal = FindAnimal(settings.animalIds[i]);
            if (animal == null) continue;
            Transform root = animal.transform;
            SetAnimalWalk(animal, false);
            yield return ZoomToAnimal(root);
        }
    }

    private void StageAnimals()
    {
        lineupPositions.Clear();
        if (settings.animalIds == null || settings.animalIds.Length == 0) return;
        Vector3 forward = FlatForward(cameraStartRotation);
        Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
        Vector3 desiredCenter = playerStartPosition + forward * settings.animalLineupDistance;
        float width = Mathf.Max(settings.lineupClearWidth, (settings.animalIds.Length - 1) * settings.animalSpacing + 2.5f);
        Vector3 center = FindClearLineupCenter(desiredCenter, right, forward, settings.animalIds.Length);
        ClearTerrainGrass(center, width, settings.lineupClearDepth);

        for (int i = 0; i < settings.animalIds.Length; i++)
        {
            Revealable animal = FindAnimal(settings.animalIds[i]);
            if (animal == null) continue;
            float lateral = (i - (settings.animalIds.Length - 1) * .5f) * settings.animalSpacing;
            Vector3 position = center + right * lateral;
            position.y = GroundHeight(position) + settings.groundOffset - FeetBelowPivot(animal);
            bool isBird = settings.animalIds[i] == "nuthatch_01" || settings.animalIds[i] == "woodpecker_01";
            Quaternion facing = isBird ? Quaternion.LookRotation(right, Vector3.up) : Quaternion.LookRotation(-forward, Vector3.up);
            animal.transform.SetPositionAndRotation(position, facing);
            lineupPositions[settings.animalIds[i]] = position;
            SetAnimalWalk(animal, false);
        }
    }

    private Vector3 FindClearLineupCenter(Vector3 desired, Vector3 right, Vector3 forward, int animalCount)
    {
        Collider[] colliders = FindObjectsByType<Collider>(FindObjectsInactive.Exclude);
        float spacing = Mathf.Max(1f, settings.animalSpacing);
        float clearance = Mathf.Max(1f, settings.lineupTreeClearance);
        Vector3 best = desired;
        float bestClearance = float.NegativeInfinity;
        Vector3[] directions = { forward, right, -right, -forward, (forward + right).normalized,
            (forward - right).normalized, (-forward + right).normalized, (-forward - right).normalized };

        for (int ring = 0; ring <= 8; ring++)
        {
            float radius = ring * 1.5f;
            int directionCount = ring == 0 ? 1 : directions.Length;
            for (int directionIndex = 0; directionIndex < directionCount; directionIndex++)
            {
                Vector3 candidate = desired + (ring == 0 ? Vector3.zero : directions[directionIndex] * radius);
                if (!InsideForestTerrain(candidate)) continue;
                float minimumClearance = float.PositiveInfinity;
                bool clear = true;
                for (int i = 0; i < animalCount; i++)
                {
                    float lateral = (i - (animalCount - 1) * .5f) * spacing;
                    Vector3 animalPoint = candidate + right * lateral;
                    float distance = NearestTreeColliderDistance(animalPoint, colliders);
                    minimumClearance = Mathf.Min(minimumClearance, distance);
                    if (distance < clearance)
                    {
                        clear = false;
                        break;
                    }
                }
                if (clear) return candidate;
                if (minimumClearance > bestClearance)
                {
                    bestClearance = minimumClearance;
                    best = candidate;
                }
            }
        }
        Debug.LogWarning("No fully tree-clear finale row was found; using the closest available clearing.", this);
        return best;
    }

    private static float NearestTreeColliderDistance(Vector3 position, Collider[] colliders)
    {
        float nearest = float.PositiveInfinity;
        foreach (Collider collider in colliders)
        {
            if (!ForestTreeCollisionGuard.IsTreeCollider(collider)) continue;
            Bounds bounds = collider.bounds;
            float dx = Mathf.Max(bounds.min.x - position.x, 0f, position.x - bounds.max.x);
            float dz = Mathf.Max(bounds.min.z - position.z, 0f, position.z - bounds.max.z);
            nearest = Mathf.Min(nearest, Mathf.Sqrt(dx * dx + dz * dz));
        }
        return float.IsPositiveInfinity(nearest) ? 1000f : nearest;
    }

    private static bool InsideForestTerrain(Vector3 position)
    {
        Terrain[] terrains = Terrain.activeTerrains;
        if (terrains == null || terrains.Length == 0) return true;
        foreach (Terrain terrain in terrains)
        {
            if (terrain == null || terrain.terrainData == null) continue;
            Vector3 local = terrain.transform.InverseTransformPoint(position);
            Vector3 size = terrain.terrainData.size;
            if (local.x >= 0f && local.z >= 0f && local.x <= size.x && local.z <= size.z) return true;
        }
        return false;
    }

    private static float FeetBelowPivot(Revealable animal)
    {
        if (animal == null) return 0f;
        Renderer[] renderers = animal.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return 0f;
        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
        return animal.transform.position.y - bounds.min.y;
    }

    private IEnumerator ApproachLineup()
    {
        if (viewCamera == null || settings.playerApproachDistance <= 0f) yield break;
        Vector3 direction = FlatForward(cameraStartRotation);
        Vector3 move = direction * settings.playerApproachDistance;
        Vector3 from = viewCamera.transform.position;
        Vector3 to = from + move;
        bool cameraFollowsPlayer = player != null && viewCamera.transform.IsChildOf(player);
        float elapsed = 0f;
        float duration = Mathf.Max(.1f, settings.cameraWalkDuration * .6f);
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            if (cameraFollowsPlayer) player.position = playerStartPosition + move * t;
            else viewCamera.transform.position = Vector3.Lerp(from, to, t);
            yield return null;
        }
        if (cameraFollowsPlayer) player.position = playerStartPosition + move;
        else viewCamera.transform.position = to;
        if (player != null) player.position = playerStartPosition + move;
        playerStartPosition += move;
    }

    private void ClearTerrainGrass(Vector3 worldCenter, float worldWidth, float worldDepth)
    {
        foreach (Terrain terrain in FindObjectsByType<Terrain>())
        {
            TerrainData data = terrain != null ? terrain.terrainData : null;
            if (data == null || data.detailPrototypes == null || data.detailPrototypes.Length == 0) continue;
            Vector3 local = terrain.transform.InverseTransformPoint(worldCenter);
            Vector3 size = data.size;
            if (local.x < 0f || local.z < 0f || local.x > size.x || local.z > size.z) continue;

            int detailWidth = data.detailWidth;
            int detailHeight = data.detailHeight;
            int centerX = Mathf.RoundToInt(local.x / Mathf.Max(.01f, size.x) * detailWidth);
            int centerZ = Mathf.RoundToInt(local.z / Mathf.Max(.01f, size.z) * detailHeight);
            int halfWidth = Mathf.CeilToInt(worldWidth * .5f / Mathf.Max(.01f, size.x) * detailWidth);
            int halfDepth = Mathf.CeilToInt(worldDepth * .5f / Mathf.Max(.01f, size.z) * detailHeight);
            int x0 = Mathf.Clamp(centerX - halfWidth, 0, detailWidth - 1);
            int z0 = Mathf.Clamp(centerZ - halfDepth, 0, detailHeight - 1);
            int width = Mathf.Clamp(centerX + halfWidth - x0, 1, detailWidth - x0);
            int height = Mathf.Clamp(centerZ + halfDepth - z0, 1, detailHeight - z0);
            for (int layer = 0; layer < data.detailPrototypes.Length; layer++)
            {
                int[,] details = data.GetDetailLayer(x0, z0, width, height, layer);
                Array.Clear(details, 0, details.Length);
                data.SetDetailLayer(x0, z0, layer, details);
            }
        }
    }

    private IEnumerator ZoomToAnimal(Transform animal)
    {
        if (viewCamera == null || animal == null) yield break;
        Vector3 originalPosition = viewCamera.transform.position;
        Quaternion originalRotation = viewCamera.transform.rotation;
        Vector3 direction = FlatForward(originalRotation);
        Vector3 focus = animal.position + Vector3.up * 1.1f;
        Vector3 closePosition = focus - direction * settings.animalZoomDistance + Vector3.up * .35f;
        yield return MoveCamera(originalPosition, originalRotation, closePosition, Quaternion.LookRotation(focus - closePosition, Vector3.up), settings.animalApproachDuration * .45f);
        yield return new WaitForSecondsRealtime(settings.animalZoomHoldDuration);
        yield return MoveCamera(viewCamera.transform.position, viewCamera.transform.rotation, originalPosition, originalRotation, settings.animalApproachDuration * .45f);
    }

    private IEnumerator FrameAnimalGroup()
    {
        if (viewCamera == null) yield break;
        int count = settings.animalIds != null ? settings.animalIds.Length : 0;
        Vector3 groupCenter = Vector3.zero;
        int stagedCount = 0;
        for (int i = 0; i < count; i++)
        {
            Revealable animal = FindAnimal(settings.animalIds[i]);
            if (animal == null) continue;
            if (!lineupPositions.TryGetValue(settings.animalIds[i], out Vector3 position)) position = animal.transform.position;
            animal.transform.position = position;
            groupCenter += position;
            stagedCount++;
            SetAnimalWalk(animal, false);
        }
        if (stagedCount == 0) yield break;
        groupCenter /= stagedCount;
        Vector3 forward = FlatForward(cameraStartRotation);
        Vector3 groupLook = groupCenter + Vector3.up * 1f;
        Vector3 cameraEnd = groupCenter - forward * settings.groupCameraDistance + Vector3.up * 2.5f;
        yield return MoveCamera(viewCamera.transform.position, viewCamera.transform.rotation, cameraEnd, Quaternion.LookRotation(groupLook - cameraEnd, Vector3.up), 1.25f);
        yield return new WaitForSecondsRealtime(settings.groupHoldDuration);
    }

    private IEnumerator ShowChoice()
    {
        choiceGroup.gameObject.SetActive(true);
        choiceGroup.interactable = true;
        choiceGroup.blocksRaycasts = true;
        bool answered = false;
        bool yes = false;
        Button yesButton = uiView != null ? uiView.yesButton : FindButton(choiceGroup.transform, "Yes Choice");
        Button noButton = uiView != null ? uiView.noButton : FindButton(choiceGroup.transform, "No Choice");
        if (yesButton == null || noButton == null)
        {
            Debug.LogError("Ending choice buttons were not created.");
            GameCompletionScene.LoadFinalScreen();
            yield break;
        }
        yesButton.onClick.AddListener(() => { yes = true; answered = true; });
        noButton.onClick.AddListener(() => { yes = false; answered = true; });
        yield return FadeGroup(choiceGroup, 0f, 1f, settings.fadeDuration);
        while (!answered) yield return null;
        choiceGroup.interactable = false;
        choiceGroup.blocksRaycasts = false;
        yield return FadeGroup(choiceGroup, 1f, 0f, settings.fadeDuration);
        choiceGroup.gameObject.SetActive(false);

        if (!yes)
        {
            yield return new WaitForSecondsRealtime(settings.noChoiceWait);
            yield return FadeBlack(0f, 1f, settings.fadeDuration);
            yield return new WaitForSecondsRealtime(settings.noChoiceBlackWait);
            GameCompletionScene.LoadFinalScreen();
            yield break;
        }

        EndingSequenceState.BeginPhotoMode();
        Time.timeScale = previousTimeScale;
        OpeningCutscene.IsPlaying = false;
        foreach (KeyValuePair<Behaviour, bool> pair in previousAnimalBehaviourStates)
            if (pair.Key != null) pair.Key.enabled = pair.Value;
        foreach (KeyValuePair<Animator, float> pair in animatorSpeed)
            if (pair.Key != null) pair.Key.speed = pair.Value;
        foreach (KeyValuePair<Animator, AnimatorUpdateMode> pair in animatorUpdateModes)
            if (pair.Key != null) pair.Key.updateMode = pair.Value;
        foreach (Revealable animal in FindObjectsByType<Revealable>()) SetAnimalWalk(animal, true);
        if (explorerMover != null)
        {
            previousMoveSpeed = explorerMover.MoveSpeed;
            explorerMover.MoveSpeed = Mathf.Min(previousMoveSpeed, 1.35f);
            explorerMover.enabled = explorerMoverWasEnabled;
        }
        if (explorerCamera != null) explorerCamera.enabled = explorerCameraWasEnabled;
        photoModeEnabled = true;
        SetPhotoPromptVisible(true);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private IEnumerator CaptureFinalPhoto()
    {
        photoTaken = true;
        OpeningCutscene.IsPlaying = true;
        SetPhotoPromptVisible(false);
        if (explorerCamera != null) explorerCamera.enabled = false;
        if (explorerMover != null) explorerMover.enabled = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        yield return new WaitForEndOfFrame();
        finalPhoto = ScreenCapture.CaptureScreenshotAsTexture();
        if (finalPhoto == null)
        {
            photoTaken = false;
            OpeningCutscene.IsPlaying = false;
            SetPhotoPromptVisible(true);
            if (explorerCamera != null) explorerCamera.enabled = explorerCameraWasEnabled;
            if (explorerMover != null) explorerMover.enabled = explorerMoverWasEnabled;
            yield break;
        }
        StartCoroutine(PlayShutterFlash());
        yield return new WaitForSecondsRealtime(settings.photoDisplayDelay);
        photoImage.texture = finalPhoto;
        photoGroup.gameObject.SetActive(true);
        photoGroup.interactable = true;
        photoGroup.blocksRaycasts = true;
        if (saveButton != null) saveButton.interactable = true;
        if (retakeButton != null) retakeButton.gameObject.SetActive(true);
        if (finishButton != null) finishButton.gameObject.SetActive(true);
        yield return FadeGroup(photoGroup, 0f, 1f, settings.fadeDuration);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void SaveFinalPhoto()
    {
        if (finalPhoto == null || saving) return;
        saving = true;
        saveButton.interactable = false;
        try
        {
            string folder = Path.Combine(Application.persistentDataPath, settings.exportFolderName);
            Directory.CreateDirectory(folder);
            string fileName = "FinalPhoto_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + "_" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".png";
            string path = Path.GetFullPath(Path.Combine(folder, fileName));
            File.WriteAllBytes(path, finalPhoto.EncodeToPNG());
            bool addedToReview = FieldEvidenceBook.SaveCapturedImage(finalPhoto, null,
                photoMemo != null ? photoMemo.text : string.Empty, "탐험 후기 사진");
            photoStatus.text = addedToReview
                ? "사진과 메모를 관찰 후기에 저장했습니다"
                : "사진은 기기에 저장했지만 관찰 후기 보관함에 기록하지 못했습니다";
            saveButton.interactable = false;
            if (retakeButton != null) retakeButton.gameObject.SetActive(true);
            if (finishButton != null) finishButton.gameObject.SetActive(true);
            saving = false;
        }
        catch (Exception exception)
        {
            Debug.LogError("Could not export the finale photo: " + exception);
            photoStatus.text = settings.saveFailedText;
            saveButton.interactable = true;
            saving = false;
        }
    }

    private IEnumerator PlayShutterFlash()
    {
        if (shutterFlash == null) yield break;
        shutterFlash.gameObject.SetActive(true);
        shutterFlash.color = new Color(0f, 0f, 0f, .9f);
        yield return new WaitForSecondsRealtime(.045f);
        shutterFlash.color = new Color(1f, 1f, 1f, .92f);
        float elapsed = 0f;
        while (elapsed < .18f)
        {
            elapsed += Time.unscaledDeltaTime;
            Color color = Color.white;
            color.a = Mathf.Lerp(.92f, 0f, Mathf.Clamp01(elapsed / .18f));
            shutterFlash.color = color;
            yield return null;
        }
        shutterFlash.gameObject.SetActive(false);
    }

    private void RetakePhoto()
    {
        if (finalPhoto != null) Destroy(finalPhoto);
        finalPhoto = null;
        photoTaken = false;
        saving = false;
        if (photoImage != null) photoImage.texture = null;
        if (photoMemo != null) photoMemo.text = string.Empty;
        if (photoStatus != null) photoStatus.text = string.Empty;
        if (saveButton != null) saveButton.interactable = true;
        if (retakeButton != null) retakeButton.gameObject.SetActive(false);
        if (finishButton != null) finishButton.gameObject.SetActive(false);
        if (photoGroup != null)
        {
            photoGroup.alpha = 0f;
            photoGroup.interactable = false;
            photoGroup.blocksRaycasts = false;
            photoGroup.gameObject.SetActive(false);
        }
        OpeningCutscene.IsPlaying = false;
        if (explorerCamera != null) explorerCamera.enabled = explorerCameraWasEnabled;
        if (explorerMover != null) explorerMover.enabled = explorerMoverWasEnabled;
        SetPhotoPromptVisible(true);
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void FinishPhotoMode()
    {
        if (explorerMover != null) explorerMover.MoveSpeed = previousMoveSpeed;
        photoModeEnabled = false;
        GameCompletionScene.LoadMainMenu();
    }

    private void PrepareAnimals()
    {
        HashSet<string> sequenceIds = new HashSet<string>(settings.animalIds ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
        foreach (Revealable animal in FindObjectsByType<Revealable>())
        {
            if (animal == null) continue;
            if (settings.hideAnimalsOutsideSequence && !sequenceIds.Contains(animal.RevealId))
            {
                hiddenAnimals.Add(animal.gameObject);
                animal.gameObject.SetActive(false);
                continue;
            }
            animal.SetTemporarilyUnpixelated();
            foreach (Behaviour behaviour in animal.GetComponentsInChildren<Behaviour>(true))
            {
                if (behaviour == null || behaviour is Animator || behaviour is Revealable || behaviour == this) continue;
                if (!previousAnimalBehaviourStates.ContainsKey(behaviour))
                    previousAnimalBehaviourStates.Add(behaviour, behaviour.enabled);
                behaviour.enabled = false;
            }
            foreach (Animator animator in animal.GetComponentsInChildren<Animator>(true))
            {
                if (animator == null) continue;
                animatorSpeed[animator] = animator.speed;
                animatorUpdateModes[animator] = animator.updateMode;
                animator.updateMode = AnimatorUpdateMode.UnscaledTime;
            }
        }
    }

    private void PauseForestSimulation()
    {
        // Pause scaled Forest simulation while this controller's cinematic uses unscaled time.
        Time.timeScale = 0f;
        // Keep the Forest camera's normal clear flags and culling mask so the world stays visible.
    }

    private void SetAnimalWalk(Revealable animal, bool walking)
    {
        if (animal == null) return;
        foreach (Animator animator in animal.GetComponentsInChildren<Animator>(true))
        {
            if (animator == null) continue;
            animator.speed = walking
                ? (animatorSpeed.TryGetValue(animator, out float speed) ? speed : 1f)
                : 0f;
            foreach (AnimatorControllerParameter parameter in animator.parameters)
            {
                if (parameter.type == AnimatorControllerParameterType.Float &&
                    (parameter.name.IndexOf("move", StringComparison.OrdinalIgnoreCase) >= 0 || parameter.name.IndexOf("speed", StringComparison.OrdinalIgnoreCase) >= 0))
                    animator.SetFloat(parameter.name, walking ? 1f : 0f);
            }
        }
    }

    private Revealable FindAnimal(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;
        foreach (Revealable animal in FindObjectsByType<Revealable>())
            if (animal != null && string.Equals(animal.RevealId, id, StringComparison.OrdinalIgnoreCase)) return animal;
        Debug.LogWarning("Ending sequence animal was not found: " + id);
        return null;
    }

    private float GroundHeight(Vector3 position)
    {
        Terrain terrain = Terrain.activeTerrain;
        if (terrain != null) return terrain.SampleHeight(position) + terrain.transform.position.y;
        if (Physics.Raycast(position + Vector3.up * 20f, Vector3.down, out RaycastHit hit, 60f)) return hit.point.y;
        return position.y;
    }

    private static Vector3 FlatForward(Quaternion rotation)
    {
        Vector3 forward = rotation * Vector3.forward;
        forward.y = 0f;
        return forward.sqrMagnitude > .001f ? forward.normalized : Vector3.forward;
    }

    private IEnumerator MoveCamera(Vector3 fromPosition, Quaternion fromRotation, Vector3 toPosition, Quaternion toRotation, float duration)
    {
        if (viewCamera == null) yield break;
        if (duration <= 0f)
        {
            viewCamera.transform.SetPositionAndRotation(toPosition, toRotation);
            yield break;
        }
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            viewCamera.transform.SetPositionAndRotation(Vector3.Lerp(fromPosition, toPosition, t), Quaternion.Slerp(fromRotation, toRotation, t));
            yield return null;
        }
        viewCamera.transform.SetPositionAndRotation(toPosition, toRotation);
    }

    private IEnumerator AimCameraAtDirection(Vector3 direction, float duration)
    {
        if (viewCamera == null) yield break;
        Quaternion from = viewCamera.transform.rotation;
        Quaternion to = Quaternion.LookRotation(direction.normalized, Vector3.up);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / Mathf.Max(.01f, duration)));
            viewCamera.transform.rotation = Quaternion.Slerp(from, to, t);
            yield return null;
        }
        viewCamera.transform.rotation = to;
    }

    private void BuildCanvas()
    {
        GameObject prefab = Resources.Load<GameObject>("EndingSequence/EndingSequenceUI");
        if (prefab != null)
        {
            GameObject instance = Instantiate(prefab);
            instance.name = "Ending Forest UI";
            EnsureGraphicRenderers(instance);
            RectTransform prefabRect = instance.GetComponent<RectTransform>();
            if (prefabRect != null)
            {
                Stretch(prefabRect);
                prefabRect.localScale = Vector3.one;
                prefabRect.localPosition = Vector3.zero;
            }
            uiView = instance.GetComponent<EndingSequencePrefabView>();
            if (uiView != null)
            {
                canvas = uiView.canvas;
                canvas.enabled = true;
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.overrideSorting = true;
                canvas.sortingOrder = 2100;
                canvasRect = canvas.transform as RectTransform;
                blackScreen = uiView.blackScreen;
                choiceGroup = uiView.choiceGroup;
                photoGroup = uiView.photoGroup;
                photoImage = uiView.photoPreview;
                photoStatus = uiView.photoStatus;
                saveButton = uiView.saveButton;
                blackScreen.color = new Color(0f, 0f, 0f, 1f);
                SetCentered(uiView.choicePanelFill.rectTransform, settings.panelSize);
                SetCentered(uiView.choicePanelEdges.rectTransform, settings.panelSize);
                SetCentered(uiView.photoPanelFill.rectTransform, new Vector2(1740f, 940f));
                SetCentered(uiView.photoPanelEdges.rectTransform, new Vector2(1740f, 940f));
                uiView.invitation.text = settings.invitation;
                uiView.invitation.font = settings.displayFont != null ? settings.displayFont : uiView.invitation.font;
                uiView.photoCaption.text = settings.photoCaption;
                uiView.photoCaption.font = settings.displayFont != null ? settings.displayFont : uiView.photoCaption.font;
                uiView.photoStatus.font = settings.displayFont != null ? settings.displayFont : uiView.photoStatus.font;
                Text yesLabel = uiView.yesButton.GetComponentInChildren<Text>(true);
                Text noLabel = uiView.noButton.GetComponentInChildren<Text>(true);
                Text saveLabel = uiView.saveButton.GetComponentInChildren<Text>(true);
                StyleEndingButton(uiView.yesButton);
                StyleEndingButton(uiView.noButton);
                StyleEndingButton(uiView.saveButton);
                if (yesLabel != null) { yesLabel.text = settings.yesText; yesLabel.font = settings.displayFont != null ? settings.displayFont : yesLabel.font; }
                if (noLabel != null) { noLabel.text = settings.noText; noLabel.font = settings.displayFont != null ? settings.displayFont : noLabel.font; }
                if (saveLabel != null) { saveLabel.text = settings.saveText; saveLabel.font = settings.displayFont != null ? settings.displayFont : saveLabel.font; }
                uiView.yesButton.onClick.RemoveAllListeners();
                uiView.noButton.onClick.RemoveAllListeners();
                saveButton.onClick.RemoveAllListeners();
                saveButton.onClick.AddListener(SaveFinalPhoto);
                EnsureEventSystem();
                EnsurePhotoControls();
                return;
            }
            Destroy(instance);
            Debug.LogWarning("Ending UI prefab has no EndingSequencePrefabView; using runtime fallback UI.");
        }

        GameObject canvasObject = new GameObject("Ending Forest UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 2100;
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = .5f;
        canvasRect = canvasObject.GetComponent<RectTransform>();
        EnsureEventSystem();
        blackScreen = MakeImage("Finale Fade to Black", canvasRect, Color.black);
        Stretch(blackScreen.rectTransform);
        blackScreen.color = new Color(0f, 0f, 0f, 1f);
        blackScreen.raycastTarget = false;
        BuildChoicePanel();
        BuildPhotoDisplay();
        EnsurePhotoControls();
    }

    private void BuildChoicePanel()
    {
        choiceGroup = MakeGroup("Editable Final Choice UI", canvasRect);
        Image fill = MakeImage("Cyan Panel Fill", choiceGroup.transform, Color.white);
        fill.sprite = Resources.Load<Sprite>("UI/IdentificationPanel/PanelFillBlue");
        fill.preserveAspect = false;
        SetCentered(fill.rectTransform, settings.panelSize);
        Image edge = MakeImage("Cyan Panel Edges", choiceGroup.transform, Color.white);
        edge.sprite = Resources.Load<Sprite>("UI/IdentificationPanel/PanelEdgesCyan");
        edge.preserveAspect = false;
        SetCentered(edge.rectTransform, settings.panelSize);
        Text invitation = MakeText("Editable Ending Invitation", choiceGroup.transform, settings.invitation, 48);
        invitation.rectTransform.anchorMin = new Vector2(.15f, .49f);
        invitation.rectTransform.anchorMax = new Vector2(.85f, .78f);
        invitation.rectTransform.offsetMin = invitation.rectTransform.offsetMax = Vector2.zero;
        MakeOctagonalButton("Yes Choice", settings.yesText, new Vector2(-190f, -125f), () => { });
        MakeOctagonalButton("No Choice", settings.noText, new Vector2(190f, -125f), () => { });
        choiceGroup.gameObject.SetActive(false);
    }

    private void MakeOctagonalButton(string objectName, string label, Vector2 position, UnityEngine.Events.UnityAction action)
    {
        GameObject buttonObject = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        rect.SetParent(choiceGroup.transform, false);
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
        rect.pivot = new Vector2(.5f, .5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = settings.choiceButtonSize;
        Image image = buttonObject.GetComponent<Image>();
        image.sprite = FieldGuidePresentation.OctagonalButtonSpriteForHeight(settings.choiceButtonSize.y);
        image.type = Image.Type.Sliced;
        image.color = new Color(0f, 0f, 0f, .8f);
        Button button = buttonObject.GetComponent<Button>();
        button.targetGraphic = image;
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1f, 1f, 1f, .9f);
        colors.pressedColor = new Color(.75f, .75f, .75f, .9f);
        button.colors = colors;
        button.onClick.AddListener(action);
        Text text = MakeText("Editable Button Label", buttonObject.transform, label, 34);
        Stretch(text.rectTransform);
    }

    private void BuildPhotoDisplay()
    {
        photoGroup = MakeGroup("Editable Final Photo UI", canvasRect);
        Image shade = MakeImage("Photo Stage Shade", photoGroup.transform, new Color(0f, 0f, 0f, .84f));
        Stretch(shade.rectTransform);
        Image panel = MakeImage("Photo Panel Fill", photoGroup.transform, Color.white);
        panel.sprite = Resources.Load<Sprite>("UI/IdentificationPanel/PanelFillBlue");
        SetCentered(panel.rectTransform, new Vector2(1740f, 940f));
        Image edges = MakeImage("Photo Panel Edges", photoGroup.transform, Color.white);
        edges.sprite = Resources.Load<Sprite>("UI/IdentificationPanel/PanelEdgesCyan");
        SetCentered(edges.rectTransform, new Vector2(1740f, 940f));
        GameObject photoObject = new GameObject("Final Photo Preview", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
        photoObject.transform.SetParent(photoGroup.transform, false);
        photoImage = photoObject.GetComponent<RawImage>();
        photoImage.raycastTarget = false;
        photoImage.rectTransform.anchorMin = new Vector2(.08f, .2f);
        photoImage.rectTransform.anchorMax = new Vector2(.76f, .88f);
        photoImage.rectTransform.offsetMin = photoImage.rectTransform.offsetMax = Vector2.zero;
        AspectRatioFitter fitter = photoObject.GetComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        Text caption = MakeText("Editable Final Photo Caption", photoGroup.transform, settings.photoCaption, 38);
        caption.rectTransform.anchorMin = new Vector2(.08f, .08f);
        caption.rectTransform.anchorMax = new Vector2(.76f, .17f);
        caption.rectTransform.offsetMin = caption.rectTransform.offsetMax = Vector2.zero;
        saveButton = CreatePhotoSaveButton();
        photoStatus = MakeText("Editable Photo Export Status", photoGroup.transform, "", 17);
        photoStatus.horizontalOverflow = HorizontalWrapMode.Wrap;
        photoStatus.rectTransform.anchorMin = new Vector2(.79f, .22f);
        photoStatus.rectTransform.anchorMax = new Vector2(.97f, .42f);
        photoStatus.rectTransform.offsetMin = photoStatus.rectTransform.offsetMax = Vector2.zero;
        photoGroup.gameObject.SetActive(false);
    }

    private void EnsurePhotoControls()
    {
        if (photoPrompt == null)
        {
            GameObject promptButton = new GameObject("Photo Prompt Button", typeof(RectTransform), typeof(Image), typeof(Button));
            RectTransform promptRect = promptButton.GetComponent<RectTransform>();
            promptRect.SetParent(canvasRect, false);
            promptRect.anchorMin = promptRect.anchorMax = new Vector2(.5f, .5f);
            promptRect.pivot = new Vector2(.5f, .5f);
            promptRect.anchoredPosition = new Vector2(0f, -30f);
            promptRect.sizeDelta = new Vector2(760f, 128f);
            Image promptImage = promptButton.GetComponent<Image>();
            promptImage.color = new Color(0f, 0f, 0f, 0f);
            promptImage.raycastTarget = true;
            Button captureButton = promptButton.GetComponent<Button>();
            captureButton.targetGraphic = promptImage;
            captureButton.onClick.AddListener(() => { if (!photoTaken && !saving) StartCoroutine(CaptureFinalPhoto()); });
            photoPrompt = MakeText("Photo Prompt Caption", promptButton.transform, "엔딩 사진 촬영해보세요", 42);
            photoPrompt.rectTransform.anchorMin = new Vector2(0f, .43f);
            photoPrompt.rectTransform.anchorMax = new Vector2(1f, 1f);
            photoPrompt.rectTransform.offsetMin = photoPrompt.rectTransform.offsetMax = Vector2.zero;
            photoPrompt.color = Color.white;
            photoPromptHint = MakeText("Photo Prompt Controls Hint", promptButton.transform, "스페이스 바 / 더블 클릭", 24);
            photoPromptHint.rectTransform.anchorMin = new Vector2(0f, 0f);
            photoPromptHint.rectTransform.anchorMax = new Vector2(1f, .43f);
            photoPromptHint.rectTransform.offsetMin = photoPromptHint.rectTransform.offsetMax = Vector2.zero;
            photoPromptHint.color = new Color(1f, 1f, 1f, .88f);
        }
        SetPhotoPromptVisible(false);

        if (shutterFlash == null)
        {
            shutterFlash = MakeImage("Photo Shutter Flash", canvasRect, Color.clear);
            Stretch(shutterFlash.rectTransform);
            shutterFlash.raycastTarget = false;
            shutterFlash.gameObject.SetActive(false);
        }
        if (photoMemo == null)
            photoMemo = CreatePhotoMemoInput(photoGroup.transform);

        if (photoStatus != null)
        {
            photoStatus.rectTransform.anchorMin = new Vector2(.79f, .82f);
            photoStatus.rectTransform.anchorMax = new Vector2(.97f, .95f);
            photoStatus.rectTransform.offsetMin = photoStatus.rectTransform.offsetMax = Vector2.zero;
            photoStatus.alignment = TextAnchor.MiddleCenter;
        }
        if (saveButton != null)
        {
            StyleEndingButton(saveButton);
            RectTransform rect = saveButton.transform as RectTransform;
            rect.anchorMin = new Vector2(.80f, .35f);
            rect.anchorMax = new Vector2(.96f, .45f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            Text label = saveButton.GetComponentInChildren<Text>(true);
            if (label != null) label.text = "기록 저장";
            saveButton.onClick.RemoveAllListeners();
            saveButton.onClick.AddListener(SaveFinalPhoto);
        }
        if (retakeButton == null)
            retakeButton = CreatePhotoActionButton("Retake Photo Button", "다시 촬영", new Vector2(.80f, .23f), new Vector2(.96f, .33f), RetakePhoto);
        if (finishButton == null)
            finishButton = CreatePhotoActionButton("Finish Photo Review Button", "메인 화면으로", new Vector2(.80f, .10f), new Vector2(.96f, .20f), FinishPhotoMode);
        Text finishLabel = finishButton.GetComponentInChildren<Text>(true);
        if (finishLabel != null) finishLabel.text = "메인 화면으로";
        StyleEndingButton(retakeButton);
        StyleEndingButton(finishButton);
        retakeButton.gameObject.SetActive(false);
        finishButton.gameObject.SetActive(false);

        if (photoClosingLine == null)
            photoClosingLine = photoGroup.transform.Find("Photo Closing Line")?.GetComponent<Text>();
        if (photoClosingLine == null)
        {
            photoClosingLine = MakeText("Photo Closing Line", photoGroup.transform,
                "관찰과 탐험이 계속되길, 당신의 세상이 더 선명해지길", 20);
            photoClosingLine.rectTransform.anchorMin = new Vector2(.77f, .005f);
            photoClosingLine.rectTransform.anchorMax = new Vector2(.99f, .09f);
            photoClosingLine.rectTransform.offsetMin = photoClosingLine.rectTransform.offsetMax = Vector2.zero;
            photoClosingLine.color = Color.white;
        }
    }

    private InputField CreatePhotoMemoInput(Transform parent)
    {
        GameObject inputObject = new GameObject("Photo Memo Input", typeof(RectTransform), typeof(Image), typeof(InputField));
        RectTransform rect = inputObject.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(.79f, .49f);
        rect.anchorMax = new Vector2(.97f, .78f);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        Image background = inputObject.GetComponent<Image>();
        background.color = new Color(.08f, .09f, .10f, .9f);
        GameObject valueObject = new GameObject("Memo Text", typeof(RectTransform), typeof(Text));
        RectTransform valueRect = valueObject.GetComponent<RectTransform>();
        valueRect.SetParent(inputObject.transform, false);
        valueRect.anchorMin = Vector2.zero; valueRect.anchorMax = Vector2.one;
        valueRect.offsetMin = new Vector2(12f, 10f); valueRect.offsetMax = new Vector2(-12f, -10f);
        Text value = valueObject.GetComponent<Text>();
        value.font = settings.displayFont != null ? settings.displayFont : Resources.Load<Font>("FieldEvidenceBook/Pretendard-SemiBold");
        if (value.font == null) value.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        value.fontSize = 20; value.color = settings.textColor; value.alignment = TextAnchor.UpperLeft;
        value.horizontalOverflow = HorizontalWrapMode.Wrap; value.verticalOverflow = VerticalWrapMode.Overflow;
        GameObject placeholderObject = new GameObject("Memo Placeholder", typeof(RectTransform), typeof(Text));
        RectTransform placeholderRect = placeholderObject.GetComponent<RectTransform>();
        placeholderRect.SetParent(inputObject.transform, false);
        placeholderRect.anchorMin = Vector2.zero; placeholderRect.anchorMax = Vector2.one;
        placeholderRect.offsetMin = new Vector2(12f, 10f); placeholderRect.offsetMax = new Vector2(-12f, -10f);
        Text placeholder = placeholderObject.GetComponent<Text>();
        placeholder.font = value.font; placeholder.fontSize = 18; placeholder.color = new Color(.78f, .8f, .79f, .7f);
        placeholder.text = "이 사진에 대한 메모를 적어 주세요";
        placeholder.alignment = TextAnchor.UpperLeft; placeholder.horizontalOverflow = HorizontalWrapMode.Wrap;
        InputField input = inputObject.GetComponent<InputField>();
        input.textComponent = value; input.placeholder = placeholder; input.lineType = InputField.LineType.MultiLineNewline;
        return input;
    }

    private void SetPhotoPromptVisible(bool visible)
    {
        if (photoPrompt != null) photoPrompt.gameObject.SetActive(visible);
        if (photoPromptHint != null) photoPromptHint.gameObject.SetActive(visible);
    }

    private Button CreatePhotoActionButton(string objectName, string label, Vector2 min, Vector2 max, UnityEngine.Events.UnityAction action)
    {
        GameObject buttonObject = new GameObject(objectName, typeof(RectTransform), typeof(Image), typeof(Button));
        RectTransform rect = buttonObject.GetComponent<RectTransform>(); rect.SetParent(photoGroup.transform, false);
        rect.anchorMin = min; rect.anchorMax = max; rect.offsetMin = rect.offsetMax = Vector2.zero;
        Image image = buttonObject.GetComponent<Image>(); image.sprite = FieldGuidePresentation.OctagonalButtonSpriteForHeight(settings.choiceButtonSize.y);
        image.type = Image.Type.Sliced; image.color = new Color(0f, 0f, 0f, .8f);
        Button button = buttonObject.GetComponent<Button>(); button.targetGraphic = image;
        button.onClick.AddListener(action);
        Text buttonLabel = MakeText(objectName + " Label", buttonObject.transform, label, 24);
        Stretch(buttonLabel.rectTransform);
        return button;
    }

    private Button CreatePhotoSaveButton()
    {
        GameObject buttonObject = new GameObject("Editable Save Photo Button", typeof(RectTransform), typeof(Image), typeof(Button));
        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        rect.SetParent(photoGroup.transform, false);
        rect.anchorMin = new Vector2(.80f, .46f);
        rect.anchorMax = new Vector2(.96f, .56f);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        Image image = buttonObject.GetComponent<Image>();
        image.sprite = FieldGuidePresentation.OctagonalButtonSpriteForHeight(settings.choiceButtonSize.y);
        image.type = Image.Type.Sliced;
        image.color = new Color(0f, 0f, 0f, .8f);
        Button button = buttonObject.GetComponent<Button>();
        button.targetGraphic = image;
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1f, 1f, 1f, .9f);
        colors.pressedColor = new Color(.75f, .75f, .75f, .9f);
        button.colors = colors;
        button.onClick.AddListener(SaveFinalPhoto);
        Text text = MakeText("Editable Save Label", buttonObject.transform, settings.saveText, 30);
        Stretch(text.rectTransform);
        return button;
    }

    private static void StyleEndingButton(Button button)
    {
        if (button == null) return;
        Image image = button.targetGraphic as Image;
        if (image == null) image = button.GetComponent<Image>();
        if (image != null) image.color = new Color(0f, 0f, 0f, .8f);
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1f, 1f, 1f, .9f);
        colors.pressedColor = new Color(.75f, .75f, .75f, .9f);
        button.colors = colors;
    }

    private Text MakeText(string objectName, Transform parent, string value, int size)
    {
        GameObject textObject = new GameObject(objectName, typeof(RectTransform), typeof(Text));
        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        Text text = textObject.GetComponent<Text>();
        text.font = settings.displayFont != null ? settings.displayFont : Resources.Load<Font>("FieldEvidenceBook/Pretendard-SemiBold");
        if (text.font == null) text.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        text.text = value;
        text.fontSize = size;
        text.color = settings.textColor;
        text.alignment = TextAnchor.MiddleCenter;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        return text;
    }

    private static Image MakeImage(string objectName, Transform parent, Color color)
    {
        GameObject imageObject = new GameObject(objectName, typeof(RectTransform), typeof(Image));
        RectTransform rect = imageObject.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        Image image = imageObject.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static CanvasGroup MakeGroup(string objectName, RectTransform parent)
    {
        GameObject groupObject = new GameObject(objectName, typeof(RectTransform), typeof(CanvasGroup));
        RectTransform rect = groupObject.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        Stretch(rect);
        CanvasGroup group = groupObject.GetComponent<CanvasGroup>();
        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false;
        return group;
    }

    private void GateGameplayCanvases()
    {
        foreach (Canvas candidate in Resources.FindObjectsOfTypeAll<Canvas>())
        {
            if (candidate == null || candidate == canvas || !candidate.gameObject.scene.IsValid()) continue;
            bool known = false;
            for (int i = 0; i < gatedCanvases.Count; i++)
                if (gatedCanvases[i].Key == candidate) { known = true; break; }
            if (!known) gatedCanvases.Add(new KeyValuePair<Canvas, bool>(candidate, candidate.enabled));
            candidate.enabled = false;
        }
    }

    private static void EnsureEventSystem()
    {
        EventSystem eventSystem = EventSystem.current != null ? EventSystem.current : FindAnyObjectByType<EventSystem>();
        if (eventSystem == null)
        {
            GameObject eventObject = new GameObject("Ending Event System", typeof(EventSystem));
            eventSystem = eventObject.GetComponent<EventSystem>();
        }
        InputSystemUIInputModule inputModule = eventSystem.GetComponent<InputSystemUIInputModule>();
        if (inputModule == null)
        {
            foreach (BaseInputModule module in eventSystem.GetComponents<BaseInputModule>()) module.enabled = false;
            inputModule = eventSystem.gameObject.AddComponent<InputSystemUIInputModule>();
            inputModule.AssignDefaultActions();
        }
        else inputModule.enabled = true;
    }

    private static Button FindButton(Transform root, string name)
    {
        foreach (Button button in root.GetComponentsInChildren<Button>(true))
            if (button.gameObject.name == name) return button;
        return null;
    }

    private static void EnsureGraphicRenderers(GameObject root)
    {
        if (root == null) return;
        foreach (Graphic graphic in root.GetComponentsInChildren<Graphic>(true))
            if (graphic != null && graphic.GetComponent<CanvasRenderer>() == null)
                graphic.gameObject.AddComponent<CanvasRenderer>();
        foreach (Button button in root.GetComponentsInChildren<Button>(true))
            if (button != null && button.targetGraphic == null)
                button.targetGraphic = button.GetComponent<Graphic>();
    }

    private IEnumerator FadeBlack(float from, float to, float duration)
    {
        blackScreen.gameObject.SetActive(true);
        blackScreen.transform.SetAsLastSibling();
        if (duration <= 0f) { blackScreen.color = new Color(0f, 0f, 0f, to); yield break; }
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            blackScreen.color = new Color(0f, 0f, 0f, Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / duration)));
            yield return null;
        }
        blackScreen.color = new Color(0f, 0f, 0f, to);
    }

    private static IEnumerator FadeGroup(CanvasGroup group, float from, float to, float duration)
    {
        group.gameObject.SetActive(true);
        group.alpha = from;
        if (duration <= 0f) { group.alpha = to; yield break; }
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            group.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / duration));
            yield return null;
        }
        group.alpha = to;
    }

    private static void SetCentered(RectTransform rect, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
        rect.pivot = new Vector2(.5f, .5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = size;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
}
