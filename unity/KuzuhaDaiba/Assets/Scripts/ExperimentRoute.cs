using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable] public class RoutePoint { public float e; public float n; public float hw; }
[Serializable] public class RouteFile { public int version; public string note; public float length_m; public RoutePoint[] waypoints; }

// 体験の経路(StreamingAssets/route.json)。実際の台場内の通路だけを通る。座標: 東=+X、北=+Z。hw=歩ける幅の半分[m]
public class ExperimentRoute
{
    public readonly List<Vector3> Points = new List<Vector3>();
    public readonly List<float> HalfWidths = new List<float>();
    readonly List<float> cum = new List<float>();   // 始点から、各点までの距離
    public float Length { get; private set; }
    public bool Loaded { get { return Points.Count >= 2; } }

    public static ExperimentRoute Load(string name = "route.json")
    {
        var r = new ExperimentRoute();
        var text = StreamingIO.ReadAllText(name);
        if (string.IsNullOrEmpty(text)) { Debug.LogWarning("Kuzuha: " + name + " がありません(Assets/StreamingAssets/ に入れてください)"); return r; }
        var f = JsonUtility.FromJson<RouteFile>(text);
        if (f == null || f.waypoints == null) return r;
        float acc = 0f;
        foreach (var w in f.waypoints)
        {
            var p = new Vector3(w.e, 0f, w.n);
            if (r.Points.Count > 0) acc += Vector3.Distance(r.Points[r.Points.Count - 1], p);
            r.Points.Add(p); r.HalfWidths.Add(w.hw); r.cum.Add(acc);
        }
        r.Length = acc;
        return r;
    }

    // 点pに、経路上で、いちばん近い点。s=始点からの距離、dist=水平距離、hw=その場所の、歩ける幅の半分
    public Vector3 Closest(Vector3 p, out float s, out float dist, out float hw)
    {
        float best = float.MaxValue; Vector3 bp = Points[0]; s = 0f; hw = HalfWidths[0];
        for (int i = 0; i < Points.Count - 1; i++)
        {
            Vector3 a = Points[i], b = Points[i + 1]; Vector3 ab = b - a;
            float len2 = ab.x * ab.x + ab.z * ab.z;
            float t = len2 > 1e-6f ? Mathf.Clamp01(((p.x - a.x) * ab.x + (p.z - a.z) * ab.z) / len2) : 0f;
            Vector3 q = a + ab * t;
            float d = Mathf.Sqrt((p.x - q.x) * (p.x - q.x) + (p.z - q.z) * (p.z - q.z));
            if (d < best) { best = d; bp = q; s = cum[i] + Mathf.Sqrt(len2) * t; hw = Mathf.Lerp(HalfWidths[i], HalfWidths[i + 1], t); }
        }
        dist = best;
        return bp;
    }

    // 歩ける幅の外へ出ないように、経路の近くへ戻す(高さは、そのまま)
    public Vector3 Clamp(Vector3 p)
    {
        if (!Loaded) return p;
        float s, d, hw;
        Vector3 q = Closest(p, out s, out d, out hw);
        if (d <= hw || d < 1e-5f) return p;
        float k = hw / d;
        return new Vector3(q.x + (p.x - q.x) * k, p.y, q.z + (p.z - q.z) * k);
    }

    // 始点からの距離sの点と、そこで進む向き
    public Vector3 PointAt(float s, out Vector3 forward)
    {
        forward = Vector3.forward;
        if (!Loaded) return Vector3.zero;
        s = Mathf.Clamp(s, 0f, Length);
        for (int i = 0; i < Points.Count - 1; i++)
        {
            if (s <= cum[i + 1] || i == Points.Count - 2)
            {
                Vector3 a = Points[i], b = Points[i + 1];
                float len = cum[i + 1] - cum[i];
                float t = len > 1e-6f ? (s - cum[i]) / len : 0f;
                Vector3 d = b - a; d.y = 0f;
                forward = d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.forward;
                return a + (b - a) * t;
            }
        }
        return Points[Points.Count - 1];
    }
}
