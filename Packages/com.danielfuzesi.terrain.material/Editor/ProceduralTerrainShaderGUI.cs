namespace DanielFuzesi.Terrain.Material.Editor
{
    using System.Collections.Generic;
    using UnityEditor;
    using UnityEngine;
    using UnityEngine.Rendering;
    using DanielFuzesi.Terrain.Quadtree;

    // Inspector for Custom/ProceduralTerrain, laid out like the Terrain Noise Editor: one card per biome on
    // the Biomes tab and the shared settings on the Settings tab. Biomes are discovered from "_<Biome>Tex"
    // properties and any property this class does not know about is still shown (in its biome's Other
    // section, or under Advanced), so adding a shader property never requires touching this file.
    public class ProceduralTerrainShaderGUI : ShaderGUI
    {
        const string StateKey = "ProceduralTerrainShaderGUI.";

        // Properties with a hand-made control. Everything else falls through to Other / Advanced.
        static readonly string[] BiomeSuffixes =
        {
            "Tex", "Tint", "Normal", "BumpScale", "Height", "HeightScale", "Smoothness", "Metallic", "RockSlope",
            "VariationScale", "VariationOffset", "VariationRotation", "VariationBlend"
        };
        static readonly HashSet<string> GlobalNames = new()
        {
            "_DebugMode", "_USE_PARALLAX_MAPPING", "_ParallaxFadeStart", "_ParallaxFadeEnd", "_TextureWorldSize",
            "_USE_TRIPLANAR_MAPPING", "_TriplanarBlendOffset", "_TriplanarBlendExponent",
            "_SlopeRockStart", "_SlopeRockEnd", "_BlendDepth", "_BlendHeightStrength", "_TilingVariationCells",
            "_MacroVariationStrength", "_SnowTemperature", "_SnowBlend", "_SnowMaxSlope", "_SnowColor",
            "_SnowSunAzimuth", "_SnowSunExposure", "_SnowGullyFill", "_GullySoilBias", "_SedimentColor", "_SedimentStrength",
            "_TerrainShadowStrength", "_TerrainShadowSoftness", "_LightWrap", "_ShadeColor", "_GullyOcclusion",
            "_HorizonFadeStart", "_SunHazeColor", "_SunHazePower"
        };

        // _DebugMode KeywordEnum entries, in order.
        static readonly string[] DebugKeywords = { "_DEBUGMODE_OFF", "_DEBUGMODE_WHITE", "_DEBUGMODE_NORMAL", "_DEBUGMODE_EROSION" };
        const int ErosionDebugMode = 3;

        static GUIContent L(string text, string tooltip) => new(text, tooltip);

        static readonly GUIContent[] Tabs =
        {
            L("Biomes", "The textures and look of each biome's ground material."),
            L("Settings", "Settings shared by every biome: texture size, snow, erosion surface, atmosphere, borders between biomes, repetition, parallax and debug views.")
        };
        static readonly GUIContent ExpandAll = L("Expand All", "Open every biome.");
        static readonly GUIContent CollapseAll = L("Collapse All", "Close every biome.");
        static readonly GUIContent TurnOff = L("Turn Off", "Switch the debug view off and show the biome textures again.");

        // Biome card
        static readonly GUIContent Header = L("", "Click to open or close this biome.");
        static readonly GUIContent Albedo = L("Albedo", "The colour texture. The swatch beside it is a tint multiplied over the texture: mid grey leaves it darker, white shows it unchanged.");
        static readonly GUIContent Normal = L("Normal", "Normal map: fakes small bumps and grooves in the lighting without adding geometry.");
        static readonly GUIContent NormalStrength = L("Normal Strength", "How pronounced the bumps of the normal map are. 0 is flat, 1 is the map as authored, 2 exaggerates it.");
        static readonly GUIContent Height = L("Height", "Height map (white = high). Used for parallax depth and to decide which material wins on the border between two biomes.");
        static readonly GUIContent Depth = L("Depth", "How deep parallax makes this material look. 0 turns parallax off for this biome. Has no effect while Parallax is disabled on the Settings tab.");
        static readonly GUIContent TileSize = L("Tile Size (m)", "How many metres of ground one copy of the texture covers. This is Texture Size / Tiling; edit whichever is easier. Setting it makes the tiling the same on both axes.");
        static readonly GUIContent Tiling = L("Tiling", "How many times the texture repeats across one Texture Size (Settings tab). Higher values give smaller, more detailed tiles.");
        static readonly GUIContent Offset = L("Offset", "Slides the texture across the ground, in tiles.");
        static readonly GUIContent Smoothness = L("Smoothness", "How shiny the surface is. 0 is rough and matte (dry rock, sand), 1 is mirror-like (wet, polished).");
        static readonly GUIContent Metallic = L("Metallic", "How metal-like the surface is. Leave at 0 for natural ground.");
        static readonly GUIContent RockSlopeOffset = L("Rock Slope Offset (°)", "Degrees added to the Rock Slope angles (Settings tab) where this biome is. Sand stands at up to about 34°, so a desert with +12 keeps its dune slip faces sandy while real cliffs still turn to rock. Negative values bring rock out on gentler slopes.");
        static readonly GUIContent PatchSize = L("Patch Size (m)", "Rough size of the patches that each get their own random shift and rotation. Smaller patches hide repetition better but look busier.");
        static readonly GUIContent Shift = L("Shift", "How far each patch slides the texture, in tiles. 0 keeps every patch aligned, 1 allows any position.");
        static readonly GUIContent MaxRotation = L("Max Rotation (°)", "How far each patch may turn the texture, either way. 180 allows any orientation; use a small angle for textures with a clear direction, such as dunes or strata.");
        static readonly GUIContent PatchEdge = L("Edge Softness", "Width of the cross-fade between two patches. Wider is softer, but more pixels need a second texture sample, which costs performance.");

        // Settings tab
        static readonly GUIContent TextureSize = L("Texture Size (m)", "Metres of ground covered by one texture tile when a biome's Tiling is 1. Changing it rescales every biome's textures and repetition patches together.");
        static readonly GUIContent RockSlope = L("Rock Slope (°)", "Steep ground shows the Mountain (rock) material whatever the biome. The rock starts to appear at the first angle and fully replaces the biome's own material at the second. Bring them closer for a sharper edge.");
        static readonly GUIContent TriplanarEnable = L("Triplanar", "Projects the textures from the side as well as from above, so they do not stretch down cliffs. Off shows the plain top-down projection, for comparison. Flat ground costs the same either way; steep ground takes one or two extra albedo and normal samples per pixel.");
        static readonly GUIContent TriplanarOffset = L("Blend Offset", "How steep the ground must be before the side projections appear. Higher values keep them to cliffs and narrow the blend between projections, which is also cheaper; 0 blends them in on every slope. Where two projections overlap, the one whose Height map stands highest wins; that seam's softness and height influence are Edge Softness and Height Influence under Biome Borders.");
        static readonly GUIContent TriplanarSharpness = L("Blend Sharpness", "How abruptly one projection takes over from another. 1 gives a wide zone where the Height maps pick the projection, higher values a tighter seam with less stretched texture in it.");
        static readonly GUIContent SnowTemperature = L("Snow Temperature", "Ground colder than this is covered in snow. Temperature is the terrain's final climate (-1 cold, 1 hot): it drops with height and towards the cold latitude bands, so the snow line follows both. Drag fully left (-1.5) to turn snow off.");
        static readonly GUIContent SnowBlend = L("Edge Softness", "Width of the snow line, in climate units. Small values give a sharp line, large values a long patchy fade.");
        static readonly GUIContent SnowMaxSlope = L("Max Slope (°)", "Snow does not settle on ground steeper than this; it fades out over the 10 degrees below it.");
        static readonly GUIContent SnowColor = L("Colour", "Colour laid over the ground where there is snow.");
        static readonly GUIContent SnowSunAzimuth = L("Sun Direction (°)", "Where the sun shines from over a day, as a compass bearing: 0 = +Z (north), 90 = +X (east), 180 = south, 270 = west. Slopes facing it melt first, slopes facing away keep their snow longest.");
        static readonly GUIContent SnowSunExposure = L("Sun Exposure", "How much the direction a slope faces moves its snow line, in climate units. 0 ignores the sun; 0.1 to 0.2 gives clearly snowier shaded faces.");
        static readonly GUIContent SnowGullyFill = L("Gully Fill", "How much colder erosion gullies count, in climate units, so snow lingers in them below the snow line, like filled couloirs. 0 turns it off.");
        static readonly GUIContent GullySoilBias = L("Gully Soil (°)", "Degrees taken off the slope at the bottom of erosion gullies before the Rock Slope test, so the drainage keeps the biome's soil and runs as lines of grass or sand through bare rock faces. Ridges and flat ground are unaffected. 0 turns it off.");
        static readonly GUIContent SedimentColor = L("Sediment Colour", "Colour multiplied over the ground at the bottom of erosion gullies, where washed-down sediment and moisture collect. White leaves it unchanged.");
        static readonly GUIContent SedimentStrength = L("Sediment Strength", "How strongly the Sediment Colour shows in gullies. 0 turns it off.");
        static readonly GUIContent ShowErosionMask = L("Show Mask", "Switch the debug view to the erosion mask: white on ridges and flat ground, black at the bottom of gullies, mid grey where a biome has no erosion. Click again to switch it off.");
        static readonly GUIContent FogEnable = L("Enable", "Scene fog (Lighting settings). It is the terrain's atmospheric perspective: distant ridges fade into the haze, which sells the scale of the world. Applies to every object in the scene, not only the terrain.");
        static readonly GUIContent FogModeLabel = L("Mode", "Exponential Squared keeps nearby ground clear and fades distant terrain quickly; Exponential fades more evenly; Linear fades between two distances.");
        static readonly GUIContent FogColor = L("Colour", "Colour of the haze. Match it to the sky near the horizon so far terrain melts into the sky.");
        static readonly GUIContent FogDensity = L("Density", "How thick the haze is. For a world kilometres across keep it small: 0.0002 to 0.0006 with Exponential Squared.");
        static readonly GUIContent FogRange = L("Distance (m)", "Linear fog starts at the first distance from the camera and is full at the second.");
        static readonly GUIContent ShadowStrength = L("Terrain Shadow", "How dark the shadow a hill casts on the ground behind it is. 0 turns terrain shadows off in the material; 1 blocks the sun completely, leaving only the Shade Colour and ambient light. How far shadows reach is set by the height source (Shadow Reach on Terrain Worldgen's Quadtree Worldgen Source).");
        static readonly GUIContent ShadowSoftness = L("Shadow Softness", "Width of the edge of terrain shadows. Low values give a crisp line, high values a long gradual falloff like a hazy day. At a very low sun, high values also dim open ground.");
        static readonly GUIContent LightWrap = L("Light Wrap", "Lets sunlight creep past the edge where a surface turns away from the sun, so sharp crests and dune edges end in a gradient instead of a hard line. 0 is physically plain; 0.2 to 0.4 looks soft and natural.");
        static readonly GUIContent ShadeColor = L("Shade Colour", "Fill light on every surface the sun does not reach: back faces, terrain shadows and object shadows. It tints the ground's own colour. A cool blue against a warm sun gives the classic cinematic contrast; brighter values lift the shadows.");
        static readonly GUIContent GullyOcclusion = L("Gully Occlusion", "How much darker the bottom of erosion gullies is under ambient light. It makes the relief read from a distance. 0 turns it off.");
        static readonly GUIContent RebakeShadows = L("Rebake Shadows", "Terrain shadows remember the compass direction of the sun from when the terrain was generated; its height in the sky is live. After turning the sun, click to regenerate the terrain with the new direction. Play mode only.");
        static readonly GUIContent AmbientSky = L("Ambient Sky", "Light arriving from above on every object in the scene. This is what keeps shaded ground from going black.");
        static readonly GUIContent AmbientEquator = L("Ambient Horizon", "Ambient light arriving from the sides.");
        static readonly GUIContent AmbientGround = L("Ambient Ground", "Ambient light bounced up from the ground, seen on undersides and steep faces.");
        static readonly GUIContent ViewDistance = L("View Distance (m)", "Terrain has completely faded into the haze at this distance, so its far edge and the ground that appears when the terrain recentres are never seen. It is the distance the terrain always reaches around the camera, worked out from Quad Tree Size and Recenter LOD on the terrain manager; change those to change it, then click Match. If a camera's far plane is nearer, the fade ends there instead.");
        static readonly GUIContent MatchView = L("Match Cameras & Fog", "Set the far plane of every camera in the scene to the View Distance and the fog thickness so the haze is nearly full there.");
        static readonly GUIContent HorizonFade = L("Fade Start", "Where the final fade into the haze begins, as a fraction of the View Distance. Lower is a longer, gentler fade; higher keeps distant terrain clearer but fades it faster.");
        static readonly GUIContent SunHazeColor = L("Sun Glow", "Colour added to the haze when looking towards the sun, on the terrain and in the sky alike. Black turns it off; raise the intensity for a stronger sunset glow.");
        static readonly GUIContent SunHazePower = L("Sun Glow Tightness", "How tightly the glow hugs the sun. Low values wash half the sky, high values keep a small halo.");
        static readonly GUIContent SkyZenith = L("Sky Colour", "Colour of the sky overhead. Towards the horizon it blends into the haze (the fog colour plus the sun glow).");
        static readonly GUIContent SkyHazeHeight = L("Haze Height", "How high above the horizon the haze reaches into the sky. Higher hides distant mountains more completely.");
        static readonly GUIContent SkySunSize = L("Sun Size", "Size of the sun's disk in the sky.");
        static readonly GUIContent SkySunBrightness = L("Sun Brightness", "Brightness of the sun's disk, as a multiple of the sun light's colour.");
        static readonly GUIContent BorderSoftness = L("Edge Softness", "Width of the soft edge left where two biome materials meet. Low values give a crisp border, high values a gradual fade.");
        static readonly GUIContent HeightInfluence = L("Height Influence", "How much each material's Height map breaks up the border: the material that stands higher wins, so sand settles between rocks instead of fading over them. 0 gives a plain fade.");
        static readonly GUIContent Variety = L("Variety", "How many different shifts and rotations are used to hide texture repetition. 0 turns the feature off for every biome (cheapest); higher values repeat less often.");
        static readonly GUIContent Brightness = L("Brightness Variation", "Strength of the large, soft light and dark patches laid over the ground to break up uniform areas. 0 turns them off.");
        static readonly GUIContent ParallaxEnable = L("Enable", "Parallax makes flat ground look like it has real depth by shifting the texture with the view angle. It is the most expensive part of the material: up to 32 extra height samples per pixel near the camera.");
        static readonly GUIContent ParallaxFade = L("Fade Distance (m)", "Parallax starts fading out at the first distance from the camera and is gone at the second. Shorter distances are cheaper.");
        static readonly GUIContent DebugView = L("View", "Off: the normal material. White: plain white terrain, to judge lighting and shape. Normal: shows the terrain's surface direction as colour. Erosion: the erosion mask, white on ridges and black at the bottom of gullies.");

        MaterialEditor editor;
        MaterialProperty[] props;
        MaterialProperty worldSize, variety, parallax;
        readonly List<string> biomes = new();

        static GUIStyle sectionStyle;
        static GUIStyle summaryStyle;
        static GUIStyle bannerStyle;
        static GUIContent debugBanner;

        bool VarietyOff => variety != null && !variety.hasMixedValue && variety.floatValue <= 0f;
        bool ParallaxOff => parallax != null && !parallax.hasMixedValue && parallax.intValue == 0;

        public override void OnGUI(MaterialEditor materialEditor, MaterialProperty[] properties)
        {
            // Styles are created on first use: EditorStyles is not available before OnGUI.
            sectionStyle ??= new GUIStyle(EditorStyles.foldout) { fontStyle = FontStyle.Bold };
            summaryStyle ??= new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleRight };
            bannerStyle ??= new GUIStyle(EditorStyles.wordWrappedMiniLabel) { alignment = TextAnchor.MiddleLeft };
            debugBanner ??= new GUIContent(" A debug view is active: biome textures are not shown.",
                EditorGUIUtility.IconContent("console.warnicon.sml").image);

            editor = materialEditor;
            props = properties;
            worldSize = Find("_TextureWorldSize");
            variety = Find("_TilingVariationCells");
            parallax = Find("_USE_PARALLAX_MAPPING");

            biomes.Clear();
            foreach (var p in props)
                if (p.propertyType == ShaderPropertyType.Texture && p.name.Length > 4 && p.name.EndsWith("Tex"))
                    biomes.Add(p.name.Substring(1, p.name.Length - 4));

            DrawDebugBanner();

            int tab = SessionState.GetInt(StateKey + "Tab", 0);
            int selected = GUILayout.Toolbar(tab, Tabs);
            if (selected != tab) SessionState.SetInt(StateKey + "Tab", selected);
            EditorGUILayout.Space(2);

            if (selected == 0) DrawBiomes();
            else DrawSettings();
        }

        // Shown on both tabs so a forgotten debug view is never a mystery.
        void DrawDebugBanner()
        {
            var mode = Find("_DebugMode");
            if (mode == null || mode.hasMixedValue || mode.floatValue == 0f) return;

            EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
            GUILayout.Label(debugBanner, bannerStyle);
            if (GUILayout.Button(TurnOff, GUILayout.Width(70))) SetDebugMode(mode, 0);
            EditorGUILayout.EndHorizontal();
        }

        // The KeywordEnum drawer only updates keywords when its own popup changes.
        static void SetDebugMode(MaterialProperty mode, int index)
        {
            mode.floatValue = index;
            foreach (Material material in mode.targets)
            {
                foreach (string keyword in material.shaderKeywords)
                    if (keyword.StartsWith("_DEBUGMODE_")) material.DisableKeyword(keyword);
                material.EnableKeyword(DebugKeywords[index]);
            }
        }

        void DrawBiomes()
        {
            EditorGUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(ExpandAll, EditorStyles.miniButtonLeft, GUILayout.Width(84))) SetCards(true);
            if (GUILayout.Button(CollapseAll, EditorStyles.miniButtonRight, GUILayout.Width(84))) SetCards(false);
            EditorGUILayout.EndHorizontal();

            foreach (string biome in biomes) DrawBiome(biome);

            if (biomes.Count == 0)
                EditorGUILayout.HelpBox("This shader has no biome textures (properties named _<Biome>Tex).", MessageType.Info);
        }

        void SetCards(bool open)
        {
            foreach (string biome in biomes) SessionState.SetBool(StateKey + "Biome." + biome, open);
        }

        void DrawBiome(string biome)
        {
            string prefix = "_" + biome;
            var albedo = Find(prefix + "Tex");
            var tint = Find(prefix + "Tint");
            var heightScale = Find(prefix + "HeightScale");

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            if (DrawBiomeHeader(biome, albedo, tint, heightScale))
            {
                EditorGUI.indentLevel++;

                if (Section("Textures", "Textures", "The maps that make up this biome's ground and how large they appear."))
                {
                    editor.TexturePropertySingleLine(Albedo, albedo, tint);
                    var normal = Find(prefix + "Normal");
                    if (normal != null)
                    {
                        editor.TexturePropertySingleLine(Normal, normal);
                        Draw(Find(prefix + "BumpScale"), NormalStrength);
                    }
                    var height = Find(prefix + "Height");
                    if (height != null)
                    {
                        editor.TexturePropertySingleLine(Height, height);
                        Draw(heightScale, Depth);
                    }
                    EditorGUILayout.Space(2);
                    DrawTiling(albedo);
                }

                if (Section("Surface", "Surface", "How this biome's ground reflects light, and how steep it gets before rock shows."))
                {
                    Draw(Find(prefix + "Smoothness"), Smoothness);
                    Draw(Find(prefix + "Metallic"), Metallic);
                    Draw(Find(prefix + "RockSlope"), RockSlopeOffset);
                }

                var patchScale = Find(prefix + "VariationScale");
                if (patchScale != null &&
                    Section("Repetition", "Repetition", "Hides the visible repeating of this biome's texture by shifting and rotating it differently in each patch of ground.", false))
                {
                    if (VarietyOff)
                        EditorGUILayout.HelpBox("Off for every biome: Variety is 0 on the Settings tab.", MessageType.None);
                    using (new EditorGUI.DisabledScope(VarietyOff))
                    {
                        DrawPatchSize(patchScale);
                        Draw(Find(prefix + "VariationOffset"), Shift);
                        DrawRotation(Find(prefix + "VariationRotation"));
                        Draw(Find(prefix + "VariationBlend"), PatchEdge);
                    }
                }

                DrawUnknown(biome);
                EditorGUI.indentLevel--;
            }
            EditorGUILayout.EndVertical();
        }

        // Foldout, tinted thumbnail, name and a one-line summary so closed cards can still be scanned.
        bool DrawBiomeHeader(string biome, MaterialProperty albedo, MaterialProperty tint, MaterialProperty heightScale)
        {
            string key = StateKey + "Biome." + biome;
            bool open = SessionState.GetBool(key, false);

            Rect row = EditorGUILayout.GetControlRect();
            Rect arrowRect = new(row.x, row.y, 14, row.height);
            Rect thumbRect = new(row.x + 16, row.y + 1, row.height - 2, row.height - 2);
            Rect labelRect = new(thumbRect.xMax + 6, row.y, row.xMax - thumbRect.xMax - 6, row.height);

            bool now = EditorGUI.Foldout(arrowRect, open, GUIContent.none);

            if (Event.current.type == EventType.Repaint)
            {
                Texture texture = albedo.textureValue;
                Color color = tint != null ? tint.colorValue : Color.white;
                color.a = 1f;
                if (texture != null) GUI.DrawTexture(thumbRect, texture, ScaleMode.ScaleAndCrop, false, 0f, color, 0f, 2f);
                else EditorGUI.DrawRect(thumbRect, Color.gray);
            }

            Header.text = biome;
            EditorGUI.LabelField(labelRect, Header, EditorStyles.boldLabel);

            string summary = Summarize(albedo, heightScale);
            // Dropped rather than overlapped when the inspector is narrow.
            if (EditorStyles.boldLabel.CalcSize(Header).x + summaryStyle.CalcSize(new GUIContent(summary)).x + 8f < labelRect.width)
                GUI.Label(labelRect, summary, summaryStyle);

            Event click = Event.current;
            if (click.type == EventType.MouseDown && click.button == 0 && row.Contains(click.mousePosition))
            {
                now = !now;
                click.Use();
            }

            if (now != open) SessionState.SetBool(key, now);
            return now;
        }

        string Summarize(MaterialProperty albedo, MaterialProperty heightScale)
        {
            if (albedo.textureValue == null) return "no texture";

            string summary = "";
            float tiling = albedo.textureScaleAndOffset.x;
            if (worldSize != null && tiling > 0f) summary = (worldSize.floatValue / tiling).ToString("0.#") + " m tiles";
            if (!ParallaxOff && heightScale != null && heightScale.floatValue > 0f) summary += "   parallax";
            return summary;
        }

        // Tile size in metres next to the raw tiling, like Feature Size next to Frequency in the noise editor.
        void DrawTiling(MaterialProperty albedo)
        {
            Vector4 st = albedo.textureScaleAndOffset;
            EditorGUI.showMixedValue = albedo.hasMixedValue;
            EditorGUI.BeginChangeCheck();

            if (worldSize != null)
            {
                EditorGUI.BeginChangeCheck();
                float size = EditorGUILayout.FloatField(TileSize, st.x > 0f ? worldSize.floatValue / st.x : 0f);
                if (EditorGUI.EndChangeCheck() && size > 0f) st.x = st.y = worldSize.floatValue / size;
            }
            Vector2 tiling = EditorGUILayout.Vector2Field(Tiling, new Vector2(st.x, st.y));
            Vector2 offset = EditorGUILayout.Vector2Field(Offset, new Vector2(st.z, st.w));

            if (EditorGUI.EndChangeCheck())
                albedo.textureScaleAndOffset = new Vector4(tiling.x, tiling.y, offset.x, offset.y);
            EditorGUI.showMixedValue = false;
        }

        // The shader stores a noise frequency per Texture Size; metres are easier to picture.
        void DrawPatchSize(MaterialProperty scale)
        {
            if (worldSize == null)
            {
                Draw(scale, PatchSize);
                return;
            }

            EditorGUI.showMixedValue = scale.hasMixedValue;
            EditorGUI.BeginChangeCheck();
            float size = EditorGUILayout.FloatField(PatchSize, scale.floatValue > 0f ? worldSize.floatValue / scale.floatValue : 0f);
            if (EditorGUI.EndChangeCheck() && size > 0f) scale.floatValue = worldSize.floatValue / size;
            EditorGUI.showMixedValue = false;
        }

        // Stored as 0..1 of a half turn, shown in degrees.
        void DrawRotation(MaterialProperty rotation)
        {
            if (rotation == null) return;

            EditorGUI.showMixedValue = rotation.hasMixedValue;
            EditorGUI.BeginChangeCheck();
            float degrees = EditorGUILayout.Slider(MaxRotation, rotation.floatValue * 180f, 0f, 180f);
            if (EditorGUI.EndChangeCheck()) rotation.floatValue = degrees / 180f;
            EditorGUI.showMixedValue = false;
        }

        // Properties of this biome that were added to the shader after this inspector was written.
        void DrawUnknown(string biome)
        {
            bool any = false, open = false;
            foreach (var p in props)
            {
                if (!BelongsTo(p.name, biome) || IsKnownBiomeProperty(p.name, biome) || Hidden(p)) continue;
                if (!any)
                {
                    any = true;
                    open = Section("Other", "Other", "Properties of this biome that have no dedicated control yet.");
                }
                if (open) editor.ShaderProperty(p, p.displayName);
            }
        }

        void DrawSettings()
        {
            if (Section("Texturing", "Texturing", "How large textures appear on the ground and where rock takes over."))
            {
                EditorGUI.indentLevel++;
                Draw(worldSize, TextureSize);
                RangeField(RockSlope, Find("_SlopeRockStart"), Find("_SlopeRockEnd"), 0f, 90f, true);
                var triplanar = Find("_USE_TRIPLANAR_MAPPING");
                Draw(triplanar, TriplanarEnable);
                using (new EditorGUI.DisabledScope(triplanar != null && !triplanar.hasMixedValue && triplanar.intValue == 0))
                {
                    Draw(Find("_TriplanarBlendOffset"), TriplanarOffset);
                    Draw(Find("_TriplanarBlendExponent"), TriplanarSharpness);
                }
                EditorGUI.indentLevel--;
            }

            if (Section("Snow", "Snow", "Snow laid over cold ground. It reads the climate the terrain was made from, so it needs no height of its own."))
            {
                EditorGUI.indentLevel++;
                var snowTemperature = Find("_SnowTemperature");
                Draw(snowTemperature, SnowTemperature);
                using (new EditorGUI.DisabledScope(snowTemperature != null && !snowTemperature.hasMixedValue && snowTemperature.floatValue <= -1.5f))
                {
                    Draw(Find("_SnowBlend"), SnowBlend);
                    Draw(Find("_SnowMaxSlope"), SnowMaxSlope);
                    Draw(Find("_SnowColor"), SnowColor);
                    var exposure = Find("_SnowSunExposure");
                    Draw(exposure, SnowSunExposure);
                    using (new EditorGUI.DisabledScope(exposure != null && !exposure.hasMixedValue && exposure.floatValue <= 0f))
                        Draw(Find("_SnowSunAzimuth"), SnowSunAzimuth);
                    Draw(Find("_SnowGullyFill"), SnowGullyFill);
                }
                EditorGUI.indentLevel--;
            }

            if (Section("Erosion", "Erosion Surface", "How the ground reacts to the erosion carved into the terrain: gullies keep their soil through rock faces and collect darker sediment. Erosion strength itself is set per biome in the Terrain Noise Editor."))
            {
                EditorGUI.indentLevel++;
                Draw(Find("_GullySoilBias"), GullySoilBias);
                Draw(Find("_SedimentColor"), SedimentColor);
                Draw(Find("_SedimentStrength"), SedimentStrength);
                var mode = Find("_DebugMode");
                if (mode != null)
                {
                    EditorGUILayout.BeginHorizontal();
                    GUILayout.FlexibleSpace();
                    bool showing = !mode.hasMixedValue && Mathf.RoundToInt(mode.floatValue) == ErosionDebugMode;
                    if (GUILayout.Toggle(showing, ShowErosionMask, EditorStyles.miniButton, GUILayout.Width(84)) != showing)
                        SetDebugMode(mode, showing ? 0 : ErosionDebugMode);
                    EditorGUILayout.EndHorizontal();
                }
                EditorGUI.indentLevel--;
            }

            if (Section("Lighting", "Lighting", "How sunlight and shade fall on the ground. The sun itself (colour, intensity, direction) is the scene's directional light."))
            {
                EditorGUI.indentLevel++;
                var strength = Find("_TerrainShadowStrength");
                Draw(strength, ShadowStrength);
                using (new EditorGUI.DisabledScope(strength != null && !strength.hasMixedValue && strength.floatValue <= 0f))
                    Draw(Find("_TerrainShadowSoftness"), ShadowSoftness);
                Draw(Find("_LightWrap"), LightWrap);
                Draw(Find("_ShadeColor"), ShadeColor);
                Draw(Find("_GullyOcclusion"), GullyOcclusion);
                EditorGUILayout.BeginHorizontal();
                GUILayout.FlexibleSpace();
                using (new EditorGUI.DisabledScope(!Application.isPlaying || LinearQuadTreeManager.Instance == null))
                    if (GUILayout.Button(RebakeShadows, EditorStyles.miniButton, GUILayout.Width(110)))
                        LinearQuadTreeManager.Instance.RegenerateTerrain();
                EditorGUILayout.EndHorizontal();
                EditorGUI.indentLevel--;
            }

            if (Section("Atmosphere", "Atmosphere", "Ambient light, distance haze and sky. Ambient and fog are the scene's Lighting settings and the sky is the scene's skybox material, shown here so they can be tuned with the terrain. Changes made in Play mode are lost when it stops."))
            {
                EditorGUI.indentLevel++;
                DrawAmbient();
                EditorGUILayout.Space(2);
                DrawFog();
                DrawViewDistance();
                EditorGUILayout.Space(2);
                DrawSky();
                EditorGUI.indentLevel--;
            }

            if (Section("Borders", "Biome Borders", "How two biome materials meet. Only the look changes: terrain height and collision are not affected."))
            {
                EditorGUI.indentLevel++;
                Draw(Find("_BlendDepth"), BorderSoftness);
                var influence = Find("_BlendHeightStrength");
                Draw(influence, HeightInfluence);
                if (influence != null && influence.floatValue > 0f)
                {
                    string missing = MissingHeightMaps();
                    if (missing != null)
                        EditorGUILayout.HelpBox("No Height map on " + missing + ", so its borders are a plain fade.", MessageType.Info);
                }
                EditorGUI.indentLevel--;
            }

            if (Section("SharedRepetition", "Repetition", "Hides the visible repeating of tiled textures. Each biome has its own patch settings on the Biomes tab."))
            {
                EditorGUI.indentLevel++;
                Draw(variety, Variety);
                Draw(Find("_MacroVariationStrength"), Brightness);
                if (VarietyOff)
                    EditorGUILayout.HelpBox("Variety is 0: textures tile plainly and each biome's Repetition settings have no effect.", MessageType.None);
                EditorGUI.indentLevel--;
            }

            if (Section("Parallax", "Parallax", "Fake depth from each biome's Height map. Looks best on rocky ground near the camera and is the most expensive option here."))
            {
                EditorGUI.indentLevel++;
                Draw(parallax, ParallaxEnable);
                using (new EditorGUI.DisabledScope(ParallaxOff))
                    RangeField(ParallaxFade, Find("_ParallaxFadeStart"), Find("_ParallaxFadeEnd"), 0f, 1000f, false);
                if (!ParallaxOff && !AnyDepth())
                    EditorGUILayout.HelpBox("Nothing to show yet: raise Depth under a biome's Height map on the Biomes tab.", MessageType.Info);
                EditorGUI.indentLevel--;
            }

            if (Section("Debug", "Debug", "Views for checking the terrain without its textures."))
            {
                EditorGUI.indentLevel++;
                Draw(Find("_DebugMode"), DebugView);
                EditorGUI.indentLevel--;
            }

            if (Section("Advanced", "Advanced", "Render order and any property without a dedicated control.", false))
            {
                EditorGUI.indentLevel++;
                foreach (var p in props)
                {
                    if (GlobalNames.Contains(p.name) || Hidden(p) || BelongsToAnyBiome(p.name)) continue;
                    editor.ShaderProperty(p, p.displayName);
                }
                editor.RenderQueueField();
                EditorGUI.indentLevel--;
            }
        }

        // RenderSettings belong to the open scene, so edits mark it dirty instead of the material.
        static void DrawFog()
        {
            EditorGUI.BeginChangeCheck();
            bool fog = EditorGUILayout.Toggle(FogEnable, RenderSettings.fog);
            FogMode mode = RenderSettings.fogMode;
            Color color = RenderSettings.fogColor;
            float density = RenderSettings.fogDensity;
            float start = RenderSettings.fogStartDistance, end = RenderSettings.fogEndDistance;
            using (new EditorGUI.DisabledScope(!fog))
            {
                mode = (FogMode)EditorGUILayout.EnumPopup(FogModeLabel, mode);
                color = EditorGUILayout.ColorField(FogColor, color);
                Rect rect = EditorGUI.PrefixLabel(EditorGUILayout.GetControlRect(), mode == FogMode.Linear ? FogRange : FogDensity);
                int indent = EditorGUI.indentLevel;
                EditorGUI.indentLevel = 0;
                if (mode == FogMode.Linear)
                {
                    float half = (rect.width - 4) * 0.5f;
                    start = EditorGUI.FloatField(new Rect(rect.x, rect.y, half, rect.height), start);
                    end = EditorGUI.FloatField(new Rect(rect.x + half + 4, rect.y, half, rect.height), end);
                }
                else
                {
                    // Logarithmic slider: useful densities span four orders of magnitude.
                    const float fieldWidth = 64f;
                    Rect sliderRect = new(rect.x, rect.y, rect.width - fieldWidth - 4, rect.height);
                    Rect fieldRect = new(rect.xMax - fieldWidth, rect.y, fieldWidth, rect.height);
                    EditorGUI.BeginChangeCheck();
                    float log = GUI.HorizontalSlider(sliderRect, Mathf.Log10(Mathf.Max(density, 1e-5f)), -5f, -1f);
                    if (EditorGUI.EndChangeCheck()) density = Mathf.Pow(10f, log);
                    density = Mathf.Max(0f, EditorGUI.FloatField(fieldRect, density));
                }
                EditorGUI.indentLevel = indent;
            }
            if (!EditorGUI.EndChangeCheck()) return;

            RenderSettings.fog = fog;
            RenderSettings.fogMode = mode;
            RenderSettings.fogColor = color;
            RenderSettings.fogDensity = density;
            RenderSettings.fogStartDistance = Mathf.Max(0f, start);
            RenderSettings.fogEndDistance = Mathf.Max(start, end);
            MarkSceneDirty();
        }

        static void MarkSceneDirty()
        {
            if (!Application.isPlaying)
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        }

        // Gradient ambient: three authored colours, so shade never depends on a baked sky probe.
        static void DrawAmbient()
        {
            EditorGUI.BeginChangeCheck();
            Color sky = EditorGUILayout.ColorField(AmbientSky, RenderSettings.ambientSkyColor, true, false, true);
            Color equator = EditorGUILayout.ColorField(AmbientEquator, RenderSettings.ambientEquatorColor, true, false, true);
            Color ground = EditorGUILayout.ColorField(AmbientGround, RenderSettings.ambientGroundColor, true, false, true);
            if (!EditorGUI.EndChangeCheck()) return;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = sky;
            RenderSettings.ambientEquatorColor = equator;
            RenderSettings.ambientGroundColor = ground;
            MarkSceneDirty();
        }

        void DrawViewDistance()
        {
            Draw(Find("_HorizonFadeStart"), HorizonFade);
            var manager = Object.FindFirstObjectByType<LinearQuadTreeManager>();
            if (manager == null) return;

            // Read-only: it follows the quadtree's size and recentre LOD on the terrain manager.
            float metres = Mathf.Max(1f, manager.CoveredDistance);
            using (new EditorGUI.DisabledScope(true))
                EditorGUILayout.FloatField(ViewDistance, metres);
            var cameras = Object.FindObjectsByType<Camera>(FindObjectsSortMode.None);
            float nearest = float.MaxValue;
            foreach (var camera in cameras) nearest = Mathf.Min(nearest, camera.farClipPlane);
            if (nearest < metres - 0.5f)
                EditorGUILayout.HelpBox($"A camera's far plane is {nearest:0} m, so terrain fades out there instead of at {metres:0} m.", MessageType.Info);

            EditorGUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            bool match = GUILayout.Button(MatchView, EditorStyles.miniButton, GUILayout.Width(140));
            EditorGUILayout.EndHorizontal();
            if (!match) return;

            foreach (var camera in cameras)
            {
                Undo.RecordObject(camera, "Match View Distance");
                camera.farClipPlane = metres;
            }
            // Haze about 98 % at the view distance: exp(-(2)^2) for Exponential Squared, exp(-3.9) for Exponential.
            RenderSettings.fogDensity = (RenderSettings.fogMode == FogMode.Exponential ? 3.9f : 2f) / metres;
            RenderSettings.fogEndDistance = metres;
            MarkSceneDirty();
        }

        // The sun glow lives on the terrain material and is copied to the sky, which shares haze_color.
        void DrawSky()
        {
            var hazeColor = Find("_SunHazeColor");
            var hazePower = Find("_SunHazePower");
            Draw(hazeColor, SunHazeColor);
            Draw(hazePower, SunHazePower);

            Material sky = RenderSettings.skybox;
            if (sky == null || !sky.HasProperty("_ZenithColor"))
            {
                EditorGUILayout.HelpBox("The scene's skybox does not use Custom/HazeSky, so the sky will not match the haze at the horizon.", MessageType.Info);
                return;
            }

            EditorGUI.BeginChangeCheck();
            Color zenith = EditorGUILayout.ColorField(SkyZenith, sky.GetColor("_ZenithColor"));
            float height = EditorGUILayout.Slider(SkyHazeHeight, sky.GetFloat("_HazeHeight"), 0.02f, 1f);
            float sunSize = EditorGUILayout.Slider(SkySunSize, sky.GetFloat("_SunSize"), 0.005f, 0.2f);
            float sunBrightness = EditorGUILayout.Slider(SkySunBrightness, sky.GetFloat("_SunBrightness"), 0f, 32f);
            bool edited = EditorGUI.EndChangeCheck();

            bool hazeKnown = hazeColor != null && hazePower != null && !hazeColor.hasMixedValue && !hazePower.hasMixedValue;
            bool drifted = hazeKnown && (sky.GetColor("_SunHazeColor") != hazeColor.colorValue || sky.GetFloat("_SunHazePower") != hazePower.floatValue);
            if (!edited && !drifted) return;

            Undo.RecordObject(sky, "Sky");
            sky.SetColor("_ZenithColor", zenith);
            sky.SetFloat("_HazeHeight", height);
            sky.SetFloat("_SunSize", sunSize);
            sky.SetFloat("_SunBrightness", sunBrightness);
            if (hazeKnown)
            {
                sky.SetColor("_SunHazeColor", hazeColor.colorValue);
                sky.SetFloat("_SunHazePower", hazePower.floatValue);
            }
            EditorUtility.SetDirty(sky);
        }

        string MissingHeightMaps()
        {
            string missing = null;
            foreach (string biome in biomes)
            {
                var height = Find("_" + biome + "Height");
                if (height == null || height.textureValue != null) continue;
                missing = missing == null ? biome : missing + ", " + biome;
            }
            return missing;
        }

        bool AnyDepth()
        {
            foreach (string biome in biomes)
            {
                var depth = Find("_" + biome + "HeightScale");
                if (depth != null && (depth.hasMixedValue || depth.floatValue > 0f)) return true;
            }
            return false;
        }

        // Two number fields with a range slider between them. Fields may exceed max unless clampMax is set.
        static void RangeField(GUIContent label, MaterialProperty low, MaterialProperty high, float min, float max, bool clampMax)
        {
            if (low == null || high == null) return;

            Rect rect = EditorGUI.PrefixLabel(EditorGUILayout.GetControlRect(), label);
            int indent = EditorGUI.indentLevel;
            EditorGUI.indentLevel = 0;
            const float fieldWidth = 48f;
            Rect minRect = new(rect.x, rect.y, fieldWidth, rect.height);
            Rect maxRect = new(rect.xMax - fieldWidth, rect.y, fieldWidth, rect.height);
            Rect sliderRect = new(minRect.xMax + 4, rect.y, rect.width - 2 * fieldWidth - 8, rect.height);

            float a = low.floatValue, b = high.floatValue;
            EditorGUI.showMixedValue = low.hasMixedValue || high.hasMixedValue;
            EditorGUI.BeginChangeCheck();
            a = EditorGUI.FloatField(minRect, a);
            b = EditorGUI.FloatField(maxRect, b);
            if (sliderRect.width > 20) EditorGUI.MinMaxSlider(sliderRect, ref a, ref b, min, max);
            if (EditorGUI.EndChangeCheck())
            {
                a = Mathf.Max(a, min);
                if (clampMax)
                {
                    a = Mathf.Min(a, max);
                    b = Mathf.Min(b, max);
                }
                low.floatValue = a;
                high.floatValue = Mathf.Max(a, b);
            }
            EditorGUI.showMixedValue = false;
            EditorGUI.indentLevel = indent;
        }

        // A bold foldout whose open state is shared by all biome cards and survives script reloads.
        static bool Section(string key, string title, string tooltip, bool openByDefault = true)
        {
            key = StateKey + "Section." + key;
            bool open = SessionState.GetBool(key, openByDefault);
            bool now = EditorGUILayout.Foldout(open, L(title, tooltip), true, sectionStyle);
            if (now != open) SessionState.SetBool(key, now);
            return now;
        }

        MaterialProperty Find(string name) => FindProperty(name, props, false);

        void Draw(MaterialProperty p, GUIContent label)
        {
            if (p != null) editor.ShaderProperty(p, label);
        }

        static bool Hidden(MaterialProperty p) => (p.propertyFlags & ShaderPropertyFlags.HideInInspector) != 0;

        static bool BelongsTo(string name, string biome) =>
            name.Length > biome.Length && name[0] == '_' && string.CompareOrdinal(name, 1, biome, 0, biome.Length) == 0;

        bool BelongsToAnyBiome(string name)
        {
            foreach (string biome in biomes)
                if (BelongsTo(name, biome)) return true;
            return false;
        }

        static bool IsKnownBiomeProperty(string name, string biome)
        {
            foreach (string suffix in BiomeSuffixes)
                if (name.Length == biome.Length + 1 + suffix.Length && name.EndsWith(suffix, System.StringComparison.Ordinal)) return true;
            return false;
        }
    }
}
