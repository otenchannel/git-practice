using UnityEngine;

// 経路の上に、進む方向を示す線を引く。条件AとBで同じ(根拠の情報は含まない)。
public class RouteGuide : MonoBehaviour
{
    public Transform head;
    public ExperimentRoute route;
    public bool visible;
    public float aheadMeters = 30f;
    public float behindMeters = 2f;
    public float lift = 0.12f;
    public float lineWidth = 0.25f;

    LineRenderer line;

    void Awake()
    {
        var go = new GameObject("RouteLine");
        go.transform.SetParent(transform, false);
        line = go.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.widthMultiplier = lineWidth;
        var sh = Shader.Find("Sprites/Default");
        if (sh == null) sh = Shader.Find("Universal Render Pipeline/Unlit");
        if (sh != null) line.material = new Material(sh);
        line.startColor = new Color(1f, 1f, 1f, 0.9f);
        line.endColor = new Color(1f, 1f, 1f, 0.9f);
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.enabled = false;
    }

    void LateUpdate()
    {
        if (line == null) return;
        if (!visible || route == null || !route.Loaded || head == null) { line.enabled = false; return; }
        float s, d, hw;
        route.Closest(head.position, out s, out d, out hw);
        float s0 = Mathf.Max(0f, s - behindMeters), s1 = Mathf.Min(route.Length, s + aheadMeters);
        int n = Mathf.Max(2, Mathf.CeilToInt(s1 - s0) + 1);
        line.positionCount = n;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / (n - 1);
            Vector3 fwd;
            Vector3 p = route.PointAt(Mathf.Lerp(s0, s1, t), out fwd);
            p.y = GroundY(p) + lift;
            line.SetPosition(i, p);
        }
        line.enabled = true;
    }

    static float GroundY(Vector3 p)
    {
        RaycastHit hit;
        if (Physics.Raycast(new Vector3(p.x, 400f, p.z), Vector3.down, out hit, 800f, ~0, QueryTriggerInteraction.Ignore)) return hit.point.y;
        return 0f;
    }
}
