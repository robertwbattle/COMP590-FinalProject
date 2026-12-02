using System.Collections.Generic;
using BlindSpot.Shared;
using UnityEngine;
using UnityEngine.Rendering;

namespace BlindSpot.Drone
{
    /// <summary>
    /// Reusable through-wall silhouette/outline renderer (shared by DRN-04 scanner silhouettes
    /// and DRN-05 tagged-enemy outlines). Creates lightweight mesh or skinned-mesh proxy renderers mirroring
    /// each Renderer in ITaggable.Renderers with a ZTest Always overlay material, so it works
    /// automatically on both the main camera and rifle scope camera without editing shared URP assets.
    /// </summary>
    public sealed class ThroughWallHighlighter
    {
        private sealed class TargetEntry
        {
            public readonly List<OverlayBinding> Bindings = new List<OverlayBinding>();
            public Material ActiveMaterial;
            public bool Visible;
        }

        private struct OverlayBinding
        {
            public Renderer Source;
            public Renderer Overlay;
            public Mesh Mesh;
        }

        private readonly string _overlayPrefix;
        private readonly Dictionary<ITaggable, TargetEntry> _entries = new Dictionary<ITaggable, TargetEntry>();
        private readonly List<ITaggable> _pruneBuffer = new List<ITaggable>();

        public int ActiveTargetCount
        {
            get
            {
                int count = 0;
                foreach (var kvp in _entries)
                {
                    if (kvp.Value.Visible) count++;
                }

                return count;
            }
        }

        public ThroughWallHighlighter(string overlayPrefix = "_ThroughWallOverlay")
        {
            _overlayPrefix = overlayPrefix;
        }

        /// <summary>Shows or updates a through-wall overlay material on every renderer of target.</summary>
        public void SetHighlight(ITaggable target, Material material)
        {
            if (target == null || material == null)
            {
                return;
            }

            if (!_entries.TryGetValue(target, out TargetEntry entry))
            {
                entry = CreateEntry(target);
                _entries[target] = entry;
            }

            entry.ActiveMaterial = material;
            entry.Visible = true;

            for (int i = 0; i < entry.Bindings.Count; i++)
            {
                OverlayBinding b = entry.Bindings[i];
                if (b.Source == null || b.Overlay == null)
                {
                    continue;
                }

                if (b.Overlay.gameObject.layer != b.Source.gameObject.layer)
                {
                    b.Overlay.gameObject.layer = b.Source.gameObject.layer;
                }

                if (b.Overlay.sharedMaterial != material)
                {
                    ApplyMaterialToSubmeshes(b.Overlay, b.Mesh, material);
                }

                bool shouldEnable = b.Source.enabled && b.Source.gameObject.activeInHierarchy;
                if (b.Overlay.enabled != shouldEnable)
                {
                    b.Overlay.enabled = shouldEnable;
                }
            }
        }

        /// <summary>Hides the through-wall overlay for a specific target.</summary>
        public void ClearHighlight(ITaggable target)
        {
            if (target == null || !_entries.TryGetValue(target, out TargetEntry entry))
            {
                return;
            }

            entry.Visible = false;
            entry.ActiveMaterial = null;
            for (int i = 0; i < entry.Bindings.Count; i++)
            {
                if (entry.Bindings[i].Overlay != null)
                {
                    entry.Bindings[i].Overlay.enabled = false;
                }
            }
        }

        /// <summary>Hides all overlays not contained in keepSet and cleans up destroyed targets.</summary>
        public void ClearExcept(HashSet<ITaggable> keepSet)
        {
            _pruneBuffer.Clear();
            foreach (var kvp in _entries)
            {
                ITaggable target = kvp.Key;
                TargetEntry entry = kvp.Value;

                if (IsDestroyed(target, entry))
                {
                    _pruneBuffer.Add(target);
                    continue;
                }

                if (keepSet == null || !keepSet.Contains(target))
                {
                    if (entry.Visible)
                    {
                        entry.Visible = false;
                        entry.ActiveMaterial = null;
                        for (int i = 0; i < entry.Bindings.Count; i++)
                        {
                            if (entry.Bindings[i].Overlay != null)
                            {
                                entry.Bindings[i].Overlay.enabled = false;
                            }
                        }
                    }
                }
            }

            for (int i = 0; i < _pruneBuffer.Count; i++)
            {
                RemoveEntry(_pruneBuffer[i]);
            }
        }

        /// <summary>Hides all overlays currently managed by this highlighter.</summary>
        public void ClearAll()
        {
            ClearExcept(null);
        }

        /// <summary>Destroys all pooled overlay GameObjects owned by this highlighter.</summary>
        public void Dispose()
        {
            foreach (var kvp in _entries)
            {
                DestroyEntryOverlays(kvp.Value);
            }

            _entries.Clear();
        }

        public bool HasActiveHighlight(ITaggable target)
        {
            return target != null && _entries.TryGetValue(target, out TargetEntry entry) && entry.Visible;
        }

        public Material GetActiveMaterial(ITaggable target)
        {
            return target != null && _entries.TryGetValue(target, out TargetEntry entry) && entry.Visible
                ? entry.ActiveMaterial
                : null;
        }

        private TargetEntry CreateEntry(ITaggable target)
        {
            TargetEntry entry = new TargetEntry();
            IReadOnlyList<Renderer> renderers = target.Renderers;
            if (renderers == null)
            {
                return entry;
            }

            for (int i = 0; i < renderers.Count; i++)
            {
                Renderer src = renderers[i];
                if (src == null)
                {
                    continue;
                }

                SkinnedMeshRenderer skinned = src as SkinnedMeshRenderer;
                MeshFilter srcFilter = src.GetComponent<MeshFilter>();
                Mesh mesh = skinned != null ? skinned.sharedMesh : srcFilter != null ? srcFilter.sharedMesh : null;
                if (mesh == null)
                {
                    continue;
                }

                GameObject overlayGo = new GameObject($"{_overlayPrefix}_{i}");
                overlayGo.layer = src.gameObject.layer;
                overlayGo.transform.SetParent(src.transform, false);
                overlayGo.transform.localPosition = Vector3.zero;
                overlayGo.transform.localRotation = Quaternion.identity;
                overlayGo.transform.localScale = Vector3.one;

                Renderer overlayRenderer;
                if (skinned != null)
                {
                    // Reuse the skeleton so outlines follow animation without a per-frame CPU BakeMesh.
                    SkinnedMeshRenderer overlay = overlayGo.AddComponent<SkinnedMeshRenderer>();
                    overlay.sharedMesh = mesh;
                    overlay.bones = skinned.bones;
                    overlay.rootBone = skinned.rootBone;
                    overlay.localBounds = skinned.localBounds;
                    overlay.quality = skinned.quality;
                    overlay.updateWhenOffscreen = skinned.updateWhenOffscreen;
                    overlayRenderer = overlay;
                }
                else
                {
                    overlayGo.AddComponent<MeshFilter>().sharedMesh = mesh;
                    overlayRenderer = overlayGo.AddComponent<MeshRenderer>();
                }
                overlayRenderer.shadowCastingMode = ShadowCastingMode.Off;
                overlayRenderer.receiveShadows = false;
                overlayRenderer.lightProbeUsage = LightProbeUsage.Off;
                overlayRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                overlayRenderer.enabled = false;

                entry.Bindings.Add(new OverlayBinding
                {
                    Source = src,
                    Overlay = overlayRenderer,
                    Mesh = mesh,
                });
            }

            return entry;
        }

        private static void ApplyMaterialToSubmeshes(Renderer renderer, Mesh mesh, Material material)
        {
            int submeshes = mesh != null
                ? Mathf.Max(1, mesh.subMeshCount)
                : 1;

            if (submeshes == 1)
            {
                renderer.sharedMaterial = material;
            }
            else
            {
                Material[] mats = new Material[submeshes];
                for (int i = 0; i < submeshes; i++)
                {
                    mats[i] = material;
                }

                renderer.sharedMaterials = mats;
            }
        }

        private static bool IsDestroyed(ITaggable target, TargetEntry entry)
        {
            if (target is Object unityObj && unityObj == null)
            {
                return true;
            }

            if (entry.Bindings.Count == 0)
            {
                return false;
            }

            for (int i = 0; i < entry.Bindings.Count; i++)
            {
                if (entry.Bindings[i].Source != null)
                {
                    return false;
                }
            }

            return true;
        }

        private void RemoveEntry(ITaggable target)
        {
            if (_entries.TryGetValue(target, out TargetEntry entry))
            {
                DestroyEntryOverlays(entry);
                _entries.Remove(target);
            }
        }

        private static void DestroyEntryOverlays(TargetEntry entry)
        {
            for (int i = 0; i < entry.Bindings.Count; i++)
            {
                if (entry.Bindings[i].Overlay != null)
                {
                    Object.Destroy(entry.Bindings[i].Overlay.gameObject);
                }
            }

            entry.Bindings.Clear();
        }
    }
}
