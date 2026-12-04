using UnityEngine;

namespace BlindSpot.Weapons
{
    /// <summary>
    /// Small ammo counter by the scope: rounds in the magazine, what's in the chamber,
    /// and reload, magazine, or open-bolt state.
    /// </summary>
    public class AmmoDisplay : MonoBehaviour
    {
        [SerializeField] private RifleAction _action;
        [SerializeField] private TextMesh _text;

        private string _last;

        private void OnEnable()
        {
            if (_action != null)
            {
                _action.Changed += Refresh;
            }

            Refresh();
        }

        private void OnDisable()
        {
            if (_action != null)
            {
                _action.Changed -= Refresh;
            }
        }

        private void LateUpdate()
        {
            Refresh();
        }

        public void Refresh()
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
            else if (!action.HasMagazineInserted) status = "INSERT MAG";
            else if (!action.IsBoltClosed) status = "BOLT OPEN";
            else if (action.Chamber != ChamberState.Loaded)
            {
                if (action.MagazineCount > 0) status = "WORK BOLT";
                else status = action.ReloadMode == RifleReloadMode.Physical ? "DROP MAG" : "RELOAD";
            }
            else status = string.Empty;

            return $"{action.MagazineCount}{chamber}\n{status}";
        }
    }
}
