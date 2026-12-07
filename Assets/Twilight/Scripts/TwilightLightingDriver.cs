using System.Collections.Generic;
using BlindSpot.Shared;
using UnityEngine;
using UnityEngine.Rendering;

namespace BlindSpot.Twilight
{
    /// <summary>
    /// Smoothly deepens dusk lighting toward deep blue twilight from wave 1 to wave 5 (POL-08),
    /// holding at twilight for waves 5+ and resetting to the authored dusk on GameSignals.RunStarted.
    /// Transitions over the breather between waves (on GameSignals.WaveCleared) rather than jumping
    /// mid-combat. Reads the active scene's lighting as its Wave 1 baseline and clones runtime
    /// materials/light probes in memory so the dusk assets on disk are never modified.
    /// Zero realtime shadows, zero post-processing, zero extra lightmap memory.
    /// </summary>
    public class TwilightLightingDriver : MonoBehaviour
    {
        public const int DefaultMaxTwilightWave = 5;
        public const float DefaultTransitionSeconds = 5.0f;

        private static readonly int ZenithColorId = Shader.PropertyToID("_ZenithColor");
        private static readonly int HorizonColorId = Shader.PropertyToID("_HorizonColor");
        private static readonly int GroundColorId = Shader.PropertyToID("_GroundColor");
        private static readonly int SunColorId = Shader.PropertyToID("_SunColor");
        private static readonly int SunDirectionId = Shader.PropertyToID("_SunDirection");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        [Header("Wave Progression")]
        [SerializeField] private int maxTwilightWave = DefaultMaxTwilightWave;
        [SerializeField] private float transitionDurationSeconds = DefaultTransitionSeconds;

        [Header("Wave 5 Deep Blue Twilight Targets (Not Full Night)")]
        [SerializeField] private Color twilightZenithColor = new Color(0.030f, 0.058f, 0.145f, 1f);
        [SerializeField] private Color twilightHorizonColor = new Color(0.145f, 0.215f, 0.375f, 1f);
        [SerializeField] private Color twilightGroundColor = new Color(0.055f, 0.080f, 0.145f, 1f);
        [SerializeField] private Color twilightSunColor = new Color(0.24f, 0.25f, 0.36f, 1f);
        [SerializeField] private float twilightSunElevationY = -0.025f;

        [SerializeField] private Color twilightFogColor = new Color(0.095f, 0.145f, 0.265f, 1f);
        [SerializeField] private float twilightFogStartDistance = 16f;
        [SerializeField] private float twilightFogEndDistance = 235f;

        [SerializeField] private Color twilightAmbientSky = new Color(0.23f, 0.33f, 0.56f, 1f);
        [SerializeField] private Color twilightAmbientEquator = new Color(0.17f, 0.24f, 0.40f, 1f);
        [SerializeField] private Color twilightAmbientGround = new Color(0.09f, 0.12f, 0.21f, 1f);
        [SerializeField] private float twilightReflectionIntensity = 0.20f;

        [Header("Baked Town & Light Probe Cool Twilight Tint")]
        [Tooltip("Multiplies cloned runtime Town materials' base color at twilight=1 without breaking SRP batching or modifying assets on disk.")]
        [SerializeField] private Color townTwilightColorMultiplier = new Color(0.52f, 0.62f, 0.90f, 1f);
        [Tooltip("Scales baked LightProbe SH RGB channels at twilight=1 so dynamic enemies and weapons cool and darken cleanly.")]
        [SerializeField] private Vector3 lightProbeTwilightScale = new Vector3(0.46f, 0.58f, 0.88f);

        [Header("Shadowless Realtime Key Light for Dynamic Enemies")]
        [SerializeField] private Light enemyKeyLight;
        [SerializeField] private Color enemyKeyLightColor = new Color(0.62f, 0.76f, 1.0f, 1f);
        [SerializeField] private float enemyKeyLightWave5Intensity = 0.44f;

        private struct TownMatEntry
        {
            public Material Original;
            public Material RuntimeClone;
            public Color BaseColor;
            public bool HasBaseColor;
            public bool HasLegacyColor;
            public List<Renderer> BoundRenderers;
        }

        private bool baselineCaptured;
        private Material sourceSkyboxAsset;
        private Material runtimeSkyboxMaterial;
        private bool hasSkyZenith;
        private bool hasSkyHorizon;
        private bool hasSkyGround;
        private bool hasSkySunColor;
        private bool hasSkySunDir;
        private Color baseSkyZenith;
        private Color baseSkyHorizon;
        private Color baseSkyGround;
        private Color baseSkySunColor;
        private Vector4 baseSkySunDir;

        private bool baseFogEnabled;
        private FogMode baseFogMode;
        private Color baseFogColor;
        private float baseFogStart;
        private float baseFogEnd;
        private Color baseAmbientSky;
        private Color baseAmbientEquator;
        private Color baseAmbientGround;
        private float baseReflectionIntensity;

        private SphericalHarmonicsL2[] baseLightProbes;
        private SphericalHarmonicsL2[] workingLightProbes;
        private readonly List<TownMatEntry> townMaterials = new List<TownMatEntry>();

        private float currentTwilight;
        private float targetTwilight;
        private float transitionStartTwilight;
        private float transitionElapsed;
        private bool isTransitioning;
        private float lastAppliedTwilight = -1f;
        private int currentWave = 1;

        public float CurrentTwilight => currentTwilight;
        public float TargetTwilight => targetTwilight;
        public bool IsTransitioning => isTransitioning;
        public int MaxTwilightWave => Mathf.Max(2, maxTwilightWave);
        public float TransitionDurationSeconds => transitionDurationSeconds;
        public Light EnemyKeyLight => enemyKeyLight;
        public Material SourceSkyboxAsset => sourceSkyboxAsset;
        public Material RuntimeSkyboxMaterial => runtimeSkyboxMaterial;
        public int TrackedTownMaterialCount => townMaterials.Count;

        private void Awake()
        {
            EnsureKeyLightSafety();
            CaptureBaseline();
            ApplyTwilight(0f);
        }

        private void OnEnable()
        {
            EnsureKeyLightSafety();
            if (!baselineCaptured)
            {
                CaptureBaseline();
            }

            GameSignals.RunStarted += HandleRunStarted;
            GameSignals.WaveCleared += HandleWaveCleared;
            GameSignals.WaveStarted += HandleWaveStarted;
        }

        private void OnDisable()
        {
            GameSignals.RunStarted -= HandleRunStarted;
            GameSignals.WaveCleared -= HandleWaveCleared;
            GameSignals.WaveStarted -= HandleWaveStarted;
        }

        private void OnDestroy()
        {
            RestoreBaseline();
        }

        private void Update()
        {
            if (!isTransitioning)
            {
                return;
            }

            float duration = Mathf.Max(0.01f, transitionDurationSeconds);
            transitionElapsed += Time.deltaTime;
            float u = Mathf.Clamp01(transitionElapsed / duration);
            float eased = u * u * (3f - 2f * u);
            currentTwilight = Mathf.Lerp(transitionStartTwilight, targetTwilight, eased);
            ApplyTwilight(currentTwilight);

            if (u >= 1f)
            {
                isTransitioning = false;
                currentTwilight = targetTwilight;
                ApplyTwilight(currentTwilight);
            }
        }

        /// <summary>Computes target twilight [0..1] for a 1-based wave index (Wave 1 = 0, Wave 5+ = 1).</summary>
        public float ComputeTargetTwilightForWave(int wave)
        {
            int clampedWave = Mathf.Max(1, wave);
            return Mathf.Clamp01((clampedWave - 1) / (float)(MaxTwilightWave - 1));
        }

        public void SetTransitionDurationForTesting(float seconds)
        {
            transitionDurationSeconds = Mathf.Max(0.01f, seconds);
        }

        /// <summary>Immediately sets twilight [0..1] (for deterministic tests and Editor comparison renders).</summary>
        public void SetTwilightImmediate(float value)
        {
            if (!baselineCaptured)
            {
                CaptureBaseline();
            }

            currentTwilight = Mathf.Clamp01(value);
            targetTwilight = currentTwilight;
            isTransitioning = false;
            ApplyTwilight(currentTwilight);
        }

        /// <summary>Captures the active scene's lighting, skybox, light probes, and town materials as the Wave 1 baseline.</summary>
        public void CaptureBaseline()
        {
            if (baselineCaptured)
            {
                return;
            }

            baselineCaptured = true;
            sourceSkyboxAsset = RenderSettings.skybox;
            if (sourceSkyboxAsset != null)
            {
                runtimeSkyboxMaterial = new Material(sourceSkyboxAsset)
                {
                    name = sourceSkyboxAsset.name + "_TwilightRuntime"
                };

                hasSkyZenith = runtimeSkyboxMaterial.HasProperty(ZenithColorId);
                hasSkyHorizon = runtimeSkyboxMaterial.HasProperty(HorizonColorId);
                hasSkyGround = runtimeSkyboxMaterial.HasProperty(GroundColorId);
                hasSkySunColor = runtimeSkyboxMaterial.HasProperty(SunColorId);
                hasSkySunDir = runtimeSkyboxMaterial.HasProperty(SunDirectionId);

                if (hasSkyZenith) baseSkyZenith = runtimeSkyboxMaterial.GetColor(ZenithColorId);
                if (hasSkyHorizon) baseSkyHorizon = runtimeSkyboxMaterial.GetColor(HorizonColorId);
                if (hasSkyGround) baseSkyGround = runtimeSkyboxMaterial.GetColor(GroundColorId);
                if (hasSkySunColor) baseSkySunColor = runtimeSkyboxMaterial.GetColor(SunColorId);
                if (hasSkySunDir) baseSkySunDir = runtimeSkyboxMaterial.GetVector(SunDirectionId);

                RenderSettings.skybox = runtimeSkyboxMaterial;
            }

            baseFogEnabled = RenderSettings.fog;
            baseFogMode = RenderSettings.fogMode;
            baseFogColor = RenderSettings.fogColor;
            baseFogStart = RenderSettings.fogStartDistance;
            baseFogEnd = RenderSettings.fogEndDistance;
            baseAmbientSky = RenderSettings.ambientSkyColor;
            baseAmbientEquator = RenderSettings.ambientEquatorColor;
            baseAmbientGround = RenderSettings.ambientGroundColor;
            baseReflectionIntensity = RenderSettings.reflectionIntensity;

            if (LightmapSettings.lightProbes != null && LightmapSettings.lightProbes.bakedProbes != null)
            {
                SphericalHarmonicsL2[] probes = LightmapSettings.lightProbes.bakedProbes;
                if (probes.Length > 0)
                {
                    baseLightProbes = new SphericalHarmonicsL2[probes.Length];
                    workingLightProbes = new SphericalHarmonicsL2[probes.Length];
                    System.Array.Copy(probes, baseLightProbes, probes.Length);
                    System.Array.Copy(probes, workingLightProbes, probes.Length);
                }
            }

            BindTownMaterialsForRuntimeTint();
        }

        /// <summary>Restores every scene lighting setting, skybox asset, light probe array, and town sharedMaterial cleanly.</summary>
        public void RestoreBaseline()
        {
            if (!baselineCaptured)
            {
                return;
            }

            baselineCaptured = false;
            lastAppliedTwilight = -1f;

            if (sourceSkyboxAsset != null)
            {
                RenderSettings.skybox = sourceSkyboxAsset;
            }

            if (runtimeSkyboxMaterial != null)
            {
                DestroySafe(runtimeSkyboxMaterial);
                runtimeSkyboxMaterial = null;
            }

            RenderSettings.fog = baseFogEnabled;
            RenderSettings.fogMode = baseFogMode;
            RenderSettings.fogColor = baseFogColor;
            RenderSettings.fogStartDistance = baseFogStart;
            RenderSettings.fogEndDistance = baseFogEnd;
            RenderSettings.ambientSkyColor = baseAmbientSky;
            RenderSettings.ambientEquatorColor = baseAmbientEquator;
            RenderSettings.ambientGroundColor = baseAmbientGround;
            RenderSettings.reflectionIntensity = baseReflectionIntensity;

            if (baseLightProbes != null && LightmapSettings.lightProbes != null)
            {
                LightmapSettings.lightProbes.bakedProbes = baseLightProbes;
            }
            baseLightProbes = null;
            workingLightProbes = null;

            for (int i = 0; i < townMaterials.Count; i++)
            {
                TownMatEntry entry = townMaterials[i];
                if (entry.BoundRenderers != null && entry.Original != null)
                {
                    for (int r = 0; r < entry.BoundRenderers.Count; r++)
                    {
                        Renderer rend = entry.BoundRenderers[r];
                        if (rend == null) continue;
                        Material[] mats = rend.sharedMaterials;
                        bool changed = false;
                        for (int m = 0; m < mats.Length; m++)
                        {
                            if (ReferenceEquals(mats[m], entry.RuntimeClone))
                            {
                                mats[m] = entry.Original;
                                changed = true;
                            }
                        }
                        if (changed)
                        {
                            rend.sharedMaterials = mats;
                        }
                    }
                }

                if (entry.RuntimeClone != null)
                {
                    DestroySafe(entry.RuntimeClone);
                }
            }
            townMaterials.Clear();

            if (enemyKeyLight != null)
            {
                enemyKeyLight.intensity = 0f;
                enemyKeyLight.enabled = false;
            }
        }

        private void HandleRunStarted()
        {
            currentWave = 1;
            SetTwilightImmediate(0f);
        }

        private void HandleWaveCleared(int clearedWave)
        {
            int nextWave = Mathf.Max(1, clearedWave) + 1;
            currentWave = nextWave;
            BeginTransitionTo(ComputeTargetTwilightForWave(nextWave));
        }

        private void HandleWaveStarted(int wave)
        {
            currentWave = Mathf.Max(1, wave);
            float desired = ComputeTargetTwilightForWave(currentWave);
            if (Mathf.Abs(desired - targetTwilight) > 0.001f || (!isTransitioning && Mathf.Abs(desired - currentTwilight) > 0.001f))
            {
                BeginTransitionTo(desired);
            }
        }

        private void BeginTransitionTo(float newTarget)
        {
            float clamped = Mathf.Clamp01(newTarget);
            if (Mathf.Abs(clamped - currentTwilight) <= 0.0005f)
            {
                currentTwilight = clamped;
                targetTwilight = clamped;
                isTransitioning = false;
                ApplyTwilight(currentTwilight);
                return;
            }

            transitionStartTwilight = currentTwilight;
            targetTwilight = clamped;
            transitionElapsed = 0f;
            isTransitioning = true;
        }

        private void ApplyTwilight(float t)
        {
            t = Mathf.Clamp01(t);
            if (Mathf.Abs(t - lastAppliedTwilight) < 0.0002f)
            {
                return;
            }
            lastAppliedTwilight = t;

            // 1. Skybox (runtime clone only)
            if (runtimeSkyboxMaterial != null)
            {
                if (hasSkyZenith) runtimeSkyboxMaterial.SetColor(ZenithColorId, Color.Lerp(baseSkyZenith, twilightZenithColor, t));
                if (hasSkyHorizon) runtimeSkyboxMaterial.SetColor(HorizonColorId, Color.Lerp(baseSkyHorizon, twilightHorizonColor, t));
                if (hasSkyGround) runtimeSkyboxMaterial.SetColor(GroundColorId, Color.Lerp(baseSkyGround, twilightGroundColor, t));
                if (hasSkySunColor) runtimeSkyboxMaterial.SetColor(SunColorId, Color.Lerp(baseSkySunColor, twilightSunColor, t));
                if (hasSkySunDir)
                {
                    Vector3 dir = new Vector3(
                        baseSkySunDir.x,
                        Mathf.Lerp(baseSkySunDir.y, twilightSunElevationY, t),
                        baseSkySunDir.z).normalized;
                    runtimeSkyboxMaterial.SetVector(SunDirectionId, new Vector4(dir.x, dir.y, dir.z, 0f));
                }
            }

            // 2. Fog
            RenderSettings.fog = baseFogEnabled;
            RenderSettings.fogColor = Color.Lerp(baseFogColor, twilightFogColor, t);
            RenderSettings.fogStartDistance = Mathf.Lerp(baseFogStart, twilightFogStartDistance, t);
            RenderSettings.fogEndDistance = Mathf.Lerp(baseFogEnd, twilightFogEndDistance, t);

            // 3. Ambient trilight & reflections
            RenderSettings.ambientSkyColor = Color.Lerp(baseAmbientSky, twilightAmbientSky, t);
            RenderSettings.ambientEquatorColor = Color.Lerp(baseAmbientEquator, twilightAmbientEquator, t);
            RenderSettings.ambientGroundColor = Color.Lerp(baseAmbientGround, twilightAmbientGround, t);
            RenderSettings.reflectionIntensity = Mathf.Lerp(baseReflectionIntensity, twilightReflectionIntensity, t);

            // 4. Baked LightProbes SH cool twilight tint (for dynamic enemies & weapons)
            if (baseLightProbes != null && workingLightProbes != null && LightmapSettings.lightProbes != null)
            {
                float rScale = Mathf.Lerp(1f, lightProbeTwilightScale.x, t);
                float gScale = Mathf.Lerp(1f, lightProbeTwilightScale.y, t);
                float bScale = Mathf.Lerp(1f, lightProbeTwilightScale.z, t);

                for (int i = 0; i < baseLightProbes.Length; i++)
                {
                    SphericalHarmonicsL2 src = baseLightProbes[i];
                    SphericalHarmonicsL2 dst = src;
                    for (int coeff = 0; coeff < 9; coeff++)
                    {
                        dst[0, coeff] = src[0, coeff] * rScale;
                        dst[1, coeff] = src[1, coeff] * gScale;
                        dst[2, coeff] = src[2, coeff] * bScale;
                    }
                    workingLightProbes[i] = dst;
                }

                LightmapSettings.lightProbes.bakedProbes = workingLightProbes;
            }

            // 5. Cloned baked-town shared materials (preserves SRP batching & leaves disk assets untouched)
            Color townTint = Color.Lerp(Color.white, townTwilightColorMultiplier, t);
            for (int i = 0; i < townMaterials.Count; i++)
            {
                TownMatEntry entry = townMaterials[i];
                if (entry.RuntimeClone == null) continue;
                Color tinted = new Color(
                    entry.BaseColor.r * townTint.r,
                    entry.BaseColor.g * townTint.g,
                    entry.BaseColor.b * townTint.b,
                    entry.BaseColor.a);
                if (entry.HasBaseColor) entry.RuntimeClone.SetColor(BaseColorId, tinted);
                if (entry.HasLegacyColor) entry.RuntimeClone.SetColor(ColorId, tinted);
            }

            // 6. Shadowless realtime directional rim/key light for dynamic enemies at twilight
            if (enemyKeyLight != null)
            {
                enemyKeyLight.shadows = LightShadows.None;
                enemyKeyLight.color = enemyKeyLightColor;
                float intensity = Mathf.Lerp(0f, enemyKeyLightWave5Intensity, t);
                enemyKeyLight.intensity = intensity;
                enemyKeyLight.enabled = intensity > 0.005f;
            }
        }

        private void BindTownMaterialsForRuntimeTint()
        {
            townMaterials.Clear();
            TowerAnchors anchors = FindFirstObjectByType<TowerAnchors>();
            if (anchors == null)
            {
                return;
            }

            MeshRenderer[] renderers = anchors.GetComponentsInChildren<MeshRenderer>(true);
            Dictionary<Material, int> indexByOriginal = new Dictionary<Material, int>();

            for (int i = 0; i < renderers.Length; i++)
            {
                MeshRenderer rend = renderers[i];
                if (rend == null) continue;

                Material[] mats = rend.sharedMaterials;
                bool changed = false;

                for (int m = 0; m < mats.Length; m++)
                {
                    Material orig = mats[m];
                    if (orig == null) continue;

                    bool hasBase = orig.HasProperty(BaseColorId);
                    bool hasColor = orig.HasProperty(ColorId);
                    if (!hasBase && !hasColor) continue;

                    if (!indexByOriginal.TryGetValue(orig, out int entryIdx))
                    {
                        Material clone = new Material(orig) { name = orig.name + "_TwilightRuntime" };
                        Color baseCol = hasBase ? orig.GetColor(BaseColorId) : orig.GetColor(ColorId);
                        TownMatEntry entry = new TownMatEntry
                        {
                            Original = orig,
                            RuntimeClone = clone,
                            BaseColor = baseCol,
                            HasBaseColor = hasBase,
                            HasLegacyColor = hasColor,
                            BoundRenderers = new List<Renderer>()
                        };
                        entryIdx = townMaterials.Count;
                        townMaterials.Add(entry);
                        indexByOriginal[orig] = entryIdx;
                    }

                    TownMatEntry tracked = townMaterials[entryIdx];
                    mats[m] = tracked.RuntimeClone;
                    if (!tracked.BoundRenderers.Contains(rend))
                    {
                        tracked.BoundRenderers.Add(rend);
                    }
                    changed = true;
                }

                if (changed)
                {
                    rend.sharedMaterials = mats;
                }
            }
        }

        private void EnsureKeyLightSafety()
        {
            if (enemyKeyLight == null)
            {
                enemyKeyLight = GetComponentInChildren<Light>(true);
            }
            if (enemyKeyLight != null)
            {
                enemyKeyLight.shadows = LightShadows.None;
                enemyKeyLight.renderMode = LightRenderMode.ForcePixel;
            }
        }

        private static void DestroySafe(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying)
            {
                Destroy(obj);
            }
            else
            {
                DestroyImmediate(obj);
            }
        }
    }
}
