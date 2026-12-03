using System;
using UnityEngine;

namespace Beograd42.Track
{
    /// <summary>
    /// Raspored trase koji generise Blender skripta build_route.py (route_5k/21k/42k.json).
    /// Koordinate su u metrima: "y" iz Blendera je Unity Z (smer trcanja), "x" je bocni odmak (+ desno).
    /// </summary>
    [Serializable]
    public class RouteData
    {
        public string race;
        public float segmentLength;
        public float moduleLength;
        public float lengthMeters;
        public RouteSegment[] segments;
        public RouteLandmark[] landmarks;
        public RouteBackground[] background;

        public static RouteData FromJson(TextAsset json) => JsonUtility.FromJson<RouteData>(json.text);
    }

    /// <summary>Jedan segment staze (30 m) na poziciji y duz trase.</summary>
    [Serializable]
    public class RouteSegment
    {
        public int index;
        public string segment;   // ime modela, npr. "Seg_Water"
        public float y;
        public float z;
        public string section;   // deonica trase, npr. "Brankov most"
    }

    /// <summary>Znamenitost pored staze.</summary>
    [Serializable]
    public class RouteLandmark
    {
        public string name;      // ime modela, npr. "LM_HramSvetogSave"
        public float y;
        public float x;
        public float progress;   // 0..1 udeo staze
        public string side;      // "L" ili "R"
        public float halfAlong;  // pola duzine koju zauzima duz staze

        /// <summary>
        /// Rotacija oko Y: fasada modela gleda ka -Z, pa se okrece ka stazi.
        /// Varijante sa sufiksom _Route su vec orijentisane duz staze.
        /// </summary>
        public float YawDegrees => name.EndsWith("_Route") ? 0f : (side == "R" ? 90f : -90f);
    }

    /// <summary>Pozadinski OSM modul (120 m) ili tlo.</summary>
    [Serializable]
    public class RouteBackground
    {
        public string module;    // ime modela, npr. "BG_Terazije_00_R"
        public float y;
    }
}
