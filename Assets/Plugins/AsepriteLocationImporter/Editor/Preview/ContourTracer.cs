using System.Collections.Generic;
using UnityEngine;

namespace Psynetika.AsepriteLocationImporter.Editor.Preview
{
    /// <summary>
    /// Трейсер контуров по пиксельной маске (алгоритм Moore-Neighbor tracing).
    /// Возвращает список замкнутых контуров (loops) в пиксельных координатах.
    /// </summary>
    public static class ContourTracer
    {
        // 8 направлений для обхода соседей (по часовой стрелке, начиная с востока)
        private static readonly Vector2Int[] Directions = new[]
        {
            new Vector2Int(1, 0),   // E
            new Vector2Int(1, 1),   // NE
            new Vector2Int(0, 1),   // N
            new Vector2Int(-1, 1),  // NW
            new Vector2Int(-1, 0),  // W
            new Vector2Int(-1, -1), // SW
            new Vector2Int(0, -1),  // S
            new Vector2Int(1, -1)   // SE
        };

        // Ограничения производительности
        private const int MaxContours = 50;
        private const int MaxPointsPerContour = 2000;
        private const int MaxTotalPoints = 10000;

        /// <summary>
        /// Найти все контуры в маске.
        /// </summary>
        /// <param name="mask">Пиксельная маска</param>
        /// <param name="minArea">Минимальная площадь контура в пикселях (меньшие отбрасываются)</param>
        /// <returns>Список контуров (каждый — список точек в пиксельных координатах)</returns>
        public static List<List<Vector2>> Trace(SpriteMask2D mask, float minArea)
        {
            var result = new List<List<Vector2>>();
            if (mask == null || mask.SolidCount == 0)
                return result;

            // Быстрый путь: если спрайт маленький, возвращаем bounds
            if (mask.Width * mask.Height <= 64 * 64)
            {
                if (RectDecomposer.TryGetBounds(mask, out var bounds))
                {
                    var rectContour = new List<Vector2>
                    {
                        new Vector2(bounds.xMin, bounds.yMin),
                        new Vector2(bounds.xMax, bounds.yMin),
                        new Vector2(bounds.xMax, bounds.yMax),
                        new Vector2(bounds.xMin, bounds.yMax),
                        new Vector2(bounds.xMin, bounds.yMin)
                    };
                    result.Add(rectContour);
                }
                return result;
            }

            var visited = new bool[mask.Width, mask.Height];
            int totalPoints = 0;

            for (int y = 0; y < mask.Height && result.Count < MaxContours; y++)
            {
                for (int x = 0; x < mask.Width && result.Count < MaxContours; x++)
                {
                    if (mask[x, y] && !visited[x, y])
                    {
                        var contour = TraceContour(mask, visited, x, y);
                        if (contour.Count >= 3)
                        {
                            float area = CalculateArea(contour);
                            if (area >= minArea)
                            {
                                // Ограничить количество точек в контуре
                                if (contour.Count > MaxPointsPerContour)
                                {
                                    contour = SimplifyContour(contour, MaxPointsPerContour);
                                }
                                result.Add(contour);
                                totalPoints += contour.Count;
                                if (totalPoints >= MaxTotalPoints)
                                    break;
                            }
                        }
                    }
                }
            }

            // Если контуров слишком много или слишком много точек — вернуть bounding box
            if (result.Count >= MaxContours || totalPoints >= MaxTotalPoints)
            {
                result.Clear();
                if (RectDecomposer.TryGetBounds(mask, out var bounds))
                {
                    var rectContour = new List<Vector2>
                    {
                        new Vector2(bounds.xMin, bounds.yMin),
                        new Vector2(bounds.xMax, bounds.yMin),
                        new Vector2(bounds.xMax, bounds.yMax),
                        new Vector2(bounds.xMin, bounds.yMax),
                        new Vector2(bounds.xMin, bounds.yMin)
                    };
                    result.Add(rectContour);
                }
            }

            return result;
        }

        /// <summary>
        /// Обойти один контур, начиная с заданной точки.
        /// </summary>
        private static List<Vector2> TraceContour(SpriteMask2D mask, bool[,] visited, int startX, int startY)
        {
            var contour = new List<Vector2>();
            int x = startX;
            int y = startY;
            int dir = 0; // Начинаем смотреть на восток

            // Найти начальное направление: ищем первый твердый сосед
            for (int i = 0; i < 8; i++)
            {
                int nx = x + Directions[i].x;
                int ny = y + Directions[i].y;
                if (mask[nx, ny])
                {
                    dir = i;
                    break;
                }
            }

            int startDir = dir;
            int iterations = 0;
            const int maxIterations = 100000; // Защита от бесконечного цикла

            do
            {
                if (iterations++ > maxIterations)
                {
                    Debug.LogWarning("ContourTracer: превышено максимальное число итераций");
                    break;
                }

                contour.Add(new Vector2(x, y));
                visited[x, y] = true;

                // Ищем следующий пиксель контура (проверяем соседей против часовой стрелки)
                int nextDir = (dir + 6) % 8; // Начинаем поиск с направления "налево" от текущего
                bool found = false;

                for (int i = 0; i < 8; i++)
                {
                    int checkDir = (nextDir + i) % 8;
                    int nx = x + Directions[checkDir].x;
                    int ny = y + Directions[checkDir].y;

                    if (mask[nx, ny])
                    {
                        x = nx;
                        y = ny;
                        dir = checkDir;
                        found = true;
                        break;
                    }
                }

                if (!found)
                    break; // Изолированный пиксель

            } while (x != startX || y != startY || dir != startDir);

            // Замкнуть контур
            if (contour.Count > 0 && (contour[0] - contour[^1]).sqrMagnitude > 0.001f)
            {
                contour.Add(contour[0]);
            }

            return contour;
        }

        /// <summary>
        /// Вычислить площадь полигона (формула шнурка).
        /// </summary>
        private static float CalculateArea(List<Vector2> polygon)
        {
            float area = 0f;
            for (int i = 0; i < polygon.Count - 1; i++)
            {
                area += polygon[i].x * polygon[i + 1].y - polygon[i + 1].x * polygon[i].y;
            }
            return Mathf.Abs(area) * 0.5f;
        }

        /// <summary>
        /// Упростить контур до заданного максимального количества точек.
        /// Берёт каждую N-ю точку.
        /// </summary>
        private static List<Vector2> SimplifyContour(List<Vector2> contour, int maxPoints)
        {
            if (contour.Count <= maxPoints) return contour;

            var simplified = new List<Vector2>(maxPoints);
            float step = (float)(contour.Count - 1) / (maxPoints - 1);
            for (int i = 0; i < maxPoints - 1; i++)
            {
                int index = Mathf.RoundToInt(i * step);
                simplified.Add(contour[index]);
            }
            simplified.Add(contour[^1]); // Последняя точка
            return simplified;
        }
    }
}