using System;
using System.IO;
using System.Text;
using System.Linq;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;

namespace HoLy.PackageCreator.Editor
{
    /// <summary>
    /// Generates a Unity UPM package structure according to conventions described in Readme.md
    /// </summary>
    public static class PackageGenerator
    {
        /// <summary>
        /// Options for generating a package. Unless specified otherwise, sensible defaults are used.
        /// </summary>
        [Serializable]
        public class PackageConfig
        {
            /// <summary>
            /// The unique package name in reverse-DNS format, e.g., com.company.product. Required.
            /// </summary>
            [JsonProperty("name")]
            public string Name; // com.company.product

            /// <summary>
            /// Human-readable display name for the package.
            /// </summary>
            [JsonProperty("displayName")]
            public string DisplayName;

            /// <summary>
            /// Semantic version (MAJOR.MINOR.PATCH). Defaults to 1.0.0 if not provided.
            /// </summary>
            [JsonProperty("version")]
            public string Version = "1.0.0";

            /// <summary>
            /// Optional package description. If empty, the field is omitted from the manifest.
            /// </summary>
            [JsonProperty("description")]
            public string Description;

            /// <summary>
            /// Represents the author information for the package, including name, email, and URL.
            /// </summary>
            [JsonProperty("author")]
            public AuthorDetails AuthorDetails;

            /// <summary>
            /// Target Unity version. Only major.minor are written to the manifest. Defaults to the running editor version.
            /// </summary>
            [JsonProperty("unity")]
            public string UnityVersion = GetUnityLtsVersion(Application.unityVersion); // target

            /// <summary>
            /// Optional sample entries. When present, sample folders are created and serialized to the manifest.
            /// </summary>
            [JsonProperty("samples")]
            public SampleOption[] Samples; // Only add samples if length > 0

            /// <summary>
            /// Whether to generate README.md, CHANGELOG.md, and LICENSE.md. Enabled by default.
            /// </summary>
            [JsonIgnore]
            public bool GenerateDocs = true;

            /// <summary>
            /// Whether to generate Runtime, Editor, and Tests asmdefs. Enabled by default.
            /// </summary>
            [JsonIgnore]
            public bool GenerateAsmdefs = true;
        }

        [Serializable]
        public class AuthorDetails
        {
            /// <summary>
            /// Reserved for future use. Not currently written to the manifest.
            /// </summary>
            [JsonProperty("name")]
            public string Name;

            /// <summary>
            /// Reserved for future use. Not currently written to the manifest.
            /// </summary>
            [JsonProperty("email")]
            public string Email;

            /// <summary>
            /// Reserved for future use. Not currently written to the manifest.
            /// </summary>
            [JsonProperty("url")]
            public string Url;
        }

        [Serializable]
        public class SampleOption
        {
            public SampleOption()
            {

            }

            public SampleOption(int index)
            {
                Path = $"Sample{index}";
                DisplayName = $"Sample{index}";
            }

            /// <summary>
            /// Folder name created under Samples~/. Defaults to "Sample".
            /// </summary>
            [JsonProperty("path")]
            public string Path = "Sample"; // folder name under Samples~/

            /// <summary>
            /// Display name shown in Package Manager. Defaults to the <see cref="Path"/>.
            /// </summary>
            [JsonProperty("displayName")]
            public string DisplayName = "Sample";

            /// <summary>
            /// A short description for the sample.
            /// </summary>
            [JsonProperty("description")]
            public string Description = "Sample content";
        }

        /// <summary>
        /// Creates a new package under the specified <paramref name="rootPath"/> using the provided <paramref name="packageConfig"/>.
        /// </summary>
        /// <param name="rootPath">Absolute path to the directory where the package folder (named <c>packageConfig.Name</c>) will be created.</param>
        /// <param name="packageConfig">Generation options. Must include a valid name and version.</param>
        /// <returns>Absolute path to the created package root.</returns>
        /// <exception cref="ArgumentException">Thrown when <paramref name="rootPath"/> is null or whitespace.</exception>
        /// <exception cref="InvalidOperationException">Thrown when options fail validation.</exception>
        /// <exception cref="IOException">Thrown when the destination folder already exists.</exception>
        public static string CreatePackageAt(string rootPath, PackageConfig packageConfig)
        {
            if (string.IsNullOrWhiteSpace(rootPath)) throw new ArgumentException("rootPath is required");

            var validation = PackageValidator.Validate(packageConfig);
            if (!validation.IsValid)
            {
                var details = string.Join(
                    "; ", validation.Messages.Select(m => $"{m.Field}: {m.Message}"));
                throw new InvalidOperationException("Invalid options: " + details);
            }

            // Root dir
            var pkgRoot = Path.Combine(rootPath, packageConfig.Name);
            if (Directory.Exists(pkgRoot))
            {
                throw new IOException($"Package folder already exists: {pkgRoot}");
            }

            // Create structure
            Directory.CreateDirectory(pkgRoot);
            Directory.CreateDirectory(Path.Combine(pkgRoot, "Editor"));
            Directory.CreateDirectory(Path.Combine(pkgRoot, "Runtime"));
            Directory.CreateDirectory(Path.Combine(pkgRoot, "Tests"));
            // Samples directories
            var hasSamples = packageConfig.Samples is { Length: > 0 };
            if (hasSamples)
            {
                foreach (var s in packageConfig.Samples)
                {
                    var pathName = string.IsNullOrWhiteSpace(s?.Path) ? "Sample" : s.Path.Trim();
                    Directory.CreateDirectory(Path.Combine(pkgRoot, "Samples~", pathName));
                }
            }

            // Write files
            File.WriteAllText(Path.Combine(pkgRoot, "package.json"), BuildManifestJson(packageConfig),
                new UTF8Encoding(false));

            if (packageConfig.GenerateDocs)
            {
                WriteIfMissing(Path.Combine(pkgRoot, "README.md"),
                    $"# {packageConfig.DisplayName}\n\n{packageConfig.Description}\n");
                WriteIfMissing(Path.Combine(pkgRoot, "CHANGELOG.md"),
                    "# Changelog\n\nAll notable changes to this package will be documented in this file.\n");
                WriteIfMissing(Path.Combine(pkgRoot, "LICENSE.md"),
                    "MIT License\n\nCopyright (c) " + DateTime.Now.Year + "\n");
            }

            if (packageConfig.GenerateAsmdefs)
            {
                var asm = new AsmdefData { name = packageConfig.Name };
                var asmEditor = new AsmdefData
                {
                    name = packageConfig.Name + ".Editor", includePlatforms = new[] { "Editor" },
                    references = new string[] { }
                };
                var asmTests = new AsmdefData
                {
                    name = packageConfig.Name + ".Tests", includePlatforms = new[] { "Editor" },
                    optionalUnityReferences = new[] { "TestAssemblies" }
                };

                File.WriteAllText(Path.Combine(pkgRoot, "Runtime", packageConfig.Name + ".asmdef"),
                    AsmdefGenerator.ToJson(asm));
                File.WriteAllText(Path.Combine(pkgRoot, "Editor", packageConfig.Name + ".Editor.asmdef"),
                    AsmdefGenerator.ToJson(asmEditor));
                File.WriteAllText(Path.Combine(pkgRoot, "Tests", packageConfig.Name + ".Tests.asmdef"),
                    AsmdefGenerator.ToJson(asmTests));
            }

            // Ensure Unity tracks folders with .meta
            AssetDatabase.ImportAsset(RelativeToProject(pkgRoot), ImportAssetOptions.ForceSynchronousImport);
            AssetDatabase.Refresh();

            return pkgRoot;
        }

        static void WriteIfMissing(string path, string content)
        {
            if (!File.Exists(path))
                File.WriteAllText(path, content, new UTF8Encoding(false));
        }

        /// <summary>
        /// Builds the JSON string for package.json according to the provided <see cref="PackageConfig"/>.
        /// Only supported fields are written (name, version, displayName, optional description, unity, empty dependencies, optional samples).
        /// </summary>
        /// <param name="packageConfig">Options to read values from.</param>
        /// <returns>A formatted JSON string suitable to be written as package.json.</returns>
        public static string BuildManifestJson(PackageConfig packageConfig)
        {
            if (packageConfig == null) throw new ArgumentNullException(nameof(packageConfig));

            // Build a DTO that matches UPM schema and intentionally omits unsupported/undesired fields
            var dto = new
            {
                name = packageConfig.Name,
                displayName = packageConfig.DisplayName,
                version = packageConfig.Version,
                description = string.IsNullOrWhiteSpace(packageConfig.Description) ? null : packageConfig.Description,
                unity = packageConfig.UnityVersion,
                dependencies = new System.Collections.Generic.Dictionary<string, string>(),
                samples = packageConfig.Samples != null && packageConfig.Samples.Length > 0
                    ? packageConfig.Samples.Select(s => new
                    {
                        displayName = string.IsNullOrWhiteSpace(s?.DisplayName)
                            ? (string.IsNullOrWhiteSpace(s?.Path) ? "Sample" : s.Path.Trim())
                            : s.DisplayName.Trim(),
                        description = s?.Description ?? string.Empty,
                        path = "Samples~/" + (string.IsNullOrWhiteSpace(s?.Path) ? "Sample" : s.Path.Trim())
                    })
                    : null
            };

            return JsonConvert.SerializeObject(dto, Formatting.Indented,
                new JsonSerializerSettings { NullValueHandling = NullValueHandling.Ignore });
        }

        static string Escape(string s) => s?.Replace("\\", "\\\\").Replace("\"", "\\\"");

        static string GetUnityLtsVersion(string unityVersion)
        {
            if (string.IsNullOrEmpty(unityVersion)) return "2021.3";
            var parts = unityVersion.Split('.');
            if (parts.Length < 2) return unityVersion;
            return parts[0] + "." + parts[1];
        }

        static string RelativeToProject(string absolute)
        {
            var projectPath = Path.GetFullPath(Application.dataPath + "/..");
            var full = Path.GetFullPath(absolute);
            return full.Replace(projectPath + Path.DirectorySeparatorChar, string.Empty).Replace("\\", "/");
        }
    }

    [Serializable]
    public class AsmdefData
    {
        /// <summary>
        /// The assembly definition name.
        /// </summary>
        public string name;

        /// <summary>
        /// References to other assemblies by name.
        /// </summary>
        public string[] references;

        /// <summary>
        /// Platforms this assembly is included on (e.g., "Editor"). Null or empty means all.
        /// </summary>
        public string[] includePlatforms;

        /// <summary>
        /// Optional Unity-specific references (e.g., "TestAssemblies").
        /// </summary>
        public string[] optionalUnityReferences;
    }

    /// <summary>
    /// Utility for serializing <see cref="AsmdefData"/> to JSON.
    /// </summary>
    public static class AsmdefGenerator
    {
        /// <summary>
        /// Serializes the provided <paramref name="data"/> to a formatted JSON string.
        /// </summary>
        public static string ToJson(AsmdefData data)
        {
            return JsonUtility.ToJson(data, true);
        }
    }
}