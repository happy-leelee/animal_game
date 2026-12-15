using System.Collections.Generic;
using UnityEngine;

namespace WildlifeSlice
{
    /// <summary>Shared tree-to-tree flight, landing, head, and wing behavior for forest birds.</summary>
    public class BirdController : MonoBehaviour
    {
        public enum BirdState { Idle, Takeoff, Flying, Landing, Foraging, ExitingTrunk }
        private enum WingMode { Folded, PerchedFlick, Takeoff, Flying, LandingBrake }

        [Header("Flight and landing")]
        [SerializeField] protected List<BirdLandingPoint> landingPoints = new List<BirdLandingPoint>();
        [SerializeField] private string treeTag = "";
        [SerializeField] private string treeNameContains = "tree";
        [SerializeField, Min(0.1f)] protected float idleSecondsMin = 2f;
        [SerializeField, Min(0.1f)] protected float idleSecondsMax = 5f;
        [SerializeField, Min(0.1f)] protected float flightSpeed = 7f;
        [SerializeField, Min(0f)] protected float curveHeightPerMeter = 0.22f;
        [SerializeField] protected Vector2 curveHeightVariation = new Vector2(0.5f, 2f);
        [SerializeField, Min(0.1f)] protected float rotationSpeed = 5f;
        [SerializeField, Min(0.1f)] private float modelScale = 3.2f;
        [SerializeField] private float landingHoverOffset = 0.18f;
        [SerializeField, Min(0.05f)] private float flightTreeClearanceRadius = 0.24f;

        [Header("Wing rig")]
        [SerializeField] private Animator animator;
        [SerializeField] private Transform leftWing;
        [SerializeField] private Transform rightWing;
        [SerializeField] private Transform leftWingTip;
        [SerializeField] private Transform rightWingTip;
        [SerializeField] private Vector3 wingRotationAxis = Vector3.forward;
        [SerializeField] private float foldedWingAngle = -6f;
        [SerializeField] private float flightWingAngle = 42f;
        [SerializeField] private float perchedFlickAngle = 13f;
        [SerializeField, Min(1f)] private float flightWingFlapFrequency = 8f;
        [SerializeField, Min(1f)] private float perchedWingFlapFrequency = 12f;
        [SerializeField] private float takeoffSpreadAngle = 48f;
        [SerializeField] private float landingBrakeAngle = 52f;

        [Header("Head")]
        [SerializeField] private Transform head;
        [SerializeField, Range(0f, 60f)] private float headYawRange = 25f;
        [SerializeField, Range(0f, 40f)] private float headRollRange = 14f;
        [SerializeField, Range(0f, 50f)] private float headLookDownAngle = 24f;
        [SerializeField, Range(0.05f, 0.1f)] private float headSnapSeconds = 0.07f;
        [SerializeField] private Vector2 headSnapInterval = new Vector2(0.5f, 2f);

        protected BirdState currentState = BirdState.Idle;
        protected BirdLandingPoint currentPoint;
        protected BirdLandingPoint targetPoint;

        private readonly List<Transform> wingPivots = new List<Transform>(2);
        private readonly List<Quaternion> wingRestRotations = new List<Quaternion>(2);
        private readonly List<float> wingDirections = new List<float>(2);
        private Quaternion headOffset = Quaternion.identity;
        private Quaternion headCurrentOffset = Quaternion.identity;
        private Quaternion headBaseRotation = Quaternion.identity;
        private Vector3 flightStart;
        private Vector3 curveControlA;
        private Vector3 curveControlB;
        private Vector3 flightEnd;
        private Vector3 previousFlightDirection;
        private float flightDuration;
        private float flightElapsed;
        private float stateTimer;
        private float nextHeadSnapAt;
        private float flickTimer;
        private int flicksRemaining;
        private float flickPhase;
        private float takeoffElapsed;
        private float randomPhase;
        private float wingFlickUntil;
        private int headPoseIndex;
        private bool hasAnimatorFlightParameter;
        private string animatorFlightParameter;
        private Bounds forestFlightBounds;
        private bool hasForestFlightBounds;
        private readonly Dictionary<Transform, float> treeFlightHeightCaps = new Dictionary<Transform, float>();
        private float currentFlightHeightCap = float.PositiveInfinity;

        public BirdState State => currentState;
        public BirdLandingPoint CurrentLandingPoint => currentPoint;
        public bool HasWingRig => wingPivots.Count > 0;
        public float FlightWingFlapFrequency => flightWingFlapFrequency;
        public bool IsWingFlicking => flicksRemaining > 0 || Time.time < wingFlickUntil;
        public int HeadPoseIndex => headPoseIndex;

        protected virtual void Awake()
        {
            randomPhase = Random.value * 10f;
            if (animator == null) animator = GetComponentInChildren<Animator>();
            CacheAnimatorParameter();
            ResolveRigTransforms();
            CreateWingPivots();
            if (modelScale > 0f)
                transform.localScale *= modelScale;
        }

        protected virtual void Start()
        {
            if (landingPoints == null || landingPoints.Count == 0)
                landingPoints = BirdLandingPoint.FindOrCreate(treeTag, treeNameContains);
            landingPoints.RemoveAll(point => point == null);
            BuildForestFlightBounds();

            if (!HasAtLeastTwoTrees())
                Debug.LogWarning(name + " found fewer than two bird landing points. It will remain perched and idle.", this);

            currentPoint = ChooseInitialPoint();
            if (currentPoint != null)
            {
                currentPoint.TryReserve(this);
                currentFlightHeightCap = GetTreeFlightHeightCap(currentPoint);
                transform.position = GetLandingPosition(currentPoint);
                transform.rotation = GetPerchedRotation(currentPoint);
                OnLanded(currentPoint);
            }

            flickTimer = Random.Range(2f, 6f);
            ScheduleHeadSnap();
            if (currentState == BirdState.Idle)
                stateTimer = Random.Range(idleSecondsMin, Mathf.Max(idleSecondsMin, idleSecondsMax));
        }

        private void Update()
        {
            TickState();
            UpdateWings();
        }

        private void LateUpdate()
        {
            ApplyHeadOffsetAfterAnimator();
        }

        protected virtual void TickState()
        {
            switch (currentState)
            {
                case BirdState.Idle:
                    TickIdle();
                    break;
                case BirdState.Takeoff:
                    TickTakeoff();
                    break;
                case BirdState.Flying:
                    TickFlight();
                    break;
                case BirdState.Landing:
                    TickLanding();
                    break;
            }
        }

        protected virtual BirdLandingPoint ChooseLandingTarget()
        {
            List<BirdLandingPoint> candidates = GetAvailableLandingPoints(null);
            return candidates.Count > 0 ? candidates[Random.Range(0, candidates.Count)] : null;
        }

        protected virtual void OnLanded(BirdLandingPoint point)
        {
            currentPoint = point;
            currentState = BirdState.Idle;
            stateTimer = Random.Range(idleSecondsMin, Mathf.Max(idleSecondsMin, idleSecondsMax));
            headOffset = Quaternion.identity;
            headPoseIndex = 0;
        }

        protected virtual void ApplyPerchedPose(BirdLandingPoint point)
        {
            transform.rotation = GetPerchedRotation(point);
        }

        protected virtual Vector3 GetLandingPosition(BirdLandingPoint point)
        {
            return ClampToTreeHeight(point, point.transform.position + Vector3.up * landingHoverOffset);
        }

        protected Vector3 ClampToTreeHeight(BirdLandingPoint point, Vector3 position)
        {
            float cap = GetTreeFlightHeightCap(point);
            if (!float.IsInfinity(currentFlightHeightCap)) cap = Mathf.Min(cap, currentFlightHeightCap);
            if (!float.IsInfinity(cap)) position.y = Mathf.Min(position.y, cap);
            return position;
        }

        protected virtual Quaternion GetLandingRotation(BirdLandingPoint point)
        {
            return GetPerchedRotation(point);
        }

        protected void BeginTakeoff()
        {
            if (currentState != BirdState.Idle || landingPoints == null || !HasAtLeastTwoTrees())
            {
                stateTimer = Random.Range(idleSecondsMin, Mathf.Max(idleSecondsMin, idleSecondsMax));
                return;
            }

            BirdLandingPoint destination = ChooseLandingTarget();
            if (destination == null || !destination.TryReserve(this))
            {
                stateTimer = Random.Range(idleSecondsMin, Mathf.Max(idleSecondsMin, idleSecondsMax));
                return;
            }

            currentFlightHeightCap = Mathf.Min(GetTreeFlightHeightCap(currentPoint), GetTreeFlightHeightCap(destination));
            targetPoint = destination;
            if (currentPoint != null)
                currentPoint.Release(this);
            currentPoint = null;
            takeoffElapsed = 0f;
            currentState = BirdState.Takeoff;
            headOffset = Quaternion.identity;
            SetAnimatorFlying(true);
        }

        protected void SetHeadOffset(Quaternion offset)
        {
            headOffset = offset;
        }

        protected Quaternion MakeHeadOffset(float pitch, float yaw, float roll)
        {
            return Quaternion.Euler(pitch, yaw, roll);
        }

        protected void SetBirdState(BirdState state)
        {
            currentState = state;
        }

        /// <summary>Starts a clear, visible perch for the forest's temporary bird test mode.</summary>
        public void SetTestDisplayPerch(Vector3 worldPosition)
        {
            if (currentPoint != null)
                currentPoint.Release(this);
            if (targetPoint != null)
                targetPoint.Release(this);
            currentPoint = null;
            targetPoint = null;
            transform.SetPositionAndRotation(worldPosition, Quaternion.identity);
            currentState = BirdState.Idle;
            stateTimer = Random.Range(idleSecondsMin, Mathf.Max(idleSecondsMin, idleSecondsMax));
            SetAnimatorFlying(false);
        }

        protected List<BirdLandingPoint> GetAvailableLandingPoints(BirdLandingPoint.LandingType? onlyType)
        {
            List<BirdLandingPoint> available = new List<BirdLandingPoint>();
            foreach (BirdLandingPoint point in landingPoints)
            {
                if (point == null || (onlyType.HasValue && point.Type != onlyType.Value) || point.IsOccupied)
                    continue;
                if (currentPoint != null && point.TreeRoot == currentPoint.TreeRoot)
                    continue;
                available.Add(point);
            }
            return available;
        }

        private bool HasAtLeastTwoTrees()
        {
            HashSet<Transform> trees = new HashSet<Transform>();
            foreach (BirdLandingPoint point in landingPoints)
                if (point != null && point.TreeRoot != null)
                    trees.Add(point.TreeRoot);
            return trees.Count >= 2;
        }

        protected void SnapToTrunkPoint(BirdLandingPoint point, Vector3 outwardNormal, Vector3 surfacePoint, float surfaceOffset)
        {
            Vector3 normal = outwardNormal.sqrMagnitude > 0.001f ? outwardNormal.normalized : point.SurfaceNormal;
            transform.position = surfacePoint + normal * surfaceOffset;
            transform.rotation = Quaternion.LookRotation(-normal, Vector3.down);
            currentPoint = point;
        }

        protected void MarkTrunkForaging()
        {
            currentState = BirdState.Foraging;
            SetAnimatorFlying(false);
        }

        protected void BeginFlightFromCurrentPose()
        {
            currentState = BirdState.Idle;
            BeginTakeoff();
        }

        protected void ApplySmallWingTwitch(float amplitude = 0.65f)
        {
            wingFlickUntil = Time.time + 0.25f;
            ApplyWingPose(Mathf.Sin(Time.time * 27f + randomPhase) * amplitude, WingMode.PerchedFlick);
        }

        protected void ScheduleHeadSnap()
        {
            nextHeadSnapAt = Time.time + Random.Range(headSnapInterval.x, Mathf.Max(headSnapInterval.x, headSnapInterval.y));
        }

        protected void SetHeadSnap(float pitch, float yaw, float roll)
        {
            headOffset = MakeHeadOffset(pitch, yaw, roll);
            if (Mathf.Abs(pitch) > 15f)
                headPoseIndex = 3;
            else if (Mathf.Abs(yaw) > 8f)
                headPoseIndex = yaw < 0f ? 1 : 2;
            else
                headPoseIndex = 0;
        }

        /// <summary>Used by the mosaic presentation to capture animation poses.</summary>
        public void SetWingPoseForCapture(float phase, bool folded = false)
        {
            if (wingPivots.Count == 0)
                return;
            float angle = folded ? foldedWingAngle : phase * flightWingAngle;
            Vector3 axis = wingRotationAxis.sqrMagnitude > 0.001f ? wingRotationAxis.normalized : Vector3.forward;
            for (int i = 0; i < wingPivots.Count; i++)
                wingPivots[i].localRotation = wingRestRotations[i] * Quaternion.AngleAxis(angle * wingDirections[i], axis);
        }

        public void SetHeadPoseForCapture(int pose)
        {
            headPoseIndex = Mathf.Clamp(pose, 0, 3);
            float yaw = headPoseIndex == 1 ? -headYawRange : headPoseIndex == 2 ? headYawRange : headPoseIndex == 3 ? headYawRange * 0.35f : 0f;
            float pitch = headPoseIndex == 3 ? -headLookDownAngle : 0f;
            float roll = headPoseIndex == 3 ? headRollRange * 0.5f : 0f;
            headOffset = MakeHeadOffset(pitch, yaw, roll);
            headCurrentOffset = headOffset;
            if (head != null)
                head.localRotation = headBaseRotation * headOffset;
        }

        protected virtual BirdLandingPoint ChooseInitialPoint()
        {
            List<BirdLandingPoint> available = new List<BirdLandingPoint>();
            foreach (BirdLandingPoint point in landingPoints)
                if (point != null && !point.IsOccupied)
                    available.Add(point);
            return available.Count > 0 ? available[Random.Range(0, available.Count)] : null;
        }

        private void TickIdle()
        {
            stateTimer -= Time.deltaTime;
            TickCommonPerchedHead();
            TickPerchedWingFlick();
            if (stateTimer <= 0f)
                BeginTakeoff();
        }

        private void TickCommonPerchedHead()
        {
            if (head == null || Time.time < nextHeadSnapAt)
                return;
            float pitch = Random.value < 0.2f ? -headLookDownAngle : Random.Range(-7f, 8f);
            float yaw = Random.Range(-headYawRange, headYawRange);
            float roll = Random.Range(-headRollRange, headRollRange);
            SetHeadSnap(pitch, yaw, roll);
            ScheduleHeadSnap();
        }

        private void TickPerchedWingFlick()
        {
            if (flicksRemaining <= 0)
            {
                flickTimer -= Time.deltaTime;
                if (flickTimer <= 0f)
                {
                    flicksRemaining = Random.Range(2, 5);
                    flickPhase = 0f;
                }
                return;
            }

            flickPhase += Time.deltaTime * perchedWingFlapFrequency;
            ApplyWingPose(Mathf.Sin(flickPhase * Mathf.PI * 2f), WingMode.PerchedFlick);
            if (flickPhase >= 1f)
            {
                flicksRemaining--;
                flickPhase = 0f;
                if (flicksRemaining <= 0)
                    flickTimer = Random.Range(2f, 6f);
            }
        }

        private void TickTakeoff()
        {
            takeoffElapsed += Time.deltaTime;
            float t = Mathf.Clamp01(takeoffElapsed / 0.38f);
            float eased = t * t;
            transform.position += Vector3.up * (Time.deltaTime * Mathf.Lerp(0.5f, 2.2f, eased));
            if (!float.IsInfinity(currentFlightHeightCap)) transform.position = ClampY(transform.position, currentFlightHeightCap);
            ApplyWingPose(Mathf.Sin(Time.time * flightWingFlapFrequency * Mathf.PI * 2f), WingMode.Takeoff);
            if (t < 1f)
                return;

            if (targetPoint == null)
            {
                currentState = BirdState.Idle;
                return;
            }
            StartCurvedFlight();
        }

        private void StartCurvedFlight()
        {
            flightStart = transform.position;
            flightEnd = GetLandingPosition(targetPoint);
            Vector3 delta = flightEnd - flightStart;
            float distance = delta.magnitude;
            float curveHeight = Mathf.Max(1f, distance * curveHeightPerMeter) + Random.Range(curveHeightVariation.x, curveHeightVariation.y);
            Vector3 side = Vector3.Cross(Vector3.up, delta.normalized);
            if (side.sqrMagnitude < 0.001f) side = transform.right;
            side.Normalize();
            float lateral = Random.Range(-1.2f, 1.2f);
            for (int attempt = 0; attempt < 12; attempt++)
            {
                curveControlA = flightStart + Vector3.up * curveHeight * 0.8f + side * lateral;
                curveControlB = flightEnd + Vector3.up * curveHeight + side * (lateral * 0.55f);
                KeepControlPointInsideForest(ref curveControlA);
                KeepControlPointInsideForest(ref curveControlB);
                if (!FlightCurveIntersectsTree()) break;
                curveHeight += 2f;
            }
            flightDuration = Mathf.Max(0.9f, distance / Mathf.Max(0.1f, flightSpeed));
            flightElapsed = 0f;
            previousFlightDirection = transform.forward;
            currentState = BirdState.Flying;
        }

        private void BuildForestFlightBounds()
        {
            hasForestFlightBounds = false;
            treeFlightHeightCaps.Clear();
            foreach (BirdLandingPoint point in landingPoints)
            {
                if (point == null) continue;
                Vector3 position = point.transform.position;
                if (!hasForestFlightBounds)
                {
                    forestFlightBounds = new Bounds(position, Vector3.zero);
                    hasForestFlightBounds = true;
                }
                else
                    forestFlightBounds.Encapsulate(position);

                Transform tree = point.TreeRoot;
                if (tree != null && !treeFlightHeightCaps.ContainsKey(tree))
                {
                    Renderer[] renderers = tree.GetComponentsInChildren<Renderer>(true);
                    if (renderers.Length > 0)
                    {
                        Bounds treeBounds = renderers[0].bounds;
                        for (int i = 1; i < renderers.Length; i++) treeBounds.Encapsulate(renderers[i].bounds);
                        treeFlightHeightCaps[tree] = treeBounds.min.y + treeBounds.size.y * .7f;
                    }
                }
            }
        }

        private float GetTreeFlightHeightCap(BirdLandingPoint point)
        {
            if (point != null && point.TreeRoot != null && treeFlightHeightCaps.TryGetValue(point.TreeRoot, out float cap))
                return cap;
            return float.PositiveInfinity;
        }

        private void KeepControlPointInsideForest(ref Vector3 point)
        {
            if (!hasForestFlightBounds) return;
            const float edgeMargin = .35f;
            point.x = ClampWithin(point.x, forestFlightBounds.min.x, forestFlightBounds.max.x, edgeMargin);
            point.z = ClampWithin(point.z, forestFlightBounds.min.z, forestFlightBounds.max.z, edgeMargin);
            if (!float.IsInfinity(currentFlightHeightCap)) point.y = Mathf.Min(point.y, currentFlightHeightCap);
        }

        private static Vector3 ClampY(Vector3 position, float maximumY)
        {
            position.y = Mathf.Min(position.y, maximumY);
            return position;
        }

        private static float ClampWithin(float value, float minimum, float maximum, float margin)
        {
            float low = minimum + margin;
            float high = maximum - margin;
            if (low > high) return (minimum + maximum) * .5f;
            return Mathf.Clamp(value, low, high);
        }

        private bool FlightCurveIntersectsTree()
        {
            for (int i = 0; i < 12; i++)
            {
                float t = Mathf.Lerp(0.22f, 0.78f, i / 11f);
                Vector3 sample = CubicBezier(flightStart, curveControlA, curveControlB, flightEnd, t);
                foreach (Collider obstacle in Physics.OverlapSphere(sample, flightTreeClearanceRadius,
                             Physics.AllLayers, QueryTriggerInteraction.Ignore))
                {
                    if (WildlifeSlice.ForestTreeCollisionGuard.IsTreeCollider(obstacle))
                        return true;
                }
            }
            return false;
        }

        private void TickFlight()
        {
            flightElapsed += Time.deltaTime;
            float linearT = Mathf.Clamp01(flightElapsed / flightDuration);
            float t = linearT * linearT * (3f - 2f * linearT);
            transform.position = CubicBezier(flightStart, curveControlA, curveControlB, flightEnd, t);
            if (!float.IsInfinity(currentFlightHeightCap)) transform.position = ClampY(transform.position, currentFlightHeightCap);
            Vector3 tangent = CubicBezierTangent(flightStart, curveControlA, curveControlB, flightEnd, t).normalized;
            if (tangent.sqrMagnitude > 0.001f)
            {
                float turn = Vector3.SignedAngle(previousFlightDirection, tangent, Vector3.up);
                float bank = Mathf.Clamp(-turn * 0.35f, -16f, 16f);
                Quaternion desired = Quaternion.LookRotation(tangent, Vector3.up) * Quaternion.Euler(0f, 0f, bank);
                transform.rotation = Quaternion.Slerp(transform.rotation, desired, Time.deltaTime * rotationSpeed);
                previousFlightDirection = tangent;
            }

            float wingPhase = Mathf.Sin(Time.time * flightWingFlapFrequency * Mathf.PI * 2f + randomPhase);
            ApplyWingPose(wingPhase, linearT > 0.78f ? WingMode.LandingBrake : WingMode.Flying);
            if (linearT >= 1f)
                currentState = BirdState.Landing;
        }

        private void TickLanding()
        {
            if (targetPoint == null)
            {
                currentState = BirdState.Idle;
                return;
            }

            Vector3 landingPosition = GetLandingPosition(targetPoint);
            transform.position = Vector3.MoveTowards(transform.position, landingPosition, Time.deltaTime * flightSpeed * 0.25f);
            Quaternion desiredRotation = GetLandingRotation(targetPoint);
            transform.rotation = Quaternion.Slerp(transform.rotation, desiredRotation, Time.deltaTime * rotationSpeed);
            ApplyWingPose(Mathf.Sin(Time.time * flightWingFlapFrequency * Mathf.PI * 2f) * 0.15f, WingMode.LandingBrake);

            if (Vector3.Distance(transform.position, landingPosition) > 0.025f)
                return;

            transform.position = landingPosition;
            transform.rotation = desiredRotation;
            BirdLandingPoint landed = targetPoint;
            targetPoint = null;
            SetAnimatorFlying(false);
            OnLanded(landed);
        }

        private void UpdateWings()
        {
            if (wingPivots.Count == 0 || HasUsableWingAnimator())
                return;
            if (currentState == BirdState.Idle && flicksRemaining <= 0)
                ApplyWingPose(0f, WingMode.Folded);
        }

        private void ApplyWingPose(float phase, WingMode mode)
        {
            if (wingPivots.Count == 0 || HasUsableWingAnimator())
                return;
            float angle = mode switch
            {
                WingMode.Folded => foldedWingAngle,
                WingMode.PerchedFlick => phase * perchedFlickAngle,
                WingMode.Takeoff => Mathf.Lerp(takeoffSpreadAngle, flightWingAngle, Mathf.Abs(phase)),
                WingMode.Flying => phase * flightWingAngle,
                WingMode.LandingBrake => landingBrakeAngle + phase * 8f,
                _ => foldedWingAngle
            };
            Vector3 axis = wingRotationAxis.sqrMagnitude > 0.001f ? wingRotationAxis.normalized : Vector3.forward;
            for (int i = 0; i < wingPivots.Count; i++)
            {
                Quaternion desired = wingRestRotations[i] * Quaternion.AngleAxis(angle * wingDirections[i], axis);
                wingPivots[i].localRotation = Quaternion.Slerp(wingPivots[i].localRotation, desired, Time.deltaTime * 30f);
            }
        }

        private void ApplyHeadOffsetAfterAnimator()
        {
            if (head == null)
                return;
            float angle = Quaternion.Angle(headCurrentOffset, headOffset);
            if (angle > 0.01f)
                headCurrentOffset = Quaternion.RotateTowards(headCurrentOffset, headOffset,
                    angle * Time.deltaTime / Mathf.Max(0.05f, headSnapSeconds));
            if (animator != null && animator.runtimeAnimatorController != null)
                head.localRotation *= headCurrentOffset;
            else
                head.localRotation = headBaseRotation * headCurrentOffset;
        }

        private void ResolveRigTransforms()
        {
            if (leftWing == null) leftWing = FindPart("Wing Left");
            if (rightWing == null) rightWing = FindPart("Wing Right");
            if (leftWingTip == null) leftWingTip = FindPart("Wing Tip Left");
            if (rightWingTip == null) rightWingTip = FindPart("Wing Tip Right");
            if (head == null) head = FindPart("Head");
            if (head != null) headBaseRotation = head.localRotation;
        }

        private Transform FindPart(string partName)
        {
            foreach (Transform child in GetComponentsInChildren<Transform>(true))
                if (child.name == partName)
                    return child;
            return null;
        }

        private void CreateWingPivots()
        {
            CreateWingPivot(ref leftWing, leftWingTip, "Left", 1f);
            CreateWingPivot(ref rightWing, rightWingTip, "Right", -1f);
        }

        private void CreateWingPivot(ref Transform wing, Transform tip, string side, float direction)
        {
            if (wing == null || wing.parent == null)
                return;
            if (wing.parent.name == side + " Wing Flap Pivot")
            {
                wingPivots.Add(wing.parent);
                wingRestRotations.Add(wing.parent.localRotation);
                wingDirections.Add(direction);
                return;
            }

            Transform parent = wing.parent;
            Vector3 wingPosition = wing.localPosition;
            GameObject pivotObject = new GameObject(side + " Wing Flap Pivot");
            Transform pivot = pivotObject.transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = new Vector3(wingPosition.x * 0.6f, wingPosition.y, wingPosition.z + 0.02f);
            pivot.localRotation = Quaternion.identity;
            pivot.localScale = Vector3.one;
            wing.SetParent(pivot, true);
            if (tip != null && tip.parent == parent)
                tip.SetParent(pivot, true);

            wing = pivot;
            wingPivots.Add(pivot);
            wingRestRotations.Add(pivot.localRotation);
            wingDirections.Add(direction);
        }

        private Quaternion GetPerchedRotation(BirdLandingPoint point)
        {
            if (point == null)
                return transform.rotation;
            Vector3 forward = point.Type == BirdLandingPoint.LandingType.Trunk ? -point.SurfaceNormal : point.transform.forward;
            if (forward.sqrMagnitude < 0.001f) forward = transform.forward;
            return Quaternion.LookRotation(forward.normalized, Vector3.up);
        }

        private void CacheAnimatorParameter()
        {
            if (animator == null || animator.runtimeAnimatorController == null)
                return;
            foreach (AnimatorControllerParameter parameter in animator.parameters)
            {
                if (parameter.type != AnimatorControllerParameterType.Bool)
                    continue;
                if (parameter.name == "IsFlying" || parameter.name == "isFlying")
                {
                    hasAnimatorFlightParameter = true;
                    animatorFlightParameter = parameter.name;
                    return;
                }
            }
        }

        private void SetAnimatorFlying(bool flying)
        {
            if (animator != null && animator.runtimeAnimatorController != null && hasAnimatorFlightParameter)
                animator.SetBool(animatorFlightParameter, flying);
        }

        private bool HasUsableWingAnimator()
        {
            return animator != null && animator.runtimeAnimatorController != null && hasAnimatorFlightParameter;
        }

        private static Vector3 CubicBezier(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
        {
            float u = 1f - t;
            return u * u * u * a + 3f * u * u * t * b + 3f * u * t * t * c + t * t * t * d;
        }

        private static Vector3 CubicBezierTangent(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
        {
            float u = 1f - t;
            return 3f * u * u * (b - a) + 6f * u * t * (c - b) + 3f * t * t * (d - c);
        }

        private void OnDestroy()
        {
            if (currentPoint != null) currentPoint.Release(this);
            if (targetPoint != null) targetPoint.Release(this);
        }

        private void OnDrawGizmosSelected()
        {
            if (targetPoint == null)
                return;
            Gizmos.color = Color.cyan;
            Gizmos.DrawSphere(targetPoint.transform.position, 0.18f);
            if (currentState == BirdState.Flying)
            {
                Gizmos.color = new Color(0.3f, 0.85f, 1f, 0.85f);
                Vector3 previous = flightStart;
                for (int i = 1; i <= 24; i++)
                {
                    Vector3 next = CubicBezier(flightStart, curveControlA, curveControlB, flightEnd, i / 24f);
                    Gizmos.DrawLine(previous, next);
                    previous = next;
                }
            }
        }
    }
}
