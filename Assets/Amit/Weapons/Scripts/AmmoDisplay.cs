using UnityEngine;

namespace BlindSpot.Weapons
{
    /// <summary>
    /// Small ammo counter by the scope: rounds in the magazine, what's in the chamber,
    /// and reload or open-bolt state.
    /// </summary>
    public class AmmoDisplay : MonoBehaviour
    {
        [SerializeField] private RifleAction _action;
        [SerializeField] private TextMesh _text;

        private string _last;

        private void LateUpdate()
        {
            if (_action == null || _text == null) return;
            var value = Format(_action);
            if (value != _last)
            {
                _last = value;
                _text.text = value;
            }
        }

        public static string Format(RifleAction action)
        {
            string chamber;
            switch (action.Chamber)
            {
                case ChamberState.Loaded: chamber = "+1"; break;
                case ChamberState.Spent: chamber = " SPENT"; break;
                default: chamber = string.Empty; break;
            }

            string status;
            if (action.IsReloading) status = $"RELOAD {action.ReloadSecondsLeft:0.0}";
            else if (!action.IsBoltClosed) status = "BOLT OPEN";
            else if (action.Chamber != ChamberState.Loaded) status = action.MagazineCount > 0 ? "WORK BOLT" : "RELOAD";
            else status = string.Empty;

            return $"{action.MagazineCount}{chamber}\n{status}";
        }
    }
}
