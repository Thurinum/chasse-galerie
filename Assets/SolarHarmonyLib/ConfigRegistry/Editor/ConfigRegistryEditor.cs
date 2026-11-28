using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ArtificeToolkit.Editor;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace SolarHarmony.Config
{
    [CustomEditor(typeof(ConfigRegistry))]
    public class ConfigRegistryEditor : UnityEditor.Editor
    {
        private const float BoxGap = 8f;
        private const float SidePadding = 20f;

        private static readonly Color BoxBackground = new(0.16f, 0.16f, 0.18f, 1f);
        private static readonly Color BoxBorder = new(0.29f, 0.29f, 0.32f, 1f);
        private static readonly Color ChipIdle = new(0.22f, 0.22f, 0.25f, 1f);
        private static readonly Color ChipActive = new(0.36f, 0.56f, 0.86f, 1f);

        private VisualElement _contentContainer;
        private VisualElement _root;
        private VisualElement _categoryBar;
        private readonly List<ConfigUIElement> _configElements = new();
        private ArtificeDrawer _drawer;
        private string _lastSignature = "";
        private string _searchQuery = "";
        private string _activeCategory;

        private class ConfigUIElement
        {
            public ScriptableObject Config;
            public SerializedObject SerializedObject;
            public GroupBox Box;
            public string Category;
            public readonly List<PropertyUIElement> Properties = new();
        }

        private class PropertyUIElement
        {
            public VisualElement Container;
            public string Name;
        }

        public override VisualElement CreateInspectorGUI()
        {
            _drawer?.Dispose();
            _drawer = new ArtificeDrawer();

            var root = new VisualElement();
            _root = root;

            var header = new VisualElement
            {
                style =
                {
                    backgroundColor = new StyleColor(new Color(0.2f, 0.2f, 0.2f)),
                    paddingTop = 5,
                    paddingBottom = 8,
                    paddingLeft = SidePadding,
                    paddingRight = SidePadding,
                    marginLeft = -SidePadding,
                    marginRight = -SidePadding,
                    marginTop = -5,
                    marginBottom = 8
                }
            };

            var searchField = new ToolbarSearchField();
            searchField.style.flexGrow = 1;
            searchField.RegisterValueChangedCallback(evt =>
            {
                _searchQuery = evt.newValue;
                ApplyFilters();
            });
            header.Add(searchField);

            _categoryBar = new VisualElement
            {
                style =
                {
                    flexDirection = FlexDirection.Row,
                    flexWrap = UnityEngine.UIElements.Wrap.Wrap,
                    marginTop = 6,
                }
            };
            header.Add(_categoryBar);

            root.Add(header);

            _contentContainer = new VisualElement
            {
                style =
                {
                    flexDirection = FlexDirection.Column,
                    paddingLeft = SidePadding,
                    paddingRight = SidePadding,
                    marginLeft = -SidePadding,
                    marginRight = -SidePadding
                }
            };
            root.Add(_contentContainer);

            BuildConfigs();


            // Keep in sync when GameConfigSync adds/removes references without touching
            // this inspector.
            root.schedule.Execute(() =>
            {
                string signature = ConfigSignature();
                if (signature != _lastSignature)
                {
                    _lastSignature = signature;
                    BuildConfigs();
                }
            }).Every(500);

            return root;
        }

        private string ConfigSignature()
        {
            var configs = (target as ConfigRegistry)?.Configs;
            if (configs == null)
                return "";
            return string.Join(",", configs.Select(c =>
            {
                if (c == null)
                    return "null";
                return AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(c));
            }));
        }

        private void BuildConfigs()
        {
            _configElements.Clear();
            _contentContainer?.Clear();

            var configs = (target as ConfigRegistry)?.Configs;
            if (configs != null)
            {
                foreach (var config in configs)
                {
                    if (config == null)
                        continue;

                    var element = new ConfigUIElement
                    {
                        Config = config,
                        Category = GetCategory(config.GetType())
                    };
                    BuildBox(element);
                    _contentContainer.Add(element.Box);
                    _configElements.Add(element);
                }
            }

            BuildCategoryBar();
            ApplyFilters();
        }

        private static string GetCategory(Type type)
        {
            return type.GetCustomAttribute<RegisterConfig>()?.Category;
        }

        private static string DisplayName(Type type)
        {
            string nice = ObjectNames.NicifyVariableName(type.Name);
            const string suffix = "Config";
            if (nice.EndsWith(suffix))
                nice = nice[..^suffix.Length].TrimEnd();
            return nice;
        }

        private void BuildBox(ConfigUIElement element)
        {
            var config = element.Config;

            var box = new GroupBox { text = DisplayName(config.GetType()) };
            box.AddToClassList("gameconfig-box");
            box.style.marginBottom = BoxGap;
            box.style.backgroundColor = new StyleColor(BoxBackground);
            box.style.borderTopLeftRadius = 8;
            box.style.borderTopRightRadius = 8;
            box.style.borderBottomLeftRadius = 8;
            box.style.borderBottomRightRadius = 8;
            box.style.borderTopColor = new StyleColor(BoxBorder);
            box.style.borderBottomColor = new StyleColor(BoxBorder);
            box.style.borderLeftColor = new StyleColor(BoxBorder);
            box.style.borderRightColor = new StyleColor(BoxBorder);
            box.style.borderTopWidth = 1;
            box.style.borderBottomWidth = 1;
            box.style.borderLeftWidth = 1;
            box.style.borderRightWidth = 1;
            box.style.paddingTop = 10;
            box.style.paddingBottom = 10;
            box.style.paddingLeft = 12;
            box.style.paddingRight = 12;

            box.Q<Label>().style.unityFontStyleAndWeight = FontStyle.Bold;
            box.Q<Label>().style.marginBottom = 6;
            box.RegisterCallback<MouseDownEvent>(_ =>
            {
                EditorGUIUtility.PingObject(config);
            });

            element.Box = box;

            var configSo = new SerializedObject(config);
            element.SerializedObject = configSo;
            var it = configSo.GetIterator();

            // Advance past m_Script (depth 1) to reach the serialized fields.
            if (!it.NextVisible(true))
                return;

            while (it.NextVisible(false))
            {
                var prop = it.Copy();

                var propContainer = _drawer.CreatePropertyGUI(prop);
                if (propContainer == null)
                    continue;

                box.Add(propContainer);
                element.Properties.Add(new PropertyUIElement
                {
                    Container = propContainer,
                    Name = it.displayName.ToLower(),
                });
            }
        }

        // ---- Category badges ----------------------------------------------------

        private void BuildCategoryBar()
        {
            _categoryBar.Clear();

            var categories = _configElements
                .Select(e => e.Category)
                .Where(c => !string.IsNullOrEmpty(c))
                .Distinct()
                .OrderBy(c => c, StringComparer.OrdinalIgnoreCase)
                .ToList();

            AddCategoryChip("All", null);
            foreach (var category in categories)
                AddCategoryChip(category, category);
        }

        private void AddCategoryChip(string label, string category)
        {
            var button = new Button(() =>
            {
                _activeCategory = category;
                BuildCategoryBar();
                ApplyFilters();
            })
            {
                text = label
            };

            bool active = _activeCategory == category;
            button.style.backgroundColor = new StyleColor(active ? ChipActive : ChipIdle);
            button.style.borderTopLeftRadius = 12;
            button.style.borderTopRightRadius = 12;
            button.style.borderBottomLeftRadius = 12;
            button.style.borderBottomRightRadius = 12;
            button.style.borderTopWidth = 0;
            button.style.borderBottomWidth = 0;
            button.style.borderLeftWidth = 0;
            button.style.borderRightWidth = 0;
            button.style.paddingLeft = 12;
            button.style.paddingRight = 12;
            button.style.paddingTop = 3;
            button.style.paddingBottom = 3;
            button.style.marginRight = 5;
            button.style.marginBottom = 2;
            button.style.unityFontStyleAndWeight = active ? FontStyle.Bold : FontStyle.Normal;
            button.style.color = new StyleColor(active ? Color.white : new Color(0.8f, 0.8f, 0.82f));

            _categoryBar.Add(button);
        }

        // ---- Filtering ----------------------------------------------------------

        private void ApplyFilters()
        {
            string query = _searchQuery?.ToLower() ?? "";

            foreach (var config in _configElements)
            {
                bool categoryMatch = string.IsNullOrEmpty(_activeCategory) || config.Category == _activeCategory;
                bool titleMatch = config.Box.text.ToLower().Contains(query);
                bool anyPropVisible = false;

                foreach (var prop in config.Properties)
                {
                    bool searchMatch = titleMatch || (query.Length > 0 && prop.Name.Contains(query));
                    bool visible = categoryMatch && searchMatch;
                    prop.Container.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
                    if (visible)
                        anyPropVisible = true;
                }

                config.Box.style.display = categoryMatch && anyPropVisible ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        private void OnDisable()
        {
            _drawer?.Dispose();
            _drawer = null;
        }
    }
}
