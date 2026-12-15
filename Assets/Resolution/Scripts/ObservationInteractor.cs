using UnityEngine;
using UnityEngine.InputSystem;

public sealed class ObservationInteractor : MonoBehaviour
{
    [SerializeField] private Transform player;
    [SerializeField,Min(1f)] private float wildlifeRange=2.8f;
    private void Awake(){if(player==null)player=transform;}
    private void Update()
    {
        var k=Keyboard.current;if(k==null||EndingSequenceState.IsActive||OpeningCutscene.IsPlaying||ObservationUI.IsOpen||FieldObservationUI.IsOpen||ExplorerHud.IsExpanded||FieldGuideExperienceUI.IsOpen||FieldEvidenceBook.IsOpen)return;
        if(k.spaceKey.wasPressedThisFrame){FieldEvidenceBook.CaptureCurrentView();return;}
        if(BinocularObservation.IsActive)return;
        if(k.eKey.wasPressedThisFrame)
        {
            if(LeafHarvestable.Nearest!=null){LeafHarvestable.Nearest.Begin();return;}
        }
        if(k.lKey.wasPressedThisFrame){var call=Nearest(WildlifeEvidenceType.Call);if(call!=null)OpenWildlife(call);}
    }
    private WildlifeEvidence Nearest(WildlifeEvidenceType type)
    {
        WildlifeEvidence best=null;float d=wildlifeRange*wildlifeRange;
        foreach(var item in FindObjectsByType<WildlifeEvidence>())
        {if(item.EvidenceType!=type)continue;float q=(item.transform.position-player.position).sqrMagnitude;if(q<d){d=q;best=item;}}
        return best;
    }
    private void OpenWildlife(WildlifeEvidence item)
    {
        if(item.EvidenceType==WildlifeEvidenceType.Call)
            FieldEvidenceBook.RecordSound(item.SpeciesId,item.FieldClue);
        if(RevealManager.Instance!=null)RevealManager.Instance.SetIdentificationTarget(item.SpeciesId);
        item.Inspect();
        var kind=item.EvidenceType==WildlifeEvidenceType.Tracks?ObservationKind.Tracks:ObservationKind.Sound;
        var def=ObservationUI.FindDefinition(kind,item.SpeciesId);
        if(def!=null)ObservationUI.Open(def,item.transform.position,item.SpeciesId,item.GeneratedClip,item.FieldClue);
        ExplorerHud.ReportEvidence(item.EvidenceType==WildlifeEvidenceType.Tracks?"발자국 관찰": "울음소리 관찰");
    }
}
