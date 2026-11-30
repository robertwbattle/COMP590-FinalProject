using UnityEngine;
using UnityEngine.UI;

namespace BlindSpot.Foundation
{
    /// <summary>
    /// XR_Smoke test helper. Logs each press of a world-space UI button and shows the count.
    /// </summary>
    public class SmokeButtonLogger : MonoBehaviour
    {
        [SerializeField] private Text _label;

        private int _presses;

        public void OnPressed()
        {
            _presses++;
            Debug.Log($"[XR_Smoke] Button pressed ({_presses})");
            if (_label != null)
            {
                _label.text = $"Pressed {_presses}";
            }
        }
    }
}
