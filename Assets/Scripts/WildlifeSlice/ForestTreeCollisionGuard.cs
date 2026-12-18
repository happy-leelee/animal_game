using UnityEngine;

namespace WildlifeSlice
{
    /// <summary>Provides an extra tree-only movement check for character-controller actors.</summary>
    public static class ForestTreeCollisionGuard
    {
        public static Vector3 ConstrainCharacterMotion(CharacterController controller, Vector3 movement, float treeClearance = 0.08f)
        {
            if (controller == null || !controller.enabled)
                return movement;

            Vector3 horizontal = Vector3.ProjectOnPlane(movement, controller.transform.up);
            float distance = horizontal.magnitude;
            if (distance <= 0.0001f)
                return movement;

            Transform actor = controller.transform;
            Vector3 center = actor.TransformPoint(controller.center);
            // Cast slightly wider than the controller so it is kept outside the visible trunk.
            float radius = Mathf.Max(0.05f, controller.radius + Mathf.Max(0.06f, controller.skinWidth * 0.5f));
            float halfSegment = Mathf.Max(0f, controller.height * 0.5f - radius);
            Vector3 bottom = center - actor.up * halfSegment;
            Vector3 top = center + actor.up * halfSegment;
            float safeRadius = radius + Mathf.Max(0f, treeClearance);

            // If the actor starts a frame already intersecting a trunk, a cast can
            // report no hit. Nudge it back outside the trunk's footprint first.
            Collider[] overlaps = Physics.OverlapCapsule(bottom, top, safeRadius, Physics.AllLayers, QueryTriggerInteraction.Ignore);
            Vector3 correction = Vector3.zero;
            foreach (Collider obstacle in overlaps)
            {
                if (!IsOtherTree(obstacle, actor)) continue;
                Bounds bounds = obstacle.bounds;
                Vector3 away = center - bounds.center;
                away.y = 0f;
                if (away.sqrMagnitude < 0.0001f)
                {
                    away = actor.position - obstacle.transform.position;
                    away.y = 0f;
                }
                if (away.sqrMagnitude < 0.0001f) away = -horizontal.normalized;
                away.Normalize();
                float footprint = Mathf.Max(bounds.extents.x, bounds.extents.z);
                float currentDistance = Vector2.Distance(new Vector2(center.x, center.z), new Vector2(bounds.center.x, bounds.center.z));
                float needed = footprint + radius + Mathf.Max(0f, treeClearance);
                if (currentDistance < needed)
                    correction += away * (needed - currentDistance + 0.025f);
            }

            Vector3 castStart = correction.sqrMagnitude > 0f ? correction : Vector3.zero;
            Vector3 castBottom = bottom + castStart;
            Vector3 castTop = top + castStart;
            RaycastHit[] hits = Physics.CapsuleCastAll(castBottom, castTop, safeRadius, horizontal / distance,
                distance + controller.skinWidth + 0.06f, Physics.AllLayers, QueryTriggerInteraction.Ignore);

            float allowedDistance = distance;
            foreach (RaycastHit hit in hits)
            {
                Collider obstacle = hit.collider;
                if (!IsOtherTree(obstacle, actor))
                    continue;

                allowedDistance = Mathf.Min(allowedDistance,
                    Mathf.Max(0f, hit.distance - controller.skinWidth - 0.06f));
            }

            return correction + movement - horizontal + horizontal.normalized * allowedDistance;
        }

        private static bool IsOtherTree(Collider obstacle, Transform actor)
        {
            return obstacle != null && obstacle.transform != actor && !obstacle.transform.IsChildOf(actor) && IsTreeCollider(obstacle);
        }

        public static bool IsTreeCollider(Collider collider)
        {
            if (collider == null || collider.isTrigger)
                return false;
            if (collider.GetComponentInParent<ForestTreeDeviceMount>() != null)
                return true;

            string objectName = collider.gameObject.name;
            return objectName.IndexOf("tree", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
