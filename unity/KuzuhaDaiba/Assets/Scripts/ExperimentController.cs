using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR;
using XRUsages = UnityEngine.XR.CommonUsages;

// 評価実験の進行役。experimentMode をオンにしたときだけ動く(オフなら、これまでと同じ)。
//  流れ: 待機 → 開始(右トリガー/PCはSpace) → 経路を歩く(経路の外へは出られない) → 終了(経路の終点/時間切れ/中止) → 待機
//  条件: A=根拠の提示なし(自然色・クリックしても何も出ない) / B=根拠の提示あり(根拠の色分け+クリックで解説)
//  割り当て: StreamingAssets/assignment.csv(1行=1人。例 P001,A)。無ければ、A,B,B,A の繰り返し。参加者IDは、P001から順に自動で振る
//  記録: persistentDataPath/logs/<ID>_<条件>_<日時>.csv(時刻・出来事・詳細。クリックした物、進んだ距離、所要時間)
//  参加者に見える画面に、条件(A/B)は出さない。実験者用の情報は、PCの画面(OnGUI)だけに出す。
public class ExperimentController : MonoBehaviour
{
    public enum Condition { A_NoEvidence, B_Evidence }
    public enum State { Idle, Waiting, Running, Finished }

    [Header("参照(Kuzuha > Setup Experiment で自動設定)")]
    public ModelSwitcher switcher;
    public InfoPanel infoPanel;
    public WalkRig walk;
    public RouteGuide guide;
    public Transform head;

    [Header("設定")]
    public bool experimentMode = false;
    public float maxSeconds = 720f;       // 時間切れ(12分)
    public float finishDistance = 3f;     // 終点の、この手前に着いたら終了
    public bool useRoute = true;

    public State state = State.Idle;
    public string participantId = "";
    public Condition condition = Condition.A_NoEvidence;

    const string PrefCount = "kuzuha_participant_count";
    ExperimentRoute route;
    Condition? overrideCondition;
    float elapsed, progress, nextMark, finishedTimer, enableInteractionAt;
    int clicks;
    bool hintShown, prevTrig, prevA;
    readonly List<string> lines = new List<string>();
    readonly Dictionary<string, int> perObject = new Dictionary<string, int>();
    string lastLogPath = "";
    GameObject hudRoot;
    Text hudText;
    Texture2D bgTex;

    void Awake()
    {
        // 参加者に、設計図の重ね合わせが見えないように、ビルドでは取り除く
        foreach (var o in FindObjectsByType<DesignDrawingOverlay>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (Application.isEditor) o.showInPlayMode = false; else Destroy(o.gameObject);
        }
    }

    void Start()
    {
        if (!experimentMode) return;
        if (head == null && Camera.main != null) head = Camera.main.transform;
        if (useRoute) route = ExperimentRoute.Load();
        if (guide != null) { guide.route = route; guide.head = head; guide.visible = false; }
        if (infoPanel != null) infoPanel.Picked += OnPicked;
        BuildHud();
        EnterWaiting();
    }

    void OnDestroy() { if (infoPanel != null) infoPanel.Picked -= OnPicked; }

    // ---------- 状態 ----------
    void EnterWaiting()
    {
        state = State.Waiting;
        overrideCondition = null;
        ApplyModel(AssignCondition(PlayerPrefs.GetInt(PrefCount, 0)));
        if (walk != null) { walk.movementEnabled = false; walk.positionFilter = null; }
        if (guide != null) guide.visible = false;
        if (infoPanel != null) infoPanel.interactionEnabled = false;
        Say(XRSettings.isDeviceActive ? "準備ができました。\n右のトリガーを引くと、\n体験を始めます。" : "準備ができました。\nスペースキーを押すと、\n体験を始めます。");
    }

    void StartTrial()
    {
        int count = PlayerPrefs.GetInt(PrefCount, 0);
        participantId = "P" + (count + 1).ToString("000");
        condition = overrideCondition.HasValue ? overrideCondition.Value : AssignCondition(count);
        PlayerPrefs.SetInt(PrefCount, count + 1);
        PlayerPrefs.Save();
        ApplyModel(condition);
        PlaceAtStart();
        lines.Clear(); perObject.Clear();
        elapsed = 0f; progress = 0f; nextMark = 10f; clicks = 0; hintShown = true;
        Log("start", participantId + ";" + Short(condition) + (overrideCondition.HasValue ? ";override" : "") + ";route_m=" + (route != null && route.Loaded ? route.Length.ToString("F1") : "none"));
        if (walk != null)
        {
            walk.movementEnabled = true;
            if (useRoute && route != null && route.Loaded) walk.positionFilter = route.Clamp; else walk.positionFilter = null;
        }
        if (guide != null) guide.visible = true;
        enableInteractionAt = Time.time + 0.6f;   // 開始のトリガーを、解説のクリックと、取り違えない
        state = State.Running;
        Say("光る線に沿って、\n前へ進んでください。");
    }

    void Finish(string reason)
    {
        Log("end", reason);
        Log("summary", "reason=" + reason + ";duration_s=" + elapsed.ToString("F1") + ";progress_m=" + progress.ToString("F1")
            + ";route_m=" + (route != null && route.Loaded ? route.Length.ToString("F1") : "none") + ";clicks=" + clicks + ";distinct_objects=" + perObject.Count);
        SaveLog();
        state = State.Finished; finishedTimer = 0f;
        if (walk != null) { walk.movementEnabled = false; walk.positionFilter = null; }
        if (guide != null) guide.visible = false;
        if (infoPanel != null) infoPanel.interactionEnabled = false;
        Say("体験は、おわりです。\nヘッドセットを外してください。");
    }

    // 条件に合わせて、モデルを切り替える。参加者は、Tab/Aボタンで切り替えられない
    void ApplyModel(Condition c)
    {
        if (switcher == null) return;
        switcher.allowManualSwitch = false;
        switcher.Set(c == Condition.B_Evidence);
    }

    void PlaceAtStart()
    {
        if (!useRoute || route == null || !route.Loaded || walk == null || head == null) return;
        Vector3 fwd;
        Vector3 p0 = route.PointAt(0f, out fwd);
        float targetYaw = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
        if (XRSettings.isDeviceActive)
        {
            float headYaw = head.eulerAngles.y;
            walk.transform.RotateAround(head.position, Vector3.up, targetYaw - headYaw);
        }
        else walk.SetYaw(targetYaw);
        walk.transform.position += new Vector3(p0.x - head.position.x, 0f, p0.z - head.position.z);
    }

    // ---------- 毎フレーム ----------
    void Update()
    {
        if (!experimentMode) return;
        var kb = Keyboard.current;
        bool trig = Btn(XRNode.RightHand, XRUsages.triggerButton);
        bool a = Btn(XRNode.RightHand, XRUsages.primaryButton);
        bool trigDown = trig && !prevTrig, aDown = a && !prevA;
        prevTrig = trig; prevA = a;
        bool abortPad = Btn(XRNode.RightHand, XRUsages.secondaryButton) && Btn(XRNode.LeftHand, XRUsages.secondaryButton);   // 両手のB/Yを同時に

        switch (state)
        {
            case State.Waiting:
                if (kb != null)
                {
                    if (kb.digit1Key.wasPressedThisFrame) { overrideCondition = Condition.A_NoEvidence; ApplyModel(Condition.A_NoEvidence); }
                    if (kb.digit2Key.wasPressedThisFrame) { overrideCondition = Condition.B_Evidence; ApplyModel(Condition.B_Evidence); }
                    if (Application.isEditor && kb.f9Key.wasPressedThisFrame) { PlayerPrefs.DeleteKey(PrefCount); Debug.Log("Kuzuha: 参加者の番号を、P001に戻しました"); EnterWaiting(); }
                }
                if (trigDown || (kb != null && kb.spaceKey.wasPressedThisFrame)) StartTrial();
                break;
            case State.Running:
                UpdateRunning(kb, abortPad);
                break;
            case State.Finished:
                finishedTimer += Time.deltaTime;
                if (aDown || (kb != null && kb.spaceKey.wasPressedThisFrame) || finishedTimer > 45f) EnterWaiting();
                break;
        }
    }

    void UpdateRunning(Keyboard kb, bool abortPad)
    {
        elapsed += Time.deltaTime;
        if (infoPanel != null && Time.time >= enableInteractionAt) infoPanel.interactionEnabled = (condition == Condition.B_Evidence);
        if (route != null && route.Loaded && head != null)
        {
            float s, d, hw;
            route.Closest(head.position, out s, out d, out hw);
            if (s > progress) progress = s;
            if (progress >= nextMark) { Log("progress", progress.ToString("F0") + "m"); nextMark += 10f; }
            if (progress >= route.Length - finishDistance) { Finish("completed"); return; }
        }
        if (elapsed >= maxSeconds) { Finish("timeout"); return; }
        if ((kb != null && kb.escapeKey.wasPressedThisFrame) || abortPad) { Finish("abort"); return; }
        if (hintShown && elapsed > 8f) { Say(""); hintShown = false; }
    }

    // ---------- 記録 ----------
    void OnPicked(ObjectLedger.Row row)
    {
        if (state != State.Running) return;
        clicks++;
        string id = row != null ? row.Id : "none";
        int n; perObject.TryGetValue(id, out n); perObject[id] = n + 1;
        Log("click", id);
    }

    void Log(string ev, string detail)
    {
        lines.Add(elapsed.ToString("F1") + "," + ev + "," + (detail ?? "").Replace(",", ";"));
    }

    void SaveLog()
    {
        try
        {
            string dir = Path.Combine(Application.persistentDataPath, "logs");
            Directory.CreateDirectory(dir);
            string name = participantId + "_" + Short(condition) + "_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".csv";
            var sb = new StringBuilder();
            sb.AppendLine("time_s,event,detail");
            foreach (var l in lines) sb.AppendLine(l);
            lastLogPath = Path.Combine(dir, name);
            File.WriteAllText(lastLogPath, sb.ToString(), new UTF8Encoding(true));
            Debug.Log("Kuzuha: 記録を保存しました: " + lastLogPath);
        }
        catch (Exception e) { Debug.LogError("Kuzuha: 記録の保存に失敗: " + e.Message); }
    }

    // ---------- 条件の割り当て ----------
    static string Short(Condition c) { return c == Condition.A_NoEvidence ? "A" : "B"; }

    static Condition AssignCondition(int index)
    {
        string text = StreamingIO.ReadAllText("assignment.csv");
        if (!string.IsNullOrEmpty(text))
        {
            string[] rows = text.Split('\n');
            if (index < rows.Length)
            {
                string[] parts = rows[index].Trim().Split(',');
                string c = parts[parts.Length - 1].Trim().ToUpperInvariant();
                if (c == "B") return Condition.B_Evidence;
                if (c == "A") return Condition.A_NoEvidence;
            }
        }
        int k = index % 4;   // 既定: A,B,B,A の繰り返し
        return (k == 0 || k == 3) ? Condition.A_NoEvidence : Condition.B_Evidence;
    }

    // ---------- 入力 ----------
    static bool Btn(XRNode node, InputFeatureUsage<bool> usage)
    {
        var d = InputDevices.GetDeviceAtXRNode(node);
        bool v;
        return d.isValid && d.TryGetFeatureValue(usage, out v) && v;
    }

    // ---------- 参加者に見える文字 ----------
    void BuildHud()
    {
        if (head == null) return;
        hudRoot = new GameObject("ExperimentHud");
        hudRoot.transform.SetParent(head, false);
        var cv = hudRoot.AddComponent<Canvas>();
        cv.renderMode = RenderMode.WorldSpace;
        var root = hudRoot.transform;   // Canvas追加で Transform が RectTransform に置き換わるため、取り直す
        root.localPosition = new Vector3(0f, 0f, 1.6f);
        root.localScale = Vector3.one * 0.001f;
        hudRoot.GetComponent<RectTransform>().sizeDelta = new Vector2(1000f, 420f);
        var bgGo = new GameObject("bg");
        bgGo.transform.SetParent(root, false);
        var bg = bgGo.AddComponent<Image>();
        bg.color = new Color(0f, 0f, 0f, 0.75f);
        var brt = bg.rectTransform;
        brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one; brt.offsetMin = Vector2.zero; brt.offsetMax = Vector2.zero;
        var tGo = new GameObject("text");
        tGo.transform.SetParent(root, false);
        hudText = tGo.AddComponent<Text>();
        hudText.font = UiFont.Get();
        hudText.fontSize = 48;
        hudText.color = Color.white;
        hudText.alignment = TextAnchor.MiddleCenter;
        hudText.horizontalOverflow = HorizontalWrapMode.Wrap;
        hudText.verticalOverflow = VerticalWrapMode.Truncate;
        var trt = hudText.rectTransform;
        trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = new Vector2(30f, 20f); trt.offsetMax = new Vector2(-30f, -20f);
        hudRoot.SetActive(false);
    }

    void Say(string msg)
    {
        if (hudRoot == null) return;
        hudRoot.SetActive(!string.IsNullOrEmpty(msg));
        if (hudText != null) hudText.text = msg;
    }

    // ---------- 実験者用(PCの画面だけ。ヘッドセットの中には出ない) ----------
    void OnGUI()
    {
        if (!experimentMode) return;
        int count = PlayerPrefs.GetInt(PrefCount, 0);
        string id = state == State.Waiting ? "P" + (count + 1).ToString("000") + "(次)" : participantId;
        Condition c = state == State.Waiting ? (overrideCondition.HasValue ? overrideCondition.Value : AssignCondition(count)) : condition;
        string info = "[実験者用] 状態: " + state + "   参加者: " + id + "   条件: " + Short(c)
            + "\\n経過 " + elapsed.ToString("F0") + " 秒 / 進捗 " + progress.ToString("F0") + " / " + (route != null && route.Loaded ? route.Length.ToString("F0") : "-") + " m   クリック " + clicks
            + "\\n待機中: 1=A 2=B(試験用に、次の試行の条件を上書き) Space=開始    実行中: Esc=中止    終了後: Space=次へ" + (lastLogPath != "" ? "\\n記録: " + lastLogPath : "");
        if (bgTex == null)
        {
            bgTex = new Texture2D(1, 1);
            bgTex.SetPixel(0, 0, new Color(0f, 0f, 0f, 0.8f));
            bgTex.Apply();
        }
        var st = new GUIStyle(GUI.skin.box);
        st.alignment = TextAnchor.UpperLeft;
        st.fontSize = 18;
        st.wordWrap = true;
        st.font = UiFont.Get();
        st.normal.background = bgTex;
        st.normal.textColor = Color.white;
        GUI.Box(new Rect(10f, 10f, 1100f, 130f), info.Replace("\\n", "\n"), st);
    }
}
