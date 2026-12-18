using UnityEngine;

[DisallowMultipleComponent]
public sealed class LeafHarvestable : MonoBehaviour
{
    [SerializeField] private string targetId="oak_01";
    [SerializeField] private string displayName="활엽수 잎";
    [SerializeField] private string specimenVariant="oak";
    [SerializeField, Min(.5f)] private float interactionRange=2.8f;
    private static LeafHarvestable nearest;
    private static Transform player;
    private static int lastRefreshFrame=-1;
    public string TargetId=>targetId;
    public string DisplayName=>displayName;
    public string SpecimenVariant=>specimenVariant;
    public static LeafHarvestable Nearest=>nearest;
    public static void Configure(LeafHarvestable item,string id,string label,string variant){item.targetId=id;item.displayName=label;item.specimenVariant=variant;}
    private void Update(){if(player==null){var p=GameObject.FindGameObjectWithTag("Player");if(p!=null)player=p.transform;}}
    private void OnEnable()=>RefreshNearest();
    private void OnDisable(){if(nearest==this)nearest=null;RefreshNearest();}
    private void LateUpdate(){RefreshNearest();}
    private void RefreshNearest()
    {
        if(lastRefreshFrame==Time.frameCount)return;lastRefreshFrame=Time.frameCount;
        if(player==null){var p=GameObject.FindGameObjectWithTag("Player");if(p!=null)player=p.transform;}
        if(player==null)return;LeafHarvestable best=null;float d=interactionRange*interactionRange;
        foreach(var item in FindObjectsByType<LeafHarvestable>()){float q=(item.transform.position-player.position).sqrMagnitude;if(q<=d){best=item;d=q;}}
        if(best==nearest)return;nearest=best;ExplorerHud.SetNearbyLeafPrompt(best!=null?"E : 잎 채집" : string.Empty);
    }
    public void Begin()
    {
        if(RevealManager.Instance!=null)RevealManager.Instance.SetIdentificationTarget(targetId);
        var def=ObservationUI.FindDefinition(ObservationKind.Leaf,targetId);
        if(def==null){ExplorerHud.ReportEvidence(displayName+" 잎 표본");return;}
        ObservationUI.Open(def,transform.position,specimenVariant);
    }
}

public static class LeafSpecimenBuilder
{
    public static Mesh Build(string variant)
    {
        bool needle=variant=="pine";bool maple=variant=="maple";int lobes=maple?5:3;int segments=needle?8:28;
        var vertices=new System.Collections.Generic.List<Vector3>();var uv=new System.Collections.Generic.List<Vector2>();var triangles=new System.Collections.Generic.List<int>();
        vertices.Add(Vector3.zero);uv.Add(new Vector2(.5f,0));
        for(int i=0;i<=segments;i++)
        {
            float t=(float)i/segments;float y=needle?t:Mathf.Sin(t*Mathf.PI)*.5f+t*.5f;
            float half=needle?.035f:Mathf.Sin(t*Mathf.PI)*.27f;
            if(maple)half*=.82f+.18f*Mathf.Cos(t*lobes*2*Mathf.PI);
            vertices.Add(new Vector3(-half,y,0));uv.Add(new Vector2(0,t));vertices.Add(new Vector3(half,y,0));uv.Add(new Vector2(1,t));
        }
        for(int i=0;i<segments;i++){int a=1+i*2,b=a+1,c=a+2,d=a+3;triangles.AddRange(new[]{0,a,c,0,d,b});}
        var mesh=new Mesh{name="Observation leaf - "+variant};mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
    }
    public static Color ColorFor(string variant)=>variant=="pine"?new Color(.16f,.35f,.18f):variant=="maple"?new Color(.62f,.35f,.16f):new Color(.24f,.42f,.2f);
}
