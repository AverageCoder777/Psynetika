using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Aseprite;
using UnityEngine;
using UnityEngine.SceneManagement;
using Psynetika.AsepriteLocationImporter;
using Psynetika.AsepriteLocationImporter.Editor.Parsing;
using Psynetika.AsepriteLocationImporter.Editor.Preview;

namespace Psynetika.AsepriteLocationImporter.Editor.UI
{
    /// <summary>
    /// Главное окно плагина: Aseprite Location Importer.
    /// Позволяет выбрать .ase/.aseprite файл, настроить импорт по папкам,
    /// увидеть предпросмотр и применить на сцену.
    /// </summary>
    public class AsepriteLocationImporterWindow : EditorWindow
    {
        // ===== Константы UI =====
        private const string WindowTitle = "Aseprite Location Importer";
        private const float MinWindowWidth = 500f;
        private const float MinWindowHeight = 600f;
        private const float PreviewMinHeight = 200f;
        private const float PreviewMaxHeight = 400f;
        private const string UndoLabel = "Aseprite Location Import";

        // ===== Состояние =====
        private GameObject asepriteAsset; // Model prefab из AssetDatabase
        private AsepriteImportData importData;
        private ImportSettings importSettings;
        private PreviewManager previewManager;

        private Vector2 scrollPosition;
        private bool showGlobalSettings = true;
        private bool showFolderSettings = true;
        private bool showPreview = true;

        // Стили
        private GUIStyle headerStyle;
        private GUIStyle warningStyle;
        private GUIStyle errorStyle;
        private GUIStyle infoStyle;
        private GUIStyle foldoutHeaderStyle;

        // Кэш доступных слоёв и sorting layers
        private string[] physicsLayerNames;
        private string[] sortingLayerNames;
        private string[] tagNames;

        [MenuItem("Psynetika/Aseprite Location Importer", false, 100)]
        public static void Open()
        {
            var window = GetWindow<AsepriteLocationImporterWindow>(WindowTitle);
            window.minSize = new Vector2(MinWindowWidth, MinWindowHeight);
            window.Show();
        }

        private void OnEnable()
        {
            // Загрузить настройки
            importSettings = ImportSettings.LoadFromPrefs();

            // Инициализировать генераторы коллайдеров
            ColliderGeneratorRegistry.Initialize();

            // Кэш списков
            RefreshLayerCaches();

            // Создать менеджер превью
            previewManager = new PreviewManager();

            // Восстановить последний выбранный файл
            string lastPath = EditorPrefs.GetString(AsepriteImporterConstants.PrefKeyAsepriteFilePath, "");
            if (!string.IsNullOrEmpty(lastPath))
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(lastPath);
                if (asset != null)
                {
                    asepriteAsset = asset;
                    LoadAsepriteAsset(asset);
                }
            }

            // Подписаться на события
            EditorApplication.hierarchyChanged += OnHierarchyChanged;
            Undo.undoRedoPerformed += OnUndoRedo;
            Selection.selectionChanged += OnSelectionChanged;

            InitializeStyles();
        }

        private void OnDisable()
        {
            EditorApplication.hierarchyChanged -= OnHierarchyChanged;
            Undo.undoRedoPerformed -= OnUndoRedo;
            Selection.selectionChanged -= OnSelectionChanged;

            previewManager?.Dispose();
            previewManager = null;

            // Очистить кэш текстур
            SpriteMask2D.TextureCache.ClearSharedCache();
        }

        private void OnHierarchyChanged()
        {
            // Если превью контейнер был удален, пересоздадим при следующем обновлении
            Repaint();
        }

        private void OnUndoRedo()
        {
            Repaint();
        }

        private void OnSelectionChanged()
        {
            Repaint();
        }

        private void InitializeStyles()
        {
            headerStyle = new GUIStyle(EditorStyles.boldLabel) { fontSize = 12, margin = new RectOffset(0, 0, 4, 4) };
            warningStyle = new GUIStyle(EditorStyles.label) { normal = { textColor = EditorGUIUtility.isProSkin ? new Color(1f, 0.8f, 0.2f) : new Color(0.7f, 0.5f, 0f) } };
            errorStyle = new GUIStyle(EditorStyles.label) { normal = { textColor = EditorGUIUtility.isProSkin ? new Color(1f, 0.4f, 0.4f) : new Color(0.8f, 0f, 0f) } };
            infoStyle = new GUIStyle(EditorStyles.miniLabel) { normal = { textColor = EditorGUIUtility.isProSkin ? new Color(0.7f, 0.7f, 1f) : new Color(0.2f, 0.2f, 0.7f) } };
            foldoutHeaderStyle = new GUIStyle(EditorStyles.foldoutHeader) { fontStyle = FontStyle.Bold };
        }

        private void RefreshLayerCaches()
        {
            // Physics Layers (32 слоя)
            physicsLayerNames = new string[32];
            for (int i = 0; i < 32; i++)
            {
                string name = LayerMask.LayerToName(i);
                physicsLayerNames[i] = string.IsNullOrEmpty(name) ? $"Layer {i}" : name;
            }

            // Sorting Layers
            var sortingLayers = new List<string> { "Default" };
            foreach (var sl in SortingLayer.layers)
            {
                if (sl.name != "Default")
                    sortingLayers.Add(sl.name);
            }
            sortingLayerNames = sortingLayers.ToArray();

            // Tags
            tagNames = UnityEditorInternal.InternalEditorUtility.tags;
        }

        private void OnGUI()
        {
            try
            {
                // Верхняя панель: выбор файла
                DrawFileSelectionSection();

                EditorGUILayout.Space(4);

                // Область прокрутки для настроек
                using (var scroll = new EditorGUILayout.ScrollViewScope(scrollPosition))
                {
                    scrollPosition = scroll.scrollPosition;

                    // Глобальные настройки
                    DrawGlobalSettingsSection();

                    EditorGUILayout.Space(4);

                    // Настройки папок (если данные загружены)
                    if (importData != null)
                    {
                        DrawFolderSettingsSection();

                        EditorGUILayout.Space(4);

                        // Предупреждения и ошибки
                        DrawMessagesSection();
                    }

                    EditorGUILayout.Space(4);

                    // Кнопки действий
                    DrawActionButtons();
                }

                // Превью внизу (фиксированная область)
                if (showPreview && importData != null)
                {
                    DrawPreviewSection();
                }
            }
            catch (System.Exception e)
            {
                Debug.LogError($"AsepriteLocationImporterWindow.OnGUI error: {e}");
            }
        }

        #region UI Sections

        private void DrawFileSelectionSection()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Источник Aseprite", headerStyle);

                EditorGUI.BeginChangeCheck();
                var newAsset = (GameObject)EditorGUILayout.ObjectField(
                    new GUIContent("Файл .ase / .aseprite", "Model prefab, сгенерированный AsepriteImporter (Individual Layers)"),
                    asepriteAsset,
                    typeof(GameObject),
                    false);

                if (EditorGUI.EndChangeCheck())
                {
                    if (newAsset != asepriteAsset)
                    {
                        asepriteAsset = newAsset;
                        if (asepriteAsset != null)
                        {
                            EditorPrefs.SetString(AsepriteImporterConstants.PrefKeyAsepriteFilePath, AssetDatabase.GetAssetPath(asepriteAsset));
                            LoadAsepriteAsset(asepriteAsset);
                        }
                        else
                        {
                            ClearImportData();
                        }
                    }
                }

                // Кнопка фикса режима импорта
                if (asepriteAsset != null && importData != null && importData.HasErrors)
                {
                    var importer = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(asepriteAsset)) as AsepriteImporter;
                    if (importer != null && importer.layerImportMode == LayerImportModes.MergeFrame)
                    {
                        EditorGUILayout.HelpBox("Файл импортирован в режиме Merge Frame. Нужен Individual Layers.", MessageType.Warning);
                        if (GUILayout.Button("Переключить на Individual Layers и реимпортировать"))
                        {
                            FixImportMode();
                        }
                    }
                }
            }
        }

        private void DrawGlobalSettingsSection()
        {
            showGlobalSettings = EditorGUILayout.BeginFoldoutHeaderGroup(showGlobalSettings, "Глобальные настройки импорта", foldoutHeaderStyle);
            if (showGlobalSettings)
            {
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    EditorGUI.BeginChangeCheck();

                    // Масштаб
                    float newScale = EditorGUILayout.FloatField(
                        new GUIContent("Масштаб локации (Scale)", "Множитель масштаба всей локации. Арт и коллайдеры масштабируются вместе."),
                        importSettings.scaleMultiplier);
                    newScale = Mathf.Max(0.001f, newScale);

                    // PPU
                    float newPPU = EditorGUILayout.FloatField(
                        new GUIContent("Pixels Per Unit (PPU)", "Пикселей на юнит. Используется для пересчёта размеров спрайтов и коллайдеров."),
                        importSettings.pixelsPerUnit);
                    newPPU = Mathf.Max(0.001f, newPPU);

                    // Тип коллайдера по умолчанию
                    var generatorTypes = ColliderGeneratorRegistry.GetTypes();
                    var generatorNames = ColliderGeneratorRegistry.GetDisplayNames();
                    int currentColliderIndex = Array.IndexOf(generatorTypes, importSettings.defaultColliderType);
                    int newColliderIndex = EditorGUILayout.Popup(
                        new GUIContent("Тип коллайдера (Solid)", "Тип коллайдера, создаваемого для осязаемых объектов по умолчанию"),
                        currentColliderIndex >= 0 ? currentColliderIndex : 0,
                        generatorNames);

                    // Unity Layer по умолчанию (для всех папок)
                    int defaultUnityLayerIndex = Array.IndexOf(physicsLayerNames, importSettings.defaultUnityLayer);
                    int newDefaultUnityLayerIndex = EditorGUILayout.Popup(
                        new GUIContent("Unity Layer (gameObject.layer)", "Слой Unity по умолчанию для всех объектов (рендеринг, raycasts и т.д.)"),
                        defaultUnityLayerIndex >= 0 ? defaultUnityLayerIndex : 0,
                        physicsLayerNames);

                    // Слой физики по умолчанию для Solid
                    int solidLayerIndex = Array.IndexOf(physicsLayerNames, importSettings.defaultSolidPhysicsLayer);
                    int newSolidLayerIndex = EditorGUILayout.Popup(
                        new GUIContent("Слой физики (Solid)", "Слой физики для осязаемых объектов. Если пусто — используется Unity Layer"),
                        solidLayerIndex >= 0 ? solidLayerIndex : 0,
                        physicsLayerNames);

                    // Sorting Layer по умолчанию для Solid
                    int solidSortingIndex = Array.IndexOf(sortingLayerNames, importSettings.defaultSolidSortingLayer);
                    int newSolidSortingIndex = EditorGUILayout.Popup(
                        new GUIContent("Sorting Layer (Solid)", "Sorting Layer для осязаемых объектов (если рисуются)"),
                        solidSortingIndex >= 0 ? solidSortingIndex : 0,
                        sortingLayerNames);

                    if (EditorGUI.EndChangeCheck())
                    {
                        Undo.RecordObject(this, UndoLabel);
                        importSettings.scaleMultiplier = newScale;
                        importSettings.pixelsPerUnit = newPPU;
                        importSettings.defaultColliderType = generatorTypes[newColliderIndex];
                        importSettings.defaultUnityLayer = physicsLayerNames[newDefaultUnityLayerIndex];
                        importSettings.defaultSolidPhysicsLayer = physicsLayerNames[newSolidLayerIndex];
                        importSettings.defaultSolidSortingLayer = sortingLayerNames[newSolidSortingIndex];
                        importSettings.SaveToPrefs();

                        // Обновить превью
                        UpdatePreview();
                    }

                    // Инфо о текущем PPU из файла
                    if (importData != null && importData.pixelsPerUnit > 0)
                    {
                        EditorGUILayout.LabelField($"PPU из файла: {importData.pixelsPerUnit}", infoStyle);
                    }
                }
            }
            EditorGUILayout.EndFoldoutHeaderGroup();
        }

        private void DrawFolderSettingsSection()
        {
            showFolderSettings = EditorGUILayout.BeginFoldoutHeaderGroup(showFolderSettings, "Настройки папок и слоёв", foldoutHeaderStyle);
            if (showFolderSettings)
            {
                if (importData.rootGroups.Count == 0)
                {
                    EditorGUILayout.HelpBox("Папки не найдены. Проверьте структуру Aseprite файла.", MessageType.Info);
                }
                else
                {
                    foreach (var group in importData.rootGroups)
                    {
                        DrawGroupSettings(group, 0);
                    }
                }
            }
            EditorGUILayout.EndFoldoutHeaderGroup();
        }

        private void DrawGroupSettings(LayerGroup group, int indentLevel)
        {
            string indent = new string(' ', indentLevel * 2);
            bool isSolid = group.settings.folderType == FolderType.Solid;

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                // Заголовок группы
                using (new EditorGUILayout.HorizontalScope())
                {
                    group.settings.foldout = EditorGUILayout.Foldout(group.settings.foldout,
                        $"{indent}{(isSolid ? "🧱 " : "🎨 ")}{group.groupName} ({group.TotalLayerCount} слоёв)",
                        true, foldoutHeaderStyle);

                    // Индикатор типа
                    GUIContent typeLabel = new GUIContent(
                        isSolid ? "Solid (коллизии)" : "NonSolid (декор)",
                        isSolid ? "Объекты получат коллайдеры" : "Только визуал, без коллизий");
                    GUILayout.Label(typeLabel, GUILayout.Width(140));
                }

                if (!group.settings.foldout) return;

                EditorGUI.indentLevel += 1;
                EditorGUI.BeginChangeCheck();

                // Sorting Layer
                int sortingIndex = Array.IndexOf(sortingLayerNames, group.settings.sortingLayerName);
                int newSortingIndex = EditorGUILayout.Popup(
                    new GUIContent("Sorting Layer", "Слой сортировки для спрайтов этой группы"),
                    sortingIndex >= 0 ? sortingIndex : 0,
                    sortingLayerNames);

                // Unity Layer (для всех типов папок) - gameObject.layer
                int unityLayerIndex = Array.IndexOf(physicsLayerNames, group.settings.unityLayerName);
                int newUnityLayerIndex = EditorGUILayout.Popup(
                    new GUIContent("Unity Layer (gameObject.layer)", "Слой Unity для всех объектов этой группы (рендеринг, raycasts и т.д.)"),
                    unityLayerIndex >= 0 ? unityLayerIndex : 0,
                    physicsLayerNames);

                // Physics Layer (только для Solid)
                if (isSolid)
                {
                    int physicsIndex = Array.IndexOf(physicsLayerNames, group.settings.physicsLayerName);
                    int newPhysicsIndex = EditorGUILayout.Popup(
                        new GUIContent("Слой физики (Layer)", "Слой физики для коллизий. Если пусто — используется Unity Layer"),
                        physicsIndex >= 0 ? physicsIndex : 0,
                        physicsLayerNames);

                    // Tag
                    int tagIndex = Array.IndexOf(tagNames, group.settings.tagName);
                    int newTagIndex = EditorGUILayout.Popup(
                        new GUIContent("Тег", "Тег для объектов этой группы"),
                        tagIndex >= 0 ? tagIndex : 0,
                        tagNames);

                    // Collider Type
                    var generatorTypes = ColliderGeneratorRegistry.GetTypes();
                    var generatorNames = ColliderGeneratorRegistry.GetDisplayNames();
                    int colliderIndex = Array.IndexOf(generatorTypes, group.settings.colliderType);
                    int newColliderIndex = EditorGUILayout.Popup(
                        new GUIContent("Тип коллайдера", "Как строить коллизию"),
                        colliderIndex >= 0 ? colliderIndex : 0,
                        generatorNames);

                    // Is Trigger
                    bool newIsTrigger = EditorGUILayout.Toggle(
                        new GUIContent("Is Trigger", "Коллайдер как триггер"),
                        group.settings.isTrigger);

                    // Physics Material
                    var newPhysicsMaterial = (PhysicsMaterial2D)EditorGUILayout.ObjectField(
                        new GUIContent("Physics Material", "Физический материал для коллайдеров"),
                        group.settings.physicsMaterial,
                        typeof(PhysicsMaterial2D),
                        false);

                    // Render Sprite (для Solid обычно false)
                    bool newRenderSprite = EditorGUILayout.Toggle(
                        new GUIContent("Рисовать спрайт", "Отображать спрайт (для отладки коллизий)"),
                        group.settings.renderSprite);

                    // Z Offset
                    float newZOffset = EditorGUILayout.FloatField(
                        new GUIContent("Z Offset", "Смещение по глубине"),
                        group.settings.zOffset);

                    // Sorting Order Offset
                    int newSortingOrderOffset = EditorGUILayout.IntField(
                        new GUIContent("Sorting Order Offset", "Смещение порядка отрисовки"),
                        group.settings.sortingOrderOffset);

                    if (EditorGUI.EndChangeCheck())
                    {
                        Undo.RecordObject(this, UndoLabel);
                        group.settings.sortingLayerName = sortingLayerNames[newSortingIndex];
                        group.settings.unityLayerName = physicsLayerNames[newUnityLayerIndex];
                        group.settings.physicsLayerName = physicsLayerNames[newPhysicsIndex];
                        group.settings.tagName = tagNames[newTagIndex];
                        group.settings.colliderType = generatorTypes[newColliderIndex];
                        group.settings.isTrigger = newIsTrigger;
                        group.settings.physicsMaterial = newPhysicsMaterial;
                        group.settings.renderSprite = newRenderSprite;
                        group.settings.zOffset = newZOffset;
                        group.settings.sortingOrderOffset = newSortingOrderOffset;

                        UpdatePreview();
                    }
                }
                else
                {
                    // NonSolid настройки
                    bool newRenderSprite = EditorGUILayout.Toggle(
                        new GUIContent("Рисовать спрайт", "Отображать спрайт"),
                        group.settings.renderSprite);

                    float newZOffset = EditorGUILayout.FloatField(
                        new GUIContent("Z Offset", "Смещение по глубине (отрицательное = перед персонажем)"),
                        group.settings.zOffset);

                    int newSortingOrderOffset = EditorGUILayout.IntField(
                        new GUIContent("Sorting Order Offset", "Смещение порядка отрисовки"),
                        group.settings.sortingOrderOffset);

                    if (EditorGUI.EndChangeCheck())
                    {
                        Undo.RecordObject(this, UndoLabel);
                        group.settings.sortingLayerName = sortingLayerNames[newSortingIndex];
                        group.settings.unityLayerName = physicsLayerNames[newUnityLayerIndex];
                        group.settings.renderSprite = newRenderSprite;
                        group.settings.zOffset = newZOffset;
                        group.settings.sortingOrderOffset = newSortingOrderOffset;

                        UpdatePreview();
                    }
                }

                EditorGUI.indentLevel -= 1;

                // Подгруппы
                foreach (var child in group.children)
                {
                    DrawGroupSettings(child, indentLevel + 1);
                }
            }
        }

        private void DrawMessagesSection()
        {
            if (importData == null) return;

            bool hasMessages = importData.warnings.Count > 0 || importData.errors.Count > 0;
            if (!hasMessages) return;

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Сообщения", headerStyle);

                foreach (var error in importData.errors)
                {
                    EditorGUILayout.LabelField($"❌ {error}", errorStyle);
                }

                foreach (var warning in importData.warnings)
                {
                    EditorGUILayout.LabelField($"⚠ {warning}", warningStyle);
                }
            }
        }

        private void DrawActionButtons()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                // Кнопка обновления превью
                using (new EditorGUI.DisabledScope(asepriteAsset == null))
                {
                    if (GUILayout.Button("🔄 Обновить превью", GUILayout.Height(30)))
                    {
                        ReloadAndRefresh();
                    }
                }

                // Кнопка применения на сцену
                using (new EditorGUI.DisabledScope(asepriteAsset == null || importData == null || importData.HasErrors))
                {
                    if (GUILayout.Button("💾 Сохранить / Применить на сцену", GUILayout.Height(30)))
                    {
                        ApplyToScene();
                    }
                }
            }

            // Дополнительные действия
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(asepriteAsset == null))
                {
                    if (GUILayout.Button("📦 Сохранить как префаб..."))
                    {
                        SaveAsPrefab();
                    }
                }

                using (new EditorGUI.DisabledScope(asepriteAsset == null))
                {
                    if (GUILayout.Button("🗑 Очистить превью"))
                    {
                        ClearPreview();
                    }
                }
            }
        }

        private void DrawPreviewSection()
        {
            EditorGUILayout.Space(4);

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField("Предпросмотр (временные объекты, не сохраняются)", headerStyle);
                    GUILayout.FlexibleSpace();
                    showPreview = EditorGUILayout.ToggleLeft("Показать", showPreview, GUILayout.Width(80));
                }

                if (!showPreview) return;

                // Инфо о превью
                if (previewManager != null)
                {
                    var objects = previewManager.GetPreviewObjects();
                    EditorGUILayout.LabelField($"Объектов в превью: {objects.Count}", infoStyle);
                }

                // Область для Scene View превью (как в LocationScenePreview)
                Rect previewRect = GUILayoutUtility.GetRect(Screen.width, PreviewMaxHeight, GUILayout.ExpandWidth(true), GUILayout.MinHeight(PreviewMinHeight));
                DrawPreviewOverlay(previewRect);
            }
        }

        #endregion

        #region Logic

        private void LoadAsepriteAsset(GameObject asset)
        {
            try
            {
                ClearImportData();

                if (asset == null) return;

                // Парсим
                importData = AsepriteModelParser.Parse(asset);

                // Применить дефолтные настройки к группам
                ApplyDefaultSettingsToGroups();

                // Построить превью
                UpdatePreview();
            }
            catch (System.Exception e)
            {
                Debug.LogError($"AsepriteLocationImporterWindow.LoadAsepriteAsset error: {e}");
            }
        }

        private void ApplyDefaultSettingsToGroups()
        {
            if (importData == null) return;

            foreach (var group in importData.rootGroups)
            {
                ApplyDefaultSettingsToGroup(group);
            }
        }

        private void ApplyDefaultSettingsToGroup(LayerGroup group)
        {
            bool isSolid = group.settings.folderType == FolderType.Solid;

            // Unity Layer по умолчанию (для всех типов папок)
            if (!string.IsNullOrEmpty(importSettings.defaultUnityLayer))
            {
                group.settings.unityLayerName = importSettings.defaultUnityLayer;
            }

            if (isSolid)
            {
                group.settings.colliderType = importSettings.defaultColliderType;
                group.settings.physicsLayerName = importSettings.defaultSolidPhysicsLayer;
                group.settings.sortingLayerName = importSettings.defaultSolidSortingLayer;
            }

            foreach (var child in group.children)
            {
                ApplyDefaultSettingsToGroup(child);
            }
        }

        private void UpdatePreview()
        {
            try
            {
                if (previewManager == null)
                {
                    Debug.LogWarning("UpdatePreview: previewManager is null");
                    return;
                }
                if (importData == null)
                {
                    Debug.LogWarning("UpdatePreview: importData is null");
                    return;
                }
                if (importData.HasErrors)
                {
                    Debug.LogWarning($"UpdatePreview: importData has errors: {string.Join(", ", importData.errors)}");
                    return;
                }

                previewManager.BuildPreview(importData, importSettings);
                Repaint();
            }
            catch (System.Exception e)
            {
                Debug.LogError($"AsepriteLocationImporterWindow.UpdatePreview error: {e}");
            }
        }

        private void ClearPreview()
        {
            try
            {
                previewManager?.Clear();
                Repaint();
            }
            catch (System.Exception e)
            {
                Debug.LogError($"AsepriteLocationImporterWindow.ClearPreview error: {e}");
            }
        }

        private void ClearImportData()
        {
            importData = null;
            ClearPreview();
        }

        private void ReloadAndRefresh()
        {
            try
            {
                if (asepriteAsset != null)
                {
                    LoadAsepriteAsset(asepriteAsset);
                }
            }
            catch (System.Exception e)
            {
                Debug.LogError($"AsepriteLocationImporterWindow.ReloadAndRefresh error: {e}");
            }
        }

        private void FixImportMode()
        {
            try
            {
                if (asepriteAsset == null) return;

                bool fixed_ = AsepriteModelParser.TryFixImportMode(asepriteAsset);
                if (fixed_)
                {
                    // Подождем реимпорт и перезагрузим
                    EditorApplication.delayCall += () =>
                    {
                        try { LoadAsepriteAsset(asepriteAsset); }
                        catch (System.Exception e) { Debug.LogError($"FixImportMode delayCall error: {e}"); }
                    };
                }
            }
            catch (System.Exception e)
            {
                Debug.LogError($"AsepriteLocationImporterWindow.FixImportMode error: {e}");
            }
        }

        private void ApplyToScene()
        {
            try
            {
                if (importData == null || importData.HasErrors)
                {
                    EditorUtility.DisplayDialog("Ошибка", "Нет валидных данных для импорта. Проверьте ошибки выше.", "OK");
                    return;
                }

                // Подтверждение
                if (!EditorUtility.DisplayDialog(
                    "Применить локацию на сцену",
                    $"Создать объекты для «{importData.fileName}» на текущей сцене?\n\n" +
                    $"Групп: {importData.rootGroups.Count}\n" +
                    $"Слоёв: {importData.allLayers.Count}\n" +
                    $"Масштаб: {importSettings.scaleMultiplier}\n" +
                    $"PPU: {importSettings.pixelsPerUnit}",
                    "Применить", "Отмена"))
                {
                    return;
                }

                // Применить
                var result = LocationApplier.Apply(importData, importSettings);

                if (result.success)
                {
                    EditorUtility.DisplayDialog("Успех",
                        $"Локация «{importData.fileName}» применена на сцену.\n" +
                        $"Создано объектов: {result.createdObjects.Count}\n" +
                        $"Предупреждений: {result.warnings.Count}",
                        "OK");

                    // Очистить превью после успешного применения
                ClearPreview();
            }
            else
            {
                string errorMsg = string.Join("\n", result.errors);
                EditorUtility.DisplayDialog("Ошибка при применении", errorMsg, "OK");
            }

            // Логировать предупреждения
            foreach (var w in result.warnings)
            {
                Debug.LogWarning($"[AsepriteImporter] {w}");
            }
        }
        catch (System.Exception e)
        {
            Debug.LogError($"AsepriteLocationImporterWindow.ApplyToScene error: {e}");
        }
    }

        private void SaveAsPrefab()
        {
            try
            {
                if (importData == null || importData.HasErrors)
                {
                    EditorUtility.DisplayDialog("Ошибка", "Нет валидных данных для сохранения.", "OK");
                    return;
                }

                string path = EditorUtility.SaveFilePanelInProject(
                    "Сохранить локацию как префаб",
                    $"{importData.fileName}_Location",
                    "prefab",
                    "Выберите папку для сохранения префаба");

                if (string.IsNullOrEmpty(path)) return;

                var prefab = LocationApplier.ApplyAsPrefab(importData, importSettings, path);

                if (prefab != null)
                {
                    EditorUtility.DisplayDialog("Успех", $"Префаб сохранён: {path}", "OK");
                    AssetDatabase.Refresh();
                }
                else
                {
                    EditorUtility.DisplayDialog("Ошибка", "Не удалось создать префаб. См. консоль.", "OK");
                }
            }
            catch (System.Exception e)
            {
                Debug.LogError($"AsepriteLocationImporterWindow.SaveAsPrefab error: {e}");
            }
        }

        private void DrawPreviewOverlay(Rect rect)
        {
            // Рисуем фон
            EditorGUI.DrawRect(rect, new Color(0.15f, 0.15f, 0.15f, 1f));

            if (previewManager == null) return;

            try
            {
                var container = previewManager.GetContainer();
                if (container == null) return;

                // Получаем все Renderer'ы в превью (включая неактивные)
                var renderers = container.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length == 0)
                {
                    GUI.Label(rect, "Нет объектов для превью", new GUIStyle(EditorStyles.centeredGreyMiniLabel) { alignment = TextAnchor.MiddleCenter });
                    return;
                }

                // Вычислить bounds
                Bounds bounds = new Bounds();
                bool hasBounds = false;
                foreach (var r in renderers)
                {
                    try
                    {
                        if (!hasBounds)
                        {
                            bounds = r.bounds;
                            hasBounds = true;
                        }
                        else
                        {
                            bounds.Encapsulate(r.bounds);
                        }
                    }
                    catch { }
                }

                if (!hasBounds) return;

                // Нарисовать простую 2D проекцию (топ-даун вид)
                DrawTopDownPreview(rect, renderers, bounds, container);
            }
            catch
            {
                GUI.Label(rect, "Ошибка отрисовки превью", new GUIStyle(EditorStyles.centeredGreyMiniLabel) { alignment = TextAnchor.MiddleCenter });
            }
        }

        private void DrawTopDownPreview(Rect rect, Renderer[] renderers, Bounds bounds, GameObject container)
        {
            if (container == null) return;
            
            // Простой 2D превью: проецируем XY на плоскость
            float aspect = bounds.size.x / Mathf.Max(0.001f, bounds.size.y);
            float viewAspect = rect.width / rect.height;

            float scaleX, scaleY, offsetX, offsetY;

            if (aspect > viewAspect)
            {
                scaleX = rect.width / bounds.size.x;
                scaleY = scaleX;
                offsetX = rect.x;
                offsetY = rect.y + (rect.height - bounds.size.y * scaleY) * 0.5f;
            }
            else
            {
                scaleY = rect.height / bounds.size.y;
                scaleX = scaleY;
                offsetX = rect.x + (rect.width - bounds.size.x * scaleX) * 0.5f;
                offsetY = rect.y;
            }

            // Нарисовать каждый renderer
            foreach (var r in renderers)
            {
                try
                {
                    if (r is SpriteRenderer sr && sr.sprite != null)
                    {
                        DrawSpriteInPreview(sr, bounds, rect, offsetX, offsetY, scaleX, scaleY);
                    }
                    else if (r is MeshRenderer mr)
                    {
                        DrawBoundsInPreview(r.bounds, bounds, rect, offsetX, offsetY, scaleX, scaleY, Color.green);
                    }
                }
                catch { }
            }

            // Нарисовать коллайдеры
            try
            {
                var colliders = container.GetComponentsInChildren<Collider2D>();
                foreach (var c in colliders)
                {
                    try { DrawColliderInPreview(c, bounds, rect, offsetX, offsetY, scaleX, scaleY); }
                    catch { }
                }
            }
            catch { }
        }

        private void DrawSpriteInPreview(SpriteRenderer sr, Bounds worldBounds, Rect rect,
            float offsetX, float offsetY, float scaleX, float scaleY)
        {
            if (sr.sprite == null || sr.sprite.texture == null) return;

            // Отрисовка текстуры спрайта
            Bounds b = sr.bounds;
            float x = offsetX + (b.min.x - worldBounds.min.x) * scaleX;
            float y = offsetY + rect.height - (b.max.y - worldBounds.min.y) * scaleY; // Y инвертирован
            float w = b.size.x * scaleX;
            float h = b.size.y * scaleY;

            var destRect = new Rect(x, y, w, h);

            try
            {
                // UV координаты спрайта в текстуре атласа
                Rect texCoords = sr.sprite.textureRect;
                texCoords.x /= sr.sprite.texture.width;
                texCoords.y /= sr.sprite.texture.height;
                texCoords.width /= sr.sprite.texture.width;
                texCoords.height /= sr.sprite.texture.height;

                // Отрисовка с учётом flip (если есть)
                if (sr.flipX || sr.flipY)
                {
                    if (sr.flipX)
                    {
                        texCoords.x += texCoords.width;
                        texCoords.width = -texCoords.width;
                    }
                    if (sr.flipY)
                    {
                        texCoords.y += texCoords.height;
                        texCoords.height = -texCoords.height;
                    }
                }

                GUI.DrawTextureWithTexCoords(destRect, sr.sprite.texture, texCoords, true);
            }
            catch
            {
                // Фоллбэк: просто прямоугольник
                EditorGUI.DrawRect(destRect, new Color(0.5f, 0.7f, 1f, 0.5f));
            }
            
            // Рамка
            Handles.color = Color.white;
            Handles.DrawWireCube(new Vector3(destRect.center.x, destRect.center.y, 0), new Vector3(w, h, 0));
        }

        private void DrawBoundsInPreview(Bounds b, Bounds worldBounds, Rect rect,
            float offsetX, float offsetY, float scaleX, float scaleY, Color color)
        {
            float x = offsetX + (b.min.x - worldBounds.min.x) * scaleX;
            float y = offsetY + rect.height - (b.max.y - worldBounds.min.y) * scaleY; // Y инвертирован
            float w = b.size.x * scaleX;
            float h = b.size.y * scaleY;

            var r = new Rect(x, y, w, h);
            EditorGUI.DrawRect(r, color);
            Handles.color = Color.white;
            Handles.DrawWireCube(new Vector3(r.center.x, r.center.y, 0), new Vector3(w, h, 0));
        }

        private void DrawColliderInPreview(Collider2D c, Bounds worldBounds, Rect rect,
            float offsetX, float offsetY, float scaleX, float scaleY)
        {
            Handles.color = new Color(1f, 0.5f, 0.2f, 0.8f);

            if (c is BoxCollider2D box)
            {
                Vector2 size = box.size;
                Vector2 center = (Vector2)c.transform.TransformPoint(box.offset);
                Vector2 min = center - size * 0.5f;
                Vector2 max = center + size * 0.5f;

                float x = offsetX + (min.x - worldBounds.min.x) * scaleX;
                float y = offsetY + rect.height - (max.y - worldBounds.min.y) * scaleY;
                float w = size.x * scaleX;
                float h = size.y * scaleY;

                Handles.DrawWireCube(new Vector3(x + w * 0.5f, y + h * 0.5f, 0), new Vector3(w, h, 0));
            }
            else if (c is PolygonCollider2D poly)
            {
                for (int i = 0; i < poly.pathCount; i++)
                {
                    var path = poly.GetPath(i);
                    var points = new Vector3[path.Length + 1];
                    for (int j = 0; j < path.Length; j++)
                    {
                        Vector2 wp = c.transform.TransformPoint(path[j]);
                        points[j] = new Vector3(
                            offsetX + (wp.x - worldBounds.min.x) * scaleX,
                            offsetY + rect.height - (wp.y - worldBounds.min.y) * scaleY,
                            0);
                    }
                    points[^1] = points[0];
                    Handles.DrawAAPolyLine(2f, points);
                }
            }
            else if (c is EdgeCollider2D edge)
            {
                var points = edge.points;
                var drawPoints = new Vector3[points.Length];
                for (int j = 0; j < points.Length; j++)
                {
                    Vector2 wp = c.transform.TransformPoint(points[j]);
                    drawPoints[j] = new Vector3(
                        offsetX + (wp.x - worldBounds.min.x) * scaleX,
                        offsetY + rect.height - (wp.y - worldBounds.min.y) * scaleY,
                        0);
                }
                Handles.DrawAAPolyLine(2f, drawPoints);
            }
            else if (c is CircleCollider2D circle)
            {
                Vector2 center = c.transform.TransformPoint(circle.offset);
                float radius = circle.radius * Mathf.Max(Mathf.Abs(c.transform.lossyScale.x), Mathf.Abs(c.transform.lossyScale.y));

                float cx = offsetX + (center.x - worldBounds.min.x) * scaleX;
                float cy = offsetY + rect.height - (center.y - worldBounds.min.y) * scaleY;
                float r = radius * scaleX;

                Handles.DrawWireDisc(new Vector3(cx, cy, 0), Vector3.forward, r);
            }
        }

        #endregion
    }
}