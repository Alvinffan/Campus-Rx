using System;
using UnityEngine;

namespace CampusRx.MiniGames.Organic
{
    /// <summary>An atom of a skeletal formula: position in bond lengths; empty label = a carbon vertex (not drawn).</summary>
    [Serializable]
    public struct OrganicAtom
    {
        public Vector2 position;
        [Tooltip("Shown text, e.g. OH, O, NH2. Empty for a carbon vertex.")]
        public string label;
    }

    [Serializable]
    public struct OrganicBond
    {
        public int a, b;
        [Range(1, 3)] public int order;
    }

    /// <summary>One molecule: its skeletal formula and name / note keys (organic.mol.&lt;id&gt; / .note).</summary>
    [Serializable]
    public sealed class OrganicMolecule
    {
        public string id;
        public string nameKey;
        [Tooltip("Shown after answering: its functional group in one line.")]
        public string noteKey;
        public OrganicAtom[] atoms = Array.Empty<OrganicAtom>();
        public OrganicBond[] bonds = Array.Empty<OrganicBond>();
    }

    /// <summary>有机化学 · 结构式识别 (organic_chem class): molecules and look. Seeded by the scene builder only when empty.</summary>
    [CreateAssetMenu(fileName = "OrganicConfig", menuName = "Campus Rx/Mini Games/Organic Config")]
    public sealed class OrganicConfig : ScriptableObject
    {
        public OrganicMolecule[] molecules = Array.Empty<OrganicMolecule>();

        [Header("Round")]
        [Min(1)] public int questions = 8;
        [Min(2)] public int options = 4;
        [Tooltip("Seconds per question; out of time counts as wrong.")]
        [Min(2f)] public float secondsPerQuestion = 12f;
        [Tooltip("Answering right within this many seconds gives a bonus point.")]
        [Min(0f)] public float fastSeconds = 4f;
        [Min(0f)] public float feedbackSeconds = 1.8f;
        [Min(0.5f)] public float introSeconds = 8f;
        [Min(0.5f)] public float summarySeconds = 6f;

        [Header("Rewards")]
        [Min(0)] public int credits = 1;
        [Range(0f, 1f)] public float creditsMinRatio = 0.6f;
        public float moodPerPoint = 0.4f;
        public float moodPerfectBonus = 4f;
        [Min(0f)] public float energyCost = 3f;

        [Header("Look")]
        public Vector2 referenceResolution = new Vector2(1920f, 1080f);
        [Range(0f, 1f)] public float matchWidthOrHeight = 0.5f;
        public int sortingOrder = 200;
        public string[] fontNames = { "PingFang SC", "Hiragino Sans GB", "Microsoft YaHei", "Noto Sans CJK SC", "Arial Unicode MS", "Arial" };
        [Min(8)] public int fontBaseSize = 32;
        [Min(8)] public int titleFontSize = 40;
        [Min(8)] public int bodyFontSize = 32;
        [Min(8)] public int optionFontSize = 32;
        [Min(8)] public int atomFontSize = 40;
        [Min(8)] public int smallFontSize = 26;
        public Vector2 boardSize = new Vector2(1500f, 940f);
        public Vector2 drawingSize = new Vector2(820f, 440f);
        [Tooltip("Pixels per bond length (shrinks to fit large molecules).")]
        [Min(10f)] public float bondLength = 140f;
        [Min(1f)] public float bondThickness = 7f;
        [Tooltip("Gap between the lines of a double bond, px.")]
        [Min(1f)] public float doubleBondGap = 12f;
        public Vector2 optionSize = new Vector2(560f, 76f);
        public Color backdropColor = new Color(0f, 0f, 0f, 0.55f);
        public Color boardColor = new Color(0.96f, 0.96f, 0.94f, 0.98f);
        public Color drawingColor = new Color(1f, 1f, 1f, 1f);
        public Color bondColor = new Color(0.12f, 0.12f, 0.14f, 1f);
        public Color oxygenColor = new Color(0.80f, 0.16f, 0.14f, 1f);
        public Color nitrogenColor = new Color(0.18f, 0.32f, 0.78f, 1f);
        public Color optionColor = new Color(0.88f, 0.90f, 0.93f, 1f);
        public Color selectedColor = new Color(1f, 0.82f, 0.35f, 1f);
        public Color rightColor = new Color(0.72f, 0.90f, 0.72f, 1f);
        public Color wrongColor = new Color(0.98f, 0.76f, 0.74f, 1f);
        public Color textColor = new Color(0.14f, 0.14f, 0.16f, 1f);
        public Color mutedColor = new Color(0.42f, 0.44f, 0.48f, 1f);
        public Color accentColor = new Color(0.18f, 0.42f, 0.36f, 1f);
        public Color goodColor = new Color(0.16f, 0.58f, 0.28f, 1f);
        public Color badColor = new Color(0.80f, 0.24f, 0.20f, 1f);
    }
}
