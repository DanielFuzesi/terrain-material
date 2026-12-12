namespace DanielFuzesi.Terrain.Material.Editor
{
    using UnityEditor;
    using UnityEngine.UIElements;

    /// <summary>Getting Started page of the package. Opens once per project after install, and again from the Window menu.</summary>
    public sealed class MaterialGettingStartedWindow : EditorWindow
    {
        public const string MenuPath = "Window/Terrain/Material/Getting Started";
        public const string ShownKey = "DanielFuzesi.Terrain.Material.GettingStartedShown";
        public const string PackageName = "com.danielfuzesi.terrain.material";
        public const string SampleName = "Material Patch";
        public const string DemoScenePath = "Assets/DemoStaged/MaterialPatchStaged.unity";
        public const string ReadmeUrl = "https://github.com/DanielFuzesi/terrain-material#readme";
        public const string Title = "Terrain Material";

        public const string QuadtreeUrl = "https://github.com/DanielFuzesi/terrain-quadtree.git?path=/Packages/com.danielfuzesi.terrain.quadtree#v0.3.0";
        public const string MaterialUrl = "https://github.com/DanielFuzesi/terrain-material.git?path=/Packages/com.danielfuzesi.terrain.material#v0.2.0";
        public const string WorldgenUrl = "https://github.com/DanielFuzesi/terrain-worldgen.git?path=/Packages/com.danielfuzesi.terrain.worldgen#v0.2.0";

        private const string PendingKey = "DanielFuzesi.Terrain.Material.GettingStartedPendingScene";

        [InitializeOnLoadMethod]
        private static void OnLoad() => GettingStartedPage.Startup<MaterialGettingStartedWindow>(ShownKey, Title, PendingKey);

        [MenuItem(MenuPath)]
        public static void Open() => GettingStartedPage.Open<MaterialGettingStartedWindow>(Title);

        public static VisualElement CreateView() => GettingStartedPage.Build(Spec());

        public static string OpenDemoScene() => GettingStartedPage.OpenDemo(Spec());

        public static bool ShouldOpenOnLoad(bool batchMode, string storedFlag) => GettingStartedPage.ShouldOpenOnLoad(batchMode, false, storedFlag);

        public void CreateGUI() => rootVisualElement.Add(CreateView());

        private static GettingStartedSpec Spec() => new GettingStartedSpec
        {
            Title = Title,
            Version = GettingStartedPage.PackageVersion(typeof(MaterialGettingStartedWindow)),
            MenuPath = MenuPath,
            Summary = "Terrain Material is a tessellated URP material for Terrain Quadtree leaves: it blends three texture layers by weight and height, turns steep ground to rock, and adds parallax, triplanar cliffs, snow, gully sediment and terrain shadows. A haze skybox shader shares its distance fog, and a custom inspector groups its settings.",
            InstallIntro = "In the Package Manager choose + > Install package from git URL and add, in this order:",
            Modules = new[]
            {
                new GettingStartedModule { Name = "Terrain Quadtree", Url = QuadtreeUrl, Chip = "required" },
                new GettingStartedModule { Name = "Terrain Material", Url = MaterialUrl, Chip = "this package" },
                new GettingStartedModule
                {
                    Name = "Terrain Worldgen",
                    Url = WorldgenUrl,
                    Chip = "optional",
                    Note = "It writes the layer weights the material blends, through its Quadtree Worldgen Source.",
                },
            },
            InstallNote = "Add Terrain Quadtree first: Unity does not resolve Git dependencies between packages. Requirements: Unity 6000.3, URP 17.3 with the Forward+ rendering path, linear colour space.",
            Sections = new[]
            {
                new GettingStartedSection
                {
                    Heading = "Set up a scene",
                    Numbered = true,
                    Lines = new[]
                    {
                        "In every URP renderer asset your quality levels use, set Rendering Path to Forward+ (a new URP project has two: PC_Renderer and Mobile_Renderer).",
                        "Set up Terrain Quadtree (Window > Terrain > Quadtree > Getting Started) with a height source that writes height, normal, temperature, the surface mask and three layer weights (0 Mountain: rock, 1 Plains: default ground, 2 Desert: sand): Terrain Worldgen's Quadtree Worldgen Source, set up by the With Terrain Quadtree steps of Window > Terrain > Worldgen > Getting Started (the manager's Height Source, Generate, Heights Compute, Seed Manager), or your own TerrainHeightSource.",
                        "Duplicate the Material Patch sample's Materials/MaterialPatchTerrain.mat (Package Manager > Terrain Material > Samples; CC0 textures Rock030, Grass004 and Ground080 for the Mountain, Plains and Desert biomes, tiling and tints set), or create a material with the Custom/ProceduralTerrain shader and give those biomes (Biomes tab) albedo, normal and height textures. Set it as the Instanced Material of the Linear Quad Tree Manager. For the full Terrain Worldgen world set Snow Temperature (Settings tab, Snow) to -0.6; the sample's -0.84 suits its smaller patch.",
                        "Under Window > Rendering > Lighting > Environment, set Sun Source to your directional light: the terrain shadows follow it and are off without it. Optional: a new material with the Custom/HazeSky shader, its values left as they are, set as the Skybox Material there, with Fog turned on (the demo world uses Exponential Squared, density 0.0002, colour (0.66, 0.74, 0.8)) and the camera's Background Type set to Skybox. The terrain's distance haze and the HazeSky sky take their colour from the fog; the Atmosphere section on the material's Settings tab edits both, so the sky material needs no values of its own.",
                    },
                    After = "The Material Patch sample draws a baked copy of the Terrain Worldgen demo patch with a ready material (Materials/MaterialPatchTerrain.mat) and needs only Terrain Quadtree.",
                },
            },
            DemoScenePath = DemoScenePath,
            PackageName = PackageName,
            SampleName = SampleName,
            ReadmeUrl = ReadmeUrl,
            PendingKey = PendingKey,
        };
    }
}
