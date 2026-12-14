using UnityEngine;

namespace WildlifeSlice
{
    /// <summary>Provides an extra tree-only movement check for character-controller actors.</summary>
    public static class ForestTreeCollisionGuard
    {
        public static Vector3 ConstrainCharacterMotion(CharacterController controller, Vector3 movement)
        {
            if (controller == null || !controller.enabled)
                return movement;

            Vector3 horizontal = Vector3.ProjectOnPlane(movement, controller.transform.up);
            float distance = horizontal.magnitude;
            if (distance <= 0.0001f)
                return movement;

            Transform actor = controller.transform;
            Vector3 center = actor.TransformPoint(controller.center);
            float radius = Mathf.Max(0.05f, controller.radius - controller.skinWidth * 0.25f);
            float halfSegment = Mathf.Max(0f, controller.height * 0.5f - radius);
            Vector3 bottom = center - actor.up * halfSegment;
            Vector3 top = center + actor.up * halfSegment;
            RaycastHit[] hits = Physics.CapsuleCastAll(bottom, top, radius, horizontal / distance,
                distance + controller.skinWidth + 0.03f, Physics.AllLayers, QueryTriggerInteraction.Ignore);

            float allowedDistance = distance;
            foreach (RaycastHit hit in hits)
            {
                Collider obstacle = hit.collider;
                if (obstacle == null || obstacle.transform == actor || obstacle.transform.IsChildOf(actor) || !IsTreeCollider(obstacle))
                    continue;

                allowedDistance = Mathf.Min(allowedDistance,
                    Mathf.Max(0f, hit.distance - controller.skinWidth - 0.03f));
            }

            return movement - horizontal + horizontal.normalized * allowedDistance;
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
