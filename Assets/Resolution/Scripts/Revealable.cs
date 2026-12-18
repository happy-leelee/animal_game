using System;
using UnityEngine;
using UnityEngine.Events;

[DisallowMultipleComponent]
public sealed class Revealable : MonoBehaviour
{
    [SerializeField] private string revealId = "new_discovery";
    [SerializeField] private bool startRevealed;
    [SerializeField] private bool pixelateAsAnimal;
    [SerializeField] private bool startUnpixelated;
    [SerializeField] private bool canUseBurrows;
    [SerializeField] private UnityEvent onRevealed = new UnityEvent();

    private bool revealed;
    private bool hasStarted;
    private int originalLayer;
    private int unrevealedAnimalLayer;

    public string RevealId => revealId;
    public bool IsRevealed => revealed;
    public bool PixelatesAsAnimal => pixelateAsAnimal;
    public bool StartsUnpixelated => startUnpixelated;
    public bool CanUseBurrows => canUseBurrows;
    public UnityEvent OnRevealed => onRevealed;

    private void Awake()
    {
        originalLayer = gameObject.layer;
        unrevealedAnimalLayer = LayerMask.NameToLayer("UnrevealedAnimal");
        if (unrevealedAnimalLayer < 0)
            unrevealedAnimalLayer = originalLayer;
    }

    private void Start()
    {
        hasStarted = true;
        if (startRevealed)
            SetRevealedImmediate();
        else
            SetLayerRecursively(gameObject, InitialVisualLayer());
        RevealManager.Instance?.Register(this);
    }

    public void ConfigureRuntimeIdentity(string id, bool pixelateAnimal, bool beginUnpixelated)
    {
        if (string.IsNullOrWhiteSpace(id)) return;
        revealId = id;
        pixelateAsAnimal = pixelateAnimal;
        startUnpixelated = beginUnpixelated;
        if (!hasStarted) return;

        SetLayerRecursively(gameObject, InitialVisualLayer());
        RevealManager.Instance?.Register(this);
    }

    internal void BeginReveal()
    {
        if (revealed)
            return;
        SetLayerRecursively(gameObject, LayerMask.NameToLayer("Revealing"));
    }

    internal void CompleteReveal()
    {
        if (revealed)
            return;
        revealed = true;
        SetLayerRecursively(gameObject, LayerMask.NameToLayer("Revealed"));
        onRevealed?.Invoke();
    }

    internal void SetRevealedImmediate()
    {
        revealed = true;
        SetLayerRecursively(gameObject, LayerMask.NameToLayer("Revealed"));
    }

    internal void SetTemporarilyUnpixelated()
    {
        int revealedLayer = LayerMask.NameToLayer("Revealed");
        if (revealedLayer >= 0) SetLayerRecursively(gameObject, revealedLayer);
    }

    internal void ResetReveal()
    {
        revealed = false;
        SetLayerRecursively(gameObject, InitialVisualLayer());
    }

    private int InitialVisualLayer()
    {
        if (!pixelateAsAnimal) return originalLayer;
        if (startUnpixelated)
        {
            int revealedLayer = LayerMask.NameToLayer("Revealed");
            return revealedLayer >= 0 ? revealedLayer : originalLayer;
        }
        return unrevealedAnimalLayer;
    }

    private static void SetLayerRecursively(GameObject root, int layer)
    {
        if (layer < 0)
            return;
        root.layer = layer;
        foreach (Transform child in root.transform)
            SetLayerRecursively(child.gameObject, layer);
    }
}
