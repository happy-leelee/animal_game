using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace WildlifeSlice
{
    /// <summary>Loops the bird's location while rendering its mesh as an indistinct, glowing particle silhouette.</summary>
    public sealed class ForestBirdFlight : MonoBehaviour
    {
        [SerializeField] private Vector3 orbitCenter = new Vector3(0f, 3.4f, 1f);
        [SerializeField] private float orbitRadius = 5.5f;
        [SerializeField] private float angularSpeed = 0.48f;
        [SerializeField] private float bobHeight = 0.28f;
        [SerializeField] private float modelScale = 3.2f;
        [SerializeField] private int blurParticleCount = 1200;

        private DayOneFlowController flow;
        private Camera viewCamera;
        private Material blurMaterial;
        private Texture2D blurTexture;
        private float angle = -Mathf.PI * 0.5f;
        private bool markedVisible;

        private void Start()
        {
            flow = DayOneFlowController.EnsureInstance();
            viewCamera = Camera.main;
            transform.localScale *= modelScale;
            HideLegsAndPerch();
            CreateBlurCloudFromBirdMesh();
            UpdateFlightPose();
        }

        private void Update()
        {
            angle = Mathf.Repeat(angle + angularSpeed * Time.deltaTime, Mathf.PI * 2f);
            UpdateFlightPose();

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
            if (blurMaterial != null)
                Destroy(blurMaterial);
            if (blurTexture != null)
                Destroy(blurTexture);
        }

        private void UpdateFlightPose()
        {
            float bob = Mathf.Sin(Time.time * 2.2f) * bobHeight;
            transform.position = orbitCenter + new Vector3(Mathf.Cos(angle) * orbitRadius, bob, Mathf.Sin(angle) * orbitRadius);
            Vector3 direction = new Vector3(-Mathf.Sin(angle), 0f, Mathf.Cos(angle));
            transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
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

        private void CreateBlurCloudFromBirdMesh()
        {
            List<MeshSurface> surfaces = new List<MeshSurface>();
            Renderer[] birdRenderers = GetComponentsInChildren<Renderer>(true);
            int totalTriangles = 0;
            foreach (MeshFilter filter in GetComponentsInChildren<MeshFilter>(true))
            {
                if (!filter.gameObject.activeInHierarchy || filter.sharedMesh == null)
                    continue;
                int[] triangles = filter.sharedMesh.triangles;
                if (triangles.Length < 3)
                    continue;
                surfaces.Add(new MeshSurface(filter, filter.sharedMesh.vertices, triangles));
                totalTriangles += triangles.Length / 3;
            }

            if (totalTriangles == 0)
                return;

            GameObject cloud = new GameObject("Fuzzy White Bird Blur", typeof(ParticleSystem));
            cloud.transform.SetParent(transform, false);
            ParticleSystem particles = cloud.GetComponent<ParticleSystem>();
            ParticleSystem.MainModule main = particles.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = blurParticleCount;
            main.startLifetime = 1000f;
            main.startSpeed = 0f;
            main.startSize = 0.1f;
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.EmissionModule emission = particles.emission;
            emission.enabled = false;
            ParticleSystemRenderer particleRenderer = particles.GetComponent<ParticleSystemRenderer>();
            particleRenderer.renderMode = ParticleSystemRenderMode.Billboard;
            particleRenderer.alignment = ParticleSystemRenderSpace.View;
            particleRenderer.shadowCastingMode = ShadowCastingMode.Off;
            particleRenderer.receiveShadows = false;
            blurMaterial = CreateSoftGlowMaterial();
            particleRenderer.sharedMaterial = blurMaterial;

            ParticleSystem.Particle[] cloudParticles = new ParticleSystem.Particle[blurParticleCount];
            for (int i = 0; i < cloudParticles.Length; i++)
            {
                MeshSurface surface = SelectSurface(surfaces, totalTriangles);
                Vector3 localPosition = surface.SampleLocalPoint(transform);
                localPosition += Random.insideUnitSphere * Random.Range(0.025f, 0.09f);
                cloudParticles[i] = new ParticleSystem.Particle
                {
                    position = localPosition,
                    startSize = Random.Range(0.12f, 0.3f),
                    startColor = new Color(1f, 1f, 1f, Random.Range(0.12f, 0.28f)),
                    startLifetime = 1000f,
                    remainingLifetime = 1000f
                };
            }
            particles.SetParticles(cloudParticles, cloudParticles.Length);
            particles.Play();

            foreach (Renderer meshRenderer in birdRenderers)
                meshRenderer.enabled = false;

            GameObject glow = new GameObject("Soft Glow", typeof(Light));
            glow.transform.SetParent(transform, false);
            Light glowLight = glow.GetComponent<Light>();
            glowLight.type = LightType.Point;
            glowLight.color = Color.white;
            glowLight.intensity = 3f;
            glowLight.range = 5f;
            glowLight.shadows = LightShadows.None;
        }

        private Material CreateSoftGlowMaterial()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null)
                shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
                shader = Shader.Find("Sprites/Default");

            Material material = new Material(shader) { name = "Runtime Soft White Blur" };
            blurTexture = new Texture2D(32, 32, TextureFormat.RGBA32, false)
            {
                name = "Runtime Soft Blur Sprite",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            for (int y = 0; y < 32; y++)
            {
                for (int x = 0; x < 32; x++)
                {
                    float dx = (x + 0.5f) / 16f - 1f;
                    float dy = (y + 0.5f) / 16f - 1f;
                    float distanceSquared = dx * dx + dy * dy;
                    float alpha = Mathf.Clamp01(Mathf.Exp(-distanceSquared * 4.5f) * (1f - Mathf.SmoothStep(0.72f, 1f, distanceSquared)));
                    blurTexture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            blurTexture.Apply();

            if (material.HasProperty("_BaseMap"))
                material.SetTexture("_BaseMap", blurTexture);
            if (material.HasProperty("_MainTex"))
                material.SetTexture("_MainTex", blurTexture);
            if (material.HasProperty("_BaseColor"))
                material.SetColor("_BaseColor", Color.white);
            if (material.HasProperty("_Color"))
                material.SetColor("_Color", Color.white);
            if (material.HasProperty("_Surface")) material.SetFloat("_Surface", 1f);
            if (material.HasProperty("_Blend")) material.SetFloat("_Blend", 0f);
            if (material.HasProperty("_SrcBlend")) material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (material.HasProperty("_DstBlend")) material.SetFloat("_DstBlend", (float)BlendMode.One);
            if (material.HasProperty("_ZWrite")) material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
            return material;
        }

        private static MeshSurface SelectSurface(List<MeshSurface> surfaces, int totalTriangles)
        {
            int selected = Random.Range(0, totalTriangles);
            foreach (MeshSurface surface in surfaces)
            {
                if (selected < surface.TriangleCount)
                    return surface;
                selected -= surface.TriangleCount;
            }
            return surfaces[surfaces.Count - 1];
        }

        private sealed class MeshSurface
        {
            private readonly MeshFilter filter;
            private readonly Vector3[] vertices;
            private readonly int[] triangles;

            public int TriangleCount => triangles.Length / 3;

            public MeshSurface(MeshFilter filter, Vector3[] vertices, int[] triangles)
            {
                this.filter = filter;
                this.vertices = vertices;
                this.triangles = triangles;
            }

            public Vector3 SampleLocalPoint(Transform root)
            {
                int first = Random.Range(0, triangles.Length / 3) * 3;
                Vector3 a = vertices[triangles[first]];
                Vector3 b = vertices[triangles[first + 1]];
                Vector3 c = vertices[triangles[first + 2]];
                float u = Mathf.Sqrt(Random.value);
                float v = Random.value;
                Vector3 point = (1f - u) * a + u * (1f - v) * b + u * v * c;
                return root.InverseTransformPoint(filter.transform.TransformPoint(point));
            }
        }
    }
}
