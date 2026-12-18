using UnityEngine;

namespace WildlifeSlice
{
    /// <summary>Keeps unrevealed animal mosaic cells coarse as the animal fills the view.</summary>
    [DisallowMultipleComponent]
    public sealed class AnimalPixelationController : MonoBehaviour
    {
        [SerializeField, Min(1f)] private float baseBlockSize = 24f;
        [SerializeField, Min(2f)] private float silhouetteCellsAcross = 14f;
        [SerializeField, Min(1f)] private float minimumBlockSize = 8f;
        [SerializeField, Min(1f)] private float maximumBlockSize = 64f;

        private static readonly int BlockSizeId = Shader.PropertyToID("_AnimalPixelationBlockSize");

        private void LateUpdate()
        {
            Camera view = Camera.main;
            float blockSize = baseBlockSize;
            if (view != null)
            {
                foreach (Revealable animal in FindObjectsByType<Revealable>(FindObjectsSortMode.None))
                {
                    if (animal == null || animal.IsRevealed || !HasAnimalLayer(animal.gameObject.layer)) continue;
                    foreach (Renderer renderer in animal.GetComponentsInChildren<Renderer>())
                    {
                        if (renderer == null || !renderer.enabled) continue;
                        float projectedWidth = ProjectedWidth(view, renderer.bounds);
                        if (projectedWidth > 1f)
                            blockSize = Mathf.Max(blockSize, projectedWidth / silhouetteCellsAcross);
                    }
                }
            }

            Shader.SetGlobalFloat(BlockSizeId, Mathf.Clamp(blockSize, minimumBlockSize, maximumBlockSize));
        }

        private static bool HasAnimalLayer(int layer)
        {
            int unrevealed = LayerMask.NameToLayer("UnrevealedAnimal");
            int revealing = LayerMask.NameToLayer("Revealing");
            return layer == unrevealed || layer == revealing;
        }

        private static float ProjectedWidth(Camera camera, Bounds bounds)
        {
            Vector3 center = bounds.center;
            Vector3 extents = bounds.extents;
            float minX = float.PositiveInfinity;
            float maxX = float.NegativeInfinity;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = center + new Vector3(
                    (i & 1) == 0 ? -extents.x : extents.x,
                    (i & 2) == 0 ? -extents.y : extents.y,
                    (i & 4) == 0 ? -extents.z : extents.z);
                Vector3 screen = camera.WorldToScreenPoint(corner);
                if (screen.z <= 0f) continue;
                minX = Mathf.Min(minX, screen.x);
                maxX = Mathf.Max(maxX, screen.x);
            }
            return float.IsInfinity(minX) ? 0f : maxX - minX;
        }
    }
}
