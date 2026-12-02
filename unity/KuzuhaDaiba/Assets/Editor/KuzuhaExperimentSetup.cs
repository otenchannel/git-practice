using System.IO;
using UnityEditor;
using UnityEngine;

// メニュー Kuzuha > Setup Experiment : 実験モードの部品を、シーンに置いて、つなぐ(何度実行しても、1つだけ)
public static class KuzuhaExperimentSetup
{
    [MenuItem("Kuzuha/Setup Experiment")]
    static void Setup()
    {
        var ctrl = Object.FindFirstObjectByType<ExperimentController>(FindObjectsInactive.Include);
        GameObject go;
        if (ctrl != null) go = ctrl.gameObject;
        else
        {
            go = new GameObject("KuzuhaExperiment");
            Undo.RegisterCreatedObjectUndo(go, "Setup Experiment");
            ctrl = go.AddComponent<ExperimentController>();
        }
        var guide = go.GetComponent<RouteGuide>();
        if (guide == null) guide = go.AddComponent<RouteGuide>();

        ctrl.switcher = Object.FindFirstObjectByType<ModelSwitcher>(FindObjectsInactive.Include);
        ctrl.infoPanel = Object.FindFirstObjectByType<InfoPanel>(FindObjectsInactive.Include);
        ctrl.walk = Object.FindFirstObjectByType<WalkRig>(FindObjectsInactive.Include);
        ctrl.guide = guide;
        if (ctrl.walk != null && ctrl.walk.head != null) ctrl.head = ctrl.walk.head;
        else if (Camera.main != null) ctrl.head = Camera.main.transform;
        guide.head = ctrl.head;
        ctrl.experimentMode = true;
        EditorUtility.SetDirty(ctrl);
        EditorUtility.SetDirty(guide);

        string sa = Application.streamingAssetsPath;
        foreach (var f in new[] { "route.json", "object-ledger.csv", "features.json", "evidence.csv" })
            if (!File.Exists(Path.Combine(sa, f))) Debug.LogWarning("Kuzuha: Assets/StreamingAssets/" + f + " がありません。入れてください");
        if (!File.Exists(Path.Combine(sa, "assignment.csv"))) Debug.Log("Kuzuha: assignment.csv は、ありません(既定の A,B,B,A の繰り返しになります)");
        if (Resources.Load<Font>("Fonts/ipag") == null) Debug.LogWarning("Kuzuha: Assets/Resources/Fonts/ipag.ttf がありません。Quest で日本語が出ない場合は、入れてください");
        if (ctrl.switcher == null || ctrl.infoPanel == null || ctrl.walk == null) Debug.LogWarning("Kuzuha: ModelSwitcher / InfoPanel / WalkRig のどれかが見つかりません。先に Kuzuha > Setup MVP を実行してください");
        Selection.activeGameObject = go;
        Debug.Log("Kuzuha: 実験モードを置きました(experimentMode=オン)。▶で、待機の画面になります。Space で開始");
    }

    [MenuItem("Kuzuha/Experiment Mode ON-OFF (toggle)")]
    static void Toggle()
    {
        var ctrl = Object.FindFirstObjectByType<ExperimentController>(FindObjectsInactive.Include);
        if (ctrl == null) { Debug.LogWarning("Kuzuha: 先に Kuzuha > Setup Experiment を実行してください"); return; }
        Undo.RecordObject(ctrl, "Toggle Experiment Mode");
        ctrl.experimentMode = !ctrl.experimentMode;
        EditorUtility.SetDirty(ctrl);
        Debug.Log("Kuzuha: experimentMode = " + ctrl.experimentMode);
    }
}
