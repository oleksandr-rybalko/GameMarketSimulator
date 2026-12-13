using UnityEngine;

namespace GameMarketSim.Editor
{
    /// <summary>
    /// Tiny CPU rasterizer used to generate clean, anti-aliased placeholder PNGs.
    /// Coordinates use Texture2D convention: origin bottom-left, Y up, units in pixels.
    /// </summary>
    internal sealed class PixelCanvas
    {
        private const int PolygonSamplesPerAxis = 3;

        private readonly Color[] _pixels;

        public int Width { get; }
        public int Height { get; }

        public PixelCanvas(int width, int height) : this(width, height, new Color(0f, 0f, 0f, 0f))
        {
        }

        public PixelCanvas(int width, int height, Color fill)
        {
            Width = width;
            Height = height;
            _pixels = new Color[width * height];
            for (int i = 0; i < _pixels.Length; i++)
            {
                _pixels[i] = fill;
            }
        }

        public void BlendPixel(int x, int y, Color color, float coverage)
        {
            if ((uint)x >= (uint)Width || (uint)y >= (uint)Height)
            {
                return;
            }

            float srcA = color.a * Mathf.Clamp01(coverage);
            if (srcA <= 0f)
            {
                return;
            }

            int index = y * Width + x;
            Color dst = _pixels[index];
            float dstWeight = dst.a * (1f - srcA);
            float outA = srcA + dstWeight;
            if (outA <= 1e-5f)
            {
                _pixels[index] = new Color(0f, 0f, 0f, 0f);
                return;
            }

            _pixels[index] = new Color(
                (color.r * srcA + dst.r * dstWeight) / outA,
                (color.g * srcA + dst.g * dstWeight) / outA,
                (color.b * srcA + dst.b * dstWeight) / outA,
                outA);
        }

        public void FillVerticalGradient(Color bottom, Color top)
        {
            for (int y = 0; y < Height; y++)
            {
                float t = Height > 1 ? y / (float)(Height - 1) : 0f;
                Color rowColor = Color.Lerp(bottom, top, t);
                int rowStart = y * Width;
                for (int x = 0; x < Width; x++)
                {
                    _pixels[rowStart + x] = rowColor;
                }
            }
        }

        public void FillRect(float xMin, float yMin, float xMax, float yMax, Color color)
        {
            FillRoundedRectGradient(xMin, yMin, xMax, yMax, 0f, color, color);
        }

        public void FillRoundedRect(float xMin, float yMin, float xMax, float yMax, float radius, Color color)
        {
            FillRoundedRectGradient(xMin, yMin, xMax, yMax, radius, color, color);
        }

        public void FillRoundedRectGradient(
            float xMin, float yMin, float xMax, float yMax, float radius, Color bottom, Color top)
        {
            float centerX = (xMin + xMax) * 0.5f;
            float centerY = (yMin + yMax) * 0.5f;
            float halfX = (xMax - xMin) * 0.5f;
            float halfY = (yMax - yMin) * 0.5f;
            if (halfX <= 0f || halfY <= 0f)
            {
                return;
            }

            radius = Mathf.Clamp(radius, 0f, Mathf.Min(halfX, halfY));
            GetBounds(xMin, yMin, xMax, yMax, out int x0, out int y0, out int x1, out int y1);

            for (int y = y0; y < y1; y++)
            {
                float py = y + 0.5f;
                Color rowColor = Color.Lerp(bottom, top, Mathf.InverseLerp(yMin, yMax, py));
                float qy = Mathf.Abs(py - centerY) - (halfY - radius);
                for (int x = x0; x < x1; x++)
                {
                    float px = x + 0.5f;
                    float qx = Mathf.Abs(px - centerX) - (halfX - radius);
                    float outsideX = Mathf.Max(qx, 0f);
                    float outsideY = Mathf.Max(qy, 0f);
                    float distance = Mathf.Sqrt(outsideX * outsideX + outsideY * outsideY)
                                     + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
                    float coverage = Mathf.Clamp01(0.5f - distance);
                    if (coverage > 0f)
                    {
                        BlendPixel(x, y, rowColor, coverage);
                    }
                }
            }
        }

        public void FillCircle(float centerX, float centerY, float radius, Color color)
        {
            FillEllipse(centerX, centerY, radius, radius, color);
        }

        public void FillEllipse(float centerX, float centerY, float radiusX, float radiusY, Color color)
        {
            if (radiusX <= 0f || radiusY <= 0f)
            {
                return;
            }

            float minRadius = Mathf.Min(radiusX, radiusY);
            GetBounds(centerX - radiusX, centerY - radiusY, centerX + radiusX, centerY + radiusY,
                out int x0, out int y0, out int x1, out int y1);

            for (int y = y0; y < y1; y++)
            {
                float ny = (y + 0.5f - centerY) / radiusY;
                for (int x = x0; x < x1; x++)
                {
                    float nx = (x + 0.5f - centerX) / radiusX;
                    float distance = (Mathf.Sqrt(nx * nx + ny * ny) - 1f) * minRadius;
                    float coverage = Mathf.Clamp01(0.5f - distance);
                    if (coverage > 0f)
                    {
                        BlendPixel(x, y, color, coverage);
                    }
                }
            }
        }

        public void FillRing(float centerX, float centerY, float outerRadius, float innerRadius, Color color)
        {
            float mid = (outerRadius + innerRadius) * 0.5f;
            float halfThickness = (outerRadius - innerRadius) * 0.5f;
            GetBounds(centerX - outerRadius, centerY - outerRadius, centerX + outerRadius, centerY + outerRadius,
                out int x0, out int y0, out int x1, out int y1);

            for (int y = y0; y < y1; y++)
            {
                float dy = y + 0.5f - centerY;
                for (int x = x0; x < x1; x++)
                {
                    float dx = x + 0.5f - centerX;
                    float distance = Mathf.Abs(Mathf.Sqrt(dx * dx + dy * dy) - mid) - halfThickness;
                    float coverage = Mathf.Clamp01(0.5f - distance);
                    if (coverage > 0f)
                    {
                        BlendPixel(x, y, color, coverage);
                    }
                }
            }
        }

        public void FillLine(Vector2 from, Vector2 to, float thickness, Color color)
        {
            float radius = thickness * 0.5f;
            GetBounds(Mathf.Min(from.x, to.x) - radius, Mathf.Min(from.y, to.y) - radius,
                Mathf.Max(from.x, to.x) + radius, Mathf.Max(from.y, to.y) + radius,
                out int x0, out int y0, out int x1, out int y1);

            Vector2 segment = to - from;
            float segmentLengthSq = Mathf.Max(segment.sqrMagnitude, 1e-6f);
            for (int y = y0; y < y1; y++)
            {
                for (int x = x0; x < x1; x++)
                {
                    Vector2 toPoint = new Vector2(x + 0.5f, y + 0.5f) - from;
                    float h = Mathf.Clamp01(Vector2.Dot(toPoint, segment) / segmentLengthSq);
                    float distance = (toPoint - segment * h).magnitude - radius;
                    float coverage = Mathf.Clamp01(0.5f - distance);
                    if (coverage > 0f)
                    {
                        BlendPixel(x, y, color, coverage);
                    }
                }
            }
        }

        public void FillPolygon(Vector2[] points, Color color)
        {
            if (points == null || points.Length < 3)
            {
                return;
            }

            float minX = points[0].x, maxX = points[0].x, minY = points[0].y, maxY = points[0].y;
            for (int i = 1; i < points.Length; i++)
            {
                minX = Mathf.Min(minX, points[i].x);
                maxX = Mathf.Max(maxX, points[i].x);
                minY = Mathf.Min(minY, points[i].y);
                maxY = Mathf.Max(maxY, points[i].y);
            }

            GetBounds(minX, minY, maxX, maxY, out int x0, out int y0, out int x1, out int y1);
            const float step = 1f / PolygonSamplesPerAxis;
            const float totalSamples = PolygonSamplesPerAxis * PolygonSamplesPerAxis;

            for (int y = y0; y < y1; y++)
            {
                for (int x = x0; x < x1; x++)
                {
                    int inside = 0;
                    for (int sy = 0; sy < PolygonSamplesPerAxis; sy++)
                    {
                        float sampleY = y + (sy + 0.5f) * step;
                        for (int sx = 0; sx < PolygonSamplesPerAxis; sx++)
                        {
                            float sampleX = x + (sx + 0.5f) * step;
                            if (IsPointInPolygon(points, sampleX, sampleY))
                            {
                                inside++;
                            }
                        }
                    }

                    if (inside > 0)
                    {
                        BlendPixel(x, y, color, inside / totalSamples);
                    }
                }
            }
        }

        /// <summary>
        /// Soft additive-like light using "screen" blending. Keeps alpha unchanged.
        /// </summary>
        public void AddRadialGlow(float centerX, float centerY, float radius, Color color, float intensity)
        {
            GetBounds(centerX - radius, centerY - radius, centerX + radius, centerY + radius,
                out int x0, out int y0, out int x1, out int y1);

            for (int y = y0; y < y1; y++)
            {
                float dy = y + 0.5f - centerY;
                for (int x = x0; x < x1; x++)
                {
                    float dx = x + 0.5f - centerX;
                    float normalized = Mathf.Sqrt(dx * dx + dy * dy) / radius;
                    if (normalized >= 1f)
                    {
                        continue;
                    }

                    float falloff = 1f - normalized;
                    float strength = falloff * falloff * intensity;
                    int index = y * Width + x;
                    Color dst = _pixels[index];
                    _pixels[index] = new Color(
                        1f - (1f - dst.r) * (1f - color.r * strength),
                        1f - (1f - dst.g) * (1f - color.g * strength),
                        1f - (1f - dst.b) * (1f - color.b * strength),
                        dst.a);
                }
            }
        }

        /// <summary>
        /// Darkens the image towards the corners. <paramref name="innerRadius"/> is in normalized
        /// units where the image edge midpoints are at 1.0 and corners at ~1.41.
        /// </summary>
        public void ApplyVignette(float strength, float innerRadius)
        {
            const float outerRadius = 1.45f;
            for (int y = 0; y < Height; y++)
            {
                float ny = (y + 0.5f) / Height * 2f - 1f;
                for (int x = 0; x < Width; x++)
                {
                    float nx = (x + 0.5f) / Width * 2f - 1f;
                    float distance = Mathf.Sqrt(nx * nx + ny * ny);
                    float darken = SmoothStep(innerRadius, outerRadius, distance) * strength;
                    if (darken <= 0f)
                    {
                        continue;
                    }

                    int index = y * Width + x;
                    Color dst = _pixels[index];
                    float keep = 1f - darken;
                    _pixels[index] = new Color(dst.r * keep, dst.g * keep, dst.b * keep, dst.a);
                }
            }
        }

        public void ApplyCircleMask(float centerX, float centerY, float radius)
        {
            for (int y = 0; y < Height; y++)
            {
                float dy = y + 0.5f - centerY;
                for (int x = 0; x < Width; x++)
                {
                    float dx = x + 0.5f - centerX;
                    float coverage = Mathf.Clamp01(0.5f - (Mathf.Sqrt(dx * dx + dy * dy) - radius));
                    int index = y * Width + x;
                    Color dst = _pixels[index];
                    dst.a *= coverage;
                    _pixels[index] = dst;
                }
            }
        }

        public byte[] EncodeToPng()
        {
            var texture = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
            try
            {
                texture.SetPixels(_pixels);
                texture.Apply(false);
                return texture.EncodeToPNG();
            }
            finally
            {
                Object.DestroyImmediate(texture);
            }
        }

        private void GetBounds(float xMin, float yMin, float xMax, float yMax,
            out int x0, out int y0, out int x1, out int y1)
        {
            x0 = Mathf.Clamp(Mathf.FloorToInt(xMin) - 1, 0, Width);
            y0 = Mathf.Clamp(Mathf.FloorToInt(yMin) - 1, 0, Height);
            x1 = Mathf.Clamp(Mathf.CeilToInt(xMax) + 1, 0, Width);
            y1 = Mathf.Clamp(Mathf.CeilToInt(yMax) + 1, 0, Height);
        }

        private static bool IsPointInPolygon(Vector2[] points, float x, float y)
        {
            bool inside = false;
            for (int i = 0, j = points.Length - 1; i < points.Length; j = i++)
            {
                Vector2 a = points[i];
                Vector2 b = points[j];
                bool crosses = (a.y > y) != (b.y > y);
                if (crosses && x < (b.x - a.x) * (y - a.y) / (b.y - a.y) + a.x)
                {
                    inside = !inside;
                }
            }

            return inside;
        }

        private static float SmoothStep(float edge0, float edge1, float value)
        {
            float t = Mathf.Clamp01((value - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }
    }
}
