using UnityEditor;
using UnityEngine;

// メニュー Kuzuha > Add Design Drawing Overlay
// Assets/Private/kuzuha_design_drawing.png(設計図の画像)を、番所(原点)に合わせて、地形の上に半透明で置く。何度実行しても、1つだけ。
public static class KuzuhaDrawingOverlaySetup
{
    [MenuItem("Kuzuha/Add Design Drawing Overlay")]
    static void Add()
    {
        var guids = AssetDatabase.FindAssets("kuzuha_design_drawing t:Texture2D");
        if (guids.Length == 0)
        {
            Debug.LogWarning("Kuzuha: kuzuha_design_drawing.png が見つかりません。Assets/Private/ に入れてから、もう一度実行してください");
            return;
        }
        string path = AssetDatabase.GUIDToAssetPath(guids[0]);
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti != null)
        {
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = true;
            ti.mipmapEnabled = false;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.maxTextureSize = 4096;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.SaveAndReimport();
        }
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);

        var ov = Object.FindFirstObjectByType<DesignDrawingOverlay>(FindObjectsInactive.Include);
        GameObject go;
        if (ov != null) go = ov.gameObject;
        else
        {
            go = new GameObject("DesignDrawingOverlay");
            Undo.RegisterCreatedObjectUndo(go, "Add Design Drawing Overlay");
            ov = go.AddComponent<DesignDrawingOverlay>();
            ApplyRegistered(go);
        }
        ov.drawing = tex;
        EditorUtility.SetDirty(ov);
        Selection.activeGameObject = go;
        Debug.Log("Kuzuha: 設計図の重ね合わせを置きました(4つの目印から求めた暫定の位置・向き・縮尺。Transform で微調整できます)。実験用のアプリには入れないでください");
    }

    // 目印4点(番所・火薬庫・南虎口・箱番所)から求めた暫定の合わせ込み(2026-12-02、docs/archive-survey.md)
    //  縮尺: 0.2868 m/px(既定0.2889の0.993倍)、回転: 図の北は、図の上から34.6度左(反時計回り)、位置: 番所の画像上の点が(東3.5m, 北-2.7m)
    static void ApplyRegistered(GameObject go)
    {
        go.transform.position = new Vector3(3.5f, 20f, -2.7f);
        go.transform.rotation = Quaternion.Euler(0f, 34.6f, 0f);
        go.transform.localScale = new Vector3(0.993f, 1f, 0.993f);
    }

    [MenuItem("Kuzuha/Reset Design Drawing Overlay (registered values)")]
    static void ResetToRegistered()
    {
        var ov = Object.FindFirstObjectByType<DesignDrawingOverlay>(FindObjectsInactive.Include);
        if (ov == null) { Debug.LogWarning("Kuzuha: 先に Add Design Drawing Overlay を実行してください"); return; }
        Undo.RecordObject(ov.transform, "Reset Design Drawing Overlay");
        ApplyRegistered(ov.gameObject);
    }
}
