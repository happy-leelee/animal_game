using System;
using UnityEngine;

[CreateAssetMenu(menuName = "Wildlife Slice/Animal Presentation Registry")]
public sealed class AnimalPresentationRegistry : ScriptableObject
{
    [Serializable]
    public sealed class Presentation
    {
        public string speciesId;
        public string koreanName;
        public GameObject modelPrefab;
        public RuntimeAnimatorController idleController;
        public Material displayMaterial;
    }

    [SerializeField] private Presentation[] presentations = Array.Empty<Presentation>();
    public Presentation Find(string id)
    {
        foreach (Presentation item in presentations)
            if (item != null && string.Equals(item.speciesId, id, StringComparison.OrdinalIgnoreCase)) return item;
        return null;
    }

    public Presentation[] GetPresentations() => presentations ?? Array.Empty<Presentation>();

    public void SetPresentations(Presentation[] values) { presentations = values ?? Array.Empty<Presentation>(); }
}
