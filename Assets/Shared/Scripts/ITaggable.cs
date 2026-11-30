using System.Collections.Generic;
using UnityEngine;

namespace BlindSpot.Shared
{
    /// <summary>Tagging contract implemented by Enemy (ENM-01) and TestTarget; called by Drone scanner (DRN-04) and read by outlines (DRN-05).</summary>
    public interface ITaggable
    {
        bool IsTagged { get; }
        void Tag();
        IReadOnlyList<Renderer> Renderers { get; }
    }
}
