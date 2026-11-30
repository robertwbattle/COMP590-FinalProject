using UnityEngine;

namespace BlindSpot.Drone
{
    /// <summary>Stereo-safe full-FOV fade quad attached to the player's Head transform for 0.15 s mode-switch fades.</summary>
    public class DroneScreenFader : MonoBehaviour
    {
        [SerializeField] private Material fadeMaterial;
        [SerializeField] private float distanceFromHead = 0.22f;
        [SerializeField] private float quadScale = 2.0f;

        private GameObject quadObject;
        private MeshRenderer quadRenderer;
        private Material runtimeMaterial;
        private float currentAlpha;

        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        public float CurrentAlpha => currentAlpha;
        public Renderer FadeRenderer => quadRenderer;

        public void AttachToHead(Transform head)
        {
            if (head == null)
            {
                return;
            }

            EnsureQuad(head);
            SetAlpha(currentAlpha);
        }

        public void SetAlpha(float alpha)
        {
            currentAlpha = Mathf.Clamp01(alpha);

            if (quadRenderer == null)
            {
                return;
            }

            bool visible = currentAlpha > 0.001f;
            quadRenderer.enabled = visible;

            if (runtimeMaterial != null)
            {
                Color c = new Color(0f, 0f, 0f, currentAlpha);
                if (runtimeMaterial.HasProperty(ColorId))
                {
                    runtimeMaterial.SetColor(ColorId, c);
                }

                if (runtimeMaterial.HasProperty(BaseColorId))
                {
                    runtimeMaterial.SetColor(BaseColorId, c);
                }
            }
        }

        private void EnsureQuad(Transform head)
        {
            if (quadObject == null)
            {
                quadObject = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quadObject.name = "DroneFadeQuad";
                Collider col = quadObject.GetComponent<Collider>();
                if (col != null)
                {
                    Destroy(col);
                }

                quadRenderer = quadObject.GetComponent<MeshRenderer>();
                quadRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                quadRenderer.receiveShadows = false;
                quadRenderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                quadRenderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;

                if (fadeMaterial != null)
                {
                    runtimeMaterial = new Material(fadeMaterial);
                }
                else
                {
                    Shader shader = Shader.Find("BlindSpot/DroneFadeOverlay");
                    if (shader == null)
                    {
                        shader = Shader.Find("Universal Render Pipeline/Unlit");
                    }

                    if (shader != null)
                    {
                        runtimeMaterial = new Material(shader);
                    }
                }

                if (runtimeMaterial != null)
                {
                    quadRenderer.sharedMaterial = runtimeMaterial;
                }

                quadRenderer.enabled = false;
            }

            quadObject.transform.SetParent(head, false);
            quadObject.transform.localPosition = new Vector3(0f, 0f, distanceFromHead);
            quadObject.transform.localRotation = Quaternion.identity;
            quadObject.transform.localScale = new Vector3(quadScale, quadScale, 1f);
        }

        private void OnDestroy()
        {
            if (quadObject != null)
            {
                Destroy(quadObject);
            }

            if (runtimeMaterial != null)
            {
                Destroy(runtimeMaterial);
            }
        }
    }
}
