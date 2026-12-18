using UnityEngine;
using UnityEngine.EventSystems;

public sealed class FieldGuideSpeciesDragSource : MonoBehaviour, IBeginDragHandler, IEndDragHandler
{
    public string SpeciesName { get; set; }
    public static string DraggingSpeciesName { get; private set; }
    public void OnBeginDrag(PointerEventData eventData) { DraggingSpeciesName = SpeciesName; }
    public void OnEndDrag(PointerEventData eventData) { DraggingSpeciesName = null; }
}
