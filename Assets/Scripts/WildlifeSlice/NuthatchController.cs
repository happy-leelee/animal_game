using UnityEngine;

namespace WildlifeSlice
{
    /// <summary>Common bird movement plus trunk-clinging foraging for the Eurasian nuthatch.</summary>
    public sealed class NuthatchController : BirdController
    {
        private enum ForageAction { Peck, Look, Hop }

        [Header("Nuthatch trunk foraging")]
        [SerializeField, Range(0f, 1f)] private float trunkLandingProbability = 0.6f;
        [SerializeField] private Vector2 hopDistanceRange = new Vector2(0.05f, 0.15f);
        [SerializeField, Range(5, 6)] private int minHops = 5;
        [SerializeField, Range(5, 6)] private int maxHops = 6;
        [SerializeField, Range(2, 4)] private int peckCountMin = 2;
        [SerializeField, Range(2, 4)] private int peckCountMax = 4;
        [SerializeField] private Vector2 foragingSecondsRange = new Vector2(8f, 15f);
        [SerializeField] private float trunkSurfaceOffset = 0.32f;
        [SerializeField] private float minimumTrunkWorldHeight = 0.65f;
        [SerializeField] private float raycastDistance = 3f;
        [SerializeField] private LayerMask raycastLayers = ~0;
        [SerializeField] private float peckAngle = 35f;
        [SerializeField] private float headLookAngle = 22f;
        [SerializeField] private float bodyPeckFollow = 0.035f;

        private ForageAction forageAction;
        private float forageTimeLimit;
        private float forageActionElapsed;
        private float forageActionDuration;
        private float forageStartedAt;
        private int pecksRemaining;
        private int hopsRemaining;
        private float currentHopDistance;
        private Vector3 hopStart;
        private Vector3 hopTarget;
        private Vector3 forageNormal;
        private Vector3 forageSurfacePoint;
        private Vector3 exitStartPosition;
        private Quaternion exitStartRotation;
        private float exitElapsed;
        private float trunkSurfaceOffsetForCurrentTree;
        private Vector3 forageAnchor;
        private float nextHeadLookAt;
        private bool surfaceLost;

        protected override BirdLandingPoint ChooseInitialPoint()
        {
            if (Random.value < trunkLandingProbability)
            {
                var trunks = GetAvailableLandingPoints(BirdLandingPoint.LandingType.Trunk);
                if (trunks.Count > 0)
                    return trunks[Random.Range(0, trunks.Count)];
            }
            var branches = GetAvailableLandingPoints(BirdLandingPoint.LandingType.Branch);
            if (branches.Count > 0)
                return branches[Random.Range(0, branches.Count)];
            return base.ChooseInitialPoint();
        }

        protected override BirdLandingPoint ChooseLandingTarget()
        {
            BirdLandingPoint.LandingType preferred = Random.value < trunkLandingProbability
                ? BirdLandingPoint.LandingType.Trunk
                : BirdLandingPoint.LandingType.Branch;
            var preferredPoints = GetAvailableLandingPoints(preferred);
            if (preferredPoints.Count > 0)
                return preferredPoints[Random.Range(0, preferredPoints.Count)];

            var alternatePoints = GetAvailableLandingPoints(preferred == BirdLandingPoint.LandingType.Trunk
                ? BirdLandingPoint.LandingType.Branch
                : BirdLandingPoint.LandingType.Trunk);
            if (alternatePoints.Count > 0)
                return alternatePoints[Random.Range(0, alternatePoints.Count)];
            return base.ChooseLandingTarget();
        }

        protected override Vector3 GetLandingPosition(BirdLandingPoint point)
        {
            if (point.Type != BirdLandingPoint.LandingType.Trunk)
                return base.GetLandingPosition(point);
            GetLandingSurface(point, out Vector3 normal, out Vector3 surface);
            return ClampToTreeHeight(point, surface + normal * trunkSurfaceOffset);
        }

        protected override Quaternion GetLandingRotation(BirdLandingPoint point)
        {
            if (point.Type != BirdLandingPoint.LandingType.Trunk)
                return base.GetLandingRotation(point);
            GetLandingSurface(point, out Vector3 normal, out _);
            return Quaternion.LookRotation(-normal, Vector3.down);
        }

        protected override void OnLanded(BirdLandingPoint point)
        {
            base.OnLanded(point);
            if (point == null || point.Type != BirdLandingPoint.LandingType.Trunk)
                return;

            trunkSurfaceOffsetForCurrentTree = trunkSurfaceOffset;
            forageSurfacePoint = point.transform.position;
            forageAnchor = forageSurfacePoint;
            forageNormal = point.SurfaceNormal;
            if (TryFindSurface(out RaycastHit hit) && hit.collider != null)
            {
                forageSurfacePoint = hit.point;
                forageNormal = hit.normal;
            }
            SnapToTrunkPoint(point, forageNormal, forageSurfacePoint, trunkSurfaceOffsetForCurrentTree);
            forageStartedAt = Time.time;
            forageTimeLimit = Random.Range(foragingSecondsRange.x, Mathf.Max(foragingSecondsRange.x, foragingSecondsRange.y));
            surfaceLost = false;
            nextHeadLookAt = Time.time + Random.Range(0.35f, 0.8f);
            StartPecking();
            MarkTrunkForaging();
        }

        protected override void TickState()
        {
            if (State == BirdState.Foraging)
            {
                TickForaging();
                return;
            }
            if (State == BirdState.ExitingTrunk)
            {
                TickTrunkExit();
                return;
            }
            base.TickState();
        }

        private void TickForaging()
        {
            if (currentPoint == null || surfaceLost || Time.time - forageStartedAt >= forageTimeLimit || ReachedTrunkBottom())
            {
                BeginTrunkExit();
                return;
            }

            forageActionElapsed += Time.deltaTime;
            switch (forageAction)
            {
                case ForageAction.Peck:
                    TickPecking();
                    break;
                case ForageAction.Look:
                    TickLooking();
                    break;
                case ForageAction.Hop:
                    TickHopping();
                    break;
            }
        }

        private void StartPecking()
        {
            forageAction = ForageAction.Peck;
            pecksRemaining = Random.Range(peckCountMin, Mathf.Max(peckCountMin, peckCountMax) + 1);
            forageActionElapsed = 0f;
            forageActionDuration = 0.32f;
            ScheduleHeadSnap();
        }

        private void TickPecking()
        {
            float t = Mathf.Clamp01(forageActionElapsed / forageActionDuration);
            float peckPulse = Mathf.Sin(t * Mathf.PI);
            SetHeadSnap(-peckAngle * peckPulse, 0f, Random.Range(-2f, 2f) * peckPulse);
            if (currentPoint != null)
                transform.position = forageAnchor + forageNormal * trunkSurfaceOffsetForCurrentTree - forageNormal * (bodyPeckFollow * peckPulse);

            if (t < 1f)
                return;
            pecksRemaining--;
            if (pecksRemaining > 0)
            {
                forageActionElapsed = 0f;
                return;
            }
            StartLooking();
        }

        private void StartLooking()
        {
            forageAction = ForageAction.Look;
            forageActionElapsed = 0f;
            forageActionDuration = Random.Range(0.55f, 1.1f);
            ScheduleHeadSnap();
        }

        private void TickLooking()
        {
            if (Time.time >= nextHeadLookAt)
            {
                float yaw = Random.Range(-headLookAngle, headLookAngle);
                float roll = Random.Range(-8f, 8f);
                SetHeadSnap(Random.Range(-5f, 8f), yaw, roll);
                nextHeadLookAt = Time.time + Random.Range(0.5f, 1.1f);
            }
            if (forageActionElapsed < forageActionDuration)
                return;

            hopsRemaining = Random.Range(Mathf.Min(minHops, maxHops), Mathf.Max(minHops, maxHops) + 1);
            StartHop();
        }

        private void StartHop()
        {
            if (!TryFindSurface(out RaycastHit hit))
            {
                surfaceLost = true;
                BeginTrunkExit();
                return;
            }

            forageNormal = hit.collider != null ? hit.normal : currentPoint.SurfaceNormal;
            forageSurfacePoint = hit.collider != null ? hit.point : currentPoint.transform.position;
            if (hit.collider != null)
                forageAnchor = forageSurfacePoint;
            hopStart = transform.position;
            currentHopDistance = Random.Range(hopDistanceRange.x, Mathf.Max(hopDistanceRange.x, hopDistanceRange.y));
            hopTarget = hopStart + Vector3.down * currentHopDistance;
            forageAction = ForageAction.Hop;
            forageActionElapsed = 0f;
            forageActionDuration = 0.24f;
            ApplySmallWingTwitch();
        }

        private void TickHopping()
        {
            ApplySmallWingTwitch();
            float t = Mathf.Clamp01(forageActionElapsed / forageActionDuration);
            float bounce = Mathf.Sin(t * Mathf.PI) * 0.035f;
            transform.position = Vector3.Lerp(hopStart, hopTarget, t) + Vector3.up * bounce;

            if (forageActionElapsed < forageActionDuration)
                return;

            if (!TryFindSurface(out RaycastHit hit))
            {
                surfaceLost = true;
                BeginTrunkExit();
                return;
            }

            if (hit.collider != null)
            {
                forageNormal = hit.normal;
                forageSurfacePoint = hit.point;
                forageAnchor = forageSurfacePoint;
                transform.position = forageSurfacePoint + forageNormal * trunkSurfaceOffsetForCurrentTree;
            }
            else
            {
                forageAnchor = hopTarget - forageNormal * trunkSurfaceOffsetForCurrentTree;
                forageSurfacePoint = forageAnchor;
                transform.position = hopTarget;
            }

            hopsRemaining--;
            if (Random.value < 0.22f)
                DoSmallSideStep();
            if (hopsRemaining > 0 && !ReachedTrunkBottom())
                StartHop();
            else
                StartPecking();
        }

        private void DoSmallSideStep()
        {
            Vector3 side = Vector3.Cross(Vector3.up, forageNormal).normalized;
            if (side.sqrMagnitude < 0.001f) side = transform.right;
            float direction = Random.value < 0.5f ? -1f : 1f;
            Vector3 sideStep = side * direction * Random.Range(0.05f, 0.13f);
            transform.position += sideStep;
            forageAnchor += sideStep;
            transform.rotation = Quaternion.AngleAxis(direction * Random.Range(5f, 13f), forageNormal) * transform.rotation;
        }

        private bool TryFindSurface(out RaycastHit hit)
        {
            hit = default;
            if (currentPoint == null)
                return false;

            Transform tree = currentPoint.TreeRoot;
            Collider requestedCollider = currentPoint.SurfaceCollider;
            bool hasTreeCollider = requestedCollider != null;
            if (!hasTreeCollider && tree != null)
                hasTreeCollider = tree.GetComponentInChildren<Collider>() != null;

            if (hasTreeCollider)
            {
                Vector3 normal = forageNormal.sqrMagnitude > 0.001f ? forageNormal.normalized : currentPoint.SurfaceNormal;
                Vector3 start = transform.position + normal * raycastDistance;
                if (!Physics.Raycast(start, -normal, out hit, raycastDistance * 2f, raycastLayers, QueryTriggerInteraction.Ignore))
                    return false;
                if (requestedCollider != null && hit.collider != requestedCollider && !hit.collider.transform.IsChildOf(requestedCollider.transform))
                    return false;
                if (requestedCollider == null && tree != null && hit.collider.transform != tree && !hit.collider.transform.IsChildOf(tree))
                    return false;
                return true;
            }

            // This forest's tree mesh has no collider. The landing point's outward direction is the fallback surface normal.
            forageNormal = currentPoint.SurfaceNormal;
            return true;
        }

        private void GetLandingSurface(BirdLandingPoint point, out Vector3 normal, out Vector3 surface)
        {
            normal = point.SurfaceNormal;
            surface = point.transform.position;
            Collider target = point.SurfaceCollider;
            if (target == null && point.TreeRoot != null)
                target = point.TreeRoot.GetComponentInChildren<Collider>();
            if (target == null)
                return;

            Vector3 start = point.transform.position + normal * raycastDistance;
            if (Physics.Raycast(start, -normal, out RaycastHit hit, raycastDistance * 2f, raycastLayers, QueryTriggerInteraction.Ignore) &&
                (hit.collider == target || hit.collider.transform.IsChildOf(target.transform)))
            {
                normal = hit.normal;
                surface = hit.point;
            }
        }

        private bool ReachedTrunkBottom()
        {
            if (currentPoint != null && currentPoint.TrunkBottom != null)
                return transform.position.y <= currentPoint.TrunkBottom.position.y;
            return transform.position.y <= minimumTrunkWorldHeight;
        }

        private void BeginTrunkExit()
        {
            if (State == BirdState.ExitingTrunk)
                return;
            exitElapsed = 0f;
            exitStartPosition = transform.position;
            exitStartRotation = transform.rotation;
            SetBirdState(BirdState.ExitingTrunk);
            SetHeadSnap(0f, 0f, 0f);
        }

        private void TickTrunkExit()
        {
            exitElapsed += Time.deltaTime;
            float t = Mathf.Clamp01(exitElapsed / 0.65f);
            Vector3 normal = forageNormal.sqrMagnitude > 0.001f ? forageNormal.normalized : Vector3.forward;
            float pop = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.35f));
            Vector3 outside = exitStartPosition + normal * 0.42f;
            transform.position = Vector3.Lerp(exitStartPosition, outside, pop);
            Quaternion upright = Quaternion.LookRotation(normal, Vector3.up);
            float straighten = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.35f) / 0.65f));
            transform.rotation = Quaternion.Slerp(exitStartRotation, upright, straighten);
            ApplyWingPoseForExit(Mathf.Sin(Time.time * FlightWingFlapFrequency * Mathf.PI * 2f));
            if (t < 1f)
                return;
            BeginFlightFromCurrentPose();
        }

        private void ApplyWingPoseForExit(float phase)
        {
            ApplySmallWingTwitch(Mathf.Abs(phase));
        }

        private void OnDrawGizmosSelected()
        {
            if (currentPoint == null || currentPoint.Type != BirdLandingPoint.LandingType.Trunk)
                return;
            Gizmos.color = new Color(1f, 0.35f, 0.12f);
            Gizmos.DrawSphere(forageSurfacePoint, 0.08f);
            Gizmos.DrawRay(forageSurfacePoint, forageNormal * 0.8f);
        }
    }
}
