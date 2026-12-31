using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary> 開発中だけ使うデバッグメニューと、ワープ先をシーンに置く場所 </summary>
public static class IslandDebugBuilder
{
    private const string MenuName = "DebugMenu";
    private const string GreatLauncherName = "GreatLauncher";

    /// <summary> 確認の後、デバッグメニューとワープ先を作り直す </summary>
    [MenuItem("空島/デバッグメニューだけ置き直す")]
    private static void OnReplaceMenu()
    {
        Terrain terrain = Object.FindAnyObjectByType<Terrain>();
        if (terrain == null)
        {
            EditorUtility.DisplayDialog("デバッグメニューだけ置き直す", "Terrain が見つかりません。SorajimaScene を開いてください。", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog("デバッグメニューだけ置き直す", "DebugMenu の中を作り直します。\n自分で増やしたワープ先や、書き換えたチャプターは消えます。", "置き直す", "やめる")) return;

        PlaceMenu(terrain);
        EditorSceneManager.MarkSceneDirty(terrain.gameObject.scene);
    }

    /// <summary> デバッグメニューとワープ先がシーンに置かれる。前に置いた物は消える。住人・配達品・飛射機を置いた後に呼ぶこと </summary>
    public static void PlaceMenu(Terrain terrain)
    {
        GameObject old = GameObject.Find(MenuName);
        if (old != null) Object.DestroyImmediate(old);

        Physics.SyncTransforms();
        // [重要] : ワープ先は Canvas の中に置かない。画面の大きさに合わせて、場所がずれてしまうため
        var menu = new GameObject(MenuName);
        // 他の UI より手前で、画面を覆う白よりは後ろに出す
        GameObject canvas = IslandUIBuilder.CreateCanvas("DebugMenuCanvas", sortingOrder: 90);
        canvas.transform.SetParent(menu.transform);
        canvas.AddComponent<GraphicRaycaster>();
        var script = menu.AddComponent<DebugMenuScript>();
        IslandBuilder.SetReference(script, "player", Object.FindAnyObjectByType<PlayerMoveScript>());
        IslandBuilder.SetReference(script, "followCamera", Object.FindAnyObjectByType<ThirdPersonCameraScript>());
        CreatePanel(script, canvas.transform);

        Transform points = IslandBuilder.CreateGroup("WarpPoints", menu.transform, Vector3.zero);
        CreateWarpPoints(points, terrain);
        PlaceLauncherPoints();
        SetChapters(script);
    }

    /// <summary> 飛射機のワープ先が、それぞれの飛射機の中に置かれ、飛射機を動かすと一緒に付いてくる。飛射機を置き直した後にも呼ぶこと </summary>
    public static void PlaceLauncherPoints()
    {
        PlacePoint("Launcher_Town", "飛射機：町はずれ");
        PlacePoint("Launcher_MountainFoot", "飛射機：山のふもと");
        PlacePoint("Launcher_Cape", "飛射機：北東の岬");
        PlacePoint(GreatLauncherName, "飛射機：山頂の大飛射機");
        ConnectLostChapters();

        static void PlacePoint(string launcherName, string label)
        {
            // 櫓の床の上の、すぐに乗れる所
            const float Behind = 1.9f;
            Transform launcher = GameObject.Find(launcherName).transform;
            Transform old = launcher.Find("Warp_" + launcherName);
            if (old != null) Object.DestroyImmediate(old.gameObject);

            // 大飛射機は機械が大きいため、終わりの画面の後に立つ所と同じにする
            Transform wide = launcher.Find("ReturnPoint");
            Vector3 position = wide != null ? wide.position : launcher.position - launcher.forward * Behind;
            AddPoint(launcher, "Warp_" + launcherName, label, position, launcher.eulerAngles.y);
        }
    }

    /// <summary> 飛射機を置き直して始まる場所がなくなったチャプターが、新しい大飛射機から始まるようになる </summary>
    private static void ConnectLostChapters()
    {
        DebugMenuScript menu = Object.FindAnyObjectByType<DebugMenuScript>();
        if (menu == null) return;

        var serialized = new SerializedObject(menu);
        SerializedProperty chapters = serialized.FindProperty("chapters");
        for (int i = 0; i < chapters.arraySize; i++)
        {
            SerializedProperty startPoint = chapters.GetArrayElementAtIndex(i).FindPropertyRelative("StartPoint");
            if (startPoint.objectReferenceValue == null) startPoint.objectReferenceValue = GameObject.Find("Warp_" + GreatLauncherName).GetComponent<DebugWarpPointScript>();
        }

        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void CreatePanel(DebugMenuScript script, Transform canvas)
    {
        const float WarpWidth = 940f;
        const float ChapterWidth = 500f;
        const float Height = 700f;
        const float Bottom = -30f;

        RectTransform panel = IslandUIBuilder.CreateRect("Panel", canvas, Vector2.zero, new Vector2(1560f, 880f));
        panel.gameObject.AddComponent<Image>().color = new Color(0.05f, 0.09f, 0.18f, 0.93f);
        // ボタンを押せるようにする仕組み。遊んでいる間は要らないため、メニューと一緒に隠れるようにする
        panel.gameObject.AddComponent<EventSystem>();
        panel.gameObject.AddComponent<InputSystemUIInputModule>();

        AddText("TitleText", "デバッグメニュー", new Vector2(0f, 396f), 34);
        AddText("CloseText", "F1 か Esc で閉じる", new Vector2(600f, 396f), 22);
        AddText("WarpText", "ワープ", new Vector2(-270f, 344f), 26);
        AddText("ChapterText", "物語のチャプター", new Vector2(490f, 344f), 26);

        RectTransform warps = AddGrid("Warps", new Vector2(-270f, Bottom), new Vector2(WarpWidth, Height), columnCount: 3);
        RectTransform chapters = AddGrid("Chapters", new Vector2(490f, Bottom), new Vector2(ChapterWidth, Height), columnCount: 1);

        Button template = CreateButton("ButtonTemplate", panel, Vector2.zero, new Vector2(300f, 60f), "");
        Button restore = CreateButton("RestoreButton", panel, new Vector2(490f, -390f), new Vector2(ChapterWidth, 60f), "移す前の続きに戻す");
        restore.image.color = new Color(0.62f, 0.36f, 0.16f);

        IslandBuilder.SetReference(script, "panel", panel.gameObject);
        IslandBuilder.SetReference(script, "warpParent", warps);
        IslandBuilder.SetReference(script, "chapterParent", chapters);
        IslandBuilder.SetReference(script, "buttonTemplate", template);
        IslandBuilder.SetReference(script, "restoreButton", restore);
        // 再生していない時に、Game ビューをふさがないようにする
        panel.gameObject.SetActive(false);

        void AddText(string name, string text, Vector2 position, int size)
        {
            IslandUIBuilder.CreateText(name, panel, position, new Vector2(600f, 50f), size, TextAnchor.MiddleCenter).text = text;
        }

        RectTransform AddGrid(string name, Vector2 position, Vector2 size, int columnCount)
        {
            const float Spacing = 12f;
            RectTransform rect = IslandUIBuilder.CreateRect(name, panel, position, size);
            var grid = rect.gameObject.AddComponent<GridLayoutGroup>();
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = columnCount;
            grid.spacing = Vector2.one * Spacing;
            grid.cellSize = new Vector2((size.x - Spacing * (columnCount - 1)) / columnCount, 60f);
            return rect;
        }
    }

    private static Button CreateButton(string name, RectTransform parent, Vector2 position, Vector2 size, string label)
    {
        RectTransform rect = IslandUIBuilder.CreateRect(name, parent, position, size);
        Image back = rect.gameObject.AddComponent<Image>();
        back.color = new Color(0.20f, 0.33f, 0.52f);
        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = back;
        ColorBlock colors = button.colors;
        // 明るくするには 1 より大きい色が要るが、ボタンの色は 1 が上限のため、普段の方を暗くしておく
        colors.normalColor = new Color(0.78f, 0.78f, 0.78f);
        colors.selectedColor = colors.normalColor;
        colors.highlightedColor = Color.white;
        colors.disabledColor = new Color(0.4f, 0.4f, 0.4f, 0.5f);
        button.colors = colors;

        Text text = IslandUIBuilder.CreateText("Label", rect, Vector2.zero, Vector2.zero, 23, TextAnchor.MiddleCenter);
        text.rectTransform.anchorMin = Vector2.zero;
        text.rectTransform.anchorMax = Vector2.one;
        text.text = label;
        return button;
    }

    // ここから下は、ワープ先を置く処理。並べた順に、メニューのボタンも並ぶ

    private static void CreateWarpPoints(Transform root, Terrain terrain)
    {
        Vector3 town = IslandBuilder.ToGround(terrain, IslandShape.TownCenter);
        Transform start = GameObject.Find("Player").transform;

        // 町と、その周り
        AddPoint(root, "Warp_Start", "始まりの道", start.position, start.eulerAngles.y);
        AddNear(root, "Warp_Lookout", "高台", IslandShape.Lookout, 0f, lookAt: town);
        AddNear(root, "Warp_Town", "町の広場", town, 6f);
        AddNpc(root, "Postmaster", "配達屋の局長");
        AddNpc(root, "Clockmaker", "ロイ（時計塔）");

        // 平原
        AddNpc(root, "Miller", "ガンツ（風車の丘）");
        AddNear(root, "Warp_ClockGear", "歯車（大樹の広場）", Find("Parcel_ClockGear"), 1.6f);

        // 谷と洞窟
        AddNear(root, "Warp_Gorge", "滝つぼの谷", Find("PlaceName_WaterfallGorge"), 0f, lookAt: IslandShape.CaveChamber);
        AddNear(root, "Warp_WheatSeed", "種麦（滝の裏の洞窟）", Find("Parcel_WheatSeed"), 1.6f);
        AddNear(root, "Warp_GorgeBridge", "吊り橋", IslandShape.GorgeBridgeStart, 2f, lookAt: IslandShape.GorgeBridgeEnd);

        // 山
        AddNpc(root, "HutKeeper", "マーサ（山小屋）");
        AddNear(root, "Warp_Lake", "山小屋の池", new Vector3(IslandShape.Lake.x - 9f, IslandShape.Lake.y, IslandShape.Lake.z - 20f), 0f, lookAt: IslandShape.Lake);
        AddNear(root, "Warp_Telescope", "望遠鏡（隠れた小島）", Find("Parcel_Telescope"), 1.6f);
        AddNear(root, "Warp_Spire", "岩の塔", IslandGameBuilder.GetTop(IslandShape.Spire), 2.5f);
        AddNear(root, "Warp_Arch", "岩のアーチ", IslandShape.Arch, 3f);
        AddNear(root, "Warp_Camp", "野営地", Find("Camp"), 4f);
        AddNear(root, "Warp_LastParcel", "山頂の荷物", Find("LastParcel"), 1.8f);

        // 島のはずれ
        AddNear(root, "Warp_FarIslet", "離れた小島", Find("Feather_FarIslet") + Vector3.down * IslandGameBuilder.FloatHeight, 2.6f);
    }

    private static Vector3 Find(string name) => GameObject.Find(name).transform.position;

    /// <summary> 住人の目の前に置く </summary>
    private static void AddNpc(Transform root, string npcName, string label)
    {
        const float TalkDistance = 1.8f;
        Transform npc = GameObject.Find(npcName).transform;
        AddNear(root, "Warp_" + npcName, label, npc.position, TalkDistance, frontYaw: npc.eulerAngles.y);
    }

    /// <summary>
    /// target から distance（m）くらい離れた、立てる所を探して置く。frontYaw（度）の方向から順に、左右へ広げて探す。<br/>
    /// lookAt がなければ target の方を向く
    /// </summary>
    private static void AddNear(Transform root, string name, string label, Vector3 target, float distance, Vector3? lookAt = null, float frontYaw = 0f)
    {
        const float SearchRange = 8f;
        for (float radius = distance; radius < distance + SearchRange; radius += 0.4f)
        {
            for (int i = 0; i < 24; i++)
            {
                // 0, 15, -15, 30, -30 … の順に調べる
                float degree = (i + 1) / 2 * (i % 2 == 0 ? -15f : 15f);
                Vector3 around = target + Quaternion.Euler(0f, frontYaw + degree, 0f) * Vector3.forward * radius;
                if (!TryGetStand(around, target, out Vector3 stand)) continue;

                Vector3 direction = (lookAt ?? target) - stand;
                AddPoint(root, name, label, stand, Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg);
                return;
            }
        }

        Debug.LogWarning($"[Debug] {label} の近くに立てる所がないため、ワープ先を置きませんでした。");
    }

    /// <summary> around のすぐ下に、広くて平らで、target との間に壁がない床があれば、その場所を返す </summary>
    private static bool TryGetStand(Vector3 around, Vector3 target, out Vector3 stand)
    {
        const float MaxSlope = 28f;
        stand = around;
        if (!TryGetFloor(around, out RaycastHit floor) || Vector3.Angle(floor.normal, Vector3.up) > MaxSlope) return false;

        stand = floor.point;
        if (IslandShape.GetRiverDistance(new Vector2(stand.x, stand.z)) < 12f && stand.y < IslandShape.WaterHeight + 0.2f) return false;
        if (Physics.CheckCapsule(stand + Vector3.up * 0.6f, stand + Vector3.up * 1.6f, 0.45f, ~0, QueryTriggerInteraction.Ignore)) return false;

        // 近すぎると、着いた瞬間に羽根を取ってしまうため
        const float FeatherDistance = 2.5f;
        foreach (WindFeatherScript feather in Object.FindObjectsByType<WindFeatherScript>(FindObjectsSortMode.None))
        {
            if (Vector3.Distance(feather.transform.position, stand + Vector3.up) < FeatherDistance) return false;
        }

        // 崖のふちに立つと、着いた瞬間に落ちてしまうため、周りにも床があるか調べる
        for (int degree = 0; degree < 360; degree += 90)
        {
            Vector3 side = stand + Quaternion.Euler(0f, degree, 0f) * Vector3.forward * 0.8f;
            if (!TryGetFloor(side, out RaycastHit sideFloor) || Mathf.Abs(sideFloor.point.y - stand.y) > 0.7f) return false;
        }

        // 相手そのものに当たった時は、間に壁があるとはみなさない
        bool isBlocked = Physics.Linecast(stand + Vector3.up * 1.3f, target + Vector3.up * 1.3f, out RaycastHit wall, ~0, QueryTriggerInteraction.Ignore);
        return !isBlocked || Vector3.Distance(wall.point, target + Vector3.up * 1.3f) < 1.2f;
    }

    // 洞窟や岩の下でも使えるように、上空からではなく、少しだけ上から調べる
    private static bool TryGetFloor(Vector3 p, out RaycastHit hit) => Physics.Raycast(p + Vector3.up * 1.8f, Vector3.down, out hit, 5f, ~0, QueryTriggerInteraction.Ignore);

    private static void AddPoint(Transform root, string name, string label, Vector3 position, float yaw)
    {
        Transform point = new GameObject(name).transform;
        point.SetParent(root, worldPositionStays: true);
        point.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));

        var serialized = new SerializedObject(point.gameObject.AddComponent<DebugWarpPointScript>());
        serialized.FindProperty("label").stringValue = label;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetChapters(DebugMenuScript script)
    {
        var serialized = new SerializedObject(script);
        SerializedProperty chapters = serialized.FindProperty("chapters");
        chapters.arraySize = 0;
        Add("1　島に着いたところ（最初から）", StoryStage.Arrival, 0, "Warp_Start", isFromStart: true);
        Add("2　局長と話した後（部品 0 / 3）", StoryStage.Deliveries, 0, "Warp_Postmaster");
        Add("3　ロイに届けた後（部品 1 / 3）", StoryStage.Deliveries, 1, "Warp_Miller");
        Add("4　ガンツに届けた後（部品 2 / 3）", StoryStage.Deliveries, 2, "Warp_HutKeeper");
        Add("5　全て届けた後（部品 3 / 3）", StoryStage.Deliveries, 3, "Warp_Postmaster");
        Add("6　山頂へ、最後の荷物を取りに行く", StoryStage.LastParcel, 3, "Warp_LastParcel");
        Add("7　師匠の手紙を読んだ後", StoryStage.Letter, 3, "Warp_GreatLauncher");
        Add("8　大飛射機が完成し、飛び立つ直前", StoryStage.Letter, 3, "Warp_GreatLauncher", isBuilt: true);
        Add("9　物語が終わった後", StoryStage.Ending, 3, "Warp_GreatLauncher", isBuilt: true);
        serialized.ApplyModifiedPropertiesWithoutUndo();

        void Add(string label, StoryStage stage, int doneCount, string startPoint, bool isBuilt = false, bool isFromStart = false)
        {
            SerializedProperty chapter = chapters.GetArrayElementAtIndex(chapters.arraySize++);
            chapter.FindPropertyRelative("Label").stringValue = label;
            chapter.FindPropertyRelative("IsFromStart").boolValue = isFromStart;
            chapter.FindPropertyRelative("Stage").enumValueIndex = (int)stage;
            chapter.FindPropertyRelative("DoneCount").intValue = doneCount;
            chapter.FindPropertyRelative("IsBuilt").boolValue = isBuilt;
            chapter.FindPropertyRelative("StartPoint").objectReferenceValue = GameObject.Find(startPoint).GetComponent<DebugWarpPointScript>();
        }
    }
}
