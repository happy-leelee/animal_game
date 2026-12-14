using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed class OpeningCutscene : MonoBehaviour
{
    [SerializeField] private Transform player;
    [SerializeField] private Transform ship;
    [SerializeField] private Transform ramp;
    [SerializeField] private Transform rearHatch;
    [SerializeField] private Camera viewCamera;
    [SerializeField, Min(.1f)] private float shipHoverHeight=1.6f;
    [SerializeField, Min(.1f)] private float landingDuration=.65f;
    [SerializeField, Min(.1f)] private float exitDuration=1.35f;
    [SerializeField, Min(.1f)] private float doorDuration=.42f;
    [SerializeField, Min(.1f)] private float cameraBlendDuration=.45f;
    private ExplorerCamera explorerCamera;
    private ExplorerMover mover;
    private CharacterController characterController;
    private Renderer[] playerRenderers;
    private Vector3 landingGround;
    private Vector3 shipGroundPosition;
    private Quaternion rampClosed;
    private Quaternion hatchClosed;
    private bool finished;
    private bool skipRequested;
    public static bool IsPlaying { get; private set; }

    private void Awake()
    {
        if(player==null){var p=GameObject.FindGameObjectWithTag("Player");if(p!=null)player=p.transform;}
        if(ship==null)ship=transform.Find("Scout Ship");
        if(ship!=null){if(ramp==null)ramp=ship.Find("Hatch ramp");if(rearHatch==null)rearHatch=ship.Find("Rear hatch");}
        if(viewCamera==null)viewCamera=Camera.main;
    }
    private void Start(){if(player!=null&&ship!=null&&viewCamera!=null)StartCoroutine(Play());}
    private void Update()
    {
        if(!IsPlaying)return;
        var k=Keyboard.current;var m=Mouse.current;
        if((k!=null&&k.anyKey.wasPressedThisFrame)||(m!=null&&(m.leftButton.wasPressedThisFrame||m.rightButton.wasPressedThisFrame)))skipRequested=true;
    }
    private IEnumerator Play()
    {
        IsPlaying=true;yield return null;
        explorerCamera=viewCamera.GetComponent<ExplorerCamera>();mover=player.GetComponent<ExplorerMover>();characterController=player.GetComponent<CharacterController>();playerRenderers=player.GetComponentsInChildren<Renderer>(true);
        if(mover!=null)mover.enabled=false;if(characterController!=null)characterController.enabled=false;if(explorerCamera!=null)explorerCamera.enabled=false;
        foreach(var r in playerRenderers)if(r!=null)r.enabled=false;
        rampClosed=ramp!=null?ramp.localRotation:Quaternion.identity;hatchClosed=rearHatch!=null?rearHatch.localRotation:Quaternion.identity;
        landingGround=FindGround(ship.position);shipGroundPosition=new Vector3(ship.position.x,landingGround.y,ship.position.z);
        Vector3 hover=shipGroundPosition+Vector3.up*shipHoverHeight;ship.position=hover;
        player.SetPositionAndRotation(ship.TransformPoint(new Vector3(0,.72f,-1.8f)),ship.rotation*Quaternion.Euler(0,180,0));
        SetShot(ship.TransformPoint(new Vector3(6,4.2f,-7)),ship.position+Vector3.up*.5f,56);
        yield return new WaitForSeconds(.25f);
        if(skipRequested){Complete();yield break;}
        yield return AnimateShip(hover,shipGroundPosition+Vector3.up*.12f,landingDuration);
        if(skipRequested){Complete();yield break;}
        yield return AnimateDoors(true,doorDuration);
        foreach(var r in playerRenderers)if(r!=null)r.enabled=true;
        Vector3 start=ship.TransformPoint(new Vector3(0,.77f,-2.15f));
        Vector3 end=ship.TransformPoint(new Vector3(0,0,-5.05f));
        start=GroundRootHeight(start);end=GroundRootHeight(end);
        player.SetPositionAndRotation(start,ship.rotation*Quaternion.Euler(0,180,0));
        SetShot(ship.TransformPoint(new Vector3(4.8f,2.7f,-5.1f)),start+Vector3.up*.82f,55);
        yield return WalkDownRamp(start,end,exitDuration);
        player.position=GroundRootHeight(end);player.rotation=ship.rotation;
        if(skipRequested){Complete();yield break;}
        yield return AnimateDoors(false,doorDuration);
        yield return BlendToFirstPerson(cameraBlendDuration);
        Complete();
    }
    private IEnumerator AnimateShip(Vector3 from,Vector3 to,float duration)
    {
        float t=0;while(t<duration&&!skipRequested){t+=Time.deltaTime;float n=Mathf.SmoothStep(0,1,Mathf.Clamp01(t/duration));ship.position=Vector3.Lerp(from,to,n)+Vector3.up*Mathf.Sin(n*Mathf.PI)*.12f;SetShot(ship.TransformPoint(new Vector3(6,4.2f,-7)),ship.position+Vector3.up*.5f,56);yield return null;}ship.position=to;
    }
    private IEnumerator AnimateDoors(bool open,float duration)
    {
        Quaternion hatchStart=rearHatch!=null?rearHatch.localRotation:hatchClosed;
        Quaternion rampStart=ramp!=null?ramp.localRotation:rampClosed;
        Quaternion hatchTarget=open?hatchClosed*Quaternion.Euler(-66,0,0):hatchClosed;
        Quaternion rampTarget=open?rampClosed*Quaternion.Euler(58,0,0):rampClosed;
        float t=0;while(t<duration&&!skipRequested){t+=Time.deltaTime;float n=Mathf.SmoothStep(0,1,Mathf.Clamp01(t/duration));if(rearHatch!=null)rearHatch.localRotation=Quaternion.Slerp(hatchStart,hatchTarget,n);if(ramp!=null)ramp.localRotation=Quaternion.Slerp(rampStart,rampTarget,n);yield return null;}
        if(rearHatch!=null)rearHatch.localRotation=hatchTarget;if(ramp!=null)ramp.localRotation=rampTarget;
    }
    private IEnumerator WalkDownRamp(Vector3 from,Vector3 to,float duration)
    {
        float t=0;Quaternion facing=ship.rotation*Quaternion.Euler(0,180,0);
        while(t<duration&&!skipRequested){t+=Time.deltaTime;float n=Mathf.SmoothStep(0,1,Mathf.Clamp01(t/duration));Vector3 p=Vector3.Lerp(from,to,n);p.y=GroundRootHeight(p).y;player.position=p;player.rotation=Quaternion.Slerp(facing,ship.rotation,n);SetShot(ship.TransformPoint(new Vector3(4.8f,2.7f,-5.1f)),p+Vector3.up*.82f,55);yield return null;}
        player.position=GroundRootHeight(to);player.rotation=ship.rotation;
    }
    private IEnumerator BlendToFirstPerson(float duration)
    {
        Vector3 from=viewCamera.transform.position;Quaternion fromRot=viewCamera.transform.rotation;Vector3 to=player.position+Vector3.up*(explorerCamera!=null?explorerCamera.EyeHeight:1.215f);Quaternion toRot=Quaternion.LookRotation(player.forward,Vector3.up);float t=0;
        while(t<duration&&!skipRequested){t+=Time.deltaTime;float n=Mathf.SmoothStep(0,1,Mathf.Clamp01(t/duration));viewCamera.transform.SetPositionAndRotation(Vector3.Lerp(from,to,n),Quaternion.Slerp(fromRot,toRot,n));yield return null;}
        viewCamera.transform.SetPositionAndRotation(to,toRot);
    }
    private Vector3 FindGround(Vector3 near)
    {
        RaycastHit[] hits=Physics.RaycastAll(near+Vector3.up*30,Vector3.down,80,~0,QueryTriggerInteraction.Ignore);float nearest=float.MaxValue;Vector3 point=new Vector3(near.x,0,near.z);
        foreach(var h in hits){if(!IsGround(h.collider))continue;if(h.distance<nearest){nearest=h.distance;point=h.point;}}
        return point;
    }
    private Vector3 GroundRootHeight(Vector3 position)
    {
        Vector3 p=FindGround(position);float bottomOffset=characterController!=null?characterController.center.y-characterController.height*.5f:0f;return new Vector3(position.x,p.y-bottomOffset+0.015f,position.z);
    }
    private static bool IsGround(Collider c){return c is TerrainCollider||c!=null&&(c.name=="Meadow ground"||c.name=="Meandering trail"||c.name.Contains("Terrain • hidden surface"));}
    private void SetShot(Vector3 position,Vector3 focus,float fov){viewCamera.transform.SetPositionAndRotation(position,Quaternion.LookRotation(focus-position,Vector3.up));viewCamera.fieldOfView=fov;}
    private void Complete()
    {
        if(finished)return;finished=true;
        if(ship!=null)ship.position=shipGroundPosition+Vector3.up*.12f;
        if(ramp!=null)ramp.localRotation=rampClosed;if(rearHatch!=null)rearHatch.localRotation=hatchClosed;
        if(ship!=null){player.position=GroundRootHeight(ship.TransformPoint(new Vector3(0,0,-5.05f)));player.rotation=ship.rotation;}
        else player.position=GroundRootHeight(player.position);
        if(playerRenderers!=null)foreach(var r in playerRenderers)if(r!=null)r.enabled=true;
        if(characterController!=null)characterController.enabled=true;
        if(explorerCamera!=null){explorerCamera.SetTarget(player);explorerCamera.SetThirdPerson(false);explorerCamera.enabled=true;}
        if(mover!=null)mover.enabled=true;IsPlaying=false;enabled=false;
    }
    private void OnDisable(){if(IsPlaying&&!finished)Complete();}
}
