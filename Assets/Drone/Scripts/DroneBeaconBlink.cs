using UnityEngine;

namespace BlindSpot.Drone
{
    /// <summary>Blinks a status beacon on the drone body so it is visible from the tower nest.</summary>
    public class DroneBeaconBlink : MonoBehaviour
    {
        [SerializeField] private Renderer beaconRenderer;
        [SerializeField] private Light beaconLight;
        [SerializeField] private float blinkIntervalSeconds = 0.65f;
        [SerializeField] private float dutyCycle = 0.35f;
        [SerializeField] private Color onColor = new Color(1f, 0.25f, 0.15f, 1f);
        [SerializeField] private Color offColor = new Color(0.18f, 0.05f, 0.04f, 1f);
        [SerializeField] private float lightIntensity = 2.5f;

        private MaterialPropertyBlock propertyBlock;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private void Awake()
        {
            propertyBlock = new MaterialPropertyBlock();
        }

        private void Update()
        {
            float period = Mathf.Max(0.1f, blinkIntervalSeconds);
            float phase = (Time.time % period) / period;
            bool isOn = phase < Mathf.Clamp01(dutyCycle);

            if (beaconLight != null)
            {
                beaconLight.enabled = isOn;
                beaconLight.intensity = isOn ? lightIntensity : 0f;
            }

            if (beaconRenderer != null)
            {
                if (propertyBlock == null)
                {
                    propertyBlock = new MaterialPropertyBlock();
                }

                Color color = isOn ? onColor : offColor;
                beaconRenderer.GetPropertyBlock(propertyBlock);
                propertyBlock.SetColor(BaseColorId, color);
                propertyBlock.SetColor(ColorId, color);
                propertyBlock.SetColor(EmissionColorId, isOn ? onColor * 2.5f : Color.black);
                beaconRenderer.SetPropertyBlock(propertyBlock);
            }
        }
    }
}
