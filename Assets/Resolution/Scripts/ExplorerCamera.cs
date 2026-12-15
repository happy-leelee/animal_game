using UnityEngine;
using UnityEngine.InputSystem;

public sealed class ExplorerCamera : MonoBehaviour
{
    [SerializeField] private Transform target;
    [SerializeField] private bool startInThirdPerson;
    [SerializeField] private float mouseSensitivity = 0.12f;
    [SerializeField] private float followDistance = 4.4f;
    [SerializeField] private float followSmoothTime = 0.12f;
    [SerializeField] private float eyeHeight = 1.215f;
    [SerializeField] private float pitch;
    [SerializeField] private float minPitch = -35f;
    [SerializeField] private float maxPitch = 70f;
    private Vector3 followVelocity;
    private float yaw;
    private bool initialized;
    private bool thirdPerson;
    private Camera viewCamera;
    private Renderer[] targetRenderers;
    private bool binocularAiming;
    public bool IsThirdPerson => thirdPerson;
    public float EyeHeight { get => eyeHeight; set => eyeHeight = value; }
    public void SetTarget(Transform value) { target=value; initialized=false; CacheTargetRenderers(); }
    public void SetThirdPerson(bool value) { thirdPerson=value; ApplyViewState(); }
    public void SetBinocularAiming(bool value)
    {
        binocularAiming=value;
        if(value){Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;}
        else if(viewCamera!=null)viewCamera.fieldOfView=thirdPerson?58f:68f;
    }
    private void Awake() { viewCamera=GetComponent<Camera>(); if(target==null){var p=GameObject.FindGameObjectWithTag("Player");if(p!=null)target=p.transform;} CacheTargetRenderers(); if(GetComponent<BinocularObservation>()==null)gameObject.AddComponent<BinocularObservation>(); }
    private void Start(){thirdPerson=startInThirdPerson;InitializeAngles();ApplyViewState();UpdateCursorState();}
    private void Update()
    {
        if (target == null) return;

        bool blocked = BinocularObservation.IsCapturePaused || OpeningCutscene.IsPlaying || ObservationUI.IsOpen ||
            FieldObservationUI.IsOpen || ExplorerHud.IsExpanded || FieldGuideExperienceUI.IsOpen || FieldEvidenceBook.IsOpen;
        if (blocked)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            return;
        }

        Mouse mouse = Mouse.current;
        bool binocularLook = binocularAiming || BinocularObservation.IsActive;
        if (binocularLook)
        {
            // Keep the cursor captured and keep applying mouse look while the scope is active.
            if (Cursor.lockState != CursorLockMode.Locked) LockCursor();
        }
        else if (Cursor.lockState != CursorLockMode.Locked)
        {
            if (mouse != null && mouse.leftButton.wasPressedThisFrame) LockCursor();
            return;
        }

        if (mouse == null) return;
        Vector2 lookDelta = mouse.delta.ReadValue();
        yaw += lookDelta.x * mouseSensitivity;
        pitch = Mathf.Clamp(pitch - lookDelta.y * mouseSensitivity, minPitch, maxPitch);
    }
    private void LateUpdate()
    {
        if(target==null||BinocularObservation.IsCapturePaused||OpeningCutscene.IsPlaying)return;
        if(!initialized)InitializeAngles();
        Vector3 focus=target.position+Vector3.up*eyeHeight; Quaternion rot=Quaternion.Euler(pitch,yaw,0f);
        if(thirdPerson){Vector3 desired=focus-rot*Vector3.forward*followDistance;transform.position=Vector3.SmoothDamp(transform.position,desired,ref followVelocity,followSmoothTime);transform.rotation=Quaternion.LookRotation(focus-transform.position,Vector3.up);}
        else {transform.position=focus;transform.rotation=rot;}
    }
    private void InitializeAngles(){if(target==null)return;yaw=target.eulerAngles.y;initialized=true;followVelocity=Vector3.zero;}
    private void CacheTargetRenderers(){targetRenderers=target!=null?target.GetComponentsInChildren<Renderer>(true):null;}
    private void ApplyViewState(){if(viewCamera==null)viewCamera=GetComponent<Camera>();if(viewCamera!=null)viewCamera.fieldOfView=thirdPerson?58f:68f;if(targetRenderers==null||targetRenderers.Length==0)CacheTargetRenderers();if(targetRenderers!=null)foreach(var r in targetRenderers)if(r!=null)r.enabled=thirdPerson;followVelocity=Vector3.zero;}
    private void UpdateCursorState(){if(BinocularObservation.IsCapturePaused||OpeningCutscene.IsPlaying||ObservationUI.IsOpen||FieldObservationUI.IsOpen||ExplorerHud.IsExpanded||FieldGuideExperienceUI.IsOpen||FieldEvidenceBook.IsOpen){Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}else LockCursor();}
    private static void LockCursor(){Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;}
    private void OnDisable(){Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}
}
