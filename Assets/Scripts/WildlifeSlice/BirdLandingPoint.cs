using System.Collections.Generic;
using UnityEngine;

namespace WildlifeSlice
{
    /// <summary>A per-tree place a bird can reserve while it moves between trees.</summary>
    public sealed class BirdLandingPoint : MonoBehaviour
    {
        public enum LandingType { Branch, Trunk }

        [SerializeField] private LandingType pointType = LandingType.Branch;
        [SerializeField] private Transform treeRoot;
        [SerializeField] private Collider surfaceCollider;
        [SerializeField] private Transform trunkBottom;

        private BirdController occupant;

        public LandingType Type => pointType;
        public Transform TreeRoot => treeRoot != null ? treeRoot : transform.parent;
        public Collider SurfaceCollider => surfaceCollider;
        public Transform TrunkBottom => trunkBottom;
        public bool IsOccupied => occupant != null;
        public Vector3 SurfaceNormal => transform.forward.sqrMagnitude > 0.001f ? transform.forward : Vector3.forward;

        public bool TryReserve(BirdController bird)
        {
            if (bird == null || (occupant != null && occupant != bird))
                return false;
            occupant = bird;
            return true;
        }

        public void Release(BirdController bird)
        {
            if (occupant == bird)
                occupant = null;
        }

        public void Configure(LandingType landingType, Transform tree, Collider collider = null, Transform bottom = null)
        {
            pointType = landingType;
            treeRoot = tree;
            surfaceCollider = collider;
            trunkBottom = bottom;
        }

        public static List<BirdLandingPoint> FindOrCreate(string treeTag, string treeNameContains)
        {
            List<BirdLandingPoint> points = new List<BirdLandingPoint>(FindObjectsByType<BirdLandingPoint>(FindObjectsInactive.Exclude));
            if (points.Count > 0)
                return points;

            List<Transform> treeRoots = FindTreeRoots(treeTag, treeNameContains);
            foreach (Transform tree in treeRoots)
                CreateDefaultPoints(tree, points);
            return points;
        }

        private static List<Transform> FindTreeRoots(string treeTag, string treeNameContains)
        {
            List<Transform> roots = new List<Transform>();
            Transform[] allTransforms = FindObjectsByType<Transform>(FindObjectsInactive.Exclude);
            foreach (Transform candidate in allTransforms)
            {
                if (candidate == null || !LooksLikeTree(candidate, treeTag, treeNameContains))
                    continue;

                bool nestedTree = false;
                for (Transform parent = candidate.parent; parent != null; parent = parent.parent)
                {
                    if (LooksLikeTree(parent, treeTag, treeNameContains))
                    {
                        nestedTree = true;
                        break;
                    }
                }
                if (!nestedTree)
                    roots.Add(candidate);
            }
            return roots;
        }

        private static bool LooksLikeTree(Transform candidate, string treeTag, string treeNameContains)
        {
            bool nameMatch = !string.IsNullOrWhiteSpace(treeNameContains) &&
                             candidate.name.IndexOf(treeNameContains, System.StringComparison.OrdinalIgnoreCase) >= 0;
            bool tagMatch = false;
            if (!string.IsNullOrWhiteSpace(treeTag))
            {
                try { tagMatch = candidate.CompareTag(treeTag); }
                catch (UnityException) { }
            }
            return nameMatch || tagMatch;
        }

        private static void CreateDefaultPoints(Transform tree, List<BirdLandingPoint> results)
        {
            Renderer[] renderers = tree.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
                return;

            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);

            Vector3 radial = Random.insideUnitCircle;
            Vector3 outward = new Vector3(radial.x, 0f, radial.y);
            if (outward.sqrMagnitude < 0.01f)
                outward = tree.forward;
            outward.Normalize();

            float height = Mathf.Max(bounds.size.y, 2f);
            CreatePoint(tree, bounds, LandingType.Branch, bounds.min.y + height * 0.68f,
                outward * Mathf.Max(0.3f, bounds.extents.x * 0.45f), results);
            CreatePoint(tree, bounds, LandingType.Trunk, bounds.min.y + height * 0.64f,
                outward * Mathf.Max(0.18f, bounds.extents.x * 0.2f), results);
        }

        private static void CreatePoint(Transform tree, Bounds bounds, LandingType type, float y, Vector3 radialOffset,
            List<BirdLandingPoint> results)
        {
            GameObject pointObject = new GameObject("Auto " + type + " Landing Point");
            pointObject.transform.SetParent(tree, true);
            Vector3 center = new Vector3(bounds.center.x, y, bounds.center.z);
            pointObject.transform.position = center + radialOffset;
            Vector3 outward = new Vector3(radialOffset.x, 0f, radialOffset.z);
            if (outward.sqrMagnitude < 0.001f)
                outward = tree.forward;
            pointObject.transform.rotation = Quaternion.LookRotation(outward.normalized, Vector3.up);

            BirdLandingPoint point = pointObject.AddComponent<BirdLandingPoint>();
            point.Configure(type, tree);
            results.Add(point);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = pointType == LandingType.Trunk ? new Color(1f, 0.45f, 0.12f) : new Color(0.25f, 0.9f, 0.45f);
            Gizmos.DrawSphere(transform.position, 0.12f);
            Gizmos.DrawRay(transform.position, SurfaceNormal * 0.55f);
        }
    }
}
