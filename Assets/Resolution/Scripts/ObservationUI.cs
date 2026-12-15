using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public sealed class ObservationUI : MonoBehaviour
{
    private static ObservationUI instance;
    public static bool IsOpen { get; private set; }
    private Canvas canvas;
    private GameObject overlay;
    private RectTransform rightPanel;
    private RectTransform questionRoot;
    private Text title;
    private Text status;
    private Button saveButton;
    private Button replayButton;
    private RawImage specimenImage;
    private Camera previewCamera;
    private RenderTexture leafTexture;
    private Transform specimen;
    private AudioSource audioSource;
    private RectTransform soundCursor;
    private Texture2D generatedTexture;
    private ObservationDefinition definition;
    private Vector3 worldPosition;
    private string variant;
    private string fieldNote;
    private AudioClip sound;
    private bool dragging;
    private Vector2 lastPointer;
    private float zoom=4.1f;
    private Vector2 trackPan;

    public static ObservationDefinition FindDefinition(ObservationKind kind,string targetId)
    {
        string prefix=kind==ObservationKind.Leaf?"leaf_":kind==ObservationKind.Tracks?"tracks_":"sound_";
        return Resources.Load<ObservationDefinition>("Observations/"+prefix+targetId);
    }
    public static void Open(ObservationDefinition data,Vector3 position,string specimenVariant=null,AudioClip clip=null,string observedNote=null)
    {
        if(data==null)return;
        if(instance==null){var canvas=FindAnyObjectByType<Canvas>();if(canvas==null)return;instance=canvas.GetComponent<ObservationUI>();if(instance==null)instance=canvas.gameObject.AddComponent<ObservationUI>();}
        instance.Show(data,position,specimenVariant,clip,observedNote);
    }
    private void Awake(){instance=this;canvas=GetComponent<Canvas>();if(canvas==null)canvas=GetComponentInParent<Canvas>();BuildOverlay();}
    private void BuildOverlay()
    {
        overlay=new GameObject("Observation Mode",typeof(RectTransform),typeof(Image));var root=overlay.GetComponent<RectTransform>();root.SetParent(transform,false);root.anchorMin=Vector2.zero;root.anchorMax=Vector2.one;root.offsetMin=Vector2.zero;root.offsetMax=Vector2.zero;
        overlay.GetComponent<Image>().color=new Color(.035f,.045f,.04f,.96f);
        var view=Panel("Specimen View",root,new Vector2(0,0),new Vector2(.667f,1),new Color(.11f,.14f,.12f,1));
        specimenImage=MakeRaw("Specimen",view,new Vector2(.06f,.12f),new Vector2(.88f,.78f));
        replayButton=MakeButton("다시 듣기",view,new Vector2(.35f,.025f),new Vector2(.65f,.10f),ReplaySound);
        replayButton.gameObject.SetActive(false);
        title=MakeText("Observation Title",root,"관찰",24,Color.white,new Vector2(.03f,.94f),new Vector2(.61f,.99f),TextAnchor.MiddleLeft);
        rightPanel=Panel("Feature Questions",root,new Vector2(.667f,0),Vector2.one,new Color(.92f,.87f,.75f,1));
        MakeText("Feature Heading",rightPanel,"현장에서 확인한 단서",19,new Color(.25f,.19f,.13f),new Vector2(.05f,.93f),new Vector2(.9f,.99f),TextAnchor.MiddleLeft);
        questionRoot=new GameObject("Question List",typeof(RectTransform)).GetComponent<RectTransform>();questionRoot.SetParent(rightPanel,false);questionRoot.anchorMin=new Vector2(.04f,.17f);questionRoot.anchorMax=new Vector2(.96f,.91f);questionRoot.offsetMin=Vector2.zero;questionRoot.offsetMax=Vector2.zero;
        status=MakeText("Observation Status",rightPanel,"관찰한 단서는 자동으로 도감에 연결됩니다.",12,new Color(.35f,.29f,.2f),new Vector2(.05f,.11f),new Vector2(.9f,.17f),TextAnchor.MiddleCenter);
        saveButton=MakeButton("기록 저장",rightPanel,new Vector2(.08f,.035f),new Vector2(.84f,.065f),Save);
        MakeButton("Esc 닫기",root,new Vector2(.9f,.92f),new Vector2(.98f,.975f),Close);
        overlay.SetActive(false);
    }
    private void Show(ObservationDefinition data,Vector3 position,string specimenVariant,AudioClip clip,string observedNote)
    {
        definition=data;worldPosition=position;variant=string.IsNullOrEmpty(specimenVariant)?data.specimenVariant:specimenVariant;sound=clip;fieldNote=HideSpeciesName(observedNote);
        string label=data.kind==ObservationKind.Leaf?data.displayName:"현장 표본";
        title.text=label+" 관찰";foreach(Transform child in questionRoot)Destroy(child.gameObject);
        MakeText("Observed Field Clue",questionRoot,string.IsNullOrWhiteSpace(fieldNote)?"표본을 천천히 살펴보고 관찰 기록을 저장하세요.":fieldNote,18,new Color(.22f,.17f,.12f),new Vector2(.02f,.68f),new Vector2(.98f,.96f),TextAnchor.UpperLeft);
        MakeText("Observation Process Hint",questionRoot,"이 화면은 정답을 고르는 곳이 아닙니다.\n직접 본 흔적과 들은 소리를 기록해 도감 페이지를 복구합니다.",13,new Color(.35f,.29f,.2f),new Vector2(.02f,.42f),new Vector2(.98f,.65f),TextAnchor.UpperLeft);
        BuildSpecimen();overlay.transform.SetAsLastSibling();overlay.SetActive(true);IsOpen=true;Cursor.lockState=CursorLockMode.None;Cursor.visible=true;replayButton.gameObject.SetActive(data.kind==ObservationKind.Sound);
    }
    private void BuildSpecimen()
    {
        if(leafTexture!=null){leafTexture.Release();Destroy(leafTexture);leafTexture=null;}if(previewCamera!=null)Destroy(previewCamera.gameObject);if(specimen!=null)Destroy(specimen.gameObject);
        if(definition.kind==ObservationKind.Leaf)
        {
            int layer=30;var go=new GameObject("Leaf specimen preview",typeof(MeshFilter),typeof(MeshRenderer));go.layer=layer;specimen=go.transform;var mf=go.GetComponent<MeshFilter>();mf.sharedMesh=LeafSpecimenBuilder.Build(variant);var mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));mat.color=LeafSpecimenBuilder.ColorFor(variant);mat.SetFloat("_Cull",0);go.GetComponent<MeshRenderer>().sharedMaterial=mat;
            var vein=new GameObject("Leaf central vein",typeof(LineRenderer));vein.layer=layer;vein.transform.SetParent(specimen,false);var lr=vein.GetComponent<LineRenderer>();lr.positionCount=2;lr.SetPosition(0,new Vector3(0,0, -.012f));lr.SetPosition(1,new Vector3(0,1,-.012f));lr.startWidth=lr.endWidth=.008f;lr.material=new Material(Shader.Find("Sprites/Default"));lr.startColor=lr.endColor=new Color(.83f,.78f,.53f);
            leafTexture=new RenderTexture(768,768,16);var cg=new GameObject("Leaf observation camera");cg.layer=layer;previewCamera=cg.AddComponent<Camera>();previewCamera.enabled=false;previewCamera.clearFlags=CameraClearFlags.SolidColor;previewCamera.backgroundColor=new Color(.19f,.23f,.18f);previewCamera.cullingMask=1<<layer;previewCamera.targetTexture=leafTexture;previewCamera.transform.position=new Vector3(0,.5f,-zoom);previewCamera.transform.LookAt(Vector3.up*.5f);previewCamera.fieldOfView=30;specimenImage.texture=leafTexture;
        }
        else if(definition.kind==ObservationKind.Tracks){generatedTexture=MakePaw(definition.targetId);specimenImage.texture=generatedTexture;specimenImage.uvRect=new Rect(0,0,1,1);}
        else {generatedTexture=MakeWave(sound);specimenImage.texture=generatedTexture;BuildSoundCursor();audioSource=GetComponent<AudioSource>();if(audioSource==null)audioSource=gameObject.AddComponent<AudioSource>();}
    }
    private void Update()
    {
        if(!IsOpen)return;var k=Keyboard.current;var m=Mouse.current;if(k!=null&&k.escapeKey.wasPressedThisFrame){Close();return;}
        if(definition!=null&&definition.kind==ObservationKind.Leaf&&m!=null)
        {
            if(m.leftButton.wasPressedThisFrame){dragging=true;lastPointer=m.position.ReadValue();}if(m.leftButton.wasReleasedThisFrame)dragging=false;
            if(dragging){Vector2 p=m.position.ReadValue();Vector2 d=p-lastPointer;lastPointer=p;if(specimen!=null)specimen.Rotate(Vector3.up,d.x*.45f,Space.World);}
            if(m.scroll.ReadValue().y!=0){zoom=Mathf.Clamp(zoom-m.scroll.ReadValue().y*.002f,1.4f,7f);if(previewCamera!=null)previewCamera.transform.position=new Vector3(0,.5f,-zoom);}
            if(previewCamera!=null)previewCamera.Render();
        }
        if(definition!=null&&definition.kind==ObservationKind.Tracks&&m!=null){if(m.scroll.ReadValue().y!=0){float f=Mathf.Clamp(1f+m.scroll.ReadValue().y*.0015f,.8f,1.2f);specimenImage.uvRect=new Rect(specimenImage.uvRect.x,specimenImage.uvRect.y,Mathf.Clamp(specimenImage.uvRect.width*f,.55f,2.5f),Mathf.Clamp(specimenImage.uvRect.height*f,.55f,2.5f));}if(m.leftButton.wasPressedThisFrame){dragging=true;lastPointer=m.position.ReadValue();}if(m.leftButton.wasReleasedThisFrame)dragging=false;if(dragging){Vector2 d=m.position.ReadValue()-lastPointer;lastPointer=m.position.ReadValue();trackPan+=d*.001f;specimenImage.uvRect=new Rect(trackPan.x,trackPan.y,specimenImage.uvRect.width,specimenImage.uvRect.height);}}
        if(soundCursor!=null&&audioSource!=null&&audioSource.isPlaying){var rt=specimenImage.rectTransform;soundCursor.anchoredPosition=new Vector2(rt.rect.width*(audioSource.time/sound.length),0);}
    }
    private void BuildSoundCursor(){var o=new GameObject("Sound playback cursor",typeof(RectTransform),typeof(Image));soundCursor=o.GetComponent<RectTransform>();soundCursor.SetParent(specimenImage.transform,false);soundCursor.anchorMin=new Vector2(0,0);soundCursor.anchorMax=new Vector2(0,1);soundCursor.sizeDelta=new Vector2(3,0);o.GetComponent<Image>().color=Color.yellow;}
    public void ReplaySound(){if(sound!=null&&audioSource!=null){audioSource.Stop();audioSource.clip=sound;audioSource.Play();}}
    private void Save()
    {
        if(ObservationDatabase.Instance==null){status.text="관찰 저장 기능을 초기화하지 못했습니다.";return;}
        ObservationDatabase.Instance.SaveFieldNote(definition.targetId,definition.kind==ObservationKind.Leaf?definition.displayName:"미확인 생물 표본",definition.kind,worldPosition,fieldNote,
            definition.kind==ObservationKind.Leaf?"잎":definition.kind==ObservationKind.Tracks?"발자국":"울음소리");
        FieldGuideExperienceUI.RecordFieldObservation(definition.targetId,definition.kind,fieldNote,worldPosition);
        status.text="관찰 기록이 도감 페이지에 연결되었습니다";ExplorerHud.ReportEvidence("관찰 기록이 저장되었습니다");saveButton.interactable=false;
    }
    public void Close(){if(overlay!=null)overlay.SetActive(false);IsOpen=false;Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;}
    private static string HideSpeciesName(string value)
    {
        if(string.IsNullOrWhiteSpace(value))return value;
        return value.Replace("너구리", "미확인 생물").Replace("동고비", "작은 새").Replace("청딱다구리", "큰 새").Replace("울새", "작은 새").Replace("오소리", "포유류 표본");
    }
    private static RectTransform Panel(string n,Transform p,Vector2 a,Vector2 b,Color c){var g=new GameObject(n,typeof(RectTransform),typeof(Image));var r=g.GetComponent<RectTransform>();r.SetParent(p,false);r.anchorMin=a;r.anchorMax=b;r.offsetMin=Vector2.zero;r.offsetMax=Vector2.zero;g.GetComponent<Image>().color=c;return r;}
    private static RawImage MakeRaw(string n,Transform p,Vector2 a,Vector2 b){var g=new GameObject(n,typeof(RectTransform),typeof(RawImage));var r=g.GetComponent<RectTransform>();r.SetParent(p,false);r.anchorMin=a;r.anchorMax=b;r.offsetMin=Vector2.zero;r.offsetMax=Vector2.zero;var i=g.GetComponent<RawImage>();i.color=Color.white;return i;}
    private static Text MakeText(string n,Transform p,string value,int size,Color color,Vector2 a,Vector2 b,TextAnchor align){var g=new GameObject(n,typeof(RectTransform),typeof(Text));var r=g.GetComponent<RectTransform>();r.SetParent(p,false);r.anchorMin=a;r.anchorMax=b;r.offsetMin=Vector2.zero;r.offsetMax=Vector2.zero;var t=g.GetComponent<Text>();t.text=value;t.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");t.fontSize=size;t.color=color;t.alignment=align;t.horizontalOverflow=HorizontalWrapMode.Wrap;t.verticalOverflow=VerticalWrapMode.Truncate;return t;}
    private static Button MakeButton(string text,Transform p,Vector2 a,Vector2 b,UnityEngine.Events.UnityAction action){var g=new GameObject("Button "+text,typeof(RectTransform),typeof(Image),typeof(Button));var r=g.GetComponent<RectTransform>();r.SetParent(p,false);r.anchorMin=a;r.anchorMax=b;r.offsetMin=Vector2.zero;r.offsetMax=Vector2.zero;var im=g.GetComponent<Image>();im.color=new Color(.98f,.94f,.85f);var button=g.GetComponent<Button>();button.targetGraphic=im;button.onClick.AddListener(action);var label=MakeText("Label",r,text,11,new Color(.25f,.19f,.13f),Vector2.zero,Vector2.one,TextAnchor.MiddleCenter);label.raycastTarget=false;return button;}
    private static Texture2D MakePaw(string id)
    {
        var t=new Texture2D(256,256,TextureFormat.RGBA32,false);var clear=new Color(0,0,0,0);for(int y=0;y<256;y++)for(int x=0;x<256;x++)t.SetPixel(x,y,clear);
        Color c=new Color(.35f,.31f,.27f);Color claw=new Color(.58f,.51f,.39f);bool bird=id=="robin_01"||id=="nuthatch_01"||id=="woodpecker_01";bool badger=id=="badger_01";
        Ellipse(t,128,bird?95:105,bird?42:badger?68:58,bird?38:52,c);
        int[] offsets=badger?new[]{-58,-29,0,29,58}:bird?new[]{-46,0,46}:new[]{-42,-14,14,42};
        int toeY=badger?177:182;foreach(int offset in offsets){Ellipse(t,128+offset,toeY,badger?15:17,bird?24:26,c);for(int x=0;x<3;x++)t.SetPixel(128+offset+x-1,toeY+(bird?27:29),claw);}
        if(bird)Ellipse(t,128,50,12,22,c);
        t.Apply();return t;
    }
    private static void Ellipse(Texture2D t,int cx,int cy,int rx,int ry,Color c){for(int y=Mathf.Max(0,cy-ry);y<Mathf.Min(t.height,cy+ry);y++)for(int x=Mathf.Max(0,cx-rx);x<Mathf.Min(t.width,cx+rx);x++){float dx=(float)(x-cx)/rx,dy=(float)(y-cy)/ry;if(dx*dx+dy*dy<=1)t.SetPixel(x,y,c);}}
    private static Texture2D MakeWave(AudioClip clip)
    {
        var t=new Texture2D(768,320,TextureFormat.RGBA32,false);Color bg=new Color(.08f,.11f,.09f);Color wave=new Color(.6f,.77f,.46f);
        for(int y=0;y<t.height;y++)for(int x=0;x<t.width;x++)t.SetPixel(x,y,bg);
        float[] samples=null;if(clip!=null&&clip.samples>0){samples=new float[clip.samples*clip.channels];clip.GetData(samples,0);}
        for(int x=0;x<t.width;x++)
        {
            float magnitude=0;
            if(samples!=null){int from=x*samples.Length/t.width;int to=Mathf.Max(from+1,(x+1)*samples.Length/t.width);for(int i=from;i<Mathf.Min(to,samples.Length);i++)magnitude=Mathf.Max(magnitude,Mathf.Abs(samples[i]));}
            else magnitude=Mathf.Abs(Mathf.Sin(x*.13f)*.55f+Mathf.Sin(x*.037f)*.3f);
            int half=Mathf.Clamp(Mathf.RoundToInt(magnitude*145f),2,145);for(int y=160-half;y<=160+half;y++)t.SetPixel(x,y,wave);
        }
        t.Apply();return t;
    }
    private void OnDestroy(){if(leafTexture!=null){leafTexture.Release();Destroy(leafTexture);}if(previewCamera!=null)Destroy(previewCamera.gameObject);if(generatedTexture!=null)Destroy(generatedTexture);if(instance==this)instance=null;IsOpen=false;}
}
