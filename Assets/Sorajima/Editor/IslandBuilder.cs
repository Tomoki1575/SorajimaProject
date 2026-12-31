using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 空島のシーンを自動で組み立てるエディター拡張。Unity の上のメニュー「空島」から使う。<br/>
/// 形の数値は IslandShape、メッシュの作り方は IslandMeshFactory、寄り道の場所は IslandLandmarkBuilder、町と昼夜は IslandTownBuilder、風の羽根と自動保存は IslandGameBuilder、主人公の見た目は PlayerModelBuilder にある。
/// </summary>
public static class IslandBuilder
{
    public const string Root = "Assets/Sorajima";
    public const string GeneratedFolder = Root + "/Generated";
    private const string MaterialFolder = Root + "/Materials";
    public const string PrefabFolder = Root + "/Prefabs";
    private const string ScenePath = Root + "/Scenes/SorajimaScene.unity";
    private const string NatureName = "Nature";

    private const int HeightmapResolution = 513;
    private const int AlphamapResolution = 512;
    private const int RandomSeed = 20261231;    // 変えると、木と岩の並びが変わる

    /// <summary> 確認の後、SorajimaScene を最初から作り直す。シーンと地形に手で加えた変更は全て消える </summary>
    [MenuItem("空島/島を最初から作り直す（手で変えた所は消える）")]
    private static void OnRebuildIsland()
    {
        bool isAccepted = EditorUtility.DisplayDialog("島を最初から作り直す",
            "SorajimaScene と地形・メッシュ・プレハブを作り直します。\n手で動かした物や、塗り直した地形は元に戻ります。", "作り直す", "やめる");
        if (!isAccepted) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        BuildIsland();
    }

    /// <summary> 開いているシーンの木と岩だけを、今の地形の高さに合わせて置き直す。地形を手で変えた後に使う </summary>
    [MenuItem("空島/木と岩だけ置き直す")]
    private static void OnReplaceNature()
    {
        Terrain terrain = Object.FindAnyObjectByType<Terrain>();
        if (terrain == null)
        {
            EditorUtility.DisplayDialog("木と岩だけ置き直す", "Terrain が見つかりません。SorajimaScene を開いてください。", "OK");
            return;
        }

        GameObject old = GameObject.Find(NatureName);
        if (old != null) Undo.DestroyObjectImmediate(old);

        GameObject nature = PlaceNature(terrain, LoadNaturePrefabs());
        Undo.RegisterCreatedObjectUndo(nature, "木と岩だけ置き直す");
        EditorSceneManager.MarkSceneDirty(nature.scene);
    }

    /// <summary> 確認なしで全てを作り、SorajimaScene として保存する。保存していない今のシーンの変更は失われる </summary>
    public static void BuildIsland()
    {
        foreach (string folder in new[] { GeneratedFolder, MaterialFolder, PrefabFolder, Root + "/Scenes" }) Directory.CreateDirectory(folder);
        AssetDatabase.Refresh();

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        Material solid = GetMaterial("Solid", "Sorajima/ToonLit");
        // 角ばった岩は面ごとに光と影が分かれすぎて市松模様に見えるため、境目を広くぼかす
        Material rock = GetMaterial("Rock", "Sorajima/ToonLit", material => material.SetFloat("_Softness", 0.28f));
        Material water = GetWaterMaterial();
        SetUpEnvironment();

        // 地形と島の本体
        var world = new GameObject("World").transform;
        Terrain terrain = CreateTerrain(world);
        CreateMeshObject("Rock", IslandMeshFactory.CreateMainRock(), rock, world, hasCollider: true);
        // [重要] : 川より先に呼ぶ。呼ばないと、当たり判定が地形を動かす前の場所に残っていて、川の形が壊れる
        Physics.SyncTransforms();
        CreateMeshObject("River", IslandMeshFactory.CreateRiver(p => GetSurfaceHeight(terrain, p)), water, world, hasCollider: false);
        CreateBridge(world);
        Transform islets = CreateIslets(world, rock);

        // 木と岩
        CreateNaturePrefabs(solid);
        PlaceNature(terrain, LoadNaturePrefabs());
        IslandLandmarkBuilder.CreateAll(terrain, solid, rock, water);

        // 主人公とカメラ
        GameObject player = CreatePlayer();
        Transform camera = CreateCamera(player.transform);
        PlaceAtStart(terrain, player.transform, camera);
        SetReference(player.GetComponent<PlayerMoveScript>(), "cameraTransform", camera);
        SetReference(player.GetComponent<PlayerMoveScript>(), "farIslets", islets);
        IslandUIBuilder.CreateAll(player, camera.GetComponent<Camera>());
        CreateCloudSea(camera);
        IslandTownBuilder.CreateAll(terrain);
        IslandGameBuilder.CreateAll(terrain, player);

        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();
        Debug.Log("[Island] 島を作り直しました : " + ScenePath);
    }

    /// <summary> 太陽・空・環境光・霧・影の距離・画面効果が設定される </summary>
    private static void SetUpEnvironment()
    {
        var sunObject = new GameObject("Sun");
        sunObject.transform.rotation = Quaternion.Euler(46f, -50f, 0f);
        Light sun = sunObject.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = new Color(1f, 0.96f, 0.87f);
        sun.intensity = 1.05f;
        sun.shadows = LightShadows.Soft;

        // 標準の値だと足元と影の間にすき間ができ、主人公が浮いて見えるため小さくする
        sun.shadowBias = 0.03f;
        sun.shadowNormalBias = 0.15f;
        sun.GetUniversalAdditionalLightData().usePipelineSettings = false;

        RenderSettings.sun = sun;
        RenderSettings.skybox = GetMaterial("Sky", "Sorajima/ToonSky");

        // 環境光は空から計算せず、色を直接決める。空から計算すると、ライトの焼き直しが必要になるため
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.62f, 0.78f, 0.98f);
        RenderSettings.ambientEquatorColor = new Color(0.62f, 0.72f, 0.82f);
        RenderSettings.ambientGroundColor = new Color(0.45f, 0.45f, 0.55f);

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.72f, 0.88f, 1f);
        RenderSettings.fogStartDistance = 120f;
        RenderSettings.fogEndDistance = 1500f;

        // テンプレートの 50m のままだと、少し先の木の影が急に消えて見えるため伸ばす
        if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset pipeline)
        {
            pipeline.shadowDistance = 160f;
            EditorUtility.SetDirty(pipeline);
        }

        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        SaveAsset(profile, GeneratedFolder + "/PostProcess.asset");

        var bloom = profile.Add<Bloom>();
        bloom.threshold.Override(1.05f);
        bloom.intensity.Override(0.35f);
        var color = profile.Add<ColorAdjustments>();
        color.saturation.Override(10f);
        color.contrast.Override(6f);
        // テンプレートの標準設定のままだと、雲や雪の白が灰色にくすむため切る
        var tonemapping = profile.Add<Tonemapping>();
        tonemapping.mode.Override(TonemappingMode.None);
        // 効果はプロファイルの中に入れて保存しないと、次に開いた時に消えてしまう
        AssetDatabase.AddObjectToAsset(bloom, profile);
        AssetDatabase.AddObjectToAsset(color, profile);
        AssetDatabase.AddObjectToAsset(tonemapping, profile);

        Volume volume = new GameObject("PostProcess").AddComponent<Volume>();
        volume.isGlobal = true;
        volume.sharedProfile = profile;
    }

    /// <summary> IslandShape の通りに盛り上げて塗り分けた Terrain を作って返す </summary>
    private static Terrain CreateTerrain(Transform parent)
    {
        const float Size = IslandShape.TerrainSize;
        var data = new TerrainData { heightmapResolution = HeightmapResolution, alphamapResolution = AlphamapResolution };
        // [重要] : size は heightmapResolution の後に入れる。先に入れると、解像度の変更で size が変わってしまう
        data.size = new Vector3(Size, IslandShape.TerrainHeight, Size);
        SaveAsset(data, GeneratedFolder + "/IslandTerrain.asset");

        // 地面の種類。番号は 0:草 1:道 2:岩 3:雪
        data.terrainLayers = new[]
        {
            CreateTerrainLayer("Grass", new Color(0.42f, 0.72f, 0.28f), new Color(0.50f, 0.79f, 0.32f)),
            CreateTerrainLayer("Path", new Color(0.80f, 0.68f, 0.47f), new Color(0.86f, 0.75f, 0.54f)),
            CreateTerrainLayer("Cliff", new Color(0.55f, 0.51f, 0.52f), new Color(0.63f, 0.58f, 0.56f)),
            CreateTerrainLayer("Snow", new Color(0.74f, 0.82f, 0.92f), new Color(0.82f, 0.88f, 0.95f)),
        };
        ShapeTerrain(data);

        GameObject terrainObject = Terrain.CreateTerrainGameObject(data);
        terrainObject.name = "Terrain";
        terrainObject.transform.SetParent(parent);
        terrainObject.transform.position = new Vector3(-Size / 2f, 0f, -Size / 2f);

        Terrain terrain = terrainObject.GetComponent<Terrain>();
        terrain.materialTemplate = GetMaterial("Terrain", "Sorajima/ToonTerrain");
        // 自作シェーダーが Instanced 描画に対応していないため切る
        terrain.drawInstanced = false;
        terrain.heightmapPixelError = 3f;
        // 遠くが低画質の別シェーダーに切り替わると色が変わって見えるため、島全体より長くする
        terrain.basemapDistance = 2000f;
        return terrain;
    }

    /// <summary> 地面の高さ・穴・塗り分けが、IslandShape の通りになる。手で変えた所は元に戻る </summary>
    public static void ShapeTerrain(TerrainData data)
    {
        // ① 高さ。Unity の配列は [z, x] の順なので注意
        var heights = new float[HeightmapResolution, HeightmapResolution];
        for (int z = 0; z < HeightmapResolution; z++)
        {
            for (int x = 0; x < HeightmapResolution; x++)
            {
                Vector2 p = ToWorld(x / (HeightmapResolution - 1f), z / (HeightmapResolution - 1f));
                heights[z, x] = IslandShape.GetHeight(p) / IslandShape.TerrainHeight;
            }
        }

        data.SetHeights(0, 0, heights);

        // ② 島の外側を穴にする
        SetHoles(data);

        // ③ 塗り分け。傾きを使うため、高さより後に塗る
        var paint = new float[AlphamapResolution, AlphamapResolution, 4];
        for (int z = 0; z < AlphamapResolution; z++)
        {
            for (int x = 0; x < AlphamapResolution; x++)
            {
                float u = x / (AlphamapResolution - 1f);
                float v = z / (AlphamapResolution - 1f);
                PaintPoint(paint, x, z, ToWorld(u, v), data.GetSteepness(u, v), data.GetInterpolatedHeight(u, v));
            }
        }

        data.SetAlphamaps(0, 0, paint);
        EditorUtility.SetDirty(data);
    }

    /// <summary> 島の外側・岩の中に埋まっているふち・洞窟の入口の地面が、穴になって消える </summary>
    public static void SetHoles(TerrainData data)
    {
        // ふちぎりぎりまで残すと、下げた地面が岩の底を突き抜けて、下から見えてしまう
        const float BuriedWidth = 2.5f;
        int resolution = data.holesResolution;
        var holes = new bool[resolution, resolution];       // true が「地面あり」
        for (int z = 0; z < resolution; z++)
        {
            for (int x = 0; x < resolution; x++)
            {
                Vector2 p = ToWorld((x + 0.5f) / resolution, (z + 0.5f) / resolution);
                holes[z, x] = IslandShape.GetEdgeDistance(p) > BuriedWidth && !IslandShape.IsCaveMouth(p, IslandShape.TerrainSize / resolution);
            }
        }

        data.SetHoles(0, 0, holes);
        EditorUtility.SetDirty(data);
    }

    /// <summary> 町の中の地面だけを塗り直す。町の外を手で塗った所は、そのまま残る </summary>
    public static void PaintTown(Terrain terrain)
    {
        TerrainData data = terrain.terrainData;
        int resolution = data.alphamapResolution;
        float[,,] paint = data.GetAlphamaps(0, 0, resolution, resolution);
        for (int z = 0; z < resolution; z++)
        {
            for (int x = 0; x < resolution; x++)
            {
                float u = x / (resolution - 1f);
                float v = z / (resolution - 1f);
                Vector2 p = ToWorld(u, v);
                if (Vector2.Distance(p, IslandShape.TownCenter) > IslandShape.TownAreaRadius) continue;
                PaintPoint(paint, x, z, p, data.GetSteepness(u, v), data.GetInterpolatedHeight(u, v));
            }
        }

        data.SetAlphamaps(0, 0, paint);
        EditorUtility.SetDirty(data);
    }

    /// <summary> 町の中に生えている、自然の木と岩が消える。町の外の木は、そのまま残る </summary>
    public static void ClearTownNature()
    {
        GameObject nature = GameObject.Find(NatureName);
        if (nature == null) return;

        // 消すと番号が詰まるため、後ろから順に調べる
        for (int i = nature.transform.childCount - 1; i >= 0; i--)
        {
            Transform child = nature.transform.GetChild(i);
            var p = new Vector2(child.position.x, child.position.z);
            if (Vector2.Distance(p, IslandShape.TownCenter) < IslandShape.TownAreaRadius) Object.DestroyImmediate(child.gameObject);
        }
    }

    /// <summary> 1点分の塗りの濃さが paint に入る。4種類の合計は必ず 1 になる </summary>
    private static void PaintPoint(float[,,] paint, int x, int z, Vector2 p, float steepness, float height)
    {
        float pathDistance = IslandShape.GetPathDistance(p);
        // 道のふちを少しガタガタにして、手で描いたように見せる
        float wobble = (IslandShape.GetFbm(p * 0.25f) - 0.5f) * 1.6f;
        float path = 1f - Mathf.SmoothStep(0f, 1f, (pathDistance + wobble - IslandShape.PathHalfWidth) / 1.5f + 0.5f);

        // 町の広場
        float plaza = 1f - Mathf.SmoothStep(0f, 1f, (Vector2.Distance(p, IslandShape.TownCenter) + wobble * 2f - BuildingMeshFactory.PlazaRadius - 1.4f) / 2f);
        path = Mathf.Max(path, plaza);

        float townRoad = IslandShape.GetTownRoadDistance(p);
        path = Mathf.Max(path, 1f - Mathf.SmoothStep(0f, 1f, (townRoad + wobble - 1.7f) / 1.5f + 0.5f));

        // 池の底も砂の色にする
        float lake = Vector2.Distance(p, new Vector2(IslandShape.Lake.x, IslandShape.Lake.z)) + wobble;
        path = Mathf.Max(path, 1f - Mathf.SmoothStep(0f, 1f, (lake - IslandShape.LakeRadius - 0.5f) / 2f));

        // 川底と水辺は砂の色にする
        float river = IslandShape.GetRiverDistance(p);
        if (river < 12f) path = 1f - Mathf.SmoothStep(0f, 1f, (river + wobble - 8.5f) / 2f);

        float rock = Mathf.SmoothStep(0f, 1f, (steepness - 36f) / 6f);
        rock = Mathf.Max(rock, Mathf.SmoothStep(0f, 1f, (IslandShape.CliffWidth - 4f - IslandShape.GetEdgeDistance(p)) / 2f));
        float snow = Mathf.SmoothStep(0f, 1f, (height + wobble * 6f - IslandShape.SnowHeight) / 4f) * (1f - rock);

        // 優先順位は 道 ＞ 岩 ＞ 雪 ＞ 草。残った分を次に回すので、合計が 1 になる
        float rest = 1f;
        paint[z, x, 1] = path;
        rest -= path;
        paint[z, x, 2] = rock * rest;
        rest -= rock * rest;
        paint[z, x, 3] = snow * rest;
        paint[z, x, 0] = rest - snow * rest;
    }

    /// <summary> 2色のまだら模様のテクスチャを作り、それを使う地面の素材を返す </summary>
    private static TerrainLayer CreateTerrainLayer(string name, Color dark, Color light)
    {
        const int Size = 128;
        var texture = new Texture2D(Size, Size, TextureFormat.RGB24, false);
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                // 端と端がつながるように、反対側の模様と混ぜる
                float u = x / (float)Size;
                float v = y / (float)Size;
                float noise = Mathf.Lerp(
                    Mathf.Lerp(IslandShape.GetFbm(new Vector2(u, v) * 5f), IslandShape.GetFbm(new Vector2(u - 1f, v) * 5f), u),
                    Mathf.Lerp(IslandShape.GetFbm(new Vector2(u, v - 1f) * 5f), IslandShape.GetFbm(new Vector2(u - 1f, v - 1f) * 5f), u), v);
                texture.SetPixel(x, y, Color.Lerp(dark, light, Mathf.SmoothStep(0f, 1f, (noise - 0.44f) / 0.1f)));
            }
        }

        string texturePath = $"{GeneratedFolder}/{name}.png";
        File.WriteAllBytes(texturePath, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(texturePath);

        var layer = new TerrainLayer { diffuseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath), tileSize = new Vector2(38f, 38f) };
        SaveAsset(layer, $"{GeneratedFolder}/{name}.terrainlayer");
        return layer;
    }

    /// <summary> 川・池・滝・噴水で共通の、水のマテリアルを返す </summary>
    public static Material GetWaterMaterial() => GetMaterial("Water", "Sorajima/ToonWater");

    /// <summary> 町と平原をつなぐ木の橋を作る </summary>
    private static void CreateBridge(Transform parent)
    {
        Material wood = GetColorMaterial("Wood", new Color(0.62f, 0.43f, 0.28f));

        Vector2 center = (IslandShape.BridgeStart + IslandShape.BridgeEnd) / 2f;
        Vector2 direction = IslandShape.BridgeEnd - IslandShape.BridgeStart;
        float length = direction.magnitude + 2f;

        Transform bridge = new GameObject("Bridge").transform;
        bridge.SetParent(parent);
        bridge.position = new Vector3(center.x, IslandShape.GroundHeight, center.y);
        bridge.rotation = Quaternion.LookRotation(new Vector3(direction.x, 0f, direction.y));

        CreateBox("Deck", bridge, new Vector3(0f, -0.05f, 0f), new Vector3(4.2f, 0.4f, length), wood);
        foreach (float side in new[] { -2f, 2f })
        {
            CreateBox("Rail", bridge, new Vector3(side, 1.15f, 0f), new Vector3(0.18f, 0.18f, length), wood);
            for (float z = -length / 2f + 0.5f; z < length / 2f; z += 4f)
            {
                CreateBox("Post", bridge, new Vector3(side, -2f, z), new Vector3(0.3f, 6.6f, 0.3f), wood);
            }
        }
    }

    /// <summary> 本島の周りに、眺めるための小島を浮かべ、まとめた親を返す </summary>
    private static Transform CreateIslets(Transform parent, Material material)
    {
        const int MeshCount = 3;
        const int IsletCount = 14;

        var random = new System.Random(RandomSeed);
        var meshes = new Mesh[MeshCount];
        for (int i = 0; i < MeshCount; i++) meshes[i] = SaveMesh(IslandMeshFactory.CreateIslet(i + 1));

        Transform group = new GameObject("Islets").transform;
        group.SetParent(parent);

        for (int i = 0; i < IsletCount; i++)
        {
            float angle = (i + Range(random, -0.3f, 0.3f)) / IsletCount * Mathf.PI * 2f;
            float distance = Range(random, 340f, 560f);
            float size = Range(random, 9f, 30f);

            GameObject islet = CreateMeshObject("Islet", meshes[i % MeshCount], material, group, hasCollider: true);
            islet.transform.position = new Vector3(Mathf.Cos(angle) * distance, Range(random, 5f, 110f), Mathf.Sin(angle) * distance);
            islet.transform.localScale = Vector3.one * size;
        }

        return group;
    }

    private static readonly string[] NaturePrefabNames = { "RoundTree1", "RoundTree2", "PineTree", "Boulder1", "Boulder2", "Bush" };

    /// <summary> 木と岩のプレハブを保存する。プレハブの中身を差し替えると、置いてある全ての木に反映される </summary>
    private static void CreateNaturePrefabs(Material material)
    {
        SaveNaturePrefab("RoundTree1", IslandMeshFactory.CreateRoundTree(1), material, isTree: true);
        SaveNaturePrefab("RoundTree2", IslandMeshFactory.CreateRoundTree(2), material, isTree: true);
        SaveNaturePrefab("PineTree", IslandMeshFactory.CreatePineTree(), material, isTree: true);
        SaveNaturePrefab("Boulder1", IslandMeshFactory.CreateBoulder(1), material, isTree: false);
        SaveNaturePrefab("Bush", IslandMeshFactory.CreateBush(), material, isTree: false);
        SaveNaturePrefab("Boulder2", IslandMeshFactory.CreateBoulder(2), material, isTree: false);
    }

    private static void SaveNaturePrefab(string name, Mesh mesh, Material material, bool isTree)
    {
        // 茂みは通り抜けられるように、当たり判定を付けない
        GameObject instance = CreateMeshObject(name, mesh, material, null, hasCollider: !isTree && name != "Bush");
        if (isTree)
        {
            // 葉には当たらず、幹にだけ当たるようにする
            var trunk = instance.AddComponent<CapsuleCollider>();
            trunk.radius = 0.35f;
            trunk.height = 4f;
            trunk.center = Vector3.up * 1.5f;
        }

        PrefabUtility.SaveAsPrefabAsset(instance, $"{PrefabFolder}/{name}.prefab");
        Object.DestroyImmediate(instance);
    }

    private static Dictionary<string, GameObject> LoadNaturePrefabs()
    {
        var prefabs = new Dictionary<string, GameObject>();
        foreach (string name in NaturePrefabNames) prefabs[name] = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabFolder}/{name}.prefab");
        return prefabs;
    }

    /// <summary> 木と岩を、道・川・町・急斜面を避けて並べ、まとめた親オブジェクトを返す </summary>
    private static GameObject PlaceNature(Terrain terrain, Dictionary<string, GameObject> prefabs)
    {
        const int TryCount = 2600;          // 置けるかどうかを試す回数。増やすほど木と岩が増える
        const float PineHeight = 58f;       // この高さから上は、とがった木になる
        const float TreeLimitHeight = 118f; // この高さから上には、木が生えない

        var random = new System.Random(RandomSeed);
        var nature = new GameObject(NatureName);

        for (int i = 0; i < TryCount; i++)
        {
            var p = new Vector2(Range(random, -300f, 300f), Range(random, -300f, 300f));
            float kind = Range(random, 0f, 1f);
            float size = Range(random, 0.75f, 1.35f);
            float angle = Range(random, 0f, 360f);

            if (IslandShape.GetEdgeDistance(p) < 13f) continue;
            if (IslandShape.IsLandmarkArea(p)) continue;
            if (IslandShape.GetPathDistance(p) < 5f) continue;
            if (IslandShape.GetRiverDistance(p) < 16f) continue;
            if (IslandShape.GetForestRate(p) > 0f || IslandShape.IsStartForest(p)) continue;     // 森は PlaceForest が受け持つ
            if (Vector2.Distance(p, IslandShape.TownCenter) < IslandShape.TownAreaRadius) continue;
            if (Vector2.Distance(p, IslandShape.WindmillHill) < 20f) continue;

            Vector3 position = ToGround(terrain, p);
            Vector3 local = position - terrain.transform.position;
            float steepness = terrain.terrainData.GetSteepness(local.x / IslandShape.TerrainSize, local.z / IslandShape.TerrainSize);

            string prefabName;
            if (kind < 0.12f)
            {
                prefabName = kind < 0.06f ? "Boulder1" : "Boulder2";
                position.y -= 0.3f;
                size *= 1.4f;
            }

            else
            {
                // まばらに散らすのではなく、林と開けた草原に分ける
                bool isForest = IslandShape.GetFbm(p * 0.018f + new Vector2(80f, 30f)) > 0.5f;
                if (!isForest || steepness > 33f || position.y > TreeLimitHeight) continue;

                prefabName = position.y > PineHeight ? "PineTree" : kind < 0.56f ? "RoundTree1" : "RoundTree2";
            }

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefabs[prefabName], nature.transform);
            instance.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, angle, 0f));
            instance.transform.localScale = Vector3.one * size;
            instance.isStatic = true;
        }

        // 山のふもとの森
        PlaceForest(terrain, prefabs, nature.transform, random, Rect.MinMaxRect(20f, -80f, 200f, 100f), tryCount: 9000, p => IslandShape.GetForestRate(p) >= 0.5f);
        // 始まりの小道の森。乱数を分けて、ここを変えても他の木が動かないようにする
        PlaceForest(terrain, prefabs, nature.transform, new System.Random(RandomSeed + 1), Rect.MinMaxRect(30f, -215f, 165f, -120f), tryCount: 6000, IslandShape.IsStartForest);
        return nature;
    }

    /// <summary> area の中の、isForest が true になる所に深い森を作る。大きめの木をすき間なく並べ、足元に茂みを置く </summary>
    private static void PlaceForest(Terrain terrain, Dictionary<string, GameObject> prefabs, Transform parent, System.Random random, Rect area, int tryCount, System.Func<Vector2, bool> isForest)
    {
        const float TreeInterval = 4.6f;    // 木と木の間を最低何m空けるか
        const float BushInterval = 1.6f;

        var trees = new List<Vector2>();
        var bushes = new List<Vector2>();

        for (int i = 0; i < tryCount; i++)
        {
            var p = new Vector2(Range(random, area.xMin, area.xMax), Range(random, area.yMin, area.yMax));
            bool isBush = Range(random, 0f, 1f) < 0.35f;
            float kind = Range(random, 0f, 1f);
            float size = isBush ? Range(random, 0.7f, 1.5f) : Range(random, 1.25f, 2f);
            float angle = Range(random, 0f, 360f);

            if (!isForest(p)) continue;
            if (IslandShape.IsLandmarkArea(p)) continue;
            if (IslandShape.GetPathDistance(p) < (isBush ? 2.8f : 3.8f)) continue;

            List<Vector2> placed = isBush ? bushes : trees;
            float interval = isBush ? BushInterval : TreeInterval;
            if (placed.Exists(other => Vector2.Distance(other, p) < interval)) continue;

            Vector3 position = ToGround(terrain, p);
            Vector3 local = position - terrain.transform.position;
            if (terrain.terrainData.GetSteepness(local.x / IslandShape.TerrainSize, local.z / IslandShape.TerrainSize) > 40f) continue;

            placed.Add(p);
            string prefabName = isBush ? "Bush" : kind < 0.4f ? "PineTree" : kind < 0.7f ? "RoundTree1" : "RoundTree2";
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefabs[prefabName], parent);
            instance.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, angle, 0f));
            instance.transform.localScale = Vector3.one * size;
            instance.isStatic = true;
        }
    }

    /// <summary> 主人公が始まりの小道の端に立ち、カメラがその後ろに付く。小道の先を向く </summary>
    public static void PlaceAtStart(Terrain terrain, Transform player, Transform camera)
    {
        Vector3 from = IslandShape.StartPath[0];
        Vector3 direction = Vector3.ProjectOnPlane(IslandShape.StartPath[3] - from, Vector3.up).normalized;
        player.SetPositionAndRotation(ToGround(terrain, new Vector2(from.x, from.z)), Quaternion.LookRotation(direction));
        camera.position = player.position - direction * 6f + Vector3.up * 3f;
        camera.LookAt(player.position + Vector3.up * 1.6f);
    }

    /// <summary> 主人公を作り、プレハブとして保存して、シーンに置いた物を返す </summary>
    private static GameObject CreatePlayer()
    {
        var player = new GameObject("Player") { tag = "Player" };
        var controller = player.AddComponent<CharacterController>();
        controller.height = 1.7f;
        controller.radius = 0.32f;
        // skinWidth の分だけ地面から浮くため、小さくした上で、当たり判定を上げて足元を地面に合わせる
        controller.skinWidth = 0.03f;
        controller.center = new Vector3(0f, 0.88f, 0f);
        controller.slopeLimit = 48f;
        controller.stepOffset = 0.35f;
        // スタミナとハートのスクリプトは、RequireComponent で一緒に付く
        player.AddComponent<PlayerMoveScript>();

        PlayerModelBuilder.CreateVisual(player.transform);

        PrefabUtility.SaveAsPrefabAssetAndConnect(player, PrefabFolder + "/Player.prefab", InteractionMode.AutomatedAction);
        return player;
    }

    private static Transform CreateCamera(Transform target)
    {
        var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
        Camera camera = cameraObject.AddComponent<Camera>();
        camera.fieldOfView = 60f;
        camera.nearClipPlane = 0.1f;
        camera.farClipPlane = 3000f;
        camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        cameraObject.AddComponent<AudioListener>();
        SetReference(cameraObject.AddComponent<ThirdPersonCameraScript>(), "target", target);
        return cameraObject.transform;
    }

    private static void CreateCloudSea(Transform camera)
    {
        GameObject sea = CreateMeshObject("CloudSea", IslandMeshFactory.CreateCloudSea(), GetMaterial("CloudSea", "Sorajima/CloudSea"), null, hasCollider: false);
        sea.transform.position = new Vector3(0f, -115f, 0f);
        sea.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        SetReference(sea.AddComponent<CloudSeaScript>(), "cameraTransform", camera);
    }

    // ここから下は、上の処理で何度も使う小さな部品

    private static Vector2 ToWorld(float u, float v) => new Vector2(u - 0.5f, v - 0.5f) * IslandShape.TerrainSize;

    private static float Range(System.Random random, float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());

    public static Vector3 ToGround(Terrain terrain, Vector2 p)
    {
        var position = new Vector3(p.x, 0f, p.y);
        position.y = terrain.SampleHeight(position) + terrain.transform.position.y;
        return position;
    }

    /// <summary> 真上から見て一番上にある、地面か島の岩の高さを返す。どちらもない島の外では、−無限大になる </summary>
    public static float GetSurfaceHeight(Terrain terrain, Vector2 p)
    {
        const float Top = 400f;
        var ray = new Ray(new Vector3(p.x, Top, p.y), Vector3.down);
        float height = float.NegativeInfinity;
        // 木や橋に当たらないように、調べる相手を地面と岩だけに絞る
        foreach (Collider target in new[] { terrain.GetComponent<Collider>(), terrain.transform.parent.Find("Rock").GetComponent<Collider>() })
        {
            if (target.Raycast(ray, out RaycastHit hit, Top * 2f)) height = Mathf.Max(height, hit.point.y);
        }

        return height;
    }

    public static Transform CreateGroup(string name, Transform parent, Vector3 localPosition)
    {
        Transform group = new GameObject(name).transform;
        group.SetParent(parent);
        group.localPosition = localPosition;
        return group;
    }

    private static void CreateBox(string name, Transform parent, Vector3 position, Vector3 scale, Material material)
    {
        GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = name;
        box.transform.SetParent(parent, worldPositionStays: false);
        box.transform.localPosition = position;
        box.transform.localScale = scale;
        box.GetComponent<MeshRenderer>().sharedMaterial = material;
    }

    public static GameObject CreateMeshObject(string name, Mesh mesh, Material material, Transform parent, bool hasCollider)
    {
        Mesh saved = SaveMesh(mesh);
        var meshObject = new GameObject(name);
        meshObject.transform.SetParent(parent, worldPositionStays: false);
        meshObject.AddComponent<MeshFilter>().sharedMesh = saved;
        meshObject.AddComponent<MeshRenderer>().sharedMaterial = material;
        if (hasCollider) meshObject.AddComponent<MeshCollider>().sharedMesh = saved;
        return meshObject;
    }

    /// <summary> メッシュを保存して、保存した方を返す。同じ名前の物があれば、中身だけを入れ替える </summary>
    public static Mesh SaveMesh(Mesh mesh)
    {
        if (AssetDatabase.Contains(mesh)) return mesh;

        string path = $"{GeneratedFolder}/{mesh.name}.asset";
        var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (saved == null)
        {
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        // [重要] : 消して作り直すと別の物とみなされ、使っているプレハブから形が消えてしまう
        CopyMesh(mesh, saved);
        EditorUtility.SetDirty(saved);
        Object.DestroyImmediate(mesh);
        return saved;
    }

    /// <summary> to の形が from と同じになり、画面にもすぐ反映される </summary>
    private static void CopyMesh(Mesh from, Mesh to)
    {
        // [重要] : EditorUtility.CopySerialized は使わない。Unity を開き直すまで、画面に前の形が出続けるため
        to.Clear();
        to.indexFormat = from.indexFormat;
        to.vertices = from.vertices;
        to.normals = from.normals;

        // 煙は Color32 でないと正しく表示されないため、色の形式も元に合わせる
        if (from.HasVertexAttribute(VertexAttribute.Color) && from.GetVertexAttributeFormat(VertexAttribute.Color) == VertexAttributeFormat.UNorm8) to.colors32 = from.colors32;

        else to.colors = from.colors;

        // 水のメッシュだけは、uv に3つの値を入れている
        if (from.GetVertexAttributeDimension(VertexAttribute.TexCoord0) == 3)
        {
            var uvs = new List<Vector3>();
            from.GetUVs(0, uvs);
            to.SetUVs(0, uvs);
        }

        else to.uv = from.uv;

        to.boneWeights = from.boneWeights;
        to.bindposes = from.bindposes;

        to.subMeshCount = from.subMeshCount;
        for (int i = 0; i < from.subMeshCount; i++) to.SetTriangles(from.GetTriangles(i), i);
        to.bounds = from.bounds;
    }

    private static void SaveAsset(Object asset, string path)
    {
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(asset, path);
    }

    /// <summary> 保存済みのマテリアルを返す。なければ作る。作り直しても、Inspector で変えた色は残る </summary>
    public static Material GetMaterial(string name, string shaderName, System.Action<Material> setUp = null)
    {
        string path = $"{MaterialFolder}/{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;

        material = new Material(Shader.Find(shaderName));
        setUp?.Invoke(material);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    public static Material GetColorMaterial(string name, Color color)
    {
        return GetMaterial(name, "Sorajima/ToonLit", material => material.SetColor("_BaseColor", color));
    }

    /// <summary> Inspector でアタッチするのと同じように、private な [SerializeField] へ参照を入れる </summary>
    public static void SetReference(Component component, string fieldName, Object value)
    {
        var serialized = new SerializedObject(component);
        serialized.FindProperty(fieldName).objectReferenceValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }
}
