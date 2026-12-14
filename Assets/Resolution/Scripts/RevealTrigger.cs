using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public sealed class RevealTrigger : MonoBehaviour
{
    [SerializeField] private List<string> revealIds = new List<string>();
    [SerializeField] private bool oneShot = true;
    private bool activated;

    private void Reset()
    {
        var trigger = GetComponent<Collider>();
        if (trigger != null)
            trigger.isTrigger = true;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (activated && oneShot)
            return;
        if (!other.CompareTag("Player") || RevealManager.Instance == null)
            return;
        activated = true;
        foreach (var id in revealIds)
            RevealManager.Instance.Reveal(id);
    }

    public void SetRevealIds(params string[] ids)
    {
        revealIds = new List<string>(ids);
    }
}
