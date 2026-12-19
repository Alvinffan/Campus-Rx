using UnityEngine;

namespace CampusRx.Editor.Art
{
    /// <summary>Post-processing / SSAO / shadow values applied by <see cref="RealisticLook"/>.</summary>
    [CreateAssetMenu(menuName = "Campus Rx/Art/Realistic Look Settings", fileName = "RealisticLook")]
    internal sealed class RealisticLookSettings : ScriptableObject
    {
        [Header("Colour")]
        public bool aces = true;
        [Tooltip("EV; ACES darkens mid-tones a little, so lift it slightly.")]
        public float postExposure = 0.4f;
        [Range(-100f, 100f)] public float contrast = 6f;
        [Range(-100f, 100f)] public float saturation = 6f;
        [Range(-100f, 100f)] public float temperature = 6f;
        [Range(-100f, 100f)] public float tint = 0f;
        [Tooltip("Shadows lean cool, highlights warm (subtle film look).")]
        public Color shadowTint = new Color(0f, 0.01f, 0.03f);
        public Color highlightTint = new Color(0.03f, 0.015f, -0.02f);

        [Header("Bloom / vignette")]
        public float bloomIntensity = 0.35f;
        public float bloomThreshold = 1.0f;
        [Range(0f, 1f)] public float bloomScatter = 0.7f;
        [Range(0f, 1f)] public float vignette = 0.2f;

        [Header("SSAO (PC renderer)")]
        public float aoIntensity = 0.75f;
        public float aoRadius = 0.6f;
        [Range(0f, 1f)] public float aoDirectLighting = 0.3f;
        public float aoFalloff = 60f;

        [Header("Shadows (PC pipeline)")]
        public float shadowDistance = 80f;

        public enum DetailKind { Plaster, Concrete }

        [System.Serializable]
        public sealed class DetailRule
        {
            [Tooltip("Material file name in Art/Materials (without .mat).")]
            public string material;
            public DetailKind kind;
            [Tooltip("Metres covered by one tile of the grain texture.")]
            [Min(0.1f)] public float tileMetres = 4f;
            [Range(0f, 2f)] public float normalStrength = 0.3f;

            public DetailRule() { }
            public DetailRule(string material, DetailKind kind, float tileMetres = 4f, float normalStrength = 0.3f)
            {
                this.material = material; this.kind = kind; this.tileMetres = tileMetres; this.normalStrength = normalStrength;
            }
        }

        [Header("Wall detail (URP detail maps, CC0 ambientCG; meshes get metre UVs when the campus is built)")]
        public bool surfaceDetail = true;
        public DetailRule[] detailRules = DefaultDetailRules();

        [System.Serializable]
        public sealed class GlossRule
        {
            public string material;
            [Range(0f, 1f)] public float smoothness = 0.9f;
            public GlossRule() { }
            public GlossRule(string material, float smoothness) { this.material = material; this.smoothness = smoothness; }
        }

        [Header("Glass: smoothness so it reflects the sky cubemap (Art/SkyReflection)")]
        public GlossRule[] glossRules =
        {
            new GlossRule("M_Dorm_WindowGlass", 0.92f), new GlossRule("M_Dorm_Glass", 0.92f), new GlossRule("M_Teach_GlassDark", 0.92f),
            new GlossRule("M_Teach_GlassDoor", 0.9f), new GlossRule("M_Shop_Glass", 0.9f), new GlossRule("M_Gatehouse_Window", 0.9f),
            new GlossRule("M_Lib_GlassDark", 0.9f), new GlossRule("M_Lib_GlassLight", 0.88f), new GlossRule("M_Lab_Skylight", 0.9f),
            new GlossRule("M_Prop_VendingWindow", 0.85f), new GlossRule("M_Canteen_Storefront", 0.8f), new GlossRule("M_Lab_Storefront", 0.8f),
            new GlossRule("M_Teach_FacadeWindow", 0.7f), new GlossRule("M_Facade_Library_Glass", 0.85f),
        };

        public static DetailRule[] DefaultDetailRules()
        {
            var rules = new System.Collections.Generic.List<DetailRule>();
            foreach (var m in new[]
            {
                "M_Facade_Canteen", "M_Facade_Dorm", "M_Facade_Lab", "M_Facade_Library", "M_Facade_Museum", "M_Facade_Other",
                "M_Facade_Teaching", "M_Facade_University", "M_Facade_University_Dark", "M_Facade_University_Light",
                "M_Dorm_ExtWall", "M_Dorm_ExtTrim", "M_Teach_Plaster", "M_Teach_Brick", "M_Lab_Wall", "M_Lib_White",
                "M_Lib_StoneLight", "M_Shop_Wall", "M_Gatehouse_Wall", "M_Canteen_Column", "M_Canteen_InnerWall", "M_Canteen_Brick",
                "M_Grey_Teaching", "M_Grey_Dorm", "M_Grey_Canteen", "M_Grey_Library", "M_Grey_Lab", "M_Grey_Museum", "M_Grey_OtherBuilding",
            })
                rules.Add(new DetailRule(m, DetailKind.Plaster));
            foreach (var m in new[]
            {
                "M_Facade_Band", "M_Facade_Plinth", "M_Teach_Concrete", "M_Sports_Concrete", "M_Lib_DarkWall", "M_Lib_Stone",
                "M_Canteen_Stone", "M_Lab_Stone", "M_Gate_Cap", "M_Grey_Roof", "M_Roof_Parts", "M_Lab_Roof",
            })
                rules.Add(new DetailRule(m, DetailKind.Concrete, 3f, 0.4f));
            return rules.ToArray();
        }
    }
}
