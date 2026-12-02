using UnityEngine;

// 歴彩館の設計図(左右をつないだ1枚の画像)を、地形の上に半透明で重ねる基準板。
// モデルと設計図の、位置・向き・大きさのずれを確かめるためのもの(実験用のアプリには入れない)。
//
// 合わせ方: このオブジェクトの Transform を動かす。
//   Position  X=東、Z=北、Y=高さ(地形より上。既定20m)
//   Rotation  Y=回転(上から見て時計回りが正)。図の上=北と仮定している(未確認)ので、合わなければ回す
//   Scale     X・Z=大きさ(1=既定の縮尺)。Yは1のまま
// 番所(橙の建物)の位置(pivotPx)が、このオブジェクトの原点。Position を(0, y, 0)にすると、番所が原点に来る。
// 既定の縮尺: 1分=1間、1間=1.97m(市の資料の換算)と仮定した暫定値。根拠は docs/archive-survey.md。
//
// 注意: 再生中は既定で非表示(showInPlayMode=false)。ビルド(Quest)に入れる前に、このオブジェクトを削除するか、無効にする。
// 画像は歴彩館の資料(出典: 京都府立京都学・歴彩館歴史資料アーカイブ)。Assets/Private に置き、公開リポジトリには入れない。
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class DesignDrawingOverlay : MonoBehaviour
{
    public Texture2D drawing;
    [Tooltip("番所(橙の建物)の画像上の位置[px]。左上が原点、yは下向き")]
    public Vector2 pivotPx = new Vector2(571f, 475f);
    [Tooltip("1pxが何mか。1分=1間、1間=1.97mの暫定値(22.5px/cm)")]
    public float metersPerPixel = 0.2889f;
    [Range(0.05f, 1f)] public float alpha = 0.5f;
    public bool visible = true;
    [Tooltip("再生中にも表示する(実験では必ずオフ)")]
    public bool showInPlayMode = false;

    Mesh mesh;
    Material mat;

    void OnEnable() { Rebuild(); }
    void OnDisable() { Cleanup(); }

    void OnValidate()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.delayCall += () => { if (this != null) Rebuild(); };
#endif
    }

    void Rebuild()
    {
        var mf = GetComponent<MeshFilter>();
        var mr = GetComponent<MeshRenderer>();
        Cleanup();
        if (drawing == null) { mr.enabled = false; return; }
        mesh = BuildMesh();
        mat = MakeMaterial(drawing, alpha);
        mf.sharedMesh = mesh;
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.enabled = visible && (!Application.isPlaying || showInPlayMode);
    }

    Mesh BuildMesh()
    {
        float w = drawing.width * metersPerPixel, h = drawing.height * metersPerPixel;
        float px = pivotPx.x * metersPerPixel;
        float py = (drawing.height - pivotPx.y) * metersPerPixel;   // 画像のy(下向き)→北向き
        var m = new Mesh { name = "DesignDrawingQuad", hideFlags = HideFlags.HideAndDontSave };
        // 並び: 左下・左上・右上・右下(上から見て時計回り=表)。画像の右=東(+X)、上=北(+Z)
        m.vertices = new[] { new Vector3(-px, 0, -py), new Vector3(-px, 0, h - py), new Vector3(w - px, 0, h - py), new Vector3(w - px, 0, -py) };
        m.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
        m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    static Material MakeMaterial(Texture2D tex, float a)
    {
        var sh = Shader.Find("Universal Render Pipeline/Unlit");
        if (sh == null) sh = Shader.Find("Sprites/Default");
        var m = new Material(sh) { name = "DesignDrawingOverlay (auto)", hideFlags = HideFlags.HideAndDontSave };
        if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
        if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
        var c = new Color(1f, 1f, 1f, a);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        if (m.HasProperty("_Surface"))   // URPの透明設定
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }
        return m;
    }

    void Cleanup()
    {
        Kill(mesh); Kill(mat);
        mesh = null; mat = null;
    }

    static void Kill(Object o)
    {
        if (o == null) return;
        if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
    }
}
