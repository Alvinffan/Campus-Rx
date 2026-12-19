using System.Collections.Generic;
using CampusRx.MiniGames.Organic;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.MiniGames
{
    /// <summary>
    /// Menu: Campus Rx > Mini Games > Build Organic Scene. Generates Scenes/MiniGames/Organic.unity with the
    /// <see cref="OrganicController"/> (有机化学 · 结构式识别), Data/MiniGames/Organic/OrganicConfig.asset (molecules seeded
    /// only when empty) and the definition. Text: organic.csv (organic.mol.&lt;id&gt; and .note).
    /// </summary>
    public static class OrganicSceneBuilder
    {
        public const string GameId = "organic";
        public const string ScenePath = GreyboxKit.Root + "/Scenes/MiniGames/Organic.unity";
        public const string DataDir = GreyboxKit.Root + "/Data/MiniGames/Organic";
        public const string DefinitionPath = DataDir + "/Organic.asset";
        public const string ConfigPath = DataDir + "/OrganicConfig.asset";

        [MenuItem("Campus Rx/Mini Games/Build Organic Scene")]
        public static void Build()
        {
            var config = GreyboxKit.LoadOrCreate<OrganicConfig>(ConfigPath);
            if (config.molecules == null || config.molecules.Length == 0)
            {
                Seed(config);
                EditorUtility.SetDirty(config);
                AssetDatabase.SaveAssets();
            }
            MiniGameSceneKit.Build<OrganicController>(ScenePath, "Organic", DefinitionPath, GameId, "minigame.organic.name",
                c => GreyboxKit.SetRef(c, "config", GreyboxKit.LoadOrCreate<OrganicConfig>(ConfigPath))); // reload: NewScene unloads assets
            Debug.Log("[Campus Rx] Organic scene built.");
        }

        [MenuItem("Campus Rx/Mini Games/Reset Organic Molecules To Defaults")]
        public static void ResetMolecules()
        {
            var config = GreyboxKit.LoadOrCreate<OrganicConfig>(ConfigPath);
            Seed(config);
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
        }

        // Skeletal-formula helpers: zig-zag steps are (±0.866, ±0.5) bond lengths; a ring is a hexagon of radius 1.
        const float S = 0.866f;

        sealed class M
        {
            readonly List<OrganicAtom> atoms = new List<OrganicAtom>();
            readonly List<OrganicBond> bonds = new List<OrganicBond>();
            public int Atom(float x, float y, string label = "") { atoms.Add(new OrganicAtom { position = new Vector2(x, y), label = label }); return atoms.Count - 1; }
            public M Bond(int a, int b, int order = 1) { bonds.Add(new OrganicBond { a = a, b = b, order = order }); return this; }
            public M Chain(params int[] ids) { for (int i = 1; i < ids.Length; i++) Bond(ids[i - 1], ids[i]); return this; }

            /// <summary>Hexagon (pointy top); returns the top vertex. Aromatic = alternating double bonds.</summary>
            public int Ring(bool aromatic)
            {
                var v = new int[6];
                for (int i = 0; i < 6; i++)
                {
                    float a = (90f + 60f * i) * Mathf.Deg2Rad;
                    v[i] = Atom(Mathf.Cos(a), Mathf.Sin(a));
                }
                for (int i = 0; i < 6; i++) Bond(v[i], v[(i + 1) % 6], aromatic && i % 2 == 1 ? 2 : 1);
                return v[0];
            }

            public OrganicMolecule Make(string id) => new OrganicMolecule
            {
                id = id, nameKey = $"organic.mol.{id}", noteKey = $"organic.mol.{id}.note",
                atoms = atoms.ToArray(), bonds = bonds.ToArray(),
            };
        }

        static void Seed(OrganicConfig config)
        {
            var list = new List<OrganicMolecule>();
            M m; int a, b, c, d, e, f;

            m = new M(); a = m.Atom(0, 0); b = m.Atom(S, 0.5f, "OH"); m.Chain(a, b); list.Add(m.Make("methanol"));
            m = new M(); a = m.Atom(0, 0); b = m.Atom(S, 0.5f); c = m.Atom(2 * S, 0, "OH"); m.Chain(a, b, c); list.Add(m.Make("ethanol"));
            m = new M(); a = m.Atom(0, 0); b = m.Atom(S, 0.5f); c = m.Atom(2 * S, 0, "O"); m.Chain(a, b); m.Bond(b, c, 2); list.Add(m.Make("acetaldehyde"));
            m = new M(); a = m.Atom(0, 0); b = m.Atom(S, 0.5f); c = m.Atom(S, 1.5f, "O"); d = m.Atom(2 * S, 0, "OH"); m.Chain(a, b, d); m.Bond(b, c, 2); list.Add(m.Make("acetic_acid"));
            m = new M(); a = m.Atom(0, 0); b = m.Atom(S, 0.5f); c = m.Atom(2 * S, 0); d = m.Atom(S, 1.5f, "O"); m.Chain(a, b, c); m.Bond(b, d, 2); list.Add(m.Make("acetone"));
            m = new M(); a = m.Atom(0, 0); b = m.Atom(S, 0.5f); c = m.Atom(S, 1.5f, "O"); d = m.Atom(2 * S, 0, "O"); e = m.Atom(3 * S, 0.5f); f = m.Atom(4 * S, 0); m.Chain(a, b, d, e, f); m.Bond(b, c, 2); list.Add(m.Make("ethyl_acetate"));
            m = new M(); a = m.Atom(0, 0); b = m.Atom(S, 0.5f); c = m.Atom(2 * S, 0, "O"); d = m.Atom(3 * S, 0.5f); e = m.Atom(4 * S, 0); m.Chain(a, b, c, d, e); list.Add(m.Make("diethyl_ether"));
            m = new M(); a = m.Atom(0, 0); b = m.Atom(S, 0.5f); c = m.Atom(2 * S, 0, "NH2"); m.Chain(a, b, c); list.Add(m.Make("ethylamine"));
            m = new M(); a = m.Atom(0, 0); b = m.Atom(S, 0.5f); c = m.Atom(2 * S, 0); m.Bond(a, b, 2); m.Bond(b, c); list.Add(m.Make("propene"));
            m = new M(); m.Ring(true); list.Add(m.Make("benzene"));
            m = new M(); m.Ring(false); list.Add(m.Make("cyclohexane"));
            m = new M(); a = m.Ring(true); b = m.Atom(0, 2, "OH"); m.Bond(a, b); list.Add(m.Make("phenol"));
            m = new M(); a = m.Ring(true); b = m.Atom(0, 2); m.Bond(a, b); list.Add(m.Make("toluene"));
            m = new M(); a = m.Ring(true); b = m.Atom(0, 2, "NH2"); m.Bond(a, b); list.Add(m.Make("aniline"));
            m = new M(); a = m.Ring(true); b = m.Atom(0, 2); c = m.Atom(-S, 2.5f, "O"); d = m.Atom(S, 2.5f, "OH"); m.Bond(a, b); m.Bond(b, c, 2); m.Bond(b, d); list.Add(m.Make("benzoic_acid"));
            config.molecules = list.ToArray();
        }
    }
}
