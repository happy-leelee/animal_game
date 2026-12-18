using UnityEngine;
using UnityEngine.UI;

/// <summary>Named references to the editable ending UI prefab elements.</summary>
public sealed class EndingSequencePrefabView : MonoBehaviour
{
    public Canvas canvas;
    public Image blackScreen;
    public CanvasGroup choiceGroup;
    public Image choicePanelFill;
    public Image choicePanelEdges;
    public Text invitation;
    public Button yesButton;
    public Button noButton;
    public CanvasGroup photoGroup;
    public Image photoPanelFill;
    public Image photoPanelEdges;
    public RawImage photoPreview;
    public Text photoCaption;
    public Button saveButton;
    public Text photoStatus;
}
