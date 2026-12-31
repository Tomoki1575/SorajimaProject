using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 山の寄り道スポット（吊り橋・巨木・遺跡・野営地など）を置く場所。<br/>
/// 置く位置は IslandShape で決めている。IslandBuilder.BuildIsland から呼ばれる。
/// </summary>
public static class IslandLandmarkBuilder
{
    /// <summary> 全ての寄り道スポットと、場所の名前を出すUIをシーンに置く。地形を作り終えた後に呼ぶこと </summary>
    public static void CreateAll(Terrain terrain, Material solid, Material rock, Material water)
    {
        Transform root = new GameObject("Landmarks").transform;
        Material wood = IslandBuilder.GetColorMaterial("Wood", new Color(0.62f, 0.43f, 0.28f));
        Material rope = IslandBuilder.GetColorMaterial("Rope", new Color(0.78f, 0.66f, 0.45f));
        Material stone = IslandBuilder.GetColorMaterial("Stone", new Color(0.66f, 0.68f, 0.70f));

        CreateHangingBridge("GorgeBridge", root, terrain, IslandShape.GorgeBridgeStart, IslandShape.GorgeBridgeEnd, sag: 2.2f, wood, rope);
        CreateHangingBridge("SpireBridge", root, terrain, IslandShape.SpireBridgeStart, IslandShape.SpireBridgeEnd, sag: 1.2f, wood, rope);

        Mesh stream = IslandMeshFactory.CreateGorgeStream(p => IslandBuilder.ToGround(terrain, p).y, p => IslandBuilder.GetSurfaceHeight(terrain, p));
        IslandBuilder.CreateMeshObject("GorgeStream", stream, water, root, hasCollider: false);

        GameObject lake = IslandBuilder.CreateMeshObject("Lake", IslandMeshFactory.CreateLake(), water, root, hasCollider: false);
        lake.transform.position = new Vector3(IslandShape.Lake.x, IslandShape.LakeWaterHeight, IslandShape.Lake.z);

        CreateGiantTree(root);
        CreateRuins("LakeRuins", root, terrain, IslandShape.Lake, radius: 19f, count: 9, stone);
        IslandCaveBuilder.CreateAll(root, rock);
        CreateArch(root, rock);
        CreateSpireAltar(root, stone);
        CreateFloatingStones(root, rock);
        CreateCamp(root, terrain, wood, stone);
        CreateRuins("SummitRuins", root, terrain, new Vector3(IslandShape.MountainCenter.x, 0f, IslandShape.MountainCenter.y), radius: 9.5f, count: 6, stone);

        CreatePlaceNames(root);
        CreatePlaceNameUI();
    }

    /// <summary> たるんだ吊り橋を作る。見た目の床板とは別に、なめらかな見えない床で歩けるようにする </summary>
    private static void CreateHangingBridge(string name, Transform parent, Terrain terrain, Vector3 start, Vector3 end, float sag, Material wood, Material rope)
    {
        const float HalfWidth = 1.3f;
        const float PlankInterval = 0.62f;
        const float RopeHeight = 1.15f;

        Transform bridge = IslandBuilder.CreateGroup(name, parent, Vector3.zero);
        Vector3 forward = Vector3.ProjectOnPlane(end - start, Vector3.up).normalized;
        Vector3 side = Vector3.Cross(Vector3.up, forward);

        // 橋の両端を崖のふちに合わせてから、地面に少し重ねる
        // ふちより奥から始めると、たるんだ床が地面に潜って段差で進めず、重ねないとすき間に落ちる
        const float OverlapLength = 1.2f;
        Vector3 startEdge = FindCliffEdge(terrain, start, end);
        end = FindCliffEdge(terrain, end, start);
        start = startEdge;

        // たるみは放物線。真ん中（t = 0.5）で sag になる
        Vector3 GetPoint(float t) => Vector3.Lerp(start, end, t) + Vector3.down * (4f * t * (1f - t) * sag) + Vector3.up * 0.06f;

        int plankCount = Mathf.RoundToInt(Vector3.Distance(start, end) / PlankInterval);
        var centers = new List<Vector3>();
        for (int i = 0; i <= plankCount; i++)
        {
            float t = i / (float)plankCount;
            Vector3 point = GetPoint(t);
            centers.Add(point);

            // 板ごとに少し傾けて、古い橋に見せる
            Vector3 direction = GetPoint(Mathf.Min(t + 0.01f, 1f)) - GetPoint(Mathf.Max(t - 0.01f, 0f));
            float tilt = (Mathf.PerlinNoise(i * 0.7f, start.x) - 0.5f) * 7f;
            Quaternion rotation = Quaternion.LookRotation(direction) * Quaternion.Euler(0f, tilt, 0f);
            CreateSolid("Plank", bridge, point + Vector3.down * 0.05f, rotation, new Vector3(HalfWidth * 2f, 0.1f, PlankInterval * 0.8f), wood);
        }

        // 地面に重ねる部分。坂のまま延ばすとふちの所で床が地面より低くなるため、水平に足す
        centers.Insert(0, centers[0] - forward * OverlapLength);
        centers.Add(centers[centers.Count - 1] + forward * OverlapLength);
        foreach (float d in new[] { PlankInterval, PlankInterval * 2f })
        {
            var size = new Vector3(HalfWidth * 2f, 0.1f, PlankInterval * 0.8f);
            CreateSolid("Plank", bridge, start - forward * d, Quaternion.LookRotation(forward), size, wood);
            CreateSolid("Plank", bridge, end + forward * d, Quaternion.LookRotation(forward), size, wood);
        }

        foreach (float sign in new[] { -1f, 1f })
        {
            Vector3 offset = side * (HalfWidth * sign);

            // ロープは短い棒をつないで曲線に見せる
            const int RopeCount = 16;
            for (int i = 0; i < RopeCount; i++)
            {
                Vector3 from = GetPoint(i / (float)RopeCount) + offset;
                Vector3 to = GetPoint((i + 1) / (float)RopeCount) + offset;
                CreateBeam("Rope", bridge, from + Vector3.up * RopeHeight, to + Vector3.up * RopeHeight, 0.09f, rope);
                CreateBeam("RopeVertical", bridge, from, from + Vector3.up * RopeHeight, 0.05f, rope);
            }

            foreach (Vector3 edge in new[] { start, end })
            {
                CreateBeam("Post", bridge, edge + offset + Vector3.down * 1.5f, edge + offset + Vector3.up * 1.9f, 0.32f, wood, hasCollider: true);
            }
        }

        Mesh floor = IslandBuilder.SaveMesh(IslandMeshFactory.CreateBridgeCollider(name + "Collider", centers, HalfWidth));
        bridge.gameObject.AddComponent<MeshCollider>().sharedMesh = floor;
    }

    /// <summary> from から to へ進み、地面が下がり始める手前の位置を返す。y はその場所の地面の高さ </summary>
    private static Vector3 FindCliffEdge(Terrain terrain, Vector3 from, Vector3 to)
    {
        const float Step = 0.25f;
        const float DropHeight = 0.35f;     // 橋の線より何m下がったら、崖が始まったとみなすか
        Vector3 edge = from;

        for (float d = 0f; d < Vector3.Distance(from, to) / 2f; d += Step)
        {
            Vector3 point = Vector3.MoveTowards(from, to, d);
            Vector3 ground = IslandBuilder.ToGround(terrain, new Vector2(point.x, point.z));
            if (ground.y < point.y - DropHeight) break;
            edge = ground;
        }

        return edge;
    }

    /// <summary> 森の奥に、遠くからでも見える巨木を立てる。大きさ以外は平原の木と同じプレハブ </summary>
    private static void CreateGiantTree(Transform parent)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(IslandBuilder.PrefabFolder + "/RoundTree1.prefab");
        var tree = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        tree.name = "GiantTree";
        // 道の終点と重ならないように、広場の奥へずらす
        tree.transform.position = IslandShape.GiantTree + new Vector3(5f, 0f, -5f);
        tree.transform.localScale = Vector3.one * 5.2f;
    }

    /// <summary> 石の柱を輪の形に並べる。何本かは折れたり倒れたりしている。道の上には置かない </summary>
    private static void CreateRuins(string name, Transform parent, Terrain terrain, Vector3 center, float radius, int count, Material stone)
    {
        Transform ruins = IslandBuilder.CreateGroup(name, parent, Vector3.zero);

        for (int i = 0; i < count; i++)
        {
            float angle = (i + 0.35f) * Mathf.PI * 2f / count;
            var p = new Vector2(center.x + Mathf.Cos(angle) * radius, center.z + Mathf.Sin(angle) * radius);
            if (IslandShape.GetPathDistance(p) < 3f) continue;

            Vector3 ground = IslandBuilder.ToGround(terrain, p);
            Quaternion facing = Quaternion.Euler(0f, -angle * Mathf.Rad2Deg, 0f);

            // 3本に1本は倒れた柱、残りは高さの違う柱にする
            if (i % 3 == 2)
            {
                CreateSolid("FallenPillar", ruins, ground + Vector3.up * 0.4f, facing * Quaternion.Euler(0f, 35f, 86f), new Vector3(1.1f, 4f, 0.9f), stone, hasCollider: true);
                continue;
            }

            float height = i % 2 == 0 ? 4.6f : 3f;
            CreateSolid("Pillar", ruins, ground + Vector3.up * (height / 2f - 0.5f), facing * Quaternion.Euler(3f, 0f, -4f), new Vector3(1f, height, 1.3f), stone, hasCollider: true);
        }
    }

    /// <summary> 登山道をまたぐ岩のアーチを置く </summary>
    private static void CreateArch(Transform parent, Material rock)
    {
        // 道の向きは、アーチに一番近い道の点と、その次の点から求める
        Vector3[] path = IslandShape.MountainPaths[1];
        int nearest = 0;
        for (int i = 1; i < path.Length - 1; i++)
        {
            if ((path[i] - IslandShape.Arch).sqrMagnitude < (path[nearest] - IslandShape.Arch).sqrMagnitude) nearest = i;
        }

        Vector3 direction = Vector3.ProjectOnPlane(path[nearest + 1] - path[nearest], Vector3.up);
        GameObject arch = IslandBuilder.CreateMeshObject("Arch", IslandMeshFactory.CreateArch(), rock, parent, hasCollider: true);
        arch.transform.SetPositionAndRotation(IslandShape.Arch, Quaternion.LookRotation(direction));
    }

    /// <summary> 岩の塔の上に、低い石の台を置く </summary>
    private static void CreateSpireAltar(Transform parent, Material stone)
    {
        // 浮き石への通り道を空けるため、中心から横へずらす
        Vector3 side = Vector3.Cross(Vector3.up, GetStoneDirection());
        Vector3 position = IslandShape.Spire + side * 3f;
        CreateSolid("Altar", parent, position + Vector3.up * 0.25f, Quaternion.LookRotation(side), new Vector3(1.8f, 0.7f, 1.2f), stone, hasCollider: true);
        CreateSolid("Tablet", parent, position + side * 0.4f + Vector3.up * 1.4f, Quaternion.LookRotation(side) * Quaternion.Euler(-6f, 0f, 0f), new Vector3(1.2f, 1.9f, 0.3f), stone, hasCollider: true);
    }

    /// <summary> 岩の塔から外へ、浮き石が伸びていく向き </summary>
    private static Vector3 GetStoneDirection() => Vector3.ProjectOnPlane(IslandShape.Spire, Vector3.up).normalized;

    /// <summary> 浮き石の番号から、その上面の位置を返す。左右に互い違いに並び、少しずつ高くなる </summary>
    public static Vector3 GetStonePosition(int index)
    {
        Vector3 direction = GetStoneDirection();
        Vector3 side = Vector3.Cross(Vector3.up, direction) * (index % 2 == 0 ? 1.3f : -1.3f);
        return IslandShape.Spire + direction * (StoneStart + index * StoneInterval) + side + Vector3.up * ((index + 1) * 0.5f);
    }

    public const int StoneCount = 7;
    private const float StoneStart = 10f;       // 塔の中心から最初の浮き石までの距離
    private const float StoneInterval = 6.4f;   // 浮き石の間隔。走りジャンプで約7m 跳べる

    /// <summary> 浮き石を渡った先の、小島の中心 </summary>
    public static Vector3 HiddenIslet => IslandShape.Spire + GetStoneDirection() * (StoneStart + StoneCount * StoneInterval + 5.5f) + Vector3.up * 4f;

    /// <summary> 岩の塔の先に、ジャンプで渡れる浮き石と、隠れた小島を置く </summary>
    private static void CreateFloatingStones(Transform parent, Material rock)
    {
        Transform group = IslandBuilder.CreateGroup("FloatingStones", parent, Vector3.zero);
        Mesh mesh = IslandBuilder.SaveMesh(IslandMeshFactory.CreateFloatingStone());

        for (int i = 0; i < StoneCount; i++)
        {
            GameObject stone = IslandBuilder.CreateMeshObject("Stone", mesh, rock, group, hasCollider: true);
            stone.transform.position = GetStonePosition(i);
            stone.transform.rotation = Quaternion.Euler(0f, i * 67f, 0f);
            stone.transform.localScale = Vector3.one * 2.2f;
        }

        var isletMesh = AssetDatabase.LoadAssetAtPath<Mesh>(IslandBuilder.GeneratedFolder + "/Islet2.asset");
        GameObject islet = IslandBuilder.CreateMeshObject("HiddenIslet", isletMesh, rock, group, hasCollider: true);
        islet.transform.position = HiddenIslet;
        islet.transform.localScale = Vector3.one * 7.5f;

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(IslandBuilder.PrefabFolder + "/RoundTree2.prefab");
        var tree = (GameObject)PrefabUtility.InstantiatePrefab(prefab, group);
        tree.transform.position = HiddenIslet + GetStoneDirection() * 2.5f + Vector3.up * 0.3f;
    }

    /// <summary> 町を見下ろす崖の上に、テントとたき火の跡を置く </summary>
    private static void CreateCamp(Transform parent, Terrain terrain, Material wood, Material stone)
    {
        Material cloth = IslandBuilder.GetColorMaterial("TentCloth", new Color(0.90f, 0.80f, 0.58f));
        Transform camp = IslandBuilder.CreateGroup("Camp", parent, IslandShape.Camp);

        // 町の方を向ける
        Vector3 toTown = new Vector3(IslandShape.TownCenter.x, 0f, IslandShape.TownCenter.y) - IslandShape.Camp;
        camp.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(toTown, Vector3.up));

        // テント。2枚の布を三角に立てかけた形
        Vector3 tent = camp.TransformPoint(new Vector3(-3.6f, 0f, 0.5f));
        foreach (float sign in new[] { -1f, 1f })
        {
            Vector3 position = tent + camp.right * (sign * 0.75f) + Vector3.up * 0.95f;
            CreateSolid("Tent", camp, position, camp.rotation * Quaternion.Euler(0f, 0f, sign * 38f), new Vector3(0.08f, 2.5f, 3f), cloth, hasCollider: true);
        }

        // たき火。輪に並べた石と、組んだ薪
        Vector3 fire = camp.TransformPoint(new Vector3(0.6f, 0f, 1.5f));
        for (int i = 0; i < 7; i++)
        {
            Quaternion angle = Quaternion.Euler(0f, i * 360f / 7f, 0f);
            CreateSolid("FireStone", camp, fire + angle * Vector3.forward * 0.65f + Vector3.up * 0.08f, angle, new Vector3(0.38f, 0.28f, 0.26f), stone);
        }

        for (int i = 0; i < 3; i++) CreateBeam("Log", camp, fire + Quaternion.Euler(0f, i * 120f, 0f) * Vector3.forward * 0.4f, fire + Vector3.up * 0.55f, 0.12f, wood);

        // 腰かけの丸太
        CreateBeam("Seat", camp, camp.TransformPoint(new Vector3(-0.6f, 0.25f, -0.4f)), camp.TransformPoint(new Vector3(1.8f, 0.25f, -0.4f)), 0.45f, wood, hasCollider: true);
    }

    /// <summary> それぞれの場所に、名前が出る範囲を置く。名前は Inspector で変えられる </summary>
    private static void CreatePlaceNames(Transform parent)
    {
        Transform group = IslandBuilder.CreateGroup("PlaceNames", parent, Vector3.zero);
        var summit = new Vector3(IslandShape.MountainCenter.x, 147f, IslandShape.MountainCenter.y);

        CreatePlaceName(group, "PlaceName_Lookout", "見晴らしの丘", IslandShape.Lookout, 10f);
        CreatePlaceName(group, "PlaceName_GiantTreeClearing", "大樹の広場", IslandShape.GiantTree, 14f);
        CreatePlaceName(group, "PlaceName_GorgeBridge", "風鳴りの吊り橋", (IslandShape.GorgeBridgeStart + IslandShape.GorgeBridgeEnd) / 2f, 14f);
        CreatePlaceName(group, "PlaceName_WaterfallGorge", "滝つぼの谷", IslandShape.Gorge[4], 11f);
        CreatePlaceName(group, "PlaceName_LakeRuins", "鏡池の遺跡", IslandShape.Lake, 21f);
        CreatePlaceName(group, "PlaceName_Spire", "見張り岩", IslandShape.Spire, 5f);
        CreatePlaceName(group, "PlaceName_HiddenIslet", "空のはずれの小島", HiddenIslet, 6f);
        CreatePlaceName(group, "PlaceName_Camp", "だれかの野営地", IslandShape.Camp, 8f);
        CreatePlaceName(group, "PlaceName_Summit", "山頂", summit, 8f);
    }

    /// <summary> 主人公が入ると場所の名前が画面に出る、見えない範囲を置く </summary>
    public static void CreatePlaceName(Transform parent, string objectName, string placeName, Vector3 position, float radius)
    {
        var place = new GameObject(objectName);
        place.transform.SetParent(parent);
        place.transform.position = position;
        // カメラの壁よけが、見えない範囲に反応しないようにする
        place.layer = LayerMask.NameToLayer("Ignore Raycast");

        var area = place.AddComponent<SphereCollider>();
        area.isTrigger = true;
        area.radius = radius;

        var serialized = new SerializedObject(place.AddComponent<PlaceNameTriggerScript>());
        serialized.FindProperty("placeName").stringValue = placeName;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary> 場所の名前を出す Canvas を作る </summary>
    private static void CreatePlaceNameUI()
    {
        var canvasObject = new GameObject("PlaceNameCanvas");
        canvasObject.AddComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var groupObject = new GameObject("Group", typeof(RectTransform), typeof(CanvasGroup));
        SetRect(groupObject, canvasObject.transform, new Vector2(0f, 270f), new Vector2(1000f, 130f));
        var group = groupObject.GetComponent<CanvasGroup>();
        group.alpha = 0f;

        // [Memo] : TextMeshPro は日本語フォントの準備が必要なため、パソコンのフォントで表示できる Text を使う
        var textObject = new GameObject("NameText", typeof(RectTransform));
        SetRect(textObject, groupObject.transform, new Vector2(0f, 12f), new Vector2(1000f, 100f));
        Text text = textObject.AddComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = 60;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = Color.white;
        Shadow shadow = textObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0.05f, 0.15f, 0.3f, 0.75f);
        shadow.effectDistance = new Vector2(2.5f, -2.5f);

        var lineObject = new GameObject("Line", typeof(RectTransform));
        SetRect(lineObject, groupObject.transform, new Vector2(0f, -44f), new Vector2(420f, 3f));
        lineObject.AddComponent<Image>().color = new Color(1f, 1f, 1f, 0.85f);

        var ui = canvasObject.AddComponent<PlaceNameUIScript>();
        IslandBuilder.SetReference(ui, "group", group);
        IslandBuilder.SetReference(ui, "nameText", text);
    }

    private static void SetRect(GameObject target, Transform parent, Vector2 position, Vector2 size)
    {
        var rect = (RectTransform)target.transform;
        rect.SetParent(parent, worldPositionStays: false);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    /// <summary> 2点をつなぐ細長い棒を作る </summary>
    private static void CreateBeam(string name, Transform parent, Vector3 from, Vector3 to, float width, Material material, bool hasCollider = false)
    {
        Quaternion rotation = Quaternion.FromToRotation(Vector3.forward, to - from);
        CreateSolid(name, parent, (from + to) / 2f, rotation, new Vector3(width, width, Vector3.Distance(from, to)), material, hasCollider);
    }

    /// <summary> ワールド座標で向きと大きさを決めた箱を作る。hasCollider が false なら、すり抜ける </summary>
    private static void CreateSolid(string name, Transform parent, Vector3 position, Quaternion rotation, Vector3 size, Material material, bool hasCollider = false)
    {
        GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        if (!hasCollider) Object.DestroyImmediate(box.GetComponent<Collider>());
        box.name = name;
        box.transform.SetParent(parent);
        box.transform.SetPositionAndRotation(position, rotation);
        box.transform.localScale = size;
        box.GetComponent<MeshRenderer>().sharedMaterial = material;
    }
}
