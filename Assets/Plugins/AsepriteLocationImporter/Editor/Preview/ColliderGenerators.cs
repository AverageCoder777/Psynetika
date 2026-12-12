using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Psynetika.AsepriteLocationImporter;

namespace Psynetika.AsepriteLocationImporter.Editor.Preview
{
    /// <summary>
    /// Интерфейс для генерации коллайдеров. Позволяет добавлять новые типы коллайдеров
    /// без изменения основного кода импортера.
    /// </summary>
    public interface IColliderGenerator
    {
        /// <summary>Тип коллайдера, который генерирует этот генератор</summary>
        ColliderType ColliderType { get; }

        /// <summary>Отображаемое имя для UI</summary>
        string DisplayName { get; }

        /// <summary>Описание для tooltip</summary>
        string Description { get; }

        /// <summary>
        /// Сгенерировать коллайдер(ы) для заданного объекта на основе пиксельной маски спрайта.
        /// </summary>
        /// <param name="target">Объект, на котором создаются коллайдеры</param>
        /// <param name="sprite">Спрайт, по которому строится коллизия</param>
        /// <param name="settings">Настройки импорта слоя</param>
        /// <param name="scaleMultiplier">Множитель масштаба локации</param>
        /// <param name="pixelsPerUnit">Pixels Per Unit</param>
        /// <returns>Список созданных коллайдеров</returns>
        List<Collider2D> Generate(GameObject target, Sprite sprite, LayerImportSettings settings,
            float scaleMultiplier, float pixelsPerUnit);
    }

    /// <summary>
    /// Базовый класс для генераторов коллайдеров с общей логикой.
    /// </summary>
    public abstract class BaseColliderGenerator : IColliderGenerator
    {
        public abstract ColliderType ColliderType { get; }
        public abstract string DisplayName { get; }
        public abstract string Description { get; }

        /// <summary>
        /// Получить пиксельную маску спрайта (кешируется).
        /// </summary>
        protected SpriteMask2D GetSpriteMask(Sprite sprite, float alphaThreshold)
        {
            if (sprite == null) return null;

            var cache = SpriteMask2D.TextureCache.GetSharedCache();
            return SpriteMask2D.FromSprite(sprite, alphaThreshold, cache);
        }

        /// <summary>
        /// Настроить общие свойства коллайдера.
        /// </summary>
        protected void ConfigureCollider(Collider2D collider, LayerImportSettings settings)
        {
            collider.isTrigger = settings.isTrigger;
            if (settings.physicsMaterial != null)
                collider.sharedMaterial = settings.physicsMaterial;
        }

        /// <summary>
        /// Перевести пиксельные координаты в мировые с учётом scale и PPU.
        /// </summary>
        protected Vector2 PixelToWorld(Vector2 pixelPos, Sprite sprite, float scaleMultiplier, float pixelsPerUnit)
        {
            if (sprite == null) return Vector2.zero;

            // Пивот спрайта задан относительно его rect, учитываем textureRectOffset
            Vector2 pivot = sprite.pivot - sprite.textureRectOffset;
            float ppu = pixelsPerUnit > 0 ? pixelsPerUnit : sprite.pixelsPerUnit;

            return new Vector2(
                (pixelPos.x - pivot.x) / ppu * scaleMultiplier,
                (pixelPos.y - pivot.y) / ppu * scaleMultiplier
            );
        }

        public abstract List<Collider2D> Generate(GameObject target, Sprite sprite, LayerImportSettings settings,
            float scaleMultiplier, float pixelsPerUnit);
    }

    /// <summary>
    /// Генератор BoxCollider2D: разбивает форму на прямоугольники (RectDecomposer).
    /// Быстро, подходит для тайловой геометрии.
    /// </summary>
    public class BoxColliderGenerator : BaseColliderGenerator
    {
        public override ColliderType ColliderType => ColliderType.BoxCollider2D;
        public override string DisplayName => "BoxCollider2D (прямоугольники)";
        public override string Description => "Разбивает форму на набор прямоугольников. Быстро, хорошо для тайлов.";

        public override List<Collider2D> Generate(GameObject target, Sprite sprite, LayerImportSettings settings,
            float scaleMultiplier, float pixelsPerUnit)
        {
            var result = new List<Collider2D>();
            var mask = GetSpriteMask(sprite, 0.5f);

            if (mask == null || mask.SolidCount == 0)
                return result;

            // Используем RectDecomposer из существующего проекта
            var rects = RectDecomposer.Decompose(mask, 4);

            foreach (var rect in rects)
            {
                Vector2 min = PixelToWorld(new Vector2(rect.xMin, rect.yMin), sprite, scaleMultiplier, pixelsPerUnit);
                Vector2 max = PixelToWorld(new Vector2(rect.xMax, rect.yMax), sprite, scaleMultiplier, pixelsPerUnit);

                var box = target.AddComponent<BoxCollider2D>();
                box.size = max - min;
                box.offset = (min + max) * 0.5f;
                ConfigureCollider(box, settings);
                result.Add(box);
            }

            return result;
        }
    }

    /// <summary>
    /// Генератор PolygonCollider2D: строит точный контур по пикселям.
    /// Точнее, но тяжелее для физики.
    /// </summary>
    public class PolygonColliderGenerator : BaseColliderGenerator
    {
        public override ColliderType ColliderType => ColliderType.PolygonCollider2D;
        public override string DisplayName => "PolygonCollider2D (контур)";
        public override string Description => "Строит точный контур по непрозрачным пикселям. Точнее, но дороже.";

        public override List<Collider2D> Generate(GameObject target, Sprite sprite, LayerImportSettings settings,
            float scaleMultiplier, float pixelsPerUnit)
        {
            var result = new List<Collider2D>();
            var mask = GetSpriteMask(sprite, 0.5f);

            if (mask == null || mask.SolidCount == 0)
                return result;

            // Быстрый путь для очень больших спрайтов: используем bounds
            if (mask.Width > 1024 || mask.Height > 1024)
            {
                var box = target.AddComponent<BoxCollider2D>();
                box.size = sprite.bounds.size;
                box.offset = sprite.bounds.center;
                ConfigureCollider(box, settings);
                result.Add(box);
                return result;
            }

            // Трейсим контуры
            var loops = ContourTracer.Trace(mask, 8f);
            var paths = new List<Vector2[]>();

            foreach (var loop in loops)
            {
                // Упрощаем контур
                var simplified = PathSimplifier.Simplify(loop, 1.5f, 3);
                if (simplified.Count < 3) continue;

                var path = new Vector2[simplified.Count];
                for (int i = 0; i < simplified.Count; i++)
                {
                    path[i] = PixelToWorld(simplified[i], sprite, scaleMultiplier, pixelsPerUnit);
                }
                paths.Add(path);
            }

            if (paths.Count == 0)
                return result;

            var collider = target.AddComponent<PolygonCollider2D>();
            collider.pathCount = paths.Count;
            for (int i = 0; i < paths.Count; i++)
            {
                collider.SetPath(i, paths[i]);
            }
            ConfigureCollider(collider, settings);
            result.Add(collider);

            return result;
        }
    }

    /// <summary>
    /// Генератор CompositeCollider2D: прямоугольники, слитые в единую фигуру.
    /// Лучший баланс производительности и качества для статичной геометрии.
    /// </summary>
    public class CompositeColliderGenerator : BaseColliderGenerator
    {
        public override ColliderType ColliderType => ColliderType.CompositeCollider2D;
        public override string DisplayName => "CompositeCollider2D (слитые прямоугольники)";
        public override string Description => "Прямоугольники, объединённые в единую фигуру через CompositeCollider2D. Гладкие стыки, хорошая производительность.";

        public override List<Collider2D> Generate(GameObject target, Sprite sprite, LayerImportSettings settings,
            float scaleMultiplier, float pixelsPerUnit)
        {
            var result = new List<Collider2D>();
            var mask = GetSpriteMask(sprite, 0.5f);

            if (mask == null || mask.SolidCount == 0)
                return result;

            var rects = RectDecomposer.Decompose(mask, 4);
            if (rects.Count == 0)
                return result;

            // Добавляем Rigidbody2D (Static) для CompositeCollider2D
            var body = target.GetComponent<Rigidbody2D>() ?? target.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Static;

            var composite = target.GetComponent<CompositeCollider2D>() ?? target.AddComponent<CompositeCollider2D>();
            composite.geometryType = CompositeCollider2D.GeometryType.Polygons;
            composite.isTrigger = settings.isTrigger;
            if (settings.physicsMaterial != null)
                composite.sharedMaterial = settings.physicsMaterial;

            foreach (var rect in rects)
            {
                Vector2 min = PixelToWorld(new Vector2(rect.xMin, rect.yMin), sprite, scaleMultiplier, pixelsPerUnit);
                Vector2 max = PixelToWorld(new Vector2(rect.xMax, rect.yMax), sprite, scaleMultiplier, pixelsPerUnit);

                var box = target.AddComponent<BoxCollider2D>();
                box.size = max - min;
                box.offset = (min + max) * 0.5f;
                box.compositeOperation = Collider2D.CompositeOperation.Merge;
                // BoxCollider2D настраиваем, но в результат добавляем только composite
            }

            composite.GenerateGeometry();
            result.Add(composite);

            return result;
        }
    }

    /// <summary>
    /// Быстрый генератор: один BoxCollider2D по границе спрайта.
    /// Для больших/сложных спрайтов, где детальная коллизия не нужна.
    /// </summary>
    public class BoundsColliderGenerator : BaseColliderGenerator
    {
        public override ColliderType ColliderType => ColliderType.FastBoxCollider2D;
        public override string DisplayName => "BoxCollider2D (bounds, быстро)";
        public override string Description => "Один коллайдер по границам спрайта. Максимальная производительность.";

        public override List<Collider2D> Generate(GameObject target, Sprite sprite, LayerImportSettings settings,
            float scaleMultiplier, float pixelsPerUnit)
        {
            var result = new List<Collider2D>();
            if (sprite == null) return result;

            var box = target.AddComponent<BoxCollider2D>();
            box.size = sprite.bounds.size;
            box.offset = sprite.bounds.center;
            ConfigureCollider(box, settings);
            result.Add(box);

            return result;
        }
    }

    /// <summary>
    /// Генератор EdgeCollider2D: только контур без заполнения.
    /// Подходит для one-way платформ и границ.
    /// </summary>
    public class EdgeColliderGenerator : BaseColliderGenerator
    {
        public override ColliderType ColliderType => ColliderType.EdgeCollider2D;
        public override string DisplayName => "EdgeCollider2D (контур без заполнения)";
        public override string Description => "Только контурные рёбра. Для one-way платформ и границ.";

        public override List<Collider2D> Generate(GameObject target, Sprite sprite, LayerImportSettings settings,
            float scaleMultiplier, float pixelsPerUnit)
        {
            var result = new List<Collider2D>();
            var mask = GetSpriteMask(sprite, 0.5f);

            if (mask == null || mask.SolidCount == 0)
                return result;

            // Быстрый путь для очень больших спрайтов: используем bounds
            if (mask.Width > 1024 || mask.Height > 1024)
            {
                var box = target.AddComponent<BoxCollider2D>();
                box.size = sprite.bounds.size;
                box.offset = sprite.bounds.center;
                ConfigureCollider(box, settings);
                result.Add(box);
                return result;
            }

            var loops = ContourTracer.Trace(mask, 8f);

            foreach (var loop in loops)
            {
                var simplified = PathSimplifier.Simplify(loop, 1.5f, 3);
                if (simplified.Count < 2) continue;

                var points = new Vector2[simplified.Count];
                for (int i = 0; i < simplified.Count; i++)
                {
                    points[i] = PixelToWorld(simplified[i], sprite, scaleMultiplier, pixelsPerUnit);
                }

                var edge = target.AddComponent<EdgeCollider2D>();
                edge.points = points;
                ConfigureCollider(edge, settings);
                result.Add(edge);
            }

            return result;
        }
    }

    /// <summary>
    /// Реестр генераторов коллайдеров. Позволяет получать генератор по типу.
    /// </summary>
    public static class ColliderGeneratorRegistry
    {
        private static readonly Dictionary<ColliderType, IColliderGenerator> generators = new();
        private static bool initialized = false;

        public static void Initialize()
        {
            if (initialized) return;
            initialized = true;

            Register(new BoxColliderGenerator());
            Register(new BoundsColliderGenerator());
            Register(new PolygonColliderGenerator());
            Register(new CompositeColliderGenerator());
            Register(new EdgeColliderGenerator());
        }

        public static void Register(IColliderGenerator generator)
        {
            generators[generator.ColliderType] = generator;
        }

        public static IColliderGenerator Get(ColliderType type)
        {
            Initialize();
            return generators.TryGetValue(type, out var gen) ? gen : generators[ColliderType.BoxCollider2D];
        }

        public static IEnumerable<IColliderGenerator> GetAll()
        {
            Initialize();
            return generators.Values;
        }

        public static string[] GetDisplayNames()
        {
            Initialize();
            return generators.Values.Select(g => g.DisplayName).ToArray();
        }

        public static ColliderType[] GetTypes()
        {
            Initialize();
            return generators.Keys.ToArray();
        }
    }
}