using System.Collections.Generic;
using UnityEngine;

namespace Psynetika.AsepriteLocationImporter.Editor.Preview
{
    /// <summary>
    /// Пиксельная маска спрайта для построения коллайдеров.
    /// Адаптирован из существующего проекта для самостоятельной работы.
    /// </summary>
    public class SpriteMask2D
    {
        private readonly bool[] pixels;
        private readonly Vector2 pivot;
        private readonly float pixelsPerUnit;

        public int Width { get; }
        public int Height { get; }
        public int SolidCount { get; }

        private SpriteMask2D(bool[] pixels, int width, int height, int solidCount, Vector2 pivot, float pixelsPerUnit)
        {
            this.pixels = pixels;
            this.pivot = pivot;
            this.pixelsPerUnit = pixelsPerUnit;
            Width = width;
            Height = height;
            SolidCount = solidCount;
        }

        public bool this[int x, int y] => x >= 0 && y >= 0 && x < Width && y < Height && pixels[x + y * Width];

        /// <summary>
        /// Перевод координаты пикселя в локальные координаты объекта (без scale).
        /// </summary>
        public Vector2 ToLocal(float x, float y)
        {
            return new Vector2((x - pivot.x) / pixelsPerUnit, (y - pivot.y) / pixelsPerUnit);
        }

        /// <summary>
        /// Создать маску из спрайта.
        /// </summary>
        public static SpriteMask2D FromSprite(Sprite sprite, float alphaThreshold, TextureCache cache)
        {
            if (sprite == null || sprite.texture == null)
                return null;

            Color32[] texels = cache.GetPixels(sprite.texture, out int texWidth, out int texHeight);
            if (texels == null)
                return null;

            Rect rect = sprite.textureRect.width > 0f ? sprite.textureRect : sprite.rect;
            int originX = Mathf.RoundToInt(rect.x);
            int originY = Mathf.RoundToInt(rect.y);
            int width = Mathf.RoundToInt(rect.width);
            int height = Mathf.RoundToInt(rect.height);

            if (width <= 0 || height <= 0)
                return null;

            byte threshold = (byte)Mathf.Clamp(Mathf.RoundToInt(alphaThreshold * 255f), 1, 255);
            bool[] mask = new bool[width * height];
            int solid = 0;

            for (int y = 0; y < height; y++)
            {
                int texY = originY + y;
                if (texY < 0 || texY >= texHeight) continue;

                int rowStart = texY * texWidth;

                for (int x = 0; x < width; x++)
                {
                    int texX = originX + x;
                    if (texX < 0 || texX >= texWidth) continue;

                    if (texels[rowStart + texX].a >= threshold)
                    {
                        mask[x + y * width] = true;
                        solid++;
                    }
                }
            }

            // Пивот спрайта с учётом textureRectOffset
            Vector2 spritePivot = sprite.pivot - sprite.textureRectOffset;

            return new SpriteMask2D(mask, width, height, solid, spritePivot, sprite.pixelsPerUnit);
        }

        /// <summary>
        /// Кеш текстур для чтения пикселей из атласа.
        /// </summary>
        public class TextureCache
        {
            private readonly Dictionary<Texture2D, Color32[]> cachedPixels = new();
            private readonly Dictionary<Texture2D, Vector2Int> cachedSizes = new();
            private static TextureCache sharedInstance;

            public static TextureCache GetSharedCache()
            {
                if (sharedInstance == null)
                    sharedInstance = new TextureCache();
                return sharedInstance;
            }

            public static void ClearSharedCache()
            {
                sharedInstance = new TextureCache();
            }

            public Color32[] GetPixels(Texture2D texture, out int width, out int height)
            {
                if (texture == null)
                {
                    width = 0;
                    height = 0;
                    return null;
                }

                if (cachedPixels.TryGetValue(texture, out Color32[] cached))
                {
                    Vector2Int size = cachedSizes[texture];
                    width = size.x;
                    height = size.y;
                    return cached;
                }

                width = texture.width;
                height = texture.height;
                Color32[] pixels = texture.isReadable ? texture.GetPixels32() : ReadUnreadable(texture);

                cachedPixels[texture] = pixels;
                cachedSizes[texture] = new Vector2Int(width, height);

                return pixels;
            }

            private static Color32[] ReadUnreadable(Texture2D texture)
            {
                RenderTexture temporary = RenderTexture.GetTemporary(
                    texture.width,
                    texture.height,
                    0,
                    RenderTextureFormat.ARGB32,
                    RenderTextureReadWrite.Linear);

                RenderTexture previous = RenderTexture.active;
                Texture2D readable = null;

                try
                {
                    Graphics.Blit(texture, temporary);
                    RenderTexture.active = temporary;

                    readable = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false);
                    readable.ReadPixels(new Rect(0f, 0f, texture.width, texture.height), 0, 0);
                    readable.Apply();

                    return readable.GetPixels32();
                }
                finally
                {
                    RenderTexture.active = previous;
                    RenderTexture.ReleaseTemporary(temporary);

                    if (readable != null)
                        Object.DestroyImmediate(readable);
                }
            }
        }
    }
}