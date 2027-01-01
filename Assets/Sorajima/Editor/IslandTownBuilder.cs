using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 町・風車小屋・山小屋・昼夜をシーンに置く場所。建物の形は BuildingMeshFactory にある。<br/>
/// IslandBuilder.BuildIsland から呼ばれるほか、メニューから町だけを作り直せる。
/// </summary>
public static class IslandTownBuilder
{
    private const string TownFolder = IslandBuilder.PrefabFolder + "/Town";
    private const string RootName = "Town";
    private const string DayNightName = "DayNight";

    private static readonly Color RedRoof = new Color(0.80f, 0.38f, 0.27f);
    private static readonly Color BlueRoof = new Color(0.34f, 0.48f, 0.66f);
    private static readonly Color OrangeRoof = new Color(0.87f, 0.54f, 0.28f);
    private static readonly Color GreenRoof = new Color(0.40f, 0.57f, 0.46f);
    private static readonly Color Cream = new Color(0.96f, 0.91f, 0.80f);
    private static readonly Color Yellow = new Color(0.97f, 0.86f, 0.64f);
    private static readonly Color Pink = new Color(0.95f, 0.80f, 0.73f);

    // 中に入れるようにした時、壁の厚みを引いても 6m 四方ほどの部屋が残る大きさにしてある
    private static readonly Dictionary<string, HouseStyle> HouseStyles = new Dictionary<string, HouseStyle>
    {
        ["HouseRed"] = new HouseStyle { Width = 7.6f, Depth = 8f, Floors = 2, Wall = Cream, Roof = RedRoof, Shutter = new Color(0.36f, 0.55f, 0.50f) },
        ["HouseBlue"] = new HouseStyle { Width = 7.2f, Depth = 7.8f, Floors = 2, HasStoneFloor = true, Wall = Yellow, Roof = BlueRoof, Shutter = new Color(0.72f, 0.36f, 0.27f) },
        ["HouseOrange"] = new HouseStyle { Width = 8.6f, Depth = 7.2f, Floors = 1, IsRidgeAcross = true, Wall = Cream, Roof = OrangeRoof, Shutter = new Color(0.33f, 0.47f, 0.64f) },
        ["HouseGreen"] = new HouseStyle { Width = 8.4f, Depth = 7.2f, Floors = 2, IsRidgeAcross = true, HasStoneFloor = true, Wall = Pink, Roof = GreenRoof, Shutter = new Color(0.52f, 0.38f, 0.30f) },
        ["HouseSmall"] = new HouseStyle { Width = 6.8f, Depth = 6.8f, Floors = 1, Wall = Yellow, Roof = RedRoof, Shutter = new Color(0.40f, 0.56f, 0.42f) },
        ["PostOffice"] = new HouseStyle { Width = 10.4f, Depth = 8.4f, Floors = 3, HasStoneFloor = true, Wall = Cream, Roof = BlueRoof, Shutter = new Color(0.33f, 0.47f, 0.64f) },
    };

    /// <summary> 開いているシーンの町・風車小屋・山小屋・昼夜だけを作り直す。町の中に手で置いた物と、町に重なる自然の木や岩は消える。主人公や地形の高さは変わらない </summary>
    [MenuItem("空島/町と昼夜だけ作り直す")]
    private static void OnRebuildTown()
    {
        Terrain terrain = Object.FindAnyObjectByType<Terrain>();
        if (terrain == null)
        {
            EditorUtility.DisplayDialog("町と昼夜だけ作り直す", "Terrain が見つかりません。SorajimaScene を開いてください。", "OK");
            return;
        }

        bool isAccepted = EditorUtility.DisplayDialog("町と昼夜だけ作り直す",
            "Town と DayNight を作り直します。\nこの2つの中を手で変えた所は、元に戻ります。\n町に重なる自然の木と岩は消えます。", "作り直す", "やめる");
        if (isAccepted) RebuildTown(terrain);
    }

    /// <summary> 確認なしで町と昼夜を置き直し、町の道を地面に塗る。シーンは保存しない </summary>
    public static void RebuildTown(Terrain terrain)
    {
        foreach (string name in new[] { RootName, DayNightName })
        {
            GameObject old = GameObject.Find(name);
            if (old != null) Object.DestroyImmediate(old);
        }

        IslandBuilder.ClearTownNature();
        IslandBuilder.PaintTown(terrain);
        CreateAll(terrain);
        EditorSceneManager.MarkSceneDirty(terrain.gameObject.scene);
        AssetDatabase.SaveAssets();
    }

    /// <summary> 町・風車小屋・山小屋・昼夜がシーンに置かれる。地形・太陽・雲海を作り終えた後に呼ぶこと </summary>
    public static void CreateAll(Terrain terrain)
    {
        Directory.CreateDirectory(TownFolder);
        AssetDatabase.Refresh();

        Transform root = new GameObject(RootName).transform;
        CreatePrefabs();
        PlacePlaza(root, terrain);
        PlaceHouses(root, terrain);
        PlaceSmallObjects(root, terrain);
        PlaceWindmill(root, terrain);
        PlaceMountainHut(root, terrain);
        PlaceLookout(root, terrain);

        Vector3 town = IslandBuilder.ToGround(terrain, IslandShape.TownCenter);
        IslandLandmarkBuilder.CreatePlaceName(root, "PlaceName_Town", "風見の町", town, 60f);
        IslandLandmarkBuilder.CreatePlaceName(root, "PlaceName_Windmill", "風車の丘", IslandBuilder.ToGround(terrain, IslandShape.Windmill), 20f);
        IslandLandmarkBuilder.CreatePlaceName(root, "PlaceName_MountainHut", "山小屋", IslandBuilder.ToGround(terrain, IslandShape.MountainHut), 9f);

        CreateDayNight();
    }

    /// <summary> 時刻を進める DayNight を置き、太陽と雲海をつなぐ </summary>
    private static void CreateDayNight()
    {
        var script = new GameObject(DayNightName).AddComponent<DayNightScript>();
        var sea = Object.FindAnyObjectByType<CloudSeaScript>();
        IslandBuilder.SetReference(script, "sun", RenderSettings.sun);
        IslandBuilder.SetReference(script, "cloudSea", sea != null ? sea.GetComponent<Renderer>() : null);
    }

    // ここから下は、プレハブを作る処理

    private static Material GetSolid() => IslandBuilder.GetMaterial("Solid", "Sorajima/ToonLit");

    private static Material GetGlow() => IslandBuilder.GetMaterial("NightGlow", "Sorajima/ToonGlow");

    /// <summary> 建物と小物のプレハブを、全て作り直して保存する。プレハブを直すと、置いてある物の全てに反映される </summary>
    private static void CreatePrefabs()
    {
        int seed = 1;
        Mesh puff = IslandBuilder.SaveMesh(IslandMeshFactory.CreateSmokePuff());
        foreach (KeyValuePair<string, HouseStyle> pair in HouseStyles)
        {
            GameObject house = CreateObject(pair.Key, seed++, pen => BuildingMeshFactory.AddHouse(pen, pair.Value), pen => BuildingMeshFactory.AddHouseCollider(pen, pair.Value));
            // 全ての煙突から煙が出るとうるさいため、2種類だけにする
            if (pair.Key == "HouseRed" || pair.Key == "PostOffice") AddSmoke(house.transform, puff, BuildingMeshFactory.GetChimneyTop(pair.Value));
            if (pair.Key == "PostOffice")
            {
                GameObject sign = CreateObject("PostSign", seed++, BuildingMeshFactory.AddPostSign, null);
                sign.transform.SetParent(house.transform);
                sign.transform.localPosition = new Vector3(1.83f, 4.3f, pair.Value.Depth / 2f + 0.3f);
            }

            SavePrefab(house);
        }

        CreateClockTower(seed++);
        CreateWindmill(seed++);

        GameObject hut = CreateObject("MountainHut", seed++, BuildingMeshFactory.AddMountainHut, BuildingMeshFactory.AddMountainHutCollider);
        AddSmoke(hut.transform, puff, BuildingMeshFactory.HutChimneyTop + Vector3.up * 0.2f);
        AddNightLight(hut.transform, new Vector3(0.4f, 2.1f, 3.6f), range: 9f);
        SavePrefab(hut);

        GameObject lamp = CreateObject("LampPost", seed++, BuildingMeshFactory.AddLampPost, null);
        var pole = lamp.AddComponent<CapsuleCollider>();
        pole.radius = 0.16f;
        pole.height = BuildingMeshFactory.LampHeight;
        pole.center = Vector3.up * (BuildingMeshFactory.LampHeight / 2f);
        AddNightLight(lamp.transform, Vector3.up * (BuildingMeshFactory.LampHeight - 0.1f), range: 13f);
        SavePrefab(lamp);

        SaveBoxPrefab("StallRed", seed++, pen => BuildingMeshFactory.AddStall(pen, new Color(0.85f, 0.34f, 0.29f)));
        SaveBoxPrefab("StallBlue", seed++, pen => BuildingMeshFactory.AddStall(pen, new Color(0.34f, 0.55f, 0.76f)));
        SaveBoxPrefab("Barrel", seed++, BuildingMeshFactory.AddBarrel);
        SaveBoxPrefab("Crate", seed++, BuildingMeshFactory.AddCrate);
        SaveBoxPrefab("Bench", seed++, BuildingMeshFactory.AddBench);
        SaveBoxPrefab("Fence", seed++, BuildingMeshFactory.AddFence);
        SaveBoxPrefab("FlowerBed", seed++, BuildingMeshFactory.AddFlowerBed);
        SaveBoxPrefab("Signpost", seed++, BuildingMeshFactory.AddSignpost);
    }

    /// <summary> 時計塔を作る。4つの面それぞれに、動く針を付ける </summary>
    private static void CreateClockTower(int seed)
    {
        GameObject tower = CreateObject("ClockTower", seed, BuildingMeshFactory.AddClockTower, pen =>
        {
            pen.Box(new Vector3(0f, -0.9f, 0f), new Vector3(6f, 3.2f, 6f), Color.white);
            pen.Box(new Vector3(0f, 7.5f, 0f), new Vector3(4.9f, 15f, 4.9f), Color.white);
            pen.Cylinder(Vector3.up * 14.95f, 3.9f, 0f, 6.6f, 4, Color.white);
        });

        // [重要] : メッシュの保存は1回だけにする。同じ名前で保存し直すと、先に作った針から形が消える
        Mesh hourMesh = CreateHandMesh("HourHand", 0.72f, 0.12f);
        Mesh minuteMesh = CreateHandMesh("MinuteHand", 1.08f, 0.08f);
        var hourHands = new Transform[4];
        var minuteHands = new Transform[4];
        for (int i = 0; i < 4; i++)
        {
            Transform face = IslandBuilder.CreateGroup("Face", tower.transform, Vector3.zero);
            face.localRotation = Quaternion.Euler(0f, i * 90f, 0f);
            hourHands[i] = CreateHand(hourMesh, face, BuildingMeshFactory.ClockOffset);
            minuteHands[i] = CreateHand(minuteMesh, face, BuildingMeshFactory.ClockOffset + 0.05f);
        }

        var clock = tower.AddComponent<ClockScript>();
        SetReferences(clock, "hourHands", hourHands);
        SetReferences(clock, "minuteHands", minuteHands);
        SavePrefab(tower);
    }

    private static Mesh CreateHandMesh(string name, float length, float width)
    {
        var pen = new MeshPen(0);
        BuildingMeshFactory.AddClockHand(pen, length, width);
        return IslandBuilder.SaveMesh(pen.ToMesh(name));
    }

    private static Transform CreateHand(Mesh mesh, Transform face, float offset)
    {
        GameObject hand = IslandBuilder.CreateMeshObject(mesh.name, mesh, GetSolid(), face, hasCollider: false);
        hand.transform.localPosition = new Vector3(0f, BuildingMeshFactory.ClockHeight, offset);
        return hand.transform;
    }

    private static void CreateWindmill(int seed)
    {
        GameObject windmill = CreateObject("Windmill", seed, BuildingMeshFactory.AddWindmill, BuildingMeshFactory.AddWindmillCollider);
        GameObject sails = CreateObject("Sails", seed, BuildingMeshFactory.AddSails, null);
        sails.transform.SetParent(windmill.transform, worldPositionStays: false);
        sails.transform.localPosition = BuildingMeshFactory.SailCenter;
        IslandBuilder.SetReference(windmill.AddComponent<WindmillScript>(), "sails", sails.transform);
        AddNightLight(windmill.transform, new Vector3(1.4f, 2.6f, 4.4f), range: 10f);
        SavePrefab(windmill);
    }

    /// <summary> 形と当たり判定を作った物を返す。addCollider が null なら、当たり判定を付けない </summary>
    private static GameObject CreateObject(string name, int seed, System.Action<MeshPen> addShape, System.Action<MeshPen> addCollider)
    {
        var pen = new MeshPen(seed);
        addShape(pen);
        GameObject created = IslandBuilder.CreateMeshObject(name, pen.ToMesh(name), GetSolid(), null, hasCollider: false);
        if (pen.HasGlow) created.GetComponent<MeshRenderer>().sharedMaterials = new[] { GetSolid(), GetGlow() };
        if (addCollider == null) return created;

        // 見た目のメッシュは細かすぎるため、当たり判定には簡単な形を別に作る
        var colliderPen = new MeshPen(0);
        addCollider(colliderPen);
        created.AddComponent<MeshCollider>().sharedMesh = IslandBuilder.SaveMesh(colliderPen.ToMesh(name + "Collider"));
        return created;
    }

    private static void SavePrefab(GameObject instance)
    {
        string path = $"{TownFolder}/{instance.name}.prefab";
        PrefabUtility.SaveAsPrefabAsset(instance, path);
        // 読み直さないと、マテリアルなどを作り直した時に、前の物を指したまま表示されることがある
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        Object.DestroyImmediate(instance);
    }

    /// <summary> 見た目がちょうど入る箱を、当たり判定に付けて保存する </summary>
    private static void SaveBoxPrefab(string name, int seed, System.Action<MeshPen> addShape)
    {
        GameObject created = CreateObject(name, seed, addShape, null);
        Bounds bounds = created.GetComponent<MeshFilter>().sharedMesh.bounds;
        var box = created.AddComponent<BoxCollider>();
        box.center = bounds.center;
        box.size = name == "Signpost" ? new Vector3(0.3f, bounds.size.y, 0.3f) : bounds.size;
        SavePrefab(created);
    }

    private static void AddNightLight(Transform parent, Vector3 position, float range)
    {
        Transform lightObject = IslandBuilder.CreateGroup("NightLight", parent, position);
        var light = lightObject.gameObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1f, 0.72f, 0.38f);
        light.range = range;
        light.intensity = 0f;
        // 数が多く、影まで計算すると重くなるため付けない
        light.shadows = LightShadows.None;
        lightObject.gameObject.AddComponent<NightLightScript>();
    }

    /// <summary> 煙突から上がる、もこもこした煙を付ける </summary>
    private static void AddSmoke(Transform parent, Mesh puff, Vector3 position)
    {
        Transform smoke = IslandBuilder.CreateGroup("Smoke", parent, position);
        // 粒は +z へ飛び出すため、上に向ける
        smoke.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        var particles = smoke.gameObject.AddComponent<ParticleSystem>();

        ParticleSystem.MainModule main = particles.main;
        main.startLifetime = 5.5f;
        main.startSpeed = 0.9f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.55f, 0.85f);
        main.startRotation3D = true;
        main.startRotationX = new ParticleSystem.MinMaxCurve(0f, 6f);
        main.startRotationY = new ParticleSystem.MinMaxCurve(0f, 6f);
        main.startColor = new Color(0.93f, 0.94f, 0.97f);
        main.maxParticles = 20;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.prewarm = true;

        ParticleSystem.EmissionModule emission = particles.emission;
        emission.rateOverTime = 1.7f;

        ParticleSystem.ShapeModule shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 5f;
        shape.radius = 0.08f;

        // 風に流される
        ParticleSystem.ForceOverLifetimeModule force = particles.forceOverLifetime;
        force.enabled = true;
        force.space = ParticleSystemSimulationSpace.World;
        force.x = 0.14f;
        force.z = 0.06f;

        // 透明にせず、小さくして消す。はっきりした形のままの方が、アニメ調に合う
        ParticleSystem.SizeOverLifetimeModule size = particles.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.35f), new Keyframe(0.35f, 1.1f), new Keyframe(0.7f, 1f), new Keyframe(1f, 0f)));

        var renderer = smoke.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Mesh;
        renderer.mesh = puff;
        // 境目をぼかした素材を使う。くっきりした影だと、煙が石に見える
        renderer.sharedMaterial = IslandBuilder.GetMaterial("Smoke", "Sorajima/ToonLit", material =>
        {
            material.SetFloat("_Softness", 0.3f);
            material.SetColor("_ShadowTint", new Color(0.80f, 0.84f, 0.94f));
        });
        renderer.enableGPUInstancing = false;
        // 位置・面の向き・色の順に渡す。決めておかないと、ToonLit が色を正しく読めない
        renderer.SetActiveVertexStreams(new List<ParticleSystemVertexStream> { ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Normal, ParticleSystemVertexStream.Color });
        renderer.shadowCastingMode = ShadowCastingMode.Off;
    }

    private static void SetReferences(Component component, string fieldName, Object[] values)
    {
        var serialized = new SerializedObject(component);
        SerializedProperty list = serialized.FindProperty(fieldName);
        list.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    // ここから下は、シーンに置く処理

    private static GameObject Place(string prefabName, Transform parent, Vector3 position, float yaw, string folder = TownFolder)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{folder}/{prefabName}.prefab");
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        instance.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
        return instance;
    }

    /// <summary> 町の中心から見た角度と距離の場所を返す。角度は 0 が東、90 が北 </summary>
    private static Vector3 FromTown(Terrain terrain, float degree, float distance)
    {
        float angle = degree * Mathf.Deg2Rad;
        return IslandBuilder.ToGround(terrain, IslandShape.TownCenter + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance);
    }

    /// <summary> 町の中心を向くための、y 軸の角度を返す </summary>
    private static float FaceCenter(float degree) => -90f - degree;

    /// <summary> 石畳の広場と噴水を置く </summary>
    private static void PlacePlaza(Transform root, Terrain terrain)
    {
        Transform plaza = IslandBuilder.CreateGroup("Plaza", root, IslandBuilder.ToGround(terrain, IslandShape.TownCenter));

        // 石のすき間に足が引っかからないように、当たり判定は平らな円にする
        GameObject floor = CreateObject("PlazaStones", 7, BuildingMeshFactory.AddPlaza,
            pen => pen.Cylinder(Vector3.down * 0.5f, BuildingMeshFactory.PlazaRadius, BuildingMeshFactory.PlazaRadius, 0.5f + BuildingMeshFactory.PlazaHeight, 40, Color.white));
        floor.transform.SetParent(plaza, worldPositionStays: false);

        GameObject fountain = CreateObject("Fountain", 8, BuildingMeshFactory.AddFountain, pen =>
        {
            pen.Cylinder(Vector3.zero, 2.75f, 2.75f, 0.84f, 16, Color.white);
            pen.Cylinder(Vector3.zero, 1.2f, 1.2f, 3.6f, 8, Color.white);
        });
        fountain.transform.SetParent(plaza, worldPositionStays: false);

        Material water = IslandBuilder.GetWaterMaterial();
        var waterPen = new MeshPen(0);
        waterPen.Cylinder(Vector3.zero, 2.35f, 2.35f, BuildingMeshFactory.FountainWaterHeight, 16, Color.white);
        waterPen.Cylinder(Vector3.up * 2.2f, 1.08f, 1.08f, 0.13f, 12, Color.white);
        // 上の皿から下へ落ちる水
        for (int i = 0; i < 6; i++)
        {
            waterPen.Push(Vector3.zero, i * 60f);
            waterPen.Beam(new Vector3(0f, 2.3f, 1.1f), new Vector3(0f, 2.18f, 1.32f), 0.26f, 0.05f, Color.white);
            waterPen.Beam(new Vector3(0f, 2.2f, 1.31f), new Vector3(0f, 0.55f, 1.62f), 0.24f, 0.06f, Color.white);
            waterPen.Pop();
        }

        Mesh waterMesh = waterPen.ToMesh("FountainWater");
        IslandMeshFactory.SetWaterUv(waterMesh);
        GameObject waterObject = IslandBuilder.CreateMeshObject("FountainWater", waterMesh, water, plaza, hasCollider: false);
        waterObject.transform.localPosition = Vector3.zero;
    }

    // 広場を囲む家。x が町の中心から見た角度。道は 10・100・190・280 度の向きに通っている
    private static readonly (float angle, string name)[] InnerHouses =
    {
        (25f, "HouseRed"), (44f, "ClockTower"), (63.5f, "HouseOrange"), (84.5f, "HouseSmall"),
        (117f, "HouseBlue"), (145f, "PostOffice"), (172f, "HouseGreen"),
        (205.5f, "HouseOrange"), (227f, "HouseRed"), (247.5f, "HouseBlue"), (266.5f, "HouseSmall"),
        (295.8f, "HouseGreen"), (316f, "HouseSmall"), (335.3f, "HouseRed"), (355.6f, "HouseBlue"),
    };

    // 輪の道の外側に並ぶ家。空いている角度は、庭と木にする
    private static readonly (float angle, string name)[] OuterHouses =
    {
        (20f, "HouseSmall"), (32f, "HouseGreen"), (45f, "HouseOrange"), (58f, "HouseRed"), (84f, "HouseBlue"),
        (111f, "HouseSmall"), (123f, "HouseRed"), (136f, "HouseBlue"), (162f, "HouseGreen"), (176f, "HouseOrange"),
        (201f, "HouseBlue"), (213f, "HouseSmall"), (238f, "HouseRed"), (251f, "HouseOrange"), (265f, "HouseSmall"),
        (291.5f, "HouseRed"), (306f, "HouseOrange"), (336f, "HouseBlue"),
    };

    private const float InnerDistance = 34.5f;
    private const float OuterDistance = 57f;

    private static void PlaceHouses(Transform root, Terrain terrain)
    {
        Transform houses = IslandBuilder.CreateGroup("Houses", root, Vector3.zero);
        foreach ((float angle, string name) in InnerHouses) Place(name, houses, FromTown(terrain, angle, InnerDistance), FaceCenter(angle));

        // 少しずつ向きと距離を変えて、自然にできた町に見せる
        for (int i = 0; i < OuterHouses.Length; i++)
        {
            (float angle, string name) = OuterHouses[i];
            Place(name, houses, FromTown(terrain, angle, OuterDistance + i * 7 % 5 * 0.5f), FaceCenter(angle) + (i * 5 % 7 - 3) * 2.5f);
        }

        // 輪の道の外側で、家のない所を庭にする
        foreach (float angle in new[] { 70f, 149f, 225f, 321f, 352f }) PlaceGarden(root, terrain, angle, OuterDistance + 2f);
    }

    /// <summary> 柵で囲んだ、木と花の庭を置く </summary>
    private static void PlaceGarden(Transform root, Terrain terrain, float angle, float distance)
    {
        Transform garden = IslandBuilder.CreateGroup("Garden", root, FromTown(terrain, angle, distance));
        garden.rotation = Quaternion.Euler(0f, FaceCenter(angle), 0f);
        Vector3 At(float x, float z) => garden.TransformPoint(new Vector3(x, 0f, z));
        float yaw = garden.eulerAngles.y;

        foreach (float x in new[] { -3f, 3f })
        {
            Place("Fence", garden, At(x, 3f), yaw);
            Place("Fence", garden, At(x, -3f), yaw);
            for (int i = 0; i < 2; i++) Place("Fence", garden, At(x * 1.5f, -1.5f + i * 3f), yaw + 90f);
        }

        Place("Fence", garden, At(0f, -3f), yaw);
        Place("RoundTree1", garden, At(-1.8f, -1f), angle * 3f, IslandBuilder.PrefabFolder).transform.localScale = Vector3.one * 0.85f;
        Place("FlowerBed", garden, At(1.9f, -1.6f), yaw);
        Place("FlowerBed", garden, At(2.6f, 0.6f), yaw + 90f);
        Place("Bush", garden, At(0.2f, -2f), 40f, IslandBuilder.PrefabFolder);
    }

    /// <summary> 街灯・旗・屋台・たるなどを置く </summary>
    private static void PlaceSmallObjects(Transform root, Terrain terrain)
    {
        const int LampCount = 12;
        const float LampDistance = 21f;
        Transform lamps = IslandBuilder.CreateGroup("Lamps", root, Vector3.zero);
        Transform flags = IslandBuilder.CreateGroup("Flags", root, Vector3.zero);

        // 広場を囲む街灯の間に、旗の飾りを張る
        float interval = 2f * LampDistance * Mathf.Sin(Mathf.PI / LampCount);
        var flagPen = new MeshPen(3);
        BuildingMeshFactory.AddFlagLine(flagPen, interval);
        Mesh flagMesh = IslandBuilder.SaveMesh(flagPen.ToMesh("FlagLine"));
        for (int i = 0; i < LampCount; i++)
        {
            float angle = 25f + i * 360f / LampCount;
            Vector3 position = FromTown(terrain, angle, LampDistance);
            Vector3 next = FromTown(terrain, angle + 360f / LampCount, LampDistance);
            Place("LampPost", lamps, position, angle);

            GameObject line = IslandBuilder.CreateMeshObject("FlagLine", flagMesh, GetSolid(), flags, hasCollider: false);
            line.transform.SetPositionAndRotation(position + Vector3.up * (BuildingMeshFactory.LampHeight + 0.4f), Quaternion.FromToRotation(Vector3.right, Vector3.ProjectOnPlane(next - position, Vector3.up)));
        }

        // 町の外へ向かう道と、輪の道の街灯
        foreach (float angle in new[] { 14.8f, 104.8f, 194.8f, 284.8f }) Place("LampPost", lamps, FromTown(terrain, angle, 49.5f), angle);
        foreach (float angle in new[] { 6.2f, 96.2f, 186.2f, 276.2f }) Place("LampPost", lamps, FromTown(terrain, angle, 62f), angle);
        foreach (float angle in new[] { 64f, 142.5f, 231.5f, 313.5f }) Place("LampPost", lamps, FromTown(terrain, angle, 49f), angle);

        Transform props = IslandBuilder.CreateGroup("Props", root, Vector3.zero);
        for (int i = 0; i < 4; i++)
        {
            float angle = 205f + i * 17f;
            Place(i % 2 == 0 ? "StallRed" : "StallBlue", props, FromTown(terrain, angle, 15.9f), FaceCenter(angle));
        }

        foreach (float angle in new[] { 55f, 117f, 145f, 302f, 350f }) Place("Bench", props, FromTown(terrain, angle, 10f), FaceCenter(angle));
        foreach (float angle in new[] { 35.5f, 52f, 74.5f, 159.5f, 216.5f, 345.5f }) Place("FlowerBed", props, FromTown(terrain, angle, 27.5f), FaceCenter(angle));

        foreach (Vector3 spot in new[] { new Vector3(212f, 17.6f, 0f), new Vector3(246f, 17.8f, 1f), new Vector3(128f, 28.4f, 1f), new Vector3(236.5f, 28.6f, 0f), new Vector3(305.8f, 28.6f, 1f), new Vector3(89f, 48.8f, 0f), new Vector3(218f, 50f, 1f) })
        {
            Place(spot.z > 0f ? "Crate" : "Barrel", props, FromTown(terrain, spot.x, spot.y), spot.x);
            Place("Barrel", props, FromTown(terrain, spot.x + 2.6f, spot.y + 0.3f), spot.x * 2f);
        }

        Place("Signpost", props, FromTown(terrain, 17f, 25.5f), FaceCenter(100f));
        foreach (float angle in new[] { 20f, 58f, 91f, 111f, 149f, 181f, 200f, 238f, 271f, 290f, 3f })
        {
            Place("RoundTree2", props, FromTown(terrain, angle, 67f + angle % 3f), angle * 5f, IslandBuilder.PrefabFolder).transform.localScale = Vector3.one * 0.95f;
        }
    }

    /// <summary> 丘の上に、町の方を向いた風車小屋を置く </summary>
    private static void PlaceWindmill(Transform root, Terrain terrain)
    {
        Transform hill = IslandBuilder.CreateGroup("WindmillHill", root, Vector3.zero);
        // 道は西から丘に着くため、正面を西に向ける
        Place("Windmill", hill, IslandBuilder.ToGround(terrain, IslandShape.Windmill), -90f);

        Vector3 At(float x, float z) => IslandBuilder.ToGround(terrain, IslandShape.Windmill + new Vector2(x, z));
        Place("Crate", hill, At(-3.4f, 3.6f), 20f);
        Place("Barrel", hill, At(-4.4f, 3.3f), 0f);
        Place("Barrel", hill, At(-3.6f, 4.6f), 0f);
        Place("Bench", hill, At(-3.6f, -4.4f), -60f);
        for (int i = 0; i < 4; i++) Place("Fence", hill, At(5.6f, -4.5f + i * 3f), 90f);
        Place("LampPost", hill, At(-7.5f, 6f), 0f);
    }

    /// <summary> 物語の始まりの高台に、町の方を向いたベンチと道しるべを置く。景色の邪魔にならないように、はしへ寄せる </summary>
    private static void PlaceLookout(Transform root, Terrain terrain)
    {
        Transform lookout = IslandBuilder.CreateGroup("Lookout", root, Vector3.zero);
        Vector3 At(float x, float z) => IslandBuilder.ToGround(terrain, new Vector2(IslandShape.Lookout.x + x, IslandShape.Lookout.z + z));
        Place("Bench", lookout, At(1f, -6.5f), -75f);
        Place("Signpost", lookout, At(6f, 5.5f), 0f);

        // 着いた時に、町から山までが1画面に入る向きへ、カメラが回る範囲
        const float ViewRadius = 4.5f;
        Transform view = IslandBuilder.CreateGroup("LookoutView", lookout, IslandShape.Lookout);
        view.rotation = Quaternion.LookRotation(new Vector3(IslandShape.LookoutDirection.x, 0f, IslandShape.LookoutDirection.y));
        // カメラの壁よけが、見えない範囲に反応しないようにする
        view.gameObject.layer = LayerMask.NameToLayer("Ignore Raycast");
        var area = view.gameObject.AddComponent<SphereCollider>();
        area.isTrigger = true;
        area.radius = ViewRadius;
        IslandBuilder.SetReference(view.gameObject.AddComponent<ViewTriggerScript>(), "followCamera", Object.FindAnyObjectByType<ThirdPersonCameraScript>());
    }

    private static void PlaceMountainHut(Transform root, Terrain terrain)
    {
        // 池の方を正面にする
        Vector3 position = IslandBuilder.ToGround(terrain, IslandShape.MountainHut);
        Vector3 toLake = Vector3.ProjectOnPlane(IslandShape.Lake - position, Vector3.up);
        Place("MountainHut", root, position, Quaternion.LookRotation(toLake).eulerAngles.y);
    }
}
