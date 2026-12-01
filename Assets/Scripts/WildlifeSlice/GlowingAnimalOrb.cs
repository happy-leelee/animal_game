using UnityEngine;
using UnityEngine.Rendering;

namespace WildlifeSlice
{
    public sealed class GlowingAnimalOrb : MonoBehaviour
    {
        [SerializeField] private float bobHeight = 0.12f;
        [SerializeField] private float bobSpeed = 0.8f;

        private float baseHeight;

        private void Start()
        {
            baseHeight = transform.position.y;
            CreateCore();
            CreateHalo();
        }

        private void Update()
        {
            Vector3 position = transform.position;
            position.y = baseHeight + Mathf.Sin(Time.time * bobSpeed) * bobHeight;
            transform.position = position;
            transform.Rotate(0f, 8f * Time.deltaTime, 0f, Space.World);
        }

        private void CreateCore()
        {
            GameObject core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            core.name = "Soft White Core";
            core.transform.SetParent(transform, false);
            core.transform.localScale = Vector3.one * 0.95f;
            Collider coreCollider = core.GetComponent<Collider>();
            if (coreCollider != null)
                Destroy(coreCollider);

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
                shader = Shader.Find("Standard");
            Material material = new Material(shader);
            material.color = new Color(0.96f, 0.99f, 1f, 1f);
            if (material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", new Color(0.8f, 0.92f, 1f, 1f) * 1.8f);
            }
            Renderer renderer = core.GetComponent<Renderer>();
            renderer.material = material;

            GameObject lightObject = new GameObject("Pale Halo Light", typeof(Light));
            lightObject.transform.SetParent(transform, false);
            Light haloLight = lightObject.GetComponent<Light>();
            haloLight.type = LightType.Point;
            haloLight.color = new Color(0.78f, 0.9f, 1f);
            haloLight.intensity = 1.2f;
            haloLight.range = 4.5f;
            haloLight.shadows = LightShadows.None;
        }

        private void CreateHalo()
        {
            GameObject haloObject = new GameObject("Fuzzy Light Halo", typeof(ParticleSystem), typeof(ParticleSystemRenderer));
            haloObject.transform.SetParent(transform, false);
            ParticleSystem particles = haloObject.GetComponent<ParticleSystem>();
            ParticleSystem.MainModule main = particles.main;
            main.loop = true;
            main.duration = 3f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.12f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.16f);
            main.startColor = new Color(0.84f, 0.94f, 1f, 0.38f);
            main.maxParticles = 500;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;

            ParticleSystem.EmissionModule emission = particles.emission;
            emission.rateOverTime = 150f;
            ParticleSystem.ShapeModule shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.85f;
            shape.radiusThickness = 0.12f;

            ParticleSystemRenderer renderer = haloObject.GetComponent<ParticleSystemRenderer>();
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null)
                shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader != null)
            {
                Material particleMaterial = new Material(shader);
                particleMaterial.SetTexture("_BaseMap", CreateRadialTexture());
                particleMaterial.SetColor("_BaseColor", new Color(0.84f, 0.94f, 1f, 0.72f));
                if (particleMaterial.HasProperty("_Surface"))
                    particleMaterial.SetFloat("_Surface", 1f);
                if (particleMaterial.HasProperty("_Blend"))
                    particleMaterial.SetFloat("_Blend", 2f);
                if (particleMaterial.HasProperty("_SrcBlend"))
                    particleMaterial.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                if (particleMaterial.HasProperty("_DstBlend"))
                    particleMaterial.SetFloat("_DstBlend", (float)BlendMode.One);
                if (particleMaterial.HasProperty("_SrcBlendAlpha"))
                    particleMaterial.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
                if (particleMaterial.HasProperty("_DstBlendAlpha"))
                    particleMaterial.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
                if (particleMaterial.HasProperty("_ZWrite"))
                    particleMaterial.SetFloat("_ZWrite", 0f);
                if (particleMaterial.HasProperty("_Cull"))
                    particleMaterial.SetFloat("_Cull", (float)CullMode.Off);
                particleMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                particleMaterial.SetOverrideTag("RenderType", "Transparent");
                particleMaterial.renderQueue = (int)RenderQueue.Transparent;
                renderer.material = particleMaterial;
            }
        }

        private static Texture2D CreateRadialTexture()
        {
            const int size = 48;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false, true)
            {
                name = "Soft Radial Glow",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f;
                    float dy = (y + 0.5f) / size * 2f - 1f;
                    float radius = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Pow(Mathf.Clamp01(1f - radius), 2.6f);
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }

            texture.Apply(false, true);
            return texture;
        }
    }
}
