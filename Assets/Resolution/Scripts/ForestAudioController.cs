using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Plays the forest ambience and distance-paced player footsteps in the Forest scene.</summary>
public sealed class ForestAudioController : MonoBehaviour
{
    private const float WindInterval = 30f;
    private const float FootstepSpacing = .72f;
    private static ForestAudioController instance;

    private AudioSource musicSource;
    private AudioSource windSource;
    private AudioSource footstepSource;
    private AudioClip musicClip;
    private AudioClip windClip;
    private AudioClip footstepClip;
    private Transform player;
    private CharacterController playerController;
    private Vector3 previousPlayerPosition;
    private float distanceSinceStep;
    private float nextFootstepClipTime;
    private Coroutine stopFootstepRoutine;
    private bool inForest;
    private bool windRoutineRunning;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void EnsureController()
    {
        if (FindAnyObjectByType<ForestAudioController>() != null) return;
        new GameObject("Forest Audio Controller").AddComponent<ForestAudioController>();
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        DontDestroyOnLoad(gameObject);

        musicClip = Resources.Load<AudioClip>("Dense Canopy Wind");
        windClip = Resources.Load<AudioClip>("wind sound");
        footstepClip = Resources.Load<AudioClip>("walking sound");

        musicSource = CreateSource("Forest Background Music", true, .32f);
        windSource = CreateSource("Forest Wind Gusts", false, .24f);
        footstepSource = CreateSource("Player Footsteps", false, .5f);
        FindPlayer();
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    private void Update()
    {
        bool shouldPlay = SceneManager.GetActiveScene().name == "Forest";
        if (shouldPlay != inForest)
        {
            inForest = shouldPlay;
            distanceSinceStep = 0f;
            if (inForest)
            {
                FindPlayer();
                if (musicClip != null && !musicSource.isPlaying)
                {
                    musicSource.clip = musicClip;
                    musicSource.Play();
                }
                if (!windRoutineRunning && windClip != null)
                {
                    windRoutineRunning = true;
                    StartCoroutine(WindCycle());
                }
            }
            else
            {
                musicSource.Stop();
                windSource.Stop();
                player = null;
                playerController = null;
            }
        }

        if (!inForest) return;
        if (musicClip != null && !musicSource.isPlaying && !OpeningCutscene.IsPlaying)
        {
            musicSource.clip = musicClip;
            musicSource.Play();
        }
        if (player == null) FindPlayer();
        PlayFootstepsFromMovement();
    }

    private AudioSource CreateSource(string sourceName, bool loop, float volume)
    {
        GameObject sourceObject = new GameObject(sourceName);
        sourceObject.transform.SetParent(transform, false);
        AudioSource source = sourceObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = loop;
        source.spatialBlend = 0f;
        source.volume = volume;
        return source;
    }

    private void FindPlayer()
    {
        GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
        if (playerObject == null)
        {
            ExplorerMover mover = FindAnyObjectByType<ExplorerMover>();
            if (mover != null) playerObject = mover.gameObject;
        }
        player = playerObject != null ? playerObject.transform : null;
        playerController = playerObject != null ? playerObject.GetComponent<CharacterController>() : null;
        if (player != null) previousPlayerPosition = player.position;
    }

    private void PlayFootstepsFromMovement()
    {
        if (player == null || footstepClip == null) return;
        Vector3 currentPosition = player.position;
        Vector3 delta = currentPosition - previousPlayerPosition;
        previousPlayerPosition = currentPosition;

        bool controlsPaused = OpeningCutscene.IsPlaying || ObservationUI.IsOpen || FieldObservationUI.IsOpen ||
            FieldGuideExperienceUI.IsOpen || FieldGuidePresentation.IsGuideOpen || ExplorerHud.IsExpanded ||
            FieldEvidenceBook.IsOpen || BinocularObservation.IsActive || BinocularObservation.IsCapturePaused;
        bool grounded = playerController == null || playerController.isGrounded;
        if (controlsPaused || !grounded)
        {
            distanceSinceStep = 0f;
            return;
        }

        delta.y = 0f;
        distanceSinceStep += delta.magnitude;
        while (distanceSinceStep >= FootstepSpacing)
        {
            distanceSinceStep -= FootstepSpacing;
            PlayShortFootstep();
        }
    }

    private void PlayShortFootstep()
    {
        const float effectDuration = .24f;
        if (footstepClip == null || footstepSource == null) return;
        if (stopFootstepRoutine != null) StopCoroutine(stopFootstepRoutine);
        footstepSource.Stop();
        if (footstepClip.length > effectDuration)
        {
            footstepSource.time = nextFootstepClipTime;
            nextFootstepClipTime += effectDuration;
            if (nextFootstepClipTime > footstepClip.length - effectDuration)
                nextFootstepClipTime = 0f;
        }
        footstepSource.Play();
        stopFootstepRoutine = StartCoroutine(StopFootstepAfter(effectDuration));
    }

    private IEnumerator StopFootstepAfter(float seconds)
    {
        yield return new WaitForSecondsRealtime(seconds);
        if (footstepSource != null) footstepSource.Stop();
        stopFootstepRoutine = null;
    }

    private IEnumerator WindCycle()
    {
        while (true)
        {
            if (!inForest || windClip == null)
            {
                yield return new WaitForSecondsRealtime(.5f);
                continue;
            }

            float clipLength = Mathf.Max(.1f, windClip.length);
            float fadeDuration = Mathf.Min(1.8f, clipLength * .3f);
            windSource.Stop();
            windSource.clip = windClip;
            windSource.volume = 0f;
            windSource.Play();

            yield return FadeWind(0f, .24f, fadeDuration);
            float holdDuration = Mathf.Max(0f, clipLength - fadeDuration * 2f);
            if (holdDuration > 0f) yield return new WaitForSecondsRealtime(holdDuration);
            yield return FadeWind(.24f, 0f, fadeDuration);
            windSource.Stop();

            float remainingInterval = Mathf.Max(0f, WindInterval - clipLength);
            if (remainingInterval > 0f) yield return new WaitForSecondsRealtime(remainingInterval);
        }
    }

    private IEnumerator FadeWind(float from, float to, float duration)
    {
        if (duration <= 0f)
        {
            windSource.volume = to;
            yield break;
        }
        float elapsed = 0f;
        while (elapsed < duration)
        {
            if (!inForest)
            {
                windSource.Stop();
                yield break;
            }
            elapsed += Time.unscaledDeltaTime;
            windSource.volume = Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / duration));
            yield return null;
        }
        windSource.volume = to;
    }
}
