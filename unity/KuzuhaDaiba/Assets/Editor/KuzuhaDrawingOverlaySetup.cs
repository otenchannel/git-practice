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
            go.transform.position = new Vector3(0f, 20f, 0f);   // 番所(原点)の真上
            ov = go.AddComponent<DesignDrawingOverlay>();
        }
        ov.drawing = tex;
        EditorUtility.SetDirty(ov);
        Selection.activeGameObject = go;
        Debug.Log("Kuzuha: 設計図の重ね合わせを置きました。Transform の Position(X=東, Z=北)・Rotation Y・Scale(X,Z)を動かして、モデルに合わせてください。実験用のアプリには入れないでください");
    }
}
