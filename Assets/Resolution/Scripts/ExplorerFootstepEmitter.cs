using System.Collections.Generic;
using UnityEngine;

public sealed class ExplorerFootstepEmitter : MonoBehaviour
{
    [SerializeField] private Transform player;
    [SerializeField] private float spacing=.78f;
    [SerializeField] private Vector2 printSize=new Vector2(.18f,.32f);
    [SerializeField] private float lifetime=24f;
    [SerializeField] private Material printMaterial;
    private CharacterController controller;private Vector3 last;private float walked;private int side;private readonly Queue<GameObject> prints=new Queue<GameObject>();
    private void Awake(){if(player==null)player=transform;controller=player.GetComponent<CharacterController>();last=player.position;}
    private void Update()
    {
        if(OpeningCutscene.IsPlaying||ObservationUI.IsOpen||player==null)return;
        Vector3 delta=player.position-last;last=player.position;if(controller!=null&&!controller.isGrounded)return;delta.y=0;walked+=delta.magnitude;
        if(walked>=spacing){walked=0;CreatePrint();}
    }
    private void CreatePrint()
    {
        var go=new GameObject("Astronaut footprint",typeof(MeshFilter),typeof(MeshRenderer));go.transform.position=player.position+player.forward*(side==0?.13f:-.13f)+Vector3.up*1.5f;side=1-side;
        var mesh=new Mesh{name="Boot print on ground"};mesh.vertices=new[]{new Vector3(-printSize.x*.5f,0,-printSize.y*.5f),new Vector3(-printSize.x*.5f,0,printSize.y*.5f),new Vector3(printSize.x*.5f,0,printSize.y*.5f),new Vector3(printSize.x*.5f,0,-printSize.y*.5f)};mesh.uv=new[]{new Vector2(0,0),new Vector2(0,1),new Vector2(1,1),new Vector2(1,0)};mesh.triangles=new[]{0,1,2,0,2,3};mesh.RecalculateNormals();go.GetComponent<MeshFilter>().sharedMesh=mesh;
        var renderer=go.GetComponent<Renderer>();if(printMaterial!=null)renderer.sharedMaterial=printMaterial;else {var mat=new Material(Shader.Find("Universal Render Pipeline/Unlit"));mat.color=new Color(.26f,.22f,.17f,.72f);if(mat.HasProperty("_Surface"))mat.SetFloat("_Surface",1);if(mat.HasProperty("_ZWrite"))mat.SetFloat("_ZWrite",0);mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");renderer.sharedMaterial=mat;}
        var grounded=go.AddComponent<GroundedFootprint>();grounded.PlaceOnGround();Destroy(go,lifetime);prints.Enqueue(go);while(prints.Count>36){var old=prints.Dequeue();if(old!=null)Destroy(old);}
    }
}
