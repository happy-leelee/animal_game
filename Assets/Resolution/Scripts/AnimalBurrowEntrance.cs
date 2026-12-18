using UnityEngine;

[DisallowMultipleComponent]
public sealed class AnimalBurrowEntrance : MonoBehaviour
{
    [SerializeField] private Transform exitPoint;
    [SerializeField, Min(.1f)] private float useDuration = 10f;
    public Transform ExitPoint => exitPoint != null ? exitPoint : transform;
    public float UseDuration => useDuration;
    public void Configure(Transform exit, float duration = 10f) { exitPoint = exit; useDuration = Mathf.Clamp(duration, .1f, 10f); }
    private void OnTriggerEnter(Collider other)
    {
        Revealable animal = other.GetComponentInParent<Revealable>();
        if (animal == null || !animal.CanUseBurrows) return;
        AnimalBurrowBehavior behavior = animal.GetComponent<AnimalBurrowBehavior>();
        if (behavior == null) behavior = animal.gameObject.AddComponent<AnimalBurrowBehavior>();
        behavior.TryEnter(this);
    }
}
