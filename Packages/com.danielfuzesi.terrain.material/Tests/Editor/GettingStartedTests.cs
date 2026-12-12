namespace DanielFuzesi.Terrain.Material.Tests
{
    using System;
    using System.IO;
    using System.Linq;
    using System.Reflection;
    using DanielFuzesi.Terrain.Material.Editor;
    using NUnit.Framework;
    using UnityEditor;
    using UnityEngine;
    using UnityEngine.TestTools;
    using UnityEngine.UIElements;
    using PackageInfo = UnityEditor.PackageManager.PackageInfo;

    public class GettingStartedTests
    {
        private const string UrlPattern =
            @"^https://github\.com/DanielFuzesi/terrain-(quadtree|worldgen|material)\.git\?path=/Packages/com\.danielfuzesi\.terrain\.\1#v\d+\.\d+\.\d+$";

        [Serializable]
        private class PackageManifest
        {
            public SampleEntry[] samples;
        }

        [Serializable]
        private class SampleEntry
        {
            public string displayName;
            public string path;
        }

        private static PackageInfo Package => PackageInfo.FindForAssembly(typeof(MaterialGettingStartedWindow).Assembly);

        [Test]
        public void ViewBuildsWithTitleSummaryAndButtons()
        {
            VisualElement view = MaterialGettingStartedWindow.CreateView();
            Assert.IsNotNull(view);
            Assert.AreEqual(Package.displayName, view.Q<Label>("gs-title").text);
            Assert.IsNotEmpty(view.Q<Label>("gs-summary").text);
            Assert.IsNotNull(view.Q<Button>("open-demo"));
            Assert.IsNotNull(view.Q<Button>("open-readme"));
            Assert.AreEqual(view.Query<TextField>("git-url").ToList().Count, view.Query<Button>("copy-url").ToList().Count);
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void GitUrlsPointAtReleaseTags()
        {
            VisualElement view = MaterialGettingStartedWindow.CreateView();
            var rows = view.Query<VisualElement>("gs-dep-row").ToList();
            CollectionAssert.AreEqual(
                new[] { "com.danielfuzesi.terrain.quadtree", "com.danielfuzesi.terrain.material", "com.danielfuzesi.terrain.worldgen" },
                rows.Select(r => (string)r.userData).ToArray());
            foreach (VisualElement row in rows)
            {
                string url = row.Q<TextField>("git-url").value;
                StringAssert.IsMatch(UrlPattern, url);
                if ((string)row.userData == MaterialGettingStartedWindow.PackageName)
                    StringAssert.EndsWith("#v" + Package.version, url);
                if ((string)row.userData == "com.danielfuzesi.terrain.quadtree")
                {
                    string minimum = Package.dependencies.First(d => d.name == "com.danielfuzesi.terrain.quadtree").version;
                    var tag = new Version(url.Substring(url.LastIndexOf("#v", StringComparison.Ordinal) + 2));
                    Assert.GreaterOrEqual(tag, new Version(minimum), url);
                }
            }
        }

        [Test]
        public void MenuItemOpensTheWindow()
        {
            MenuItem item = typeof(MaterialGettingStartedWindow).GetMethod("Open").GetCustomAttribute<MenuItem>();
            Assert.IsNotNull(item);
            Assert.AreEqual(MaterialGettingStartedWindow.MenuPath, item.menuItem);
            Assert.AreEqual("Window/Terrain/Material/Getting Started", MaterialGettingStartedWindow.MenuPath);
        }

        [Test]
        public void OpensOnceOnlyOutsideBatchMode()
        {
            Assert.IsFalse(MaterialGettingStartedWindow.ShouldOpenOnLoad(true, null));
            Assert.IsTrue(MaterialGettingStartedWindow.ShouldOpenOnLoad(false, null));
            Assert.IsTrue(MaterialGettingStartedWindow.ShouldOpenOnLoad(false, ""));
            Assert.IsFalse(MaterialGettingStartedWindow.ShouldOpenOnLoad(false, "1"));
        }

        [Test]
        public void ReadmeUrlIsTheDocumentationUrl()
        {
            Assert.AreEqual(Package.documentationUrl, MaterialGettingStartedWindow.ReadmeUrl);
        }

        [Test]
        public void DemoSampleHasOneScene()
        {
            string root = Package.resolvedPath;
            var manifest = JsonUtility.FromJson<PackageManifest>(File.ReadAllText(Path.Combine(root, "package.json")));
            SampleEntry sample = manifest.samples.FirstOrDefault(s => s.displayName == MaterialGettingStartedWindow.SampleName);
            Assert.IsNotNull(sample, MaterialGettingStartedWindow.SampleName);
            Assert.AreEqual(1, Directory.GetFiles(root + "/" + sample.path, "*.unity").Length);
        }

        [Test]
        public void TextHasNoDashCharacters()
        {
            VisualElement view = MaterialGettingStartedWindow.CreateView();
            foreach (Label label in view.Query<Label>().ToList())
                Assert.IsFalse(HasDash(label.text), label.name + ": " + label.text);
            foreach (TextField field in view.Query<TextField>().ToList())
                Assert.IsFalse(HasDash(field.value), field.name + ": " + field.value);
        }

        [Test]
        public void SetupNamesExist()
        {
            Assert.IsNotNull(Shader.Find("Custom/ProceduralTerrain"));
            Assert.IsNotNull(Shader.Find("Custom/HazeSky"));
            Assert.GreaterOrEqual(Shader.Find("Custom/ProceduralTerrain").FindPropertyIndex("_SnowTemperature"), 0);
        }

        private static bool HasDash(string text)
        {
            return text != null && text.Any(c => c >= (char)0x2012 && c <= (char)0x2015);
        }
    }
}
