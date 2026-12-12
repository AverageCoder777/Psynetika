# Aseprite Location Importer для Unity

Плагин для импорта 2D-локаций из файлов Aseprite (`.ase` / `.aseprite`) на сцену Unity с автоматической генерацией коллизий и настройкой слоёв.

## Особенности

- 🎨 **Импорт через Unity's AsepriteImporter** — использует нативный импортер, не требует парсинга бинарного формата вручную
- 📁 **Строгая структура папок** — распознаёт папки `Solid`/`Collidable` (коллизии) и `NonSolid`/`Decor` (декор)
- ⚙️ **Гибкая настройка слоёв** — لكل папке свой Sorting Layer, Layer (физики), Tag, Z-offset
- 🔧 **Расширяемые коллайдеры** — BoxCollider2D, PolygonCollider2D, CompositeCollider2D, EdgeCollider2D
- 👁 **Предпросмотр в реальном времени** — временные объекты в сцене, ничего не сохраняется до нажатия "Применить"
- 💾 **Отложенное сохранение** — безопасный механизм: превью очищается автоматически, реальные объекты создаются только по кнопке
- 📐 **Масштаб и PPU** — настройка Scale multiplier и Pixels Per Unit с корректным пересчётом

## Установка

1. Убедитесь, что установлен пакет **2D Aseprite Importer** (Unity Registry → 2D → Aseprite Importer)
2. Скопируйте папку `Assets/Scripts/AsepriteLocationImporter` в ваш проект
3. Перезапустите Unity или перекомпилируйте скрипты

## Использование

### 1. Подготовка Aseprite файла

В Aseprite организуйте слои в группы с фиксированными именами:

```
📁 Solid (или Collidable)          ← Осязаемые объекты: пол, стены, платформы
   📄 Ground
   📄 Walls
   📄 Platforms

📁 NonSolid (или Decor)            ← Неосязаемые объекты: декор, фон
   📁 BG_1 (Background layer 1)    ← Дальний фон (Sorting Layer: Background)
   📄 Mountains
   📄 Sky
   📁 BG_2 (Background layer 2)    ← Ближний фон
   📄 Trees
   📁 FG_1 (Foreground layer 1)    ← Передний план (Sorting Layer: Foreground)
   📄 Bushes
   📄 Particles
```

**Важно:** При импорте в Unity выберите файл `.aseprite`, в инспекторе установите **Layer Import Mode = Individual Layers**.

### 2. Открытие окна плагина

В меню Unity: **Psynetika → Aseprite Location Importer**

### 3. Настройка и импорт

1. **Выберите файл** — перетащите `.aseprite` ассет в поле "Файл .ase / .aseprite"
2. **Глобальные настройки** — задайте масштаб (Scale), PPU, тип коллайдера по умолчанию
3. **Настройки папок** — для каждой найденной группы настройте:
   - Sorting Layer (Background / Foreground / Default)
   - Слой физики (Layer) — для Solid папок
   - Тег — для Solid папок
   - Тип коллайдера — Box / Polygon / Composite / Edge
   - Z Offset — глубина отрисовки
   - Render Sprite — рисовать ли спрайт (для Solid обычно выкл.)
4. **Предпросмотр** — внизу окна визуализируется результат (временные объекты)
5. **Применить** — нажмите **"Сохранить / Применить на сцену"**

## Типы коллайдеров

| Тип | Описание | Когда использовать |
|-----|----------|-------------------|
| **BoxCollider2D** | Набор прямоугольников | Тайловая геометрия, быстрая физика |
| **PolygonCollider2D** | Точный контур по пикселям | Сложные формы, склоны |
| **CompositeCollider2D** | Прямоугольники, слитые в одну фигуру | Статичная геометрия, гладкие стыки (рекомендуется) |
| **EdgeCollider2D** | Только контурные рёбра | One-way платформы, границы |

## Горячие клавиши и советы

- **Предпросмотр обновляется автоматически** при изменении любой настройки
- **Scale и PPU** применяются ко всему превью сразу
- **Z Offset** разделяет слои по глубине (не влияет на 2D физику)
- **Sorting Order Offset** сдвигает порядок отрисовки внутри Sorting Layer
- Превью хранится в скрытом объекте `[AsepriteImporter Preview]` — он не сохраняется в сцену

## Структура кода

```
Assets/Scripts/AsepriteLocationImporter/
├── Runtime/                    # Runtime-часть (константы, данные)
│   ├── AsepriteImporterConstants.cs
│   ├── AsepriteImportData.cs
│   └── Psynetika.AsepriteLocationImporter.Runtime.asmdef
├── Editor/
│   ├── Parsing/
│   │   └── AsepriteModelParser.cs    # Парсинг через Unity's AsepriteImporter
│   ├── Preview/
│   │   ├── ColliderGenerators.cs     # IColliderGenerator + реализации
│   │   ├── SpriteMask2D.cs           # Пиксельная маска спрайта
│   │   ├── ContourTracer.cs          # Трейсинг контуров (Moore-Neighbor)
│   │   ├── PathSimplifier.cs         # Ramer-Douglas-Peucker
│   │   ├── RectDecomposer.cs         # Декомпозиция в прямоугольники
│   │   ├── PreviewManager.cs         # Временные объекты превью
│   │   └── LocationApplier.cs        # Применение на сцену (с Undo)
│   ├── UI/
│   │   └── AsepriteLocationImporterWindow.cs  # Главное окно EditorWindow
│   └── Psynetika.AsepriteLocationImporter.Editor.asmdef
```

## Расширение

### Добавление нового типа коллайдера

1. Создайте класс, реализующий `IColliderGenerator`
2. Зарегистрируйте его в `ColliderGeneratorRegistry.Register()`
3. Тип автоматически появится в выпадающих списках UI

```csharp
public class MyCustomColliderGenerator : BaseColliderGenerator
{
    public override ColliderType ColliderType => (ColliderType)100; // Кастомный enum
    public override string DisplayName => "Мой коллайдер";
    public override string Description => "Описание";
    
    public override List<Collider2D> Generate(...)
    {
        // Ваша логика
    }
}

// Регистрация (например, в InitializeOnLoad)
ColliderGeneratorRegistry.Register(new MyCustomColliderGenerator());
```

## Известные ограничения

- Требуется пакет **Unity 2D Aseprite Importer** версии 1.0+
- Файл должен быть импортирован с **Layer Import Mode = Individual Layers**
- Атлас спрайтов должен быть читаемым (или плагин использует RenderTexture fallback)
- Превью работает только в Edit Mode (не в Play Mode)

## Лицензия

MIT License — свободное использование в любых проектах.