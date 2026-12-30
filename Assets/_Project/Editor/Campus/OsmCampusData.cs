using System;
using System.Collections.Generic;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// Data/Campus/CampusOsm.json as written by Tools/osm_to_campus_json.py.
    /// Local metres, x = east, y = north, real scale. Map data (c) OpenStreetMap contributors, ODbL 1.0.
    /// Point lists are flat [x0, y0, x1, y1, ...] because JsonUtility can't read nested arrays.
    /// </summary>
    [Serializable]
    public sealed class OsmCampusData
    {
        public string attribution;
        public double originLat, originLon;
        public float[] boundary;
        public OsmBuilding[] buildings;
        public OsmRoad[] roads;
        public OsmPolygon[] water;
        public OsmArea[] areas;
        public OsmGate[] gates;
        public OsmRiver[] rivers;
        public OsmRoad[] outerRoads;
        public OsmBuilding[] outerBuildings;
        public OsmRail[] rails;
        public OsmStation[] stations;

        public static List<Vector2> Points(float[] flat)
        {
            var list = new List<Vector2>(flat.Length / 2);
            for (int i = 0; i + 1 < flat.Length; i += 2)
                list.Add(new Vector2(flat[i], flat[i + 1]));
            return list;
        }
    }

    [Serializable] public sealed class OsmBuilding { public string osmId, name, type; public int levels; public float[] pts; }
    [Serializable] public sealed class OsmRoad { public string type, name; public bool bridge, oneway; public float[] pts; }
    [Serializable] public sealed class OsmPolygon { public string name; public float[] pts; }
    [Serializable] public sealed class OsmArea { public string kind; public float[] pts; }
    [Serializable] public sealed class OsmRiver { public string name; public float width; public float[] pts; }
    [Serializable] public sealed class OsmRail { public string kind, name; public int layer; public float[] pts; }
    [Serializable] public sealed class OsmStation { public string name; public float x, y; }
    [Serializable] public sealed class OsmGate { public string name, kind; public float x, y; }
}
