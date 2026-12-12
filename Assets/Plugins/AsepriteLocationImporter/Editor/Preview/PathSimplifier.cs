using System.Collections.Generic;
using UnityEngine;

namespace Psynetika.AsepriteLocationImporter.Editor.Preview
{
    /// <summary>
    /// Упрощение полигонов алгоритмом Рамера — Дугласа — Пекера.
    /// Уменьшает количество точек контура, сохраняя форму.
    /// </summary>
    public static class PathSimplifier
    {
        /// <summary>
        /// Упростить контур.
        /// </summary>
        /// <param name="points">Точки контура в пиксельных координатах</param>
        /// <param name="tolerance">Допуск упрощения в пикселях (0 = не упрощать)</param>
        /// <param name="minPoints">Минимальное число точек в результате</param>
        /// <returns>Упрощенный контур</returns>
        public static List<Vector2> Simplify(List<Vector2> points, float tolerance, int minPoints)
        {
            if (points == null || points.Count < 3)
                return points;

            if (tolerance <= 0f)
                return new List<Vector2>(points);

            var simplified = new List<Vector2>();
            SimplifyRecursive(points, 0, points.Count - 1, tolerance, simplified);

            // Убедиться, что контур замкнут
            if (simplified.Count > 0 && (simplified[0] - simplified[^1]).sqrMagnitude > 0.001f)
            {
                simplified.Add(simplified[0]);
            }

            // Если точек слишком мало, вернуть оригинал
            if (simplified.Count < minPoints)
                return new List<Vector2>(points);

            return simplified;
        }

        private static void SimplifyRecursive(List<Vector2> points, int start, int end, float tolerance, List<Vector2> output)
        {
            if (end <= start + 1)
            {
                if (output.Count == 0 || (output[^1] - points[start]).sqrMagnitude > 0.001f)
                    output.Add(points[start]);
                return;
            }

            // Найти точку с максимальным расстоянием от прямой (start -> end)
            float maxDist = 0f;
            int maxIndex = start;

            Vector2 lineStart = points[start];
            Vector2 lineEnd = points[end];
            Vector2 lineDir = lineEnd - lineStart;
            float lineLenSq = lineDir.sqrMagnitude;

            for (int i = start + 1; i < end; i++)
            {
                float dist;
                if (lineLenSq < 0.0001f)
                {
                    dist = (points[i] - lineStart).sqrMagnitude;
                }
                else
                {
                    float t = Mathf.Clamp01(Vector2.Dot(points[i] - lineStart, lineDir) / lineLenSq);
                    Vector2 projection = lineStart + lineDir * t;
                    dist = (points[i] - projection).sqrMagnitude;
                }

                if (dist > maxDist)
                {
                    maxDist = dist;
                    maxIndex = i;
                }
            }

            float toleranceSq = tolerance * tolerance;

            if (maxDist > toleranceSq)
            {
                // Рекурсивно упрощаем обе части
                SimplifyRecursive(points, start, maxIndex, tolerance, output);
                SimplifyRecursive(points, maxIndex, end, tolerance, output);
            }
            else
            {
                // Все точки внутри допуска — оставляем только концы
                if (output.Count == 0 || (output[^1] - points[start]).sqrMagnitude > 0.001f)
                    output.Add(points[start]);
            }
        }

        /// <summary>
        /// Упростить контур, заданный массивом точек.
        /// </summary>
        public static Vector2[] Simplify(Vector2[] points, float tolerance, int minPoints)
        {
            var list = new List<Vector2>(points);
            var result = Simplify(list, tolerance, minPoints);
            return result.ToArray();
        }
    }
}