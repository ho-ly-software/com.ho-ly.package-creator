using System.Collections;
using System.IO;
using System.Linq;
using HoLy.PackageCreator.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Assertions;
using UnityEngine.TestTools;

namespace Tests.Editor
{
    public class PackageCreatorTests
    {
        string _tempRoot;

        [UnitySetUp]
        public IEnumerator UnitySetUp()
        {
            _tempRoot = Path.GetFullPath(Application.dataPath + "/../Temp/CreatedPackages");
            if (Directory.Exists(_tempRoot))
                Directory.Delete(_tempRoot, true);
            Directory.CreateDirectory(_tempRoot);
            AssetDatabase.Refresh();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator UnityTearDown()
        {
            if (Directory.Exists(_tempRoot))
            {
                Directory.Delete(_tempRoot, true);
                AssetDatabase.Refresh();
            }

            yield return null;
        }

        [UnityTest]
        public IEnumerator Validator_Rejects_Invalid_Name_And_Version()
        {
            var opt = new PackageGenerator.PackageConfig
            {
                Name = "Invalid Name",
                DisplayName = "Disp",
                Version = "1.0",
                Description = "desc"
            };
            var res = PackageValidator.Validate(opt);
            Assert.IsFalse(res.IsValid);
            Assert.IsTrue(res.Messages.Any(m => m.Field == "name"));
            Assert.IsTrue(res.Messages.Any(m => m.Field == "version"));
            yield return null;
        }

        [UnityTest]
        public IEnumerator Manifest_Includes_Samples_When_Requested()
        {
            var opt = new PackageGenerator.PackageConfig
            {
                Name = "com.company.product",
                DisplayName = "Product",
                Version = "1.2.3",
                Description = "Desc",
                Samples = new[]
                {
                    new PackageGenerator.SampleOption
                        { Path = "Demo", DisplayName = "Demo", Description = "Demo desc" }
                }
            };

            var json = PackageGenerator.BuildManifestJson(opt);
            Assert.IsTrue(json.Contains("\"samples\""));
            Assert.IsTrue(json.Contains("Samples~/Demo"));
            yield return null;
        }

        [UnityTest]
        public IEnumerator Generator_Creates_Folder_Structure_And_Files()
        {
            var opt = new PackageGenerator.PackageConfig
            {
                Name = "com.company.genertest",
                DisplayName = "Gen Test",
                Version = "0.1.0",
                Description = "Testing generator",
                GenerateDocs = true,
                GenerateAsmdefs = true
            };

            var createdPath = PackageGenerator.CreatePackageAt(_tempRoot, opt);
            // Let Unity process any pending asset/database operations
            yield return null;

            Assert.IsTrue(Directory.Exists(createdPath));
            Assert.IsTrue(File.Exists(Path.Combine(createdPath, "package.json")));
            Assert.IsTrue(Directory.Exists(Path.Combine(createdPath, "Editor")));
            Assert.IsTrue(Directory.Exists(Path.Combine(createdPath, "Runtime")));
            Assert.IsTrue(Directory.Exists(Path.Combine(createdPath, "Tests")));
            Assert.IsFalse(Directory.Exists(Path.Combine(createdPath, "Samples~")));
            Assert.IsTrue(File.Exists(Path.Combine(createdPath, "README.md")));
            Assert.IsTrue(File.Exists(Path.Combine(createdPath, "CHANGELOG.md")));
            Assert.IsTrue(File.Exists(Path.Combine(createdPath, "LICENSE.md")));
            // asmdefs
            Assert.IsTrue(File.Exists(Path.Combine(createdPath, "Runtime", opt.Name + ".asmdef")));
            Assert.IsTrue(File.Exists(Path.Combine(createdPath, "Editor", opt.Name + ".Editor.asmdef")));
            Assert.IsTrue(File.Exists(Path.Combine(createdPath, "Tests", opt.Name + ".Tests.asmdef")));
        }

        [UnityTest]
        public IEnumerator Multiple_Samples_Are_Serialized_And_Folders_Created()
        {
            var opt = new PackageGenerator.PackageConfig
            {
                Name = "com.company.multisamples",
                DisplayName = "Multi Samples",
                Version = "1.0.0",
                Description = "Has multiple samples",
                Samples = new[]
                {
                    new PackageGenerator.SampleOption
                        { Path = "SampA", DisplayName = "Sample A", Description = "Desc A" },
                    new PackageGenerator.SampleOption
                        { Path = "SampB", DisplayName = "Sample B", Description = "Desc B" }
                },
                GenerateDocs = false,
                GenerateAsmdefs = false
            };

            var json = PackageGenerator.BuildManifestJson(opt);

            Assert.IsTrue(json.Contains("\"samples\""));
            Assert.IsTrue(json.Contains("Samples~/SampA"));
            Assert.IsTrue(json.Contains("Samples~/SampB"));

            var createdPath = PackageGenerator.CreatePackageAt(_tempRoot, opt);
            // Wait a frame for folder creation/import in the editor
            yield return null;
            Assert.IsTrue(Directory.Exists(Path.Combine(createdPath, "Samples~", "SampA")));
            Assert.IsTrue(Directory.Exists(Path.Combine(createdPath, "Samples~", "SampB")));
        }
    }
}