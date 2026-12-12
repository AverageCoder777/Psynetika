using System.Collections.Generic;
using UnityEngine;

namespace Psynetika.AsepriteLocationImporter.Editor.Preview
{
    /// <summary>
    /// Декомпозиция пиксельной маски в набор прямоугольников (жадный алгоритм).
    /// Используется для генерации BoxCollider2D.
    /// </summary>
    public static class RectDecomposer
    {
        // Ограничения производительности
        private const int MaxRectangles = 200;
        private const int MaxIterations = 5000;

        /// <summary>
        /// Разбить маску на прямоугольники.
        /// </summary>
        /// <param name="mask">Пиксельная маска</param>
        /// <param name="minArea">Минимальная площадь прямоугольника в пикселях</param>
        /// <returns>Список прямоугольников в пиксельных координатах</returns>
        public static List<RectInt> Decompose(SpriteMask2D mask, int minArea)
        {
            var result = new List<RectInt>();
            if (mask == null || mask.SolidCount == 0)
                return result;

            // Быстрый путь: если спрайт маленький, используем bounds
            if (mask.Width * mask.Height <= 64 * 64)
            {
                if (TryGetBounds(mask, out var bounds))
                    result.Add(bounds);
                return result;
            }

            // Копируем маску в изменяемый массив
            var solid = new bool[mask.Width, mask.Height];
            for (int y = 0; y < mask.Height; y++)
            {
                for (int x = 0; x < mask.Width; x++)
                {
                    solid[x, y] = mask[x, y];
                }
            }

            // Жадный поиск максимальных прямоугольников
            bool foundAny;
            int iterations = 0;
            do
            {
                foundAny = false;
                var bestRect = FindLargestRectangle(solid, mask.Width, mask.Height, minArea);

                if (bestRect.width > 0 && bestRect.height > 0)
                {
                    result.Add(bestRect);
                    // Удалить найденный прямоугольник из маски
                    for (int y = bestRect.yMin; y < bestRect.yMax; y++)
                    {
                        for (int x = bestRect.xMin; x < bestRect.xMax; x++)
                        {
                            solid[x, y] = false;
                        }
                    }
                    foundAny = true;
                }

                iterations++;
            } while (foundAny && result.Count < MaxRectangles && iterations < MaxIterations);

            // Если прямоугольников слишком много — вернуть один большой bounding box
            if (result.Count >= MaxRectangles || iterations >= MaxIterations)
            {
                if (TryGetBounds(mask, out var bounds))
                {
                    result.Clear();
                    result.Add(bounds);
                }
            }

            return result;
        }

        /// <summary>
        /// Найти самый большой прямоугольник из твердых пикселей.
        /// Использует алгоритму на основе гистограмм (O(n^3) но достаточно быстро для спрайтов).
        /// </summary>
        private static RectInt FindLargestRectangle(bool[,] solid, int width, int height, int minArea)
        {
            var bestRect = new RectInt(0, 0, 0, 0);
            int bestArea = 0;

            // Для каждой строки строим гистограмму высот
            var heights = new int[width];

            for (int y = 0; y < height; y++)
            {
                // Обновить высоты для текущей строки
                for (int x = 0; x < width; x++)
                {
                    heights[x] = solid[x, y] ? heights[x] + 1 : 0;
                }

                // Найти максимальный прямоугольник в гистограмме
                var rect = LargestRectangleInHistogram(heights, y, minArea);
                if (rect.width * rect.height > bestArea)
                {
                    bestArea = rect.width * rect.height;
                    bestRect = rect;
                }
            }

            return bestRect;
        }

        /// <summary>
        /// Найти наибольший прямоугольник в гистограмме (алгоритм со стеком, O(n)).
        /// </summary>
        private static RectInt LargestRectangleInHistogram(int[] heights, int currentRow, int minArea)
        {
            var stack = new Stack<int>();
            var bestRect = new RectInt(0, 0, 0, 0);
            int bestArea = 0;

            for (int i = 0; i <= heights.Length; i++)
            {
                int h = (i == heights.Length) ? 0 : heights[i];

                while (stack.Count > 0 && h < heights[stack.Peek()])
                {
                    int height = heights[stack.Pop()];
                    int left = stack.Count == 0 ? 0 : stack.Peek() + 1;
                    int right = i - 1;
                    int width = right - left + 1;
                    int area = width * height;

                    if (area >= minArea && area > bestArea)
                    {
                        bestArea = area;
                        // Прямоугольник в координатах пикселей (y идет снизу вверх)
                        int yMin = currentRow - height + 1;
                        int yMax = currentRow + 1;
                        bestRect = new RectInt(left, yMin, width, height);
                    }
                }

                stack.Push(i);
            }

            return bestRect;
        }

        /// <summary>
        /// Получить габариты всей маски (bounding box).
        /// </summary>
        public static bool TryGetBounds(SpriteMask2D mask, out RectInt bounds)
        {
            bounds = new RectInt(0, 0, 0, 0);
            if (mask == null || mask.SolidCount == 0)
                return false;

            int minX = mask.Width, maxX = -1;
            int minY = mask.Height, maxY = -1;

            for (int y = 0; y < mask.Height; y++)
            {
                for (int x = 0; x < mask.Width; x++)
                {
                    if (mask[x, y])
                    {
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                    }
                }
            }

            if (maxX < minX || maxY < minY)
                return false;

            bounds = new RectInt(minX, minY, maxX - minX + 1, maxY - minY + 1);
            return true;
        }
    }
}