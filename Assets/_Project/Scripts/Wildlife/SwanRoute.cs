using System;
using UnityEngine;

namespace CampusRx.Wildlife
{
    /// <summary>A shore walk: first point is in the water by the bank, the rest are on land (walked out and back).</summary>
    [Serializable]
    public sealed class SwanRoute
    {
        public Vector3[] points;
    }
}
