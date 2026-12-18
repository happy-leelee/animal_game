using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace WildlifeSlice
{
    /// <summary>Displays the bird controller's animated poses through the game's hex-mosaic defocus effect.</summary>
    [DefaultExecutionOrder(1000)]
    public sealed class ForestBirdFlight : MonoBehaviour
    {
        private static readonly float[] FlapPhases = { 0f, 0.707f, 1f, 0.707f, 0f, -0.707f, -1f, -0.707f };

        [SerializeField, Range(3f, 9f)] private float wingFlapFrequency = 8f;
        [SerializeField, Range(3, 10)] private int hexMosaicRadius = 6;
        [SerializeField, Range(1, 4)] private int edgeSofteningRadius = 2;
        [SerializeField] private bool clearBirdTestMode = false;
        [SerializeField] private bool showPixelatedBirdAtEntry = true;
        [SerializeField] private Vector3 testDisplayPosition = new Vector3(0f, 3.4f, -4.5f);

        private DayOneFlowController flow;
        private Camera viewCamera;
        private Material blurMaterial;
        private Texture2D blurTexture;
        private Texture2D[] flapFrames;
        private Transform blurredBillboard;
        private BirdController bird;
        private bool markedVisible;
        private int visibleFlapFrame = -1;

        private void Start()
        {
            flow = DayOneFlowController.EnsureInstance();
            viewCamera = Camera.main;
            bird = GetComponent<BirdController>();
            HideLegsAndPerch();
            if (showPixelatedBirdAtEntry)
            {
                if (bird != null)
                    bird.SetTestDisplayPerch(testDisplayPosition);
                else
                    transform.position = testDisplayPosition;
            }
            if (clearBirdTestMode)
            {
                markedVisible = true;
                flow.MarkFlybySeen();
                return;
            }
            CreateBlurredBirdBillboard();
        }

        private void Update()
        {
            if (blurredBillboard != null && viewCamera != null)
            {
                Vector3 billboardUp = bird != null && bird.State == BirdController.BirdState.Foraging ? Vector3.down : Vector3.up;
                Quaternion facingCamera = Quaternion.LookRotation(viewCamera.transform.position - blurredBillboard.position, billboardUp);
                blurredBillboard.rotation = Quaternion.Slerp(blurredBillboard.rotation, facingCamera, Time.deltaTime * 8f);
            }
            UpdateFlapFrame();

            if (markedVisible || viewCamera == null)
                return;
            Vector3 viewport = viewCamera.WorldToViewportPoint(transform.position);
            if (viewport.z > 0f && viewport.x >= 0f && viewport.x <= 1f && viewport.y >= 0f && viewport.y <= 1f)
            {
                markedVisible = true;
                flow.MarkFlybySeen();
            }
        }

        private void OnDestroy()
        {
            if (blurMaterial != null) Destroy(blurMaterial);
            if (flapFrames != null)
            {
                foreach (Texture2D frame in flapFrames)
                    if (frame != null) Destroy(frame);
            }
            else if (blurTexture != null)
                Destroy(blurTexture);
        }

        private void HideLegsAndPerch()
        {
            foreach (Transform child in GetComponentsInChildren<Transform>(true))
            {
                string lowerName = child.name.ToLowerInvariant();
                if (lowerName.Contains("leg") || lowerName.Contains("foot") || lowerName.Contains("branch"))
                    child.gameObject.SetActive(false);
            }
        }

        private void UpdateFlapFrame()
        {
            if (flapFrames == null || flapFrames.Length < 2 || blurMaterial == null)
                return;

            bool perched = bird != null && (bird.State == BirdController.BirdState.Idle || bird.State == BirdController.BirdState.Foraging);
            int idleFrameCount = Mathf.Min(4, flapFrames.Length);
            int frameIndex;
            if (perched && !bird.IsWingFlicking)
                frameIndex = Mathf.Clamp(bird.HeadPoseIndex, 0, idleFrameCount - 1);
            else if (flapFrames.Length > idleFrameCount)
            {
                int flyingFrame = Mathf.FloorToInt(Time.time * (bird != null ? bird.FlightWingFlapFrequency : wingFlapFrequency) * (flapFrames.Length - idleFrameCount)) %
                                  (flapFrames.Length - idleFrameCount);
                frameIndex = idleFrameCount + flyingFrame;
            }
            else
                frameIndex = Mathf.FloorToInt(Time.time * wingFlapFrequency * flapFrames.Length) % flapFrames.Length;
            if (frameIndex == visibleFlapFrame)
                return;

            visibleFlapFrame = frameIndex;
            blurTexture = flapFrames[frameIndex];
            if (blurMaterial.HasProperty("_BaseMap")) blurMaterial.SetTexture("_BaseMap", blurTexture);
            if (blurMaterial.HasProperty("_MainTex")) blurMaterial.SetTexture("_MainTex", blurTexture);
        }

        private void CreateBlurredBirdBillboard()
        {
            Renderer[] birdRenderers = GetComponentsInChildren<Renderer>(true);
            if (birdRenderers.Length == 0)
                return;

            Bounds bounds = birdRenderers[0].bounds;
            for (int i = 1; i < birdRenderers.Length; i++)
                bounds.Encapsulate(birdRenderers[i].bounds);

            const int captureLayer = 31;
            Transform[] modelTransforms = GetComponentsInChildren<Transform>(true);
            int[] originalLayers = new int[modelTransforms.Length];
            for (int i = 0; i < modelTransforms.Length; i++)
            {
                originalLayers[i] = modelTransforms[i].gameObject.layer;
                modelTransforms[i].gameObject.layer = captureLayer;
            }

            const int textureSize = 256;
            RenderTexture target = new RenderTexture(textureSize, textureSize, 24, RenderTextureFormat.ARGB32)
            {
                name = "Nuthatcher Defocus Capture",
                antiAliasing = 1
            };
            target.Create();

            GameObject captureObject = new GameObject("Temporary Nuthatcher Capture Camera", typeof(Camera));
            Camera captureCamera = captureObject.GetComponent<Camera>();
            captureCamera.enabled = false;
            captureCamera.clearFlags = CameraClearFlags.SolidColor;
            captureCamera.backgroundColor = Color.clear;
            captureCamera.orthographic = true;
            captureCamera.orthographicSize = Mathf.Max(bounds.extents.y, bounds.extents.z) * 1.25f;
            captureCamera.aspect = 1f;
            captureCamera.nearClipPlane = 0.01f;
            captureCamera.farClipPlane = 100f;
            captureCamera.cullingMask = 1 << captureLayer;
            captureCamera.useOcclusionCulling = false;
            captureCamera.transform.position = bounds.center + transform.right * (bounds.size.magnitude + 2f);
            captureCamera.transform.rotation = Quaternion.LookRotation(bounds.center - captureCamera.transform.position, transform.up);

            int idleFrameCount = bird != null && bird.HasWingRig ? 4 : 1;
            int flightFrameCount = bird != null && bird.HasWingRig ? FlapPhases.Length : 0;
            flapFrames = new Texture2D[idleFrameCount + flightFrameCount];
            RenderTexture previousTarget = RenderTexture.active;
            try
            {
                for (int frame = 0; frame < flapFrames.Length; frame++)
                {
                    bool idlePose = frame < idleFrameCount;
                    if (bird != null)
                    {
                        bird.SetWingPoseForCapture(idlePose ? 0f : FlapPhases[frame - idleFrameCount], idlePose);
                        bird.SetHeadPoseForCapture(idlePose && idleFrameCount > 1 ? frame : 0);
                    }
                    RenderPipeline.SubmitRenderRequest(captureCamera,
                        new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                    RenderTexture.active = target;
                    Texture2D rawCapture = new Texture2D(textureSize, textureSize, TextureFormat.RGBA32, false, true)
                    {
                        name = "Nuthatcher Flap Capture " + frame,
                        filterMode = FilterMode.Bilinear,
                        wrapMode = TextureWrapMode.Clamp
                    };
                    rawCapture.ReadPixels(new Rect(0, 0, textureSize, textureSize), 0, 0, false);
                    rawCapture.Apply(false, false);
                    Texture2D mosaicCapture = CreateHexagonalMosaic(rawCapture, hexMosaicRadius);
                    Destroy(rawCapture);
                    flapFrames[frame] = GaussianBlur(mosaicCapture, edgeSofteningRadius);
                    Destroy(mosaicCapture);
                }
            }
            catch (System.Exception exception)
            {
                Debug.LogError("Could not capture the bird for the defocus effect: " + exception.Message, this);
            }
            finally
            {
                if (bird != null)
                {
                    bird.SetWingPoseForCapture(0f, true);
                    bird.SetHeadPoseForCapture(0);
                }
                RenderTexture.active = previousTarget;
                Destroy(captureObject);
                target.Release();
                Destroy(target);
                for (int i = 0; i < modelTransforms.Length; i++)
                    modelTransforms[i].gameObject.layer = originalLayers[i];
            }

            for (int i = 0; i < flapFrames.Length; i++)
            {
                if (flapFrames[i] != null)
                    continue;
                foreach (Texture2D capturedFrame in flapFrames)
                    if (capturedFrame != null) Destroy(capturedFrame);
                flapFrames = null;
                return;
            }

            foreach (Renderer renderer in birdRenderers)
                renderer.enabled = false;
            blurTexture = flapFrames[0];

            GameObject billboard = GameObject.CreatePrimitive(PrimitiveType.Quad);
            billboard.name = "Softly Blurred Nuthatcher Image";
            Collider quadCollider = billboard.GetComponent<Collider>();
            if (quadCollider != null) Destroy(quadCollider);
            billboard.transform.SetParent(transform, false);
            billboard.transform.localPosition = transform.InverseTransformPoint(bounds.center);
            float scale = Mathf.Max(transform.lossyScale.x, 0.001f);
            billboard.transform.localScale = new Vector3(bounds.size.z * 1.15f / scale, bounds.size.y * 1.15f / scale, 0.01f);
            blurredBillboard = billboard.transform;

            MeshRenderer meshRenderer = billboard.GetComponent<MeshRenderer>();
            meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            blurMaterial = CreateBlurMaterial();
            meshRenderer.sharedMaterial = blurMaterial;
        }

        private Texture2D CreateHexagonalMosaic(Texture2D source, int radius)
        {
            int width = source.width;
            int height = source.height;
            Color[] sourcePixels = source.GetPixels();
            long[] cellKeys = new long[sourcePixels.Length];
            Dictionary<long, MosaicCell> cells = new Dictionary<long, MosaicCell>();

            for (int i = 0; i < sourcePixels.Length; i++)
            {
                int x = i % width;
                int y = i / width;
                long key = GetHexCellKey(x - (width - 1) * 0.5f, y - (height - 1) * 0.5f, radius);
                cellKeys[i] = key;
                Color pixel = sourcePixels[i];
                cells.TryGetValue(key, out MosaicCell cell);
                cell.red += pixel.r * pixel.a;
                cell.green += pixel.g * pixel.a;
                cell.blue += pixel.b * pixel.a;
                cell.alpha += pixel.a;
                cell.samples++;
                cells[key] = cell;
            }

            Color[] mosaicPixels = new Color[sourcePixels.Length];
            for (int i = 0; i < mosaicPixels.Length; i++)
            {
                MosaicCell cell = cells[cellKeys[i]];
                float alpha = cell.alpha / cell.samples;
                if (cell.alpha > 0.0001f)
                    mosaicPixels[i] = new Color(cell.red / cell.alpha, cell.green / cell.alpha, cell.blue / cell.alpha, alpha);
                else
                    mosaicPixels[i] = Color.clear;
            }

            Texture2D mosaic = new Texture2D(width, height, TextureFormat.RGBA32, false, true)
            {
                name = "Hexagonal Nuthatcher Mosaic",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            mosaic.SetPixels(mosaicPixels);
            mosaic.Apply(false, false);
            return mosaic;
        }

        private static long GetHexCellKey(float x, float y, int radius)
        {
            const float sqrtThree = 1.7320508f;
            float q = (sqrtThree / 3f * x - 1f / 3f * y) / radius;
            float r = (2f / 3f * y) / radius;
            float s = -q - r;
            int roundedQ = Mathf.RoundToInt(q);
            int roundedR = Mathf.RoundToInt(r);
            int roundedS = Mathf.RoundToInt(s);
            float qDifference = Mathf.Abs(roundedQ - q);
            float rDifference = Mathf.Abs(roundedR - r);
            float sDifference = Mathf.Abs(roundedS - s);
            if (qDifference > rDifference && qDifference > sDifference)
                roundedQ = -roundedR - roundedS;
            else if (rDifference > sDifference)
                roundedR = -roundedQ - roundedS;
            return ((long)roundedQ << 32) ^ (uint)roundedR;
        }

        private Texture2D GaussianBlur(Texture2D source, int radius)
        {
            int width = source.width;
            int height = source.height;
            float sigma = Mathf.Max(2f, radius * 0.58f);
            float[] kernel = new float[radius * 2 + 1];
            float totalWeight = 0f;
            for (int i = -radius; i <= radius; i++)
            {
                float weight = Mathf.Exp(-(i * i) / (2f * sigma * sigma));
                kernel[i + radius] = weight;
                totalWeight += weight;
            }
            for (int i = 0; i < kernel.Length; i++) kernel[i] /= totalWeight;

            Color[] sourcePixels = source.GetPixels();
            Color[] horizontal = new Color[sourcePixels.Length];
            Color[] blurred = new Color[sourcePixels.Length];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    Color sum = Color.clear;
                    for (int k = -radius; k <= radius; k++)
                    {
                        Color pixel = sourcePixels[y * width + Mathf.Clamp(x + k, 0, width - 1)];
                        float weight = kernel[k + radius];
                        sum.r += pixel.r * pixel.a * weight;
                        sum.g += pixel.g * pixel.a * weight;
                        sum.b += pixel.b * pixel.a * weight;
                        sum.a += pixel.a * weight;
                    }
                    horizontal[y * width + x] = sum;
                }
            }

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    Color sum = Color.clear;
                    for (int k = -radius; k <= radius; k++)
                    {
                        Color pixel = horizontal[Mathf.Clamp(y + k, 0, height - 1) * width + x];
                        float weight = kernel[k + radius];
                        sum.r += pixel.r * weight;
                        sum.g += pixel.g * weight;
                        sum.b += pixel.b * weight;
                        sum.a += pixel.a * weight;
                    }
                    if (sum.a > 0.0001f)
                    {
                        sum.r /= sum.a;
                        sum.g /= sum.a;
                        sum.b /= sum.a;
                    }
                    blurred[y * width + x] = sum;
                }
            }

            Texture2D result = new Texture2D(width, height, TextureFormat.RGBA32, false, true)
            {
                name = "Softened Hexagonal Nuthatcher Mosaic",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            result.SetPixels(blurred);
            result.Apply(false, false);
            return result;
        }

        private struct MosaicCell
        {
            public float red;
            public float green;
            public float blue;
            public float alpha;
            public int samples;
        }

        private Material CreateBlurMaterial()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            Material material = new Material(shader) { name = "Nuthatcher Gaussian Defocus" };
            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", blurTexture);
            if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", blurTexture);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
            if (material.HasProperty("_Color")) material.SetColor("_Color", Color.white);
            if (material.HasProperty("_Surface")) material.SetFloat("_Surface", 1f);
            if (material.HasProperty("_Blend")) material.SetFloat("_Blend", 0f);
            if (material.HasProperty("_SrcBlend")) material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (material.HasProperty("_DstBlend")) material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (material.HasProperty("_ZWrite")) material.SetFloat("_ZWrite", 0f);
            if (material.HasProperty("_Cull")) material.SetFloat("_Cull", (float)CullMode.Off);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent;
            return material;
        }
    }
}
