using UnityEngine;
using UnityEngine.EventSystems;

public sealed class FieldGuideSpeciesDropZone : MonoBehaviour, IDropHandler
{
    public FieldGuideSpeciesCatalogue Owner { get; set; }
    public void OnDrop(PointerEventData eventData)
    {
        if (Owner != null && !string.IsNullOrWhiteSpace(FieldGuideSpeciesDragSource.DraggingSpeciesName))
            Owner.SelectCandidate(FieldGuideSpeciesDragSource.DraggingSpeciesName);
    }
}
