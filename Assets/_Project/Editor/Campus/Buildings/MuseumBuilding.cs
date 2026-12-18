using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// Pharmacy museum (药学博物馆) beside the library, Reference/图书馆和镜湖.png: a lower light stone building whose
    /// thick roof slab sweeps down in a curve from a tall left end to the right, a big dark glass wall under it on
    /// the front (+Z), a solid stone panel at the tall end (where the vertical name sign hangs; abstract plaques here).
    /// </summary>
    internal static class MuseumBuilding
    {
        const int Stone = 0, StoneLight = 1, GlassDark = 2, GlassLight = 3, Paving = 4, DarkWall = 5;
        const float HighEnd = 15.5f, LowEnd = 8.5f, RoofThickness = 0.8f;

        public static void Build(ExteriorContext ctx)
        {
            float W = ctx.spec.size.x, D = ctx.spec.size.y, hw = W * 0.5f, hd = D * 0.5f;
            float Roof(float x) => LowEnd + (HighEnd - LowEnd) * Mathf.Pow(1f - Mathf.InverseLerp(-hw, hw, x), 1.5f);
            float Under(float x) => Roof(x) - RoofThickness + 0.02f;
            float Zero(float x) => 0f;
            const int n = 16;
            var kit = new LibraryMeshKit(7);

            // body: dark glass front (set back under the roof edge), stone sides and back
            kit.Sub = Stone;
            kit.Swept(Zero, Under, -hw + 0.3f, hw - 0.3f, n, -hd + 0.3f, hd - 1.2f, alongX: true, capSub: GlassDark);
            // sweeping roof slab
            kit.Sub = StoneLight;
            kit.Swept(x => Roof(x) - RoofThickness, Roof, -hw, hw, n, -hd, hd, alongX: true, bottom: true);
            // solid stone panel at the tall end, thin fin at the low end
            float panel = Mathf.Min(3.4f, W * 0.18f);
            kit.Sub = DarkWall; // dark grey name panel (Reference/图书馆和镜湖.png, right edge)
            kit.Swept(Zero, Under, -hw, -hw + panel, 2, -hd, hd, alongX: true);
            kit.Sub = StoneLight;
            kit.Swept(Zero, Under, hw - 0.5f, hw, 1, -hd, hd, alongX: true);
            // floor slab bands across the glass, and a plinth
            kit.Box(new Vector3(-hw + panel, 4.1f, hd - 1.25f), new Vector3(hw - 0.5f, 4.7f, hd - 0.9f));
            float x2 = hw - 0.5f;
            float upperEnd = Mathf.Lerp(-hw, hw, 1f - Mathf.Pow(Mathf.Clamp01((9.2f - LowEnd) / (HighEnd - LowEnd)), 1f / 1.5f));
            if (upperEnd > -hw + panel + 1f) x2 = Mathf.Min(x2, upperEnd);
            kit.Box(new Vector3(-hw + panel, 8.3f, hd - 1.25f), new Vector3(x2, 8.9f, hd - 0.9f));
            kit.Sub = Stone;
            kit.Box(new Vector3(-hw + 0.3f, 0f, hd - 1.3f), new Vector3(hw - 0.3f, 0.5f, hd - 0.8f));
            // ground floor entrance: lighter glass doors
            kit.Sub = GlassLight;
            kit.Box(new Vector3(-1.5f, 0.5f, hd - 1.2f), new Vector3(1.5f, 3.4f, hd - 1.1f));
            float px = -hw + panel * 0.5f, top = Roof(px) - RoofThickness - 1.2f;
            // paving in front
            kit.Sub = Paving;
            kit.Box(new Vector3(-hw, 0f, hd - 0.8f), new Vector3(hw, 0.04f, hd + 3.5f));

            LibraryBuilding.AddObject(ctx, "Museum_Exterior", kit.ToMesh($"Museum_{ctx.spec.id}"), LibraryBuilding.Materials(), collider: true);

            // vertical white name on the dark panel
            var sign = new GameObject("Museum_Sign");
            sign.transform.SetParent(ctx.root, false);
            sign.transform.localPosition = new Vector3(px, top - 2.6f, hd + 0.06f);
            sign.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            sign.AddComponent<TextMesh>();
            var so = new UnityEditor.SerializedObject(sign.AddComponent<CampusRx.UI.WorldSign>());
            so.FindProperty("textKey").stringValue = "building.museum.sign";
            so.FindProperty("shader").objectReferenceValue = Shader.Find("CampusRx/WorldText");
            so.FindProperty("letterHeight").floatValue = 1.1f;
            so.FindProperty("vertical").boolValue = true;
            so.FindProperty("color").colorValue = new Color(0.93f, 0.93f, 0.90f);
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
