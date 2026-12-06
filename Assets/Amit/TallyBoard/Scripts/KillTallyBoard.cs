using System;
using System.Collections.Generic;
using BlindSpot.Shared;
using UnityEngine;

namespace BlindSpot.TallyBoard
{
    /// <summary>
    /// Diegetic chalk kill tally board for the watchtower nest (POL-05).
    /// Renders all chalk marks, optional headshot/sidearm accents, and the +N overflow counter
    /// directly into a single runtime Texture2D (1 draw call for the entire board surface),
    /// updating only on GameSignals.EnemyKilled and resetting on GameSignals.RunStarted.
    /// </summary>
    public class KillTallyBoard : MonoBehaviour
    {
        public const int DefaultMaxDrawnMarks = 100;
        public const int TextureWidth = 512;
        public const int TextureHeight = 384;

        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");

        private const int GroupsPerRow = 5;
        private const int MarksPerGroup = 5;
        private const int OverflowMinX = 336;
        private const int OverflowMaxX = 492;
        private const int OverflowMinY = 14;
        private const int OverflowMaxY = 58;

        [Header("Visuals")]
        [SerializeField] private Renderer boardFaceRenderer;
        [SerializeField] private int maxDrawnMarks = DefaultMaxDrawnMarks;

        [Header("Palette")]
        [SerializeField] private Color boardBaseColor = new Color(0.11f, 0.125f, 0.13f, 1f);
        [SerializeField] private Color chalkColor = new Color(0.92f, 0.90f, 0.84f, 1f);
        [SerializeField] private Color headshotChalkColor = new Color(0.98f, 0.80f, 0.42f, 1f);
        [SerializeField] private Color sidearmChalkColor = new Color(0.62f, 0.82f, 0.96f, 1f);
        [SerializeField] private Color headerChalkColor = new Color(0.84f, 0.82f, 0.76f, 1f);

        private Texture2D boardTexture;
        private Material runtimeMaterial;
        private Color32[] basePixels;
        private Color32[] workingPixels;

        private int totalKills;
        private int drawnMarkCount;
        private int headshotCount;
        private int sidearmCount;
        private bool initialized;

        public int TotalKills => totalKills;
        public int DrawnMarkCount => drawnMarkCount;
        public int OverflowCount => Mathf.Max(0, totalKills - MaxDrawnMarks);
        public int HeadshotCount => headshotCount;
        public int SidearmCount => sidearmCount;
        public int MaxDrawnMarks => Mathf.Max(5, maxDrawnMarks);
        public Texture2D BoardTexture => boardTexture;
        public Renderer BoardFaceRenderer => boardFaceRenderer;

        private void Awake()
        {
            EnsureInitialized();
        }

        private void OnEnable()
        {
            EnsureInitialized();
            GameSignals.EnemyKilled += HandleEnemyKilled;
            GameSignals.RunStarted += HandleRunStarted;
        }

        private void OnDisable()
        {
            GameSignals.EnemyKilled -= HandleEnemyKilled;
            GameSignals.RunStarted -= HandleRunStarted;
        }

        private void OnDestroy()
        {
            if (runtimeMaterial != null)
            {
                Destroy(runtimeMaterial);
                runtimeMaterial = null;
            }

            if (boardTexture != null)
            {
                Destroy(boardTexture);
                boardTexture = null;
            }
        }

        public void SetBoardFaceRenderer(Renderer rendererRef)
        {
            boardFaceRenderer = rendererRef;
            if (initialized)
            {
                BindTextureToRenderer();
            }
        }

        public void ClearBoard()
        {
            EnsureInitialized();
            totalKills = 0;
            drawnMarkCount = 0;
            headshotCount = 0;
            sidearmCount = 0;

            Array.Copy(basePixels, workingPixels, basePixels.Length);
            boardTexture.SetPixels32(workingPixels);
            boardTexture.Apply(false, false);
        }

        public void RecordKill(KillInfo info)
        {
            EnsureInitialized();
            totalKills++;

            if (info.Headshot)
            {
                headshotCount++;
            }

            if (info.Weapon == WeaponType.Sidearm)
            {
                sidearmCount++;
            }

            if (drawnMarkCount < MaxDrawnMarks)
            {
                drawnMarkCount++;
                DrawTallyMark(drawnMarkCount - 1, info);
            }
            else
            {
                DrawOverflowCounter(totalKills - MaxDrawnMarks);
            }

            boardTexture.SetPixels32(workingPixels);
            boardTexture.Apply(false, false);
        }

        private void HandleEnemyKilled(KillInfo info)
        {
            RecordKill(info);
        }

        private void HandleRunStarted()
        {
            ClearBoard();
        }

        private void EnsureInitialized()
        {
            if (initialized)
            {
                return;
            }

            initialized = true;
            basePixels = new Color32[TextureWidth * TextureHeight];
            workingPixels = new Color32[TextureWidth * TextureHeight];

            BuildBaseBoardPixels();
            Array.Copy(basePixels, workingPixels, basePixels.Length);

            boardTexture = new Texture2D(TextureWidth, TextureHeight, TextureFormat.RGBA32, false, false)
            {
                name = "KillTallyBoard_RuntimeTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            boardTexture.SetPixels32(workingPixels);
            boardTexture.Apply(false, false);

            BindTextureToRenderer();
        }

        private void BindTextureToRenderer()
        {
            if (boardFaceRenderer == null)
            {
                return;
            }

            if (runtimeMaterial == null)
            {
                Material src = boardFaceRenderer.sharedMaterial;
                if (src != null)
                {
                    runtimeMaterial = new Material(src) { name = src.name + "_Runtime" };
                }
                else
                {
                    Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                    runtimeMaterial = new Material(shader) { name = "KillTallyBoard_RuntimeMat" };
                }
            }

            if (runtimeMaterial.HasProperty(BaseMapId))
            {
                runtimeMaterial.SetTexture(BaseMapId, boardTexture);
            }
            if (runtimeMaterial.HasProperty(MainTexId))
            {
                runtimeMaterial.SetTexture(MainTexId, boardTexture);
            }

            boardFaceRenderer.sharedMaterial = runtimeMaterial;
        }

        private void BuildBaseBoardPixels()
        {
            for (int y = 0; y < TextureHeight; y++)
            {
                float ny = y / (float)(TextureHeight - 1);
                for (int x = 0; x < TextureWidth; x++)
                {
                    float nx = x / (float)(TextureWidth - 1);

                    // Subtle slate grain + faint chalk dust + edge vignette
                    float grain = (Hash01(x * 3 + y * 97) - 0.5f) * 0.025f;
                    float streak = Mathf.Sin(x * 0.045f + y * 0.015f) * 0.008f;
                    float edgeDist = Mathf.Min(Mathf.Min(nx, 1f - nx), Mathf.Min(ny, 1f - ny));
                    float vignette = Mathf.Lerp(0.76f, 1.0f, Mathf.SmoothStep(0f, 0.14f, edgeDist));
                    float dust = Mathf.Clamp01(0.5f - Vector2.Distance(new Vector2(nx, ny), new Vector2(0.5f, 0.52f))) * 0.04f;

                    Color c = new Color(
                        Mathf.Clamp01((boardBaseColor.r + grain + streak + dust) * vignette),
                        Mathf.Clamp01((boardBaseColor.g + grain + streak + dust) * vignette),
                        Mathf.Clamp01((boardBaseColor.b + grain + streak + dust) * vignette),
                        1f);

                    basePixels[y * TextureWidth + x] = c;
                }
            }

            // Temporarily point workingPixels at basePixels to draw header/underline/legend cleanly
            Color32[] saved = workingPixels;
            workingPixels = basePixels;

            DrawChalkText("KILLS", 24, TextureHeight - 44, 4, headerChalkColor);
            DrawChalkLine(20f, TextureHeight - 54f, TextureWidth - 20f, TextureHeight - 54f, 1.6f, headerChalkColor * 0.65f, 701);

            // Tiny bottom-left legend for optional headshot dot and sidearm tick
            DrawChalkDot(28f, 30f, 3.0f, headshotChalkColor, 811);
            DrawChalkText("HEAD", 38, 22, 2, headerChalkColor * 0.8f);
            DrawChalkChevron(116f, 30f, 3.8f, sidearmChalkColor, 823);
            DrawChalkText("SIDE", 128, 22, 2, headerChalkColor * 0.8f);

            workingPixels = saved;
        }

        private void DrawTallyMark(int zeroBasedIndex, KillInfo info)
        {
            int groupIndex = zeroBasedIndex / MarksPerGroup;
            int strokeIndex = zeroBasedIndex % MarksPerGroup;

            int row = groupIndex / GroupsPerRow;
            int col = groupIndex % GroupsPerRow;

            float marginLeft = 36f;
            float groupSpacingX = 92f;
            float topRowCenterY = TextureHeight - 92f;
            float rowSpacingY = 66f;

            float groupOriginX = marginLeft + col * groupSpacingX;
            float groupCenterY = topRowCenterY - row * rowSpacingY;

            const float strokeSpacing = 13.5f;
            const float halfHeight = 20f;

            int seed = (zeroBasedIndex + 1) * 193 + 37;
            float jitterX = (Hash01(seed) - 0.5f) * 2.4f;
            float jitterLean = (Hash01(seed + 11) - 0.5f) * 3.2f;
            float jitterTop = (Hash01(seed + 23) - 0.5f) * 2.8f;
            float jitterBot = (Hash01(seed + 31) - 0.5f) * 2.8f;

            if (strokeIndex < 4)
            {
                float x = groupOriginX + strokeIndex * strokeSpacing + jitterX;
                float x0 = x - jitterLean * 0.5f;
                float y0 = groupCenterY - halfHeight + jitterBot;
                float x1 = x + jitterLean * 0.5f;
                float y1 = groupCenterY + halfHeight + jitterTop;

                DrawChalkLine(x0, y0, x1, y1, 2.35f, chalkColor, seed);

                if (info.Headshot)
                {
                    DrawChalkDot(x1, y1 + 6.5f, 2.6f, headshotChalkColor, seed + 53);
                }

                if (info.Weapon == WeaponType.Sidearm)
                {
                    DrawChalkChevron(x0, y0 - 6.0f, 3.4f, sidearmChalkColor, seed + 71);
                }
            }
            else
            {
                // 5th mark: bold diagonal slash across all four vertical strokes
                float x0 = groupOriginX - 7.5f + jitterX * 0.5f;
                float y0 = groupCenterY - halfHeight + 3.5f + jitterBot;
                float x1 = groupOriginX + 3f * strokeSpacing + 8.5f + jitterX * 0.5f;
                float y1 = groupCenterY + halfHeight - 3.5f + jitterTop;

                DrawChalkLine(x0, y0, x1, y1, 2.65f, chalkColor, seed);

                if (info.Headshot)
                {
                    DrawChalkDot((x0 + x1) * 0.5f, groupCenterY + halfHeight + 7.5f, 2.8f, headshotChalkColor, seed + 53);
                }

                if (info.Weapon == WeaponType.Sidearm)
                {
                    DrawChalkChevron((x0 + x1) * 0.5f, groupCenterY - halfHeight - 6.5f, 3.6f, sidearmChalkColor, seed + 71);
                }
            }
        }

        private void DrawOverflowCounter(int overflow)
        {
            // Restore overflow box from basePixels so "+1" cleanly updates to "+2", etc.
            for (int y = OverflowMinY; y <= OverflowMaxY; y++)
            {
                int rowOffset = y * TextureWidth;
                for (int x = OverflowMinX; x <= OverflowMaxX; x++)
                {
                    workingPixels[rowOffset + x] = basePixels[rowOffset + x];
                }
            }

            string label = "+" + overflow;
            DrawChalkText(label, OverflowMinX + 8, OverflowMinY + 10, 4, headshotChalkColor);
        }

        private void DrawChalkLine(float x0, float y0, float x1, float y1, float radius, Color color, int seed)
        {
            float dx = x1 - x0;
            float dy = y1 - y0;
            float length = Mathf.Sqrt(dx * dx + dy * dy);
            int steps = Mathf.Max(4, Mathf.CeilToInt(length * 1.4f));

            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                // Taper slightly at stroke ends like real chalk pressure
                float pressure = Mathf.Sin(t * Mathf.PI);
                float r = radius * Mathf.Lerp(0.72f, 1.08f, pressure);
                float px = Mathf.Lerp(x0, x1, t) + (Hash01(seed + i * 7) - 0.5f) * 0.65f;
                float py = Mathf.Lerp(y0, y1, t) + (Hash01(seed + i * 13) - 0.5f) * 0.65f;
                StampChalkDab(px, py, r, color, seed + i * 29);
            }
        }

        private void DrawChalkDot(float cx, float cy, float radius, Color color, int seed)
        {
            StampChalkDab(cx, cy, radius, color, seed);
            StampChalkDab(cx + 0.5f, cy - 0.3f, radius * 0.8f, color, seed + 17);
        }

        private void DrawChalkChevron(float cx, float cy, float size, Color color, int seed)
        {
            DrawChalkLine(cx - size, cy + size * 0.45f, cx, cy - size * 0.55f, 1.35f, color, seed);
            DrawChalkLine(cx, cy - size * 0.55f, cx + size, cy + size * 0.45f, 1.35f, color, seed + 19);
        }

        private void StampChalkDab(float cx, float cy, float radius, Color color, int seed)
        {
            int minX = Mathf.Max(0, Mathf.FloorToInt(cx - radius - 1f));
            int maxX = Mathf.Min(TextureWidth - 1, Mathf.CeilToInt(cx + radius + 1f));
            int minY = Mathf.Max(0, Mathf.FloorToInt(cy - radius - 1f));
            int maxY = Mathf.Min(TextureHeight - 1, Mathf.CeilToInt(cy + radius + 1f));
            float invRadius = 1f / Mathf.Max(0.25f, radius);

            for (int y = minY; y <= maxY; y++)
            {
                float dy = y - cy;
                int rowOffset = y * TextureWidth;
                for (int x = minX; x <= maxX; x++)
                {
                    float dx = x - cx;
                    float distNorm = Mathf.Sqrt(dx * dx + dy * dy) * invRadius;
                    if (distNorm >= 1.15f)
                    {
                        continue;
                    }

                    // Chalk grain texture so marks look powdery instead of flat digital lines
                    float grain = Mathf.Lerp(0.62f, 1.0f, Hash01(x * 17 + y * 53 + seed));
                    float alpha = Mathf.Clamp01((1.12f - distNorm) * 1.15f) * grain * color.a;
                    if (alpha <= 0.01f)
                    {
                        continue;
                    }

                    Color32 dst = workingPixels[rowOffset + x];
                    float dstR = dst.r / 255f;
                    float dstG = dst.g / 255f;
                    float dstB = dst.b / 255f;

                    Color blended = new Color(
                        Mathf.Lerp(dstR, color.r, alpha),
                        Mathf.Lerp(dstG, color.g, alpha),
                        Mathf.Lerp(dstB, color.b, alpha),
                        1f);
                    workingPixels[rowOffset + x] = blended;
                }
            }
        }

        private void DrawChalkText(string text, int startX, int startY, int scale, Color color)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            int cursorX = startX;
            int stepX = 6 * scale;
            for (int i = 0; i < text.Length; i++)
            {
                byte[] glyph = GetGlyph5x7(char.ToUpperInvariant(text[i]));
                if (glyph != null)
                {
                    for (int row = 0; row < 7; row++)
                    {
                        byte bits = glyph[row];
                        // Row 0 is top of glyph -> highest Y in Unity Texture2D
                        int pyBase = startY + (6 - row) * scale;
                        for (int col = 0; col < 5; col++)
                        {
                            if ((bits & (1 << (4 - col))) == 0)
                            {
                                continue;
                            }

                            int pxBase = cursorX + col * scale;
                            StampChalkDab(
                                pxBase + scale * 0.5f,
                                pyBase + scale * 0.5f,
                                scale * 0.68f,
                                color,
                                i * 97 + row * 19 + col * 7);
                        }
                    }
                }

                cursorX += stepX;
            }
        }

        private static byte[] GetGlyph5x7(char c)
        {
            switch (c)
            {
                case '0': return new byte[] { 0x0E, 0x11, 0x13, 0x15, 0x19, 0x11, 0x0E };
                case '1': return new byte[] { 0x04, 0x0C, 0x04, 0x04, 0x04, 0x04, 0x0E };
                case '2': return new byte[] { 0x0E, 0x11, 0x01, 0x06, 0x08, 0x10, 0x1F };
                case '3': return new byte[] { 0x0E, 0x11, 0x01, 0x06, 0x01, 0x11, 0x0E };
                case '4': return new byte[] { 0x02, 0x06, 0x0A, 0x12, 0x1F, 0x02, 0x02 };
                case '5': return new byte[] { 0x1F, 0x10, 0x1E, 0x01, 0x01, 0x11, 0x0E };
                case '6': return new byte[] { 0x06, 0x08, 0x10, 0x1E, 0x11, 0x11, 0x0E };
                case '7': return new byte[] { 0x1F, 0x01, 0x02, 0x04, 0x08, 0x08, 0x08 };
                case '8': return new byte[] { 0x0E, 0x11, 0x11, 0x0E, 0x11, 0x11, 0x0E };
                case '9': return new byte[] { 0x0E, 0x11, 0x11, 0x0F, 0x01, 0x02, 0x0C };
                case '+': return new byte[] { 0x00, 0x04, 0x04, 0x1F, 0x04, 0x04, 0x00 };
                case 'A': return new byte[] { 0x0E, 0x11, 0x11, 0x1F, 0x11, 0x11, 0x11 };
                case 'D': return new byte[] { 0x1C, 0x12, 0x11, 0x11, 0x11, 0x12, 0x1C };
                case 'E': return new byte[] { 0x1F, 0x10, 0x10, 0x1E, 0x10, 0x10, 0x1F };
                case 'H': return new byte[] { 0x11, 0x11, 0x11, 0x1F, 0x11, 0x11, 0x11 };
                case 'I': return new byte[] { 0x0E, 0x04, 0x04, 0x04, 0x04, 0x04, 0x0E };
                case 'K': return new byte[] { 0x11, 0x12, 0x14, 0x18, 0x14, 0x12, 0x11 };
                case 'L': return new byte[] { 0x10, 0x10, 0x10, 0x10, 0x10, 0x10, 0x1F };
                case 'S': return new byte[] { 0x0F, 0x10, 0x10, 0x0E, 0x01, 0x01, 0x1E };
                default: return null;
            }
        }

        private static float Hash01(int seed)
        {
            unchecked
            {
                uint h = (uint)seed;
                h ^= h >> 16;
                h *= 0x7feb352du;
                h ^= h >> 15;
                h *= 0x846ca68bu;
                h ^= h >> 16;
                return (h & 0x00FFFFFFu) / 16777215f;
            }
        }
    }
}
