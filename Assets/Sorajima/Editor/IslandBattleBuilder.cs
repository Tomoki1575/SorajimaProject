using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using static SdfMesher;

/// <summary> 敵をシーンに置き、主人公に剣を持たせる場所。敵の場所を変えたい時は、シーンの Enemies の中を直接動かす </summary>
public static class IslandBattleBuilder
{
    private const string EnemiesName = "Enemies";
    private const string EnemyPrefabPath = IslandBuilder.PrefabFolder + "/StormPuff.prefab";

    /// <summary> 敵の群れの場所。x と z がおおよその場所、count が数。道から離し、避けて通れるようにしている </summary>
    private static readonly (string name, Vector2 position, int count)[] Groups =
    {
        ("SouthPlain", new Vector2(18f, -122f), 2),
        ("RiverSide", new Vector2(48f, -36f), 2),
        ("WestCape", new Vector2(-196f, -52f), 2),
        ("NorthWestPlain", new Vector2(-118f, 52f), 3),
        ("EastPlain", new Vector2(168f, -36f), 2),
        ("NorthCape", new Vector2(-14f, 206f), 2),
        ("NorthEast", new Vector2(150f, 128f), 3),
    };

    /// <summary> 確認の後、敵を元の場所に置き直す </summary>
    [MenuItem("空島/敵だけ置き直す")]
    private static void OnReplaceEnemies()
    {
        Terrain terrain = Object.FindAnyObjectByType<Terrain>();
        if (terrain == null)
        {
            EditorUtility.DisplayDialog("敵だけ置き直す", "Terrain が見つかりません。SorajimaScene を開いてください。", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog("敵だけ置き直す", "Enemies の中を作り直します。\n手で動かした敵や、増やした敵は元に戻ります。", "置き直す", "やめる")) return;

        PlaceEnemies(terrain);
        EditorSceneManager.MarkSceneDirty(terrain.gameObject.scene);
    }

    /// <summary> 敵が決まった場所に置かれる。前に置いた敵は消える </summary>
    public static void PlaceEnemies(Terrain terrain)
    {
        GameObject old = GameObject.Find(EnemiesName);
        if (old != null) Object.DestroyImmediate(old);

        GameObject prefab = CreateEnemyPrefab();
        Transform root = new GameObject(EnemiesName).transform;
        Physics.SyncTransforms();
        foreach ((string name, Vector2 position, int count) in Groups)
        {
            Vector2 center = FindQuietPlace(position);
            for (int i = 0; i < count; i++)
            {
                float angle = i * Mathf.PI * 2f / count + 0.6f;
                Vector3 spot = IslandGameBuilder.FindFreeSpot(terrain, center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 3f);
                var enemy = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root);
                enemy.name = $"StormPuff_{name}{i + 1}";
                enemy.transform.SetPositionAndRotation(spot + Vector3.down * (IslandGameBuilder.FloatHeight - 0.05f), Quaternion.Euler(0f, i * 130f, 0f));
            }
        }
    }

    /// <summary> p の近くで、道・町・島のふちから十分に離れた場所を返す。気付かれずに道を歩けるようにするため </summary>
    private static Vector2 FindQuietPlace(Vector2 p)
    {
        const float PathDistance = 15f;         // 敵が気付く距離（9m）と、群れの広がり（3m）より大きくする
        for (int i = 0; i < 400; i++)
        {
            float angle = i * 137.5f * Mathf.Deg2Rad;
            Vector2 point = p + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (1.6f * Mathf.Sqrt(i));
            if (IslandShape.GetPathDistance(point) < PathDistance || IslandShape.GetEdgeDistance(point) < 14f) continue;
            if (IslandShape.GetRiverDistance(point) < 11f || Vector2.Distance(point, IslandShape.TownCenter) < 95f) continue;
            if (GetRoughness(point) > 2.5f) continue;
            return point;
        }

        Debug.LogWarning($"[Enemy] {p} の近くに道から離れた場所がないため、そのまま置きます。");
        return p;
    }

    /// <summary> p の周り 6m の、高さの差を返す </summary>
    private static float GetRoughness(Vector2 p)
    {
        float min = float.MaxValue;
        float max = float.MinValue;
        for (int i = 0; i < 8; i++)
        {
            float angle = i * Mathf.PI / 4f;
            float height = IslandShape.GetHeight(p + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 6f);
            min = Mathf.Min(min, height);
            max = Mathf.Max(max, height);
        }

        return max - min;
    }

    // ここから下は、敵の形を作る処理

    private static GameObject CreateEnemyPrefab()
    {
        // 主人公の足元を調べる処理が、敵を地面とまちがえないようにする
        var enemy = new GameObject("StormPuff") { layer = LayerMask.NameToLayer("Ignore Raycast") };
        var controller = enemy.AddComponent<CharacterController>();
        controller.height = 1.15f;
        controller.radius = 0.5f;
        controller.center = Vector3.up * 0.62f;
        controller.slopeLimit = 48f;

        GameObject model = IslandBuilder.CreateMeshObject("Model", CreateEnemyMesh(), IslandBuilder.GetMaterial("StormPuff", "Sorajima/ToonLit", material => material.SetFloat("_Softness", 0.16f)), enemy.transform, hasCollider: false);
        GameObject shadow = IslandBuilder.CreateMeshObject("Shadow", IslandBuilder.SaveMesh(IslandMeshFactory.CreateGroundQuad()), IslandBuilder.GetMaterial("ContactShadow", "Sorajima/ContactShadow"), enemy.transform, hasCollider: false);
        shadow.transform.localPosition = Vector3.up * 0.05f;
        shadow.transform.localScale = new Vector3(1.7f, 1f, 1.7f);
        shadow.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

        IslandBuilder.SetReference(enemy.AddComponent<EnemyScript>(), "burst", CreateBurst(enemy.transform));
        var visual = enemy.AddComponent<EnemyVisualScript>();
        IslandBuilder.SetReference(visual, "model", model.transform);
        IslandBuilder.SetReference(visual, "shadow", shadow);

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(enemy, EnemyPrefabPath);
        Object.DestroyImmediate(enemy);
        return prefab;
    }

    /// <summary> もこもこした雷雲に、光る目の付いた体を作る </summary>
    private static Mesh CreateEnemyMesh()
    {
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var triangles = new List<int>();
        Build(GetCloud, new Bounds(new Vector3(0f, 0.68f, 0f), new Vector3(2.0f, 1.7f, 2.0f)), 0.045f, vertices, normals, triangles);

        var bottom = new Color(0.20f, 0.18f, 0.33f);
        var top = new Color(0.45f, 0.43f, 0.64f);
        List<Color> colors = vertices.ConvertAll(v => Color.Lerp(bottom, top, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 1.15f, v.y))));

        // 目と、つり上がった眉
        int first = vertices.Count;
        Build(GetEyes, new Bounds(new Vector3(0f, 0.70f, 0.5f), new Vector3(0.9f, 0.6f, 0.6f)), 0.018f, vertices, normals, triangles);
        for (int i = first; i < vertices.Count; i++) colors.Add(new Color(1.6f, 1.25f, 0.45f));
        first = vertices.Count;
        Build(GetBrows, new Bounds(new Vector3(0f, 0.85f, 0.5f), new Vector3(1.0f, 0.5f, 0.7f)), 0.018f, vertices, normals, triangles);
        for (int i = first; i < vertices.Count; i++) colors.Add(new Color(0.12f, 0.10f, 0.22f));

        var mesh = new Mesh { name = "StormPuff", indexFormat = IndexFormat.UInt32 };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetColors(colors);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    private static float GetCloud(Vector3 p)
    {
        float d = Ellipsoid(p, new Vector3(0f, 0.60f, 0f), new Vector3(0.56f, 0.48f, 0.52f));
        // 周りに小さな玉をくっつけて、もこもこさせる
        for (int i = 0; i < 7; i++)
        {
            float angle = i * Mathf.PI * 2f / 7f;
            var center = new Vector3(Mathf.Cos(angle) * 0.44f, 0.42f + i * 3 % 4 * 0.05f, Mathf.Sin(angle) * 0.42f);
            d = Join(d, (p - center).magnitude - 0.27f, 0.05f);
        }

        d = Join(d, (p - new Vector3(-0.22f, 0.96f, -0.04f)).magnitude - 0.29f, 0.05f);
        d = Join(d, (p - new Vector3(0.24f, 0.99f, -0.08f)).magnitude - 0.25f, 0.05f);
        d = Join(d, (p - new Vector3(0.02f, 1.16f, -0.10f)).magnitude - 0.22f, 0.05f);
        // 下は平らにして、雲らしい形にする
        return Cut(d, 0.16f - p.y, 0.08f);
    }

    private static float GetEyes(Vector3 p)
    {
        p.x = Mathf.Abs(p.x);
        return Ellipsoid(p, new Vector3(0.17f, 0.68f, 0.545f), new Vector3(0.075f, 0.105f, 0.06f));
    }

    private static float GetBrows(Vector3 p)
    {
        p.x = Mathf.Abs(p.x);
        return Limb(p, new Vector3(0.075f, 0.775f, 0.585f), new Vector3(0.29f, 0.865f, 0.515f), 0.030f, 0.022f);
    }

    /// <summary> 倒された時や、飛射機で飛び出した時に、一度だけ飛び散る煙を作る </summary>
    public static ParticleSystem CreateBurst(Transform parent)
    {
        Transform burst = IslandBuilder.CreateGroup("Burst", parent, Vector3.up * 0.7f);
        var particles = burst.gameObject.AddComponent<ParticleSystem>();

        ParticleSystem.MainModule main = particles.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = 0.5f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 5.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.55f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.80f, 0.78f, 0.95f), Color.white);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 24;

        ParticleSystem.EmissionModule emission = particles.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 18) });

        ParticleSystem.ShapeModule shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.35f;

        ParticleSystem.LimitVelocityOverLifetimeModule limit = particles.limitVelocityOverLifetime;
        limit.enabled = true;
        limit.limit = 0.6f;
        limit.dampen = 0.12f;

        ParticleSystem.SizeOverLifetimeModule size = particles.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(0.25f, 1f), new Keyframe(1f, 0f)));

        var renderer = burst.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Mesh;
        renderer.mesh = IslandBuilder.SaveMesh(IslandMeshFactory.CreateSmokePuff());
        renderer.sharedMaterial = IslandBuilder.GetMaterial("Smoke", "Sorajima/ToonLit");
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        return particles;
    }

    // ここから下は、主人公に剣を持たせる処理

    /// <summary> player の手と腰に剣が付き、PlayerSwordScript につながる。すでに剣がある時は、作り直す </summary>
    public static void AddSword(GameObject player)
    {
        foreach (Transform child in player.GetComponentsInChildren<Transform>(includeInactive: true))
        {
            if (child != null && (child.name == "Sword" || child.name == "Sheath")) Object.DestroyImmediate(child.gameObject);
        }

        Transform[] bones = player.GetComponentsInChildren<Transform>(includeInactive: true);
        Transform hand = System.Array.Find(bones, bone => bone.name == "RightHand");
        Transform hips = System.Array.Find(bones, bone => bone.name == "Hips");
        Material solid = IslandBuilder.GetMaterial("Solid", "Sorajima/ToonLit");

        // 剣の +z が刃先。腕を前へ伸ばした時に、斜め前を向くように傾ける
        GameObject sword = IslandBuilder.CreateMeshObject("Sword", CreateSwordMesh(), solid, hand, hasCollider: false);
        sword.transform.localPosition = new Vector3(-0.004f, -0.068f, 0.022f);
        sword.transform.localRotation = Quaternion.Euler(38f, 0f, 0f);
        Transform tip = IslandBuilder.CreateGroup("SwordTrail", sword.transform, new Vector3(0f, 0f, 0.66f));
        var trail = tip.gameObject.AddComponent<TrailRenderer>();
        trail.sharedMaterial = IslandBuilder.GetMaterial("WindTrail", "Sprites/Default");
        trail.time = 0.16f;
        trail.minVertexDistance = 0.04f;
        trail.numCornerVertices = 5;
        trail.widthCurve = AnimationCurve.Linear(0f, 0.32f, 1f, 0.03f);
        trail.startColor = new Color(0.85f, 0.97f, 1f, 0.75f);
        trail.endColor = new Color(0.85f, 0.97f, 1f, 0f);
        trail.shadowCastingMode = ShadowCastingMode.Off;
        trail.emitting = false;
        sword.SetActive(false);

        // 右の腰に下げた、さや。中の剣は、持ち手だけが見える
        GameObject sheath = IslandBuilder.CreateMeshObject("Sheath", CreateSheathMesh(), solid, hips, hasCollider: false);
        sheath.transform.localPosition = new Vector3(0.185f, 0.02f, 0.045f);
        sheath.transform.localRotation = Quaternion.LookRotation(new Vector3(0.16f, -0.80f, -0.62f), Vector3.right);
        GameObject hilt = IslandBuilder.CreateMeshObject("Hilt", CreateHiltMesh(), solid, sheath.transform, hasCollider: false);
        hilt.transform.localPosition = Vector3.zero;

        if (!player.TryGetComponent<PlayerSwordScript>(out var script)) script = player.AddComponent<PlayerSwordScript>();
        IslandBuilder.SetReference(script, "handSword", sword);
        IslandBuilder.SetReference(script, "sheathedSword", hilt);
        IslandBuilder.SetReference(script, "trail", trail);
    }

    /// <summary> 保存してある Player.prefab に剣を足す。Inspector で変えた値は、そのまま残る </summary>
    public static void AddSwordToPrefab()
    {
        const string Path = IslandBuilder.PrefabFolder + "/Player.prefab";
        GameObject player = PrefabUtility.LoadPrefabContents(Path);
        AddSword(player);
        PrefabUtility.SaveAsPrefabAsset(player, Path);
        PrefabUtility.UnloadPrefabContents(player);
    }

    private static Mesh CreateSwordMesh()
    {
        var steel = new Color(0.86f, 0.90f, 0.95f);
        var pen = new MeshPen(31);
        AddHilt(pen);
        // 真ん中が厚く、ふちが薄い刃。先は細くする
        pen.Box(new Vector3(0f, 0f, 0.38f), new Vector3(0.012f, 0.050f, 0.62f), steel * 0.9f);
        pen.Box(new Vector3(0f, 0f, 0.36f), new Vector3(0.018f, 0.016f, 0.56f), steel);
        pen.Box(new Vector3(0f, 0f, 0.69f), new Vector3(0.011f, 0.036f, 0.036f), Quaternion.Euler(45f, 0f, 0f), steel);
        return pen.ToMesh("Sword");
    }

    private static Mesh CreateHiltMesh()
    {
        var pen = new MeshPen(32);
        AddHilt(pen);
        return pen.ToMesh("SwordHilt");
    }

    /// <summary> 持ち手とつば。原点が、手で握る所になる </summary>
    private static void AddHilt(MeshPen pen)
    {
        var brass = new Color(0.82f, 0.60f, 0.26f);
        pen.Box(Vector3.zero, new Vector3(0.024f, 0.028f, 0.13f), new Color(0.34f, 0.20f, 0.13f));
        pen.Box(new Vector3(0f, 0f, 0.072f), new Vector3(0.032f, 0.150f, 0.024f), brass);
        pen.Box(new Vector3(0f, 0f, -0.074f), new Vector3(0.036f, 0.036f, 0.030f), Quaternion.Euler(0f, 0f, 45f), brass);
    }

    private static Mesh CreateSheathMesh()
    {
        var leather = new Color(0.40f, 0.25f, 0.16f);
        var brass = new Color(0.82f, 0.60f, 0.26f);
        var pen = new MeshPen(33);
        pen.Box(new Vector3(0f, 0f, 0.38f), new Vector3(0.030f, 0.064f, 0.58f), leather);
        pen.Box(new Vector3(0f, 0f, 0.105f), new Vector3(0.036f, 0.070f, 0.035f), brass);
        pen.Box(new Vector3(0f, 0f, 0.675f), new Vector3(0.034f, 0.060f, 0.040f), brass);
        return pen.ToMesh("SwordSheath");
    }
}
