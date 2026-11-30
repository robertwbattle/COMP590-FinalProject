using UnityEngine;

namespace BlindSpot.Weapons
{
    /// <summary>Placeholder muzzle flash: shows a flash mesh and a light for a few frames.</summary>
    public class MuzzleFlash : MonoBehaviour
    {
        [SerializeField] private GameObject _visual;
        [SerializeField] private Light _light;
        [SerializeField] private float _duration = 0.06f;

        private float _hideAt;

        private void Awake()
        {
            SetVisible(false);
        }

        public void Flash()
        {
            if (_visual != null)
            {
                _visual.transform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            }

            SetVisible(true);
            _hideAt = Time.time + _duration;
        }

        private void Update()
        {
            if (Time.time >= _hideAt && IsVisible)
            {
                SetVisible(false);
            }
        }

        private bool IsVisible => (_visual != null && _visual.activeSelf) || (_light != null && _light.enabled);

        private void SetVisible(bool visible)
        {
            if (_visual != null) _visual.SetActive(visible);
            if (_light != null) _light.enabled = visible;
        }
    }
}
