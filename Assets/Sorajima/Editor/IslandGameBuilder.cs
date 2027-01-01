using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 風の羽根・強化・自動保存・知らせの UI を、シーンに置く場所。IslandBuilder.BuildIsland から呼ばれる。<br/>
/// 羽根の場所を変えたい時は、GetFeatherSpots を変えるか、シーンの Feathers の中を直接動かす。
/// </summary>
public static class IslandGameBuilder
{
    private const string ManagerName = "GameManager";
    private const string CanvasName = "GameCanvas";
    private const string FeathersName = "Feathers";
    private const string FeatherPrefabPath = IslandBuilder.PrefabFolder + "/WindFeather.prefab";

    /// <summary> 確認の後、シーンの羽根を全て元の場所に置き直す。手で動かしたり増やしたりした羽根は消える </summary>
    [MenuItem("空島/風の羽根だけ置き直す")]
    private static void OnReplaceFeathers()
    {
        Terrain terrain = Object.FindAnyObjectByType<Terrain>();
        if (terrain == null)
        {
            EditorUtility.DisplayDialog("風の羽根だけ置き直す", "Terrain が見つかりません。SorajimaScene を開いてください。", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog("風の羽根だけ置き直す", "Feathers の中を作り直します。\n手で動かした羽根や、増やした羽根は元に戻ります。", "置き直す", "やめる")) return;

        PlaceFeathers(terrain);
        EditorSceneManager.MarkSceneDirty(terrain.gameObject.scene);
    }

    /// <summary> 確認の後、セーブデータが消えて、次の再生から最初に戻る </summary>
    [MenuItem("空島/セーブデータを消す（最初から遊ぶ）")]
    private static void OnDeleteSaveData()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("セーブデータを消す", "再生を止めてから実行してください。\n再生を止める時に、もう一度保存されてしまうためです。", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog("セーブデータを消す", "集めた風の羽根や、見つけた場所の記録が消えます。\nデバッグメニューの控えも、一緒に消えます。\nこの操作は元に戻せません。", "消す", "やめる")) return;

        SaveDataManager.DeleteAll();
        Debug.Log("[SaveData] セーブデータを消しました。次の再生は、最初から始まります。");
    }

    /// <summary> 羽根・管理役・UI がシーンに置かれ、主人公とつながる。前に置いた物は消える。主人公と町を作った後に呼ぶこと </summary>
    public static void CreateAll(Terrain terrain, GameObject player)
    {
        foreach (string name in new[] { ManagerName, CanvasName })
        {
            GameObject old = GameObject.Find(name);
            if (old != null) Object.DestroyImmediate(old);
        }

        PlaceFeathers(terrain);
        GameObject canvas = IslandUIBuilder.CreateGameUI();

        var manager = new GameObject(ManagerName);
        var feathers = manager.AddComponent<FeatherManagerScript>();
        IslandBuilder.SetReference(feathers, "stamina", player.GetComponent<PlayerStaminaScript>());
        IslandBuilder.SetReference(feathers, "player", player.GetComponent<PlayerMoveScript>());
        var save = manager.AddComponent<AutoSaveScript>();
        IslandBuilder.SetReference(save, "player", player.GetComponent<PlayerMoveScript>());
        IslandBuilder.SetReference(save, "health", player.GetComponent<PlayerHealthScript>());

        IslandQuestBuilder.CreateAll(terrain, player, manager, canvas);
        // 離れた小島の羽根へ飛ばすため、羽根より後に置く
        IslandLauncherBuilder.PlaceLaunchers(terrain);
        // 住人や配達品と重ならないように、最後に置く
        IslandBattleBuilder.PlaceEnemies(terrain);
        // 他の全ての物の近くにワープ先を作るため、一番最後に置く
        IslandDebugBuilder.PlaceMenu(terrain);
    }

    /// <summary> 羽根が決まった場所に置かれる。前に置いた羽根は消える </summary>
    public static void PlaceFeathers(Terrain terrain)
    {
        GameObject old = GameObject.Find(FeathersName);
        if (old != null) Object.DestroyImmediate(old);

        GameObject prefab = CreateFeatherPrefab();
        Transform root = new GameObject(FeathersName).transform;
        Physics.SyncTransforms();

        foreach (KeyValuePair<string, Vector3> spot in GetFeatherSpots(terrain))
        {
            var feather = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root);
            feather.name = "Feather_" + spot.Key;
            feather.transform.position = spot.Value;
        }
    }

    /// <summary> 羽根の名前と場所を返す。道なりに見つかる物、寄り道の先にある物、滑空しないと届かない物を混ぜてある </summary>
    private static Dictionary<string, Vector3> GetFeatherSpots(Terrain terrain)
    {
        Vector3 Ground(float x, float z) => IslandBuilder.ToGround(terrain, new Vector2(x, z)) + Vector3.up * FloatHeight;
        Vector3 GroundAt(Vector3 p) => Ground(p.x, p.z);

        Vector2 town = IslandShape.TownCenter;
        Vector2 mountain = IslandShape.MountainCenter;
        Vector3 bridge = (IslandShape.GorgeBridgeStart + IslandShape.GorgeBridgeEnd) / 2f;
        Vector3 gorgeExit = System.Array.FindLast(IslandShape.Gorge, p => IslandShape.GetEdgeDistance(new Vector2(p.x, p.z)) > 16f);
        Vector3 camp = GameObject.Find("Camp").transform.TransformPoint(new Vector3(3.5f, 0f, 3f));

        var spots = new Dictionary<string, Vector3>
        {
            // 道なりに見つかる
            { "Lookout", Ground(IslandShape.Lookout.x + 3f, IslandShape.Lookout.z - 8f) },
            { "Windmill", Ground(IslandShape.Windmill.x + 8f, IslandShape.Windmill.y - 7f) },
            { "Town", FindFreeSpot(terrain, town + new Vector2(-22f, 24f)) },
            { "GorgeBridge", bridge + Vector3.down * 2.2f + Vector3.up * FloatHeight },
            { "Summit", Ground(mountain.x, mountain.y) },

            // 寄り道の先にある
            { "CliffFoot", FindFreeSpot(terrain, new Vector2(198f, -114f)) },
            { "UnderStoneBridge", new Vector3(-28f, IslandShape.WaterHeight + 0.7f, -75f) },
            { "GiantTree", FindFreeSpot(terrain, new Vector2(IslandShape.GiantTree.x + 11f, IslandShape.GiantTree.z - 11f)) },
            { "WaterfallGorge", GroundAt(IslandShape.Gorge[5]) },
            { "GorgeExit", GroundAt(gorgeExit) },
            { "Cave", IslandShape.CaveChamber + Vector3.up * FloatHeight },
            { "Spire", GetTop(IslandShape.Spire) },
            { "HiddenIslet", GetTop(IslandLandmarkBuilder.HiddenIslet) },
            { "Camp", FindFreeSpot(terrain, new Vector2(camp.x, camp.z)) },
            { "RiverSource", new Vector3(-112f, IslandShape.WaterHeight + 0.7f, 30f) },
            { "WestCape", FindFreeSpot(terrain, GetEdgePoint(degree: 197f)) },
            { "NorthCape", FindFreeSpot(terrain, GetEdgePoint(degree: 96f)) },

            // 高い所から滑空すると届く
            { "Arch", GetTop(IslandShape.Arch) },
            { "ClockTower", GetTop(GameObject.Find("ClockTower").transform.position) },
            { "FarIslet", GetTop(FindFarIslet(terrain)) },
        };
        return spots;
    }

    public const float FloatHeight = 1.15f;    // 羽根の中心を、地面から何m浮かせるか

    /// <summary> 島の中心から見て degree の向きの、島のふちの少し内側を返す </summary>
    private static Vector2 GetEdgePoint(float degree)
    {
        float angle = degree * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (IslandShape.GetEdgeRadius(angle) - 15f);
    }

    /// <summary> p に一番近い、壁や木にめり込まず、平らで立てる場所を返す </summary>
    public static Vector3 FindFreeSpot(Terrain terrain, Vector2 p)
    {
        for (int i = 0; i < 200; i++)
        {
            // 黄金角で回しながら少しずつ離れると、周りをまんべんなく調べられる
            float angle = i * 137.5f * Mathf.Deg2Rad;
            Vector2 point = p + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (0.7f * Mathf.Sqrt(i));
            Vector3 ground = IslandBuilder.ToGround(terrain, point);
            Vector3 local = ground - terrain.transform.position;
            if (terrain.terrainData.GetSteepness(local.x / IslandShape.TerrainSize, local.z / IslandShape.TerrainSize) > 25f) continue;
            if (Physics.CheckCapsule(ground + Vector3.up * 1.3f, ground + Vector3.up * 2.2f, 0.9f, ~0, QueryTriggerInteraction.Ignore)) continue;
            return ground + Vector3.up * FloatHeight;
        }

        Debug.LogWarning($"[Feather] {p} の近くに空いている場所がないため、そのまま置きます。");
        return IslandBuilder.ToGround(terrain, p) + Vector3.up * FloatHeight;
    }

    /// <summary> p の真上から見て、一番上にある物の少し上を返す </summary>
    public static Vector3 GetTop(Vector3 p)
    {
        if (Physics.Raycast(new Vector3(p.x, 400f, p.z), Vector3.down, out RaycastHit hit, 800f, ~0, QueryTriggerInteraction.Ignore)) return hit.point + Vector3.up * FloatHeight;

        Debug.LogWarning($"[Feather] {p} に足場がないため、そのまま置きます。");
        return p;
    }

    /// <summary> 羽根を集めれば滑空で届く、離れた小島を返す。一番少ない羽根の数で届く島を選ぶ </summary>
    private static Vector3 FindFarIslet(Terrain terrain)
    {
        const float GlideSpeed = 11f;       // PlayerMoveScript と FeatherManagerScript の初期値に合わせる
        const float GridInterval = 8f;
        Vector3 best = Vector3.zero;
        int bestCount = int.MaxValue;
        float bestMargin = 0f;

        foreach (Transform islet in GameObject.Find("Islets").transform)
        {
            float top = GetTop(islet.position).y;
            // 島じゅうの地面から飛び出してみて、届く場所があるかを調べる
            for (float x = -260f; x <= 260f; x += GridInterval)
            {
                for (float z = -260f; z <= 260f; z += GridInterval)
                {
                    var p = new Vector2(x, z);
                    if (IslandShape.GetEdgeDistance(p) < 5f) continue;
                    // 始まってすぐ通る岬から届くと、寄り道のごほうびにならないため除く
                    if (IslandShape.IsCape(p)) continue;

                    float time = Vector2.Distance(p, new Vector2(islet.position.x, islet.position.z)) / GlideSpeed;
                    float height = IslandBuilder.ToGround(terrain, p).y;
                    for (int count = 0; count <= 15; count++)
                    {
                        float margin = height - time * (2.4f - count / 5 * 0.25f) - top;
                        if (time > (100f + count * 5f) / 7f - 1f || margin < 3f) continue;
                        if (count > bestCount || (count == bestCount && margin <= bestMargin)) break;

                        bestCount = count;
                        bestMargin = margin;
                        best = islet.position;
                        break;
                    }
                }
            }
        }

        if (bestCount == int.MaxValue) Debug.LogWarning("[Feather] 滑空で届く離れた小島がありません。");

        else Debug.Log($"[Feather] 離れた小島には、羽根 {bestCount} 個で届きます。");
        return best;
    }

    // ここから下は、羽根の形を作る処理

    /// <summary> 羽根のプレハブを保存して返す。プレハブを直すと、置いてある全ての羽根に反映される </summary>
    private static GameObject CreateFeatherPrefab()
    {
        var feather = new GameObject("WindFeather") { layer = LayerMask.NameToLayer("Ignore Raycast") };
        var area = feather.AddComponent<SphereCollider>();
        area.isTrigger = true;
        // 滑空したまま近くを通っても取れるように、見た目より大きくする
        area.radius = 1.9f;

        GameObject model = IslandBuilder.CreateMeshObject("Model", CreateFeatherMesh(), IslandBuilder.GetMaterial("WindFeather", "Sorajima/WindFeather"), feather.transform, hasCollider: false);
        model.transform.localRotation = Quaternion.Euler(0f, 0f, -18f);
        model.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

        GameObject beam = IslandBuilder.CreateMeshObject("Beam", CreateBeamMesh(), IslandBuilder.GetMaterial("LightBeam", "Sorajima/LightBeam"), feather.transform, hasCollider: false);
        beam.transform.localPosition = Vector3.down * FloatHeight;
        beam.transform.localScale = new Vector3(0.7f, 16f, 0.7f);
        beam.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        beam.GetComponent<MeshRenderer>().receiveShadows = false;

        var script = feather.AddComponent<WindFeatherScript>();
        IslandBuilder.SetReference(script, "model", model.transform);
        IslandBuilder.SetReference(script, "beam", beam);

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(feather, FeatherPrefabPath);
        Object.DestroyImmediate(feather);
        return prefab;
    }

    /// <summary> 軸を中心に、左右の毛が後ろへ反った羽根を作る。長さは約1.3m </summary>
    private static Mesh CreateFeatherMesh()
    {
        const int RowCount = 26;
        const float Length = 1.3f;
        var root = new Color(0.80f, 0.92f, 0.96f);
        var tip = new Color(0.10f, 0.58f, 0.82f);

        var vertices = new List<Vector3>();
        var colors = new List<Color>();
        var triangles = new List<int>();

        for (int row = 0; row <= RowCount; row++)
        {
            float t = row / (float)RowCount;
            float y = (t - 0.5f) * Length;
            // 横から見ると、軸がゆるく曲がっている
            float bend = 0.16f * (2f * t - 1f) * (2f * t - 1f);

            // 根元の2割は軸だけにして、そこから毛を広げ、先へ向けて細くする
            float vane = Mathf.Clamp01((t - 0.18f) / 0.82f);
            float width = 0.21f * Mathf.SmoothStep(0f, 1f, vane * 5f) * Mathf.Sqrt(Mathf.Clamp01(1f - vane * vane));
            // 毛先をギザギザにして、1枚の板に見えないようにする
            float notch = row % 6 == 0 && vane > 0.1f ? 0.62f : 1f;
            width = Mathf.Max(0.014f, width * notch);

            // 左の毛先・軸・右の毛先。毛先を上へずらすと、毛が斜めに流れて見える
            vertices.Add(new Vector3(-width * 0.8f, y + width * 0.45f, bend - width * 0.35f));
            vertices.Add(new Vector3(0f, y, bend));
            vertices.Add(new Vector3(width, y + width * 0.45f, bend - width * 0.35f));
            Color color = Color.Lerp(root, tip, Mathf.SmoothStep(0f, 1f, (t - 0.45f) / 0.55f));
            colors.Add(color * 0.82f);
            colors.Add(Color.Lerp(color, Color.white, 0.45f));
            colors.Add(color);
        }

        for (int row = 0; row < RowCount; row++)
        {
            for (int side = 0; side < 2; side++)
            {
                int i = row * 3 + side;
                triangles.AddRange(new[] { i, i + 3, i + 1, i + 1, i + 3, i + 4 });
            }
        }

        return CreateMesh("WindFeather", vertices, colors, null, triangles);
    }

    /// <summary> 半径1・高さ1 の、ふたのない筒を作る。uv の y が、下で 0、上で 1 になる </summary>
    public static Mesh CreateBeamMesh()
    {
        const int SegmentCount = 20;
        var vertices = new List<Vector3>();
        var uvs = new List<Vector2>();
        var triangles = new List<int>();

        for (int i = 0; i <= SegmentCount; i++)
        {
            float angle = i * Mathf.PI * 2f / SegmentCount;
            for (int y = 0; y < 2; y++)
            {
                vertices.Add(new Vector3(Mathf.Cos(angle), y, Mathf.Sin(angle)));
                uvs.Add(new Vector2(i / (float)SegmentCount, y));
            }

            if (i == SegmentCount) continue;
            int v = i * 2;
            triangles.AddRange(new[] { v, v + 1, v + 2, v + 2, v + 1, v + 3 });
        }

        Mesh mesh = CreateMesh("LightBeam", vertices, null, uvs, triangles);
        // 自動計算だと継ぎ目で向きがずれて線が見えるため、中心からの向きをそのまま使う
        mesh.normals = vertices.ConvertAll(v => new Vector3(v.x, 0f, v.z).normalized).ToArray();
        return mesh;
    }

    private static Mesh CreateMesh(string name, List<Vector3> vertices, List<Color> colors, List<Vector2> uvs, List<int> triangles)
    {
        var mesh = new Mesh { name = name };
        mesh.SetVertices(vertices);
        if (colors != null) mesh.SetColors(colors);
        if (uvs != null) mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}
