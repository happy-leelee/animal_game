using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public sealed class ExplorerMover : MonoBehaviour
{
    [SerializeField] private float moveSpeed=3.15f;
    [SerializeField] private float turnSpeed=12f;
    [SerializeField] private float gravity=-22f;
    private CharacterController controller;
    private float verticalVelocity;
    private void Awake(){controller=GetComponent<CharacterController>();}
    private void Update()
    {
        var keyboard=Keyboard.current;if(keyboard==null)return;
        Vector2 input=Vector2.zero;
        if(!FieldEvidenceBook.IsOpen&&!ExplorerHud.IsExpanded&&!ObservationUI.IsOpen&&!FieldObservationUI.IsOpen&&!OpeningCutscene.IsPlaying&&!BinocularObservation.IsActive&&!BinocularObservation.IsCapturePaused&&!FieldGuideExperienceUI.IsOpen){if(keyboard.wKey.isPressed)input.y++;if(keyboard.sKey.isPressed)input.y--;if(keyboard.dKey.isPressed)input.x++;if(keyboard.aKey.isPressed)input.x--;}
        input=Vector2.ClampMagnitude(input,1f);var cam=Camera.main;
        Vector3 f=cam!=null?cam.transform.forward:transform.forward;f.y=0;f.Normalize();Vector3 r=cam!=null?cam.transform.right:transform.right;r.y=0;r.Normalize();Vector3 dir=f*input.y+r*input.x;
        if(dir.sqrMagnitude>.001f)transform.rotation=Quaternion.Slerp(transform.rotation,Quaternion.LookRotation(dir),turnSpeed*Time.deltaTime);
        if(controller.isGrounded&&verticalVelocity<0)verticalVelocity=-2;verticalVelocity+=gravity*Time.deltaTime;Vector3 motion=dir*moveSpeed;motion.y=verticalVelocity;
        Vector3 movement=WildlifeSlice.ForestTreeCollisionGuard.ConstrainCharacterMotion(controller,motion*Time.deltaTime);controller.Move(movement);
    }
}
