using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Template.Editor
{
    internal class FolderGeneratorWindow : EditorWindow
    {
        private string userName = "MyName";

        // ルート直下フォルダの選択状態
        private readonly Dictionary<string, bool> _rootFolderToggles = new()
        {
            { "AssetStoreTools", true },
            { "Editor",          true },
            { "Resources",       true },
            { "Prefabs",         true },
            { "Scenes",          true },
            { "Scripts",         true },
            { "Settings",        true },
        };

        // Arts 配下フォルダの選択状態
        private bool _artsEnabled = true;
        private readonly Dictionary<string, bool> _artsFolderToggles = new()
        {
            { "Audio",     true },
            { "Materials", true },
            { "Meshes",    true },
            { "Textures",  true },
            { "Shaders",   true },
            { "Sprites",   true },
        };

        // Animation 配下フォルダの選択状態
        private bool _animationEnabled = true;
        private readonly Dictionary<string, bool> _animationFolderToggles = new()
        {
            { "Clips",       true },
            { "Controllers", true },
        };

        private bool _selectAll = true;

        [MenuItem("Tools/FolderGeneratorWindow")]
        public static void Open()
        {
            GetWindow<FolderGeneratorWindow>("Folder Generator");
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("名前を入力してください", EditorStyles.boldLabel);
            userName = EditorGUILayout.TextField("Name", userName);

            GUILayout.Space(10);

            // ---- 全選択/解除 ----
            bool newSelectAll = EditorGUILayout.ToggleLeft("すべて選択 / 解除", _selectAll, EditorStyles.boldLabel);
            if (newSelectAll != _selectAll)
            {
                _selectAll = newSelectAll;
                ApplySelectAll(_selectAll);
            }

            GUILayout.Space(6);

            // ---- ルート直下フォルダ ----
            EditorGUILayout.LabelField("ルートフォルダ直下", EditorStyles.boldLabel);
            using (new EditorGUI.IndentLevelScope())
            {
                foreach (var key in new List<string>(_rootFolderToggles.Keys))
                    _rootFolderToggles[key] = EditorGUILayout.ToggleLeft(key, _rootFolderToggles[key]);
            }

            GUILayout.Space(6);

            // ---- Arts ----
            _artsEnabled = EditorGUILayout.ToggleLeft("Arts", _artsEnabled, EditorStyles.boldLabel);
            using (new EditorGUI.IndentLevelScope())
            using (new EditorGUI.DisabledScope(!_artsEnabled))
            {
                // Arts 直下
                foreach (var key in new List<string>(_artsFolderToggles.Keys))
                    _artsFolderToggles[key] = EditorGUILayout.ToggleLeft(key, _artsFolderToggles[key]);

                // Animation（親）
                _animationEnabled = EditorGUILayout.ToggleLeft("Animation", _animationEnabled);
                using (new EditorGUI.IndentLevelScope())
                using (new EditorGUI.DisabledScope(!_animationEnabled))
                {
                    foreach (var key in new List<string>(_animationFolderToggles.Keys))
                        _animationFolderToggles[key] = EditorGUILayout.ToggleLeft(key, _animationFolderToggles[key]);
                }
            }

            GUILayout.Space(10);

            if (GUILayout.Button("フォルダ生成"))
                GenerateFolder(userName);
        }

        // ---- 全選択/解除 適用 ----
        private void ApplySelectAll(bool value)
        {
            foreach (var key in new List<string>(_rootFolderToggles.Keys))
                _rootFolderToggles[key] = value;

            _artsEnabled = value;

            foreach (var key in new List<string>(_artsFolderToggles.Keys))
                _artsFolderToggles[key] = value;

            _animationEnabled = value;

            foreach (var key in new List<string>(_animationFolderToggles.Keys))
                _animationFolderToggles[key] = value;
        }

        // ---- フォルダ生成 ----
        public void GenerateFolder(string name)
        {
            string rootPath = $"Assets/{name}";

            CreateFolderRecursive(rootPath); 

            foreach (var kvp in _rootFolderToggles)
            {
                if (kvp.Value)
                    CreateFolderRecursive($"{rootPath}/{kvp.Key}");
            }

            // Arts
            if (_artsEnabled)
            {
                string artsPath = $"{rootPath}/Arts";
                CreateFolderRecursive(artsPath);

                foreach (var kvp in _artsFolderToggles)
                {
                    if (kvp.Value)
                        CreateFolderRecursive($"{artsPath}/{kvp.Key}");
                }

                // Animation
                if (_animationEnabled)
                {
                    string animPath = $"{artsPath}/Animation";
                    CreateFolderRecursive(animPath);

                    foreach (var kvp in _animationFolderToggles)
                    {
                        if (kvp.Value)
                            CreateFolderRecursive($"{animPath}/{kvp.Key}");
                    }
                }
            }

            AssetDatabase.Refresh();
            EditorUtility.DisplayDialog("フォルダ生成", $"{name} フォルダを生成しました", "OK");
        }

        private static void CreateFolderRecursive(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;

            string parent = Path.GetDirectoryName(path)?.Replace("\\", "/");
            if (parent == null) return;

            if (!AssetDatabase.IsValidFolder(parent))
                CreateFolderRecursive(parent);

            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}