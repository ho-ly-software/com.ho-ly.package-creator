using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace HoLy.PackageCreator.Editor
{
    /// <summary>
    /// Simple IMGUI-based Package Creator window. Opens via Window > Package Creator.
    /// </summary>
    public class PackageCreatorIMGUI : EditorWindow
    {
        // Input fields
        private string _name = "com.yourcompany.packagename";
        private string _displayName = "Package Display Name";
        private string _version = "1.0.0";
        private string _description = "What does your package do?";

        // Author fields
        private string _authorName = "";
        private string _authorEmail = "";
        private string _authorUrl = "";

        // Multiple samples support
        private readonly List<PackageGenerator.SampleOption> _samples = new();

        private bool _generateDocs = true;
        private bool _generateAsmdefs = true;

        private Vector2 _scroll;
        private string _feedback = string.Empty;

        /// <summary>
        /// Opens the Unity Package Creator window (Window > Package Creator).
        /// </summary>
        [MenuItem("Window/Package Creator")]
        public static void Open()
        {
            var window = GetWindow<PackageCreatorIMGUI>(utility: true, title: "Package Creator");
            window.minSize = new Vector2(420, 420);
            window.Show();
        }

        private void OnEnable()
        {
            if (string.IsNullOrEmpty(_version)) _version = "1.0.0";
        }

        private void OnGUI()
        {
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            EditorGUILayout.LabelField("Package Details", EditorStyles.boldLabel);
            // Basic info
            _name = EditorGUILayout.TextField(new GUIContent("Package Name", "com.company.product (lowercase)"), _name);
            _displayName = EditorGUILayout.TextField("Display Name", _displayName);
            _version = EditorGUILayout.TextField(new GUIContent("Version", "Semantic versioning MAJOR.MINOR.PATCH"),
                _version);
            EditorGUILayout.LabelField(new GUIContent("Description", "A brief description of the package"));
            _description = EditorGUILayout.TextArea(_description, GUILayout.MinHeight(40));

            EditorGUILayout.Space();

            EditorGUILayout.LabelField("Author Information", EditorStyles.boldLabel);

            _authorName = EditorGUILayout.TextField("Name", _authorName);
            _authorEmail = EditorGUILayout.TextField("Email", _authorEmail);
            _authorUrl = EditorGUILayout.TextField("URL", _authorUrl);

            EditorGUILayout.Space();
            _generateDocs = EditorGUILayout.Toggle("Generate Documentation", _generateDocs);
            _generateAsmdefs = EditorGUILayout.Toggle("Generate Assembly Definitions", _generateAsmdefs);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Samples (optional)", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("+ Add Sample", GUILayout.Width(100)))
                {
                    _samples.Add(new PackageGenerator.SampleOption(_samples.Count + 1));
                }

                GUILayout.FlexibleSpace();
            }

            for (var i = 0; i < _samples.Count; i++)
            {
                var s = _samples[i];
                EditorGUILayout.BeginVertical("box");
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField($"Sample {i + 1}", EditorStyles.miniBoldLabel);
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("- Remove", GUILayout.Width(80)))
                    {
                        _samples.RemoveAt(i);
                        i--;
                    }
                }

                s.Path = EditorGUILayout.TextField("Path", s.Path);
                s.DisplayName = EditorGUILayout.TextField("Display Name", s.DisplayName);
                s.Description = EditorGUILayout.TextField("Description", s.Description);

                EditorGUILayout.EndVertical();
            }

            EditorGUILayout.EndScrollView();

            EditorGUILayout.Space();
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Create Package", GUILayout.Width(160), GUILayout.Height(28)))
                {
                    CreatePackage();
                }
            }

            if (!string.IsNullOrEmpty(_feedback))
            {
                EditorGUILayout.Space();
                EditorGUILayout.HelpBox(_feedback, MessageType.Info);
            }
        }

        /// <summary>
        /// Validates the current inputs and creates the package under the project's Packages directory.
        /// Shows feedback in the window and reveals the created folder in Finder/Explorer.
        /// </summary>
        private void CreatePackage()
        {
            var options = new PackageGenerator.PackageConfig
            {
                Name = _name?.Trim(),
                DisplayName = _displayName?.Trim(),
                Version = string.IsNullOrWhiteSpace(_version) ? "1.0.0" : _version.Trim(),
                Description = _description?.Trim(),
                AuthorDetails = new PackageGenerator.AuthorDetails
                {
                    Name = _authorName?.Trim(),
                    Email = _authorEmail?.Trim(),
                    Url = _authorUrl?.Trim(),
                },
                Samples = _samples.Count > 0 ? _samples.ToArray() : null,
                GenerateDocs = _generateDocs,
                GenerateAsmdefs = _generateAsmdefs
            };

            var validation = PackageValidator.Validate(options);
            if (!validation.IsValid)
            {
                validation.Log();
                return;
            }

            var packagesDir = System.IO.Path.GetFullPath(Application.dataPath + "/../Packages");
            try
            {
                var path = PackageGenerator.CreatePackageAt(packagesDir, options);
                _feedback = "Package created at: " + path;
                Debug.Log(_feedback);

                // Reveal in Finder/Explorer
                EditorUtility.RevealInFinder(path);
            }
            catch (System.Exception ex)
            {
                _feedback = "Error: " + ex.Message;
                Debug.LogError(ex);
            }
        }
    }
}