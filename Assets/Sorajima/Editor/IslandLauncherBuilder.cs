using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 飛射機と、山頂の大飛射機をシーンに置く場所。<br/>
/// 置いた後は、シーンの Launchers の中で、向き・角度・強さを自由に変えられる。飛ぶ道筋は、選ぶと Scene ビューに出る
/// </summary>
public static class IslandLauncherBuilder
{
    private const string LaunchersName = "Launchers";
    private const float AxleHeight = 1.5f;          // レールを支える軸の高さ
    private const float DeckHeight = 4.2f;          // 櫓の床の高さ
    private const float DeckHalfWidth = 2.5f;       // 櫓の床の、真ん中から端までの長さ
    private const float StairHalfWidth = 0.75f;     // 階段の、真ん中から端までの長さ
    private const float StairAngle = 38f;           // 階段の傾き。主人公が登れる坂（50度）より、ゆるくする
    private const float GreatScale = 1.6f;          // 大飛射機は、普通の飛射機の何倍の大きさか
    private const float NextIslandDegree = 82f;     // 山頂から見た、次の島の方角

    private static readonly Color Wood = new Color(0.58f, 0.39f, 0.25f);
    private static readonly Color DarkWood = new Color(0.38f, 0.25f, 0.17f);
    private static readonly Color Brass = new Color(0.86f, 0.63f, 0.27f);
    private static readonly Color Stone = new Color(0.64f, 0.64f, 0.66f);
    private static readonly Color Cloth = new Color(0.93f, 0.90f, 0.80f);
    private static readonly Color BlueCloth = new Color(0.26f, 0.47f, 0.68f);
    private static readonly Color BannerCloth = new Color(0.86f, 0.27f, 0.16f);     // 空と草の中で目立つ色

    /// <summary> 飛射機の部品のメッシュ。大きさ違いや壊れた姿でも、同じ物を使い回す </summary>
    private struct Parts
    {
        public Mesh Frame, Rail, Sled, Wheel, Gear, Lens;
    }

    /// <summary> 確認の後、飛射機を元の場所に置き直す </summary>
    [MenuItem("空島/飛射機だけ置き直す")]
    private static void OnReplaceLaunchers()
    {
        Terrain terrain = Object.FindAnyObjectByType<Terrain>();
        if (terrain == null)
        {
            EditorUtility.DisplayDialog("飛射機だけ置き直す", "Terrain が見つかりません。SorajimaScene を開いてください。", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog("飛射機だけ置き直す", "Launchers の中を作り直します。\n手で変えた場所・向き・角度・強さは元に戻ります。", "置き直す", "やめる")) return;

        PlaceLaunchers(terrain);
        IslandDebugBuilder.PlaceLauncherPoints();
        EditorSceneManager.MarkSceneDirty(terrain.gameObject.scene);
    }

    /// <summary> 飛射機が決まった場所に置かれ、飛び先に届く角度と強さになる。前に置いた物は消える。羽根を置いた後に呼ぶこと </summary>
    public static void PlaceLaunchers(Terrain terrain)
    {
        GameObject old = GameObject.Find(LaunchersName);
        if (old != null) Object.DestroyImmediate(old);

        Physics.SyncTransforms();
        Transform root = new GameObject(LaunchersName).transform;
        Parts parts = CreateParts();

        // ① 町はずれ → 風車の丘。最初から使える
        Vector2 mill = IslandShape.WindmillHill;
        PlaceLauncher("Launcher_Town", new Vector2(-58f, -52f), GetGround(terrain, mill + new Vector2(-9f, 6f)), 0, "町はずれ", "風車の丘");

        // ② 山のふもと → 中腹の池。1つ目の配達が終わると直る
        Vector3 lake = IslandShape.Lake;
        PlaceLauncher("Launcher_MountainFoot", new Vector2(-96f, 118f), GetGround(terrain, new Vector2(lake.x - 9f, lake.z - 20f)), 1, "山のふもと", "山小屋の池");

        // ③ 岬 → 離れた小島。2つ目の配達が終わると直る
        Vector3 islet = GameObject.Find("Feather_FarIslet").transform.position - Vector3.up * IslandGameBuilder.FloatHeight;
        Vector2 toIslet = new Vector2(islet.x, islet.z).normalized;
        float edge = IslandShape.GetEdgeRadius(Mathf.Atan2(toIslet.y, toIslet.x));
        PlaceLauncher("Launcher_Cape", toIslet * (edge - 17f), islet, 2, "北東の岬", "離れた小島");

        // ④ 山頂 → 次の島。3つの部品で完成する
        PlaceGreatLauncher(terrain, root, parts);
        PlaceNextIsland(root);

        void PlaceLauncher(string name, Vector2 around, Vector3 target, int repairDeliveries, string placeName, string destination)
        {
            // 飛射機の原点は、櫓の床の上に置く。床の下に、地面までの櫓を作る
            Vector3 position = FindOpenPlace(terrain, around, target) + Vector3.up * DeckHeight;
            Transform launcher = IslandBuilder.CreateGroup(name, root, position);
            launcher.rotation = LookFlat(target - position);
            CreateTower(terrain, launcher, DeckHalfWidth, stairX: 0f);

            GameObject broken = CreateBrokenModel(launcher, parts);
            var script = launcher.gameObject.AddComponent<LauncherScript>();
            SetUp(script, launcher, parts, broken);
            SetValue(script, "repairDeliveries", property => property.intValue = repairDeliveries);
            SetValue(script, "placeName", property => property.stringValue = placeName);
            SetValue(script, "destination", property => property.stringValue = destination);
            SetLines(script, "brokenLines", "飛射機（ひしゃき）だ。風の力で、人や荷物を遠くへ飛ばす古い機械。\n嵐で壊れていて、今は動かない。", "配達が進めば、町の人たちが直してくれるそうだ。");
            SetValue(script, "reach", property => property.floatValue = 3f);

            Physics.SyncTransforms();
            Aim(script, launcher, target);
        }
    }

    // ここから下は、置く場所と飛ばし方を決める処理

    private static Vector3 GetGround(Terrain terrain, Vector2 p) => IslandGameBuilder.FindFreeSpot(terrain, p) - Vector3.up * IslandGameBuilder.FloatHeight;

    private static Quaternion LookFlat(Vector3 direction) => Quaternion.Euler(0f, Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg, 0f);

    /// <summary> p の近くで、平らで、道・川・木・敵から離れた場所を返す。飛び出す側には、広めの空きを取る </summary>
    private static Vector3 FindOpenPlace(Terrain terrain, Vector2 p, Vector3 target)
    {
        for (int i = 0; i < 500; i++)
        {
            float angle = i * 137.5f * Mathf.Deg2Rad;
            Vector2 point = p + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (0.9f * Mathf.Sqrt(i));
            if (IslandShape.GetPathDistance(point) < 5f || IslandShape.GetRiverDistance(point) < 18f || IslandShape.GetEdgeDistance(point) < 12f) continue;

            Vector3 ground = IslandBuilder.ToGround(terrain, point);
            if (GetHeightRange(terrain, ground, 3.4f) > 1.1f) continue;

            Vector3 front = Vector3.ProjectOnPlane(target - ground, Vector3.up).normalized;
            if (HasObstacle(terrain, ground, 4.2f) || HasObstacle(terrain, ground + front * 6f, 3.2f)) continue;

            // 後ろには階段が付くため、登り口が道や川にかからないようにする
            Vector3 foot = ground - front * 8f;
            var footPoint = new Vector2(foot.x, foot.z);
            if (IslandShape.GetPathDistance(footPoint) < 4f || IslandShape.GetRiverDistance(footPoint) < 14f) continue;
            if (HasObstacle(terrain, IslandBuilder.ToGround(terrain, footPoint), 2.2f)) continue;
            return ground;
        }

        Debug.LogWarning($"[Launcher] {p} の近くに空いている場所がないため、そのまま置きます。");
        return IslandBuilder.ToGround(terrain, p);
    }

    private static float GetHeightRange(Terrain terrain, Vector3 center, float radius)
    {
        float min = center.y;
        float max = center.y;
        for (int i = 0; i < 8; i++)
        {
            float angle = i * Mathf.PI / 4f;
            float height = IslandBuilder.ToGround(terrain, new Vector2(center.x + Mathf.Cos(angle) * radius, center.z + Mathf.Sin(angle) * radius)).y;
            min = Mathf.Min(min, height);
            max = Mathf.Max(max, height);
        }

        return max - min;
    }

    /// <summary> 地面のほかに、木や建物などが center の周りにあるかを返す </summary>
    private static bool HasObstacle(Terrain terrain, Vector3 center, float radius)
    {
        foreach (Collider hit in Physics.OverlapCapsule(center, center + Vector3.up * 6f, radius, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.gameObject != terrain.gameObject) return true;
        }

        return false;
    }

    /// <summary> 途中で何にもぶつからずに target へ届く、一番低い角度と、その強さになる </summary>
    private static void Aim(LauncherScript script, Transform launcher, Vector3 target)
    {
        for (float angle = 38f; angle <= 72f; angle += 2f)
        {
            SetValue(script, "angle", property => property.floatValue = angle);
            Vector3 start = script.LaunchPoint;
            Vector3 toTarget = target - start;
            float distance = Vector3.ProjectOnPlane(toTarget, Vector3.up).magnitude;
            // 斜めに投げた物が (distance, 高さの差) を通る条件から、飛び出す速さを求める
            float cos = Mathf.Cos(angle * Mathf.Deg2Rad);
            float drop = distance * Mathf.Tan(angle * Mathf.Deg2Rad) - toTarget.y;
            if (drop <= 0f) continue;

            float power = Mathf.Sqrt(LauncherScript.Gravity * distance * distance / (2f * cos * cos * drop));
            SetValue(script, "power", property => property.floatValue = power);
            if (!IsClear(start, script.LaunchVelocity, target)) continue;

            float top = script.LaunchVelocity.y * script.LaunchVelocity.y / (2f * LauncherScript.Gravity);
            Debug.Log($"[Launcher] {launcher.name} : 角度 {angle:F0}度、強さ {power:F1}、{distance:F0}m 先、高さ {top:F0}m まで上がります。");
            return;
        }

        Debug.LogWarning($"[Launcher] {launcher.name} から、ぶつからずに届く角度がありません。");
    }

    /// <summary> 飛ぶ道筋に、体がぶつかる物がないかを返す。飛び出した直後と、着地の直前は調べない </summary>
    private static bool IsClear(Vector3 start, Vector3 velocity, Vector3 target)
    {
        const float Step = 0.02f;
        const float BodyRadius = 1.1f;
        Vector3 point = start;
        for (float time = 0f; time < 20f; time += Step)
        {
            point += velocity * Step + Vector3.down * (LauncherScript.Gravity * Step * Step / 2f);
            velocity += Vector3.down * (LauncherScript.Gravity * Step);
            if (velocity.y < 0f && Vector3.Distance(point, target) < 3f) return true;
            if (time > 0.1f && Physics.CheckSphere(point + Vector3.up * 1.2f, BodyRadius, ~0, QueryTriggerInteraction.Ignore)) return false;
        }

        return false;
    }

    // ここから下は、大飛射機と次の島

    private static void PlaceGreatLauncher(Terrain terrain, Transform root, Parts parts)
    {
        const float GreatDistance = 5.2f;       // 山頂の真ん中から、何m離すか
        const float GreatDeckHeight = 2.6f;
        const float GreatDeckHalfWidth = 3.4f;
        const float GreatStairX = -2.1f;        // 羽根と荷物をよけて、階段を右へずらす量
        float radian = NextIslandDegree * Mathf.Deg2Rad;
        var forward = new Vector3(Mathf.Cos(radian), 0f, Mathf.Sin(radian));
        Vector2 center = IslandShape.MountainCenter + new Vector2(forward.x, forward.z) * GreatDistance;
        Transform launcher = IslandBuilder.CreateGroup("GreatLauncher", root, IslandBuilder.ToGround(terrain, center) + Vector3.up * GreatDeckHeight);
        launcher.rotation = LookFlat(forward);
        launcher.localScale = Vector3.one * GreatScale;

        CreateTower(terrain, launcher, GreatDeckHalfWidth, GreatStairX);
        Transform returnPoint = CreatePart("ReturnPoint", launcher, new Vector3(0f, 0.1f, -1.75f));

        var script = launcher.gameObject.AddComponent<GreatLauncherScript>();
        GameObject[] partModels = SetUp(script, launcher, parts, broken: null);
        SetValue(script, "angle", property => property.floatValue = 46f);
        SetValue(script, "power", property => property.floatValue = 62f);
        SetValue(script, "placeName", property => property.stringValue = "山頂");
        SetValue(script, "destination", property => property.stringValue = "次の島");
        SetValue(script, "reach", property => property.floatValue = 4.6f);
        IslandBuilder.SetReference(script, "returnPoint", returnPoint);
        SetValue(script, "partModels", property =>
        {
            property.arraySize = partModels.Length;
            for (int i = 0; i < partModels.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = partModels[i];
        });
    }

    /// <summary> 雲海の向こうに、うっすら見える次の島を置く。行くことはできない </summary>
    private static void PlaceNextIsland(Transform root)
    {
        const float Distance = 1000f;
        const float Radius = 105f;
        float radian = NextIslandDegree * Mathf.Deg2Rad;
        Vector2 center = IslandShape.MountainCenter + new Vector2(Mathf.Cos(radian), Mathf.Sin(radian)) * Distance;
        Material rock = IslandBuilder.GetMaterial("Rock", "Sorajima/ToonLit");
        Transform island = IslandBuilder.CreateGroup("NextIsland", root, new Vector3(center.x, 34f, center.y));

        CreateFar("Land", "Islet1", Vector3.zero, new Vector3(Radius, Radius * 0.75f, Radius));
        CreateFar("Mountain", "Boulder1", new Vector3(26f, 14f, 8f), new Vector3(46f, 66f, 42f));
        CreateFar("Hill", "Boulder2", new Vector3(-42f, 4f, -10f), new Vector3(30f, 26f, 28f));

        void CreateFar(string name, string meshName, Vector3 position, Vector3 scale)
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>($"{IslandBuilder.GeneratedFolder}/{meshName}.asset");
            GameObject part = IslandBuilder.CreateMeshObject(name, mesh, rock, island, hasCollider: false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            part.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }
    }

    // ここから下は、見た目を組み立てる処理

    /// <summary> 動く飛射機の見た目を作り、script につなぐ。後から取り付けられる3つの部品（歯車・羽根車・風見のレンズ）を返す </summary>
    private static GameObject[] SetUp(LauncherScript script, Transform launcher, Parts parts, GameObject broken)
    {
        Material solid = GetSolid();

        Transform working = CreatePart("Working", launcher, Vector3.zero);
        IslandBuilder.CreateMeshObject("Frame", parts.Frame, solid, working, hasCollider: false);
        GameObject gear = IslandBuilder.CreateMeshObject("Gear", parts.Gear, solid, working, hasCollider: false);
        gear.transform.localPosition = new Vector3(1.02f, AxleHeight, 0f);
        GameObject wheel = IslandBuilder.CreateMeshObject("Wheel", parts.Wheel, solid, working, hasCollider: false);
        wheel.transform.localPosition = new Vector3(-1.12f, AxleHeight, 0f);

        Transform rail = CreatePart("Rail", working, Vector3.up * AxleHeight);
        IslandBuilder.CreateMeshObject("RailModel", parts.Rail, solid, rail, hasCollider: false);
        GameObject lens = IslandBuilder.CreateMeshObject("Lens", parts.Lens, solid, rail, hasCollider: false);
        lens.transform.localPosition = new Vector3(0.46f, 0.1f, 1.55f);
        GameObject sled = IslandBuilder.CreateMeshObject("Sled", parts.Sled, solid, rail, hasCollider: false);
        sled.transform.localPosition = Vector3.forward * LauncherScript.SledStart;

        ParticleSystem burst = IslandBattleBuilder.CreateBurst(rail);
        burst.transform.localPosition = Vector3.forward * LauncherScript.SledStart;

        IslandBuilder.SetReference(script, "workingModel", working.gameObject);
        IslandBuilder.SetReference(script, "brokenModel", broken);
        IslandBuilder.SetReference(script, "rail", rail);
        IslandBuilder.SetReference(script, "sled", sled.transform);
        IslandBuilder.SetReference(script, "wheel", wheel.transform);
        IslandBuilder.SetReference(script, "burst", burst);
        IslandBuilder.SetReference(script, "trail", CreateTrail(launcher));
        return new[] { gear, wheel, lens };
    }

    /// <summary> 飛射機と同じ向きの、空のオブジェクトを parent の中に作る </summary>
    private static Transform CreatePart(string name, Transform parent, Vector3 localPosition)
    {
        Transform part = IslandBuilder.CreateGroup(name, parent, localPosition);
        // [重要] : CreateGroup は、回っている親の中に作っても世界の向きのままになる。合わせないと、機械だけが飛ぶ向きとずれてしまう
        part.localRotation = Quaternion.identity;
        return part;
    }

    private static TrailRenderer CreateTrail(Transform launcher)
    {
        var trail = IslandBuilder.CreateGroup("WindTrail", launcher, Vector3.up).gameObject.AddComponent<TrailRenderer>();
        trail.sharedMaterial = IslandBuilder.GetMaterial("WindTrail", "Sprites/Default");
        trail.time = 1.1f;
        trail.minVertexDistance = 0.4f;
        trail.widthCurve = AnimationCurve.Linear(0f, 0.32f, 1f, 0.05f);
        trail.startColor = new Color(0.90f, 0.98f, 1f, 0.45f);
        trail.endColor = new Color(0.90f, 0.98f, 1f, 0f);
        trail.shadowCastingMode = ShadowCastingMode.Off;
        trail.emitting = false;
        return trail;
    }

    /// <summary> 嵐で壊れた姿。レールは地面に落ち、羽根車は外れて横に転がっている </summary>
    private static GameObject CreateBrokenModel(Transform launcher, Parts parts)
    {
        Material solid = GetSolid();
        Transform broken = CreatePart("Broken", launcher, Vector3.zero);
        IslandBuilder.CreateMeshObject("Frame", parts.Frame, solid, broken, hasCollider: false);

        GameObject rail = IslandBuilder.CreateMeshObject("RailModel", parts.Rail, solid, broken, hasCollider: false);
        rail.transform.localPosition = new Vector3(0.1f, 0.98f, 0f);
        rail.transform.localRotation = Quaternion.Euler(22f, 5f, 13f);

        GameObject wheel = IslandBuilder.CreateMeshObject("Wheel", parts.Wheel, solid, broken, hasCollider: false);
        wheel.transform.localPosition = new Vector3(-1.5f, 0.16f, -1.25f);
        wheel.transform.localRotation = Quaternion.Euler(20f, 30f, 82f);
        return broken.gameObject;
    }

    private static Material GetSolid() => IslandBuilder.GetMaterial("Solid", "Sorajima/ToonLit");

    private static Parts CreateParts()
    {
        // [重要] : 先に保存した物を使い回す。保存すると元のメッシュは消えるため、2台目を作る時に使えなくなる
        return new Parts
        {
            Frame = IslandBuilder.SaveMesh(CreateFrame()),
            Rail = IslandBuilder.SaveMesh(CreateRail()),
            Sled = IslandBuilder.SaveMesh(CreateSled()),
            Wheel = IslandBuilder.SaveMesh(CreateWheel()),
            Gear = IslandBuilder.SaveMesh(CreateGear()),
            Lens = IslandBuilder.SaveMesh(CreateLens()),
        };
    }

    /// <summary>
    /// 飛射機の床の下に、木の櫓と階段が付く。見た目とは別に、なめらかな見えない坂で階段を登れるようにする。<br/>
    /// 階段は飛ぶ向きの反対側に付き、登りながら飛び先が見える。stairX は、階段を真ん中から左右へずらす量（m）
    /// </summary>
    private static void CreateTower(Terrain terrain, Transform launcher, float halfWidth, float stairX)
    {
        // 飛射機の大きさが変わっても、階段や柵の大きさは変わらないように、拡大の影響を受けない所に作る
        Transform tower = IslandBuilder.CreateGroup("Tower", launcher.parent, launcher.position);
        tower.rotation = launcher.rotation;

        // 地面に着くまでの階段の長さを、少しずつ伸ばして調べる
        Quaternion stairRotation = Quaternion.Euler(0f, 180f, 0f);
        float slope = Mathf.Tan(StairAngle * Mathf.Deg2Rad);
        float run = 0.5f;
        while (run < 14f && run * slope < -GetGroundY(stairRotation * new Vector3(stairX, 0f, halfWidth + run))) run += 0.05f;

        var pen = new MeshPen(41);
        var walls = new MeshPen(48);
        AddDeck(pen, walls, halfWidth);
        AddLegs(pen, walls, halfWidth, GetGroundY);
        AddRailings(pen, walls, halfWidth, stairX);

        Vector3 stairCenter = stairRotation * new Vector3(stairX, 0f, 0f);
        pen.Push(stairCenter, stairRotation);
        walls.Push(stairCenter, stairRotation);
        AddStairs(pen, walls, halfWidth, run, slope);
        pen.Pop();
        walls.Pop();
        AddBanners(pen, halfWidth);

        IslandBuilder.CreateMeshObject("Model", pen.ToMesh(launcher.name + "Tower"), GetSolid(), tower, hasCollider: false);
        tower.gameObject.AddComponent<MeshCollider>().sharedMesh = IslandBuilder.SaveMesh(walls.ToMesh(launcher.name + "TowerCollider"));
        tower.name = launcher.name + "_Tower";
        // 飛射機を動かした時に、櫓も一緒に付いてくるようにする。飛射機の大きさが変わっても、櫓の大きさはそのまま残る
        tower.SetParent(launcher, worldPositionStays: true);

        // 櫓の床から見た、地面の高さ
        float GetGroundY(Vector3 local)
        {
            Vector3 world = tower.TransformPoint(local);
            return IslandBuilder.ToGround(terrain, new Vector2(world.x, world.z)).y - tower.position.y;
        }
    }

    private static void AddDeck(MeshPen pen, MeshPen walls, float halfWidth)
    {
        const float PlankWidth = 0.42f;
        int count = Mathf.RoundToInt(halfWidth * 2f / PlankWidth);
        float width = halfWidth * 2f / count;
        for (int i = 0; i < count; i++)
        {
            float x = -halfWidth + (i + 0.5f) * width;
            pen.Box(new Vector3(x, -0.05f, 0f), new Vector3(width - 0.03f, 0.10f, halfWidth * 2f + pen.Range(0f, 0.10f)), pen.Vary(Wood));
        }

        foreach (float side in new[] { -1f, 1f })
        {
            pen.Box(new Vector3(side * (halfWidth - 0.12f), -0.22f, 0f), new Vector3(0.20f, 0.24f, halfWidth * 2f + 0.3f), DarkWood);
            pen.Box(new Vector3(0f, -0.22f, side * (halfWidth - 0.12f)), new Vector3(halfWidth * 2f + 0.3f, 0.20f, 0.18f), DarkWood);
        }

        walls.Box(new Vector3(0f, -0.15f, 0f), new Vector3(halfWidth * 2f, 0.30f, halfWidth * 2f), Color.white);
    }

    /// <summary> 下へ行くほど広がる4本の柱と、筋交いを足す。柱の下は地面に埋める </summary>
    private static void AddLegs(MeshPen pen, MeshPen walls, float halfWidth, System.Func<Vector3, float> getGroundY)
    {
        const float LegWidth = 0.26f;
        const float Spread = 0.10f;         // 1m下がるごとに、何m外へ広がるか
        float inner = halfWidth - 0.22f;
        var tops = new Vector3[4];
        var feet = new Vector3[4];
        for (int i = 0; i < 4; i++)
        {
            var corner = new Vector3(i == 0 || i == 3 ? -1f : 1f, 0f, i < 2 ? -1f : 1f);
            float ground = getGroundY(corner * (inner + 0.3f));
            tops[i] = corner * inner + Vector3.down * 0.12f;
            feet[i] = corner * (inner - ground * Spread) + Vector3.up * ground;
            Vector3 buried = feet[i] + (feet[i] - tops[i]).normalized * 0.8f;
            pen.Beam(buried, tops[i], LegWidth, DarkWood);
            walls.Beam(buried, tops[i], LegWidth, Color.white);
            pen.Cylinder(feet[i] + Vector3.down * 0.5f, 0.36f, 0.30f, 0.68f, 8, Stone, varyAmount: 0.05f);
        }

        for (int i = 0; i < 4; i++)
        {
            int next = (i + 1) % 4;
            Vector3 lowA = Vector3.Lerp(tops[i], feet[i], 0.86f);
            Vector3 lowB = Vector3.Lerp(tops[next], feet[next], 0.86f);
            Vector3 highA = Vector3.Lerp(tops[i], feet[i], 0.14f);
            Vector3 highB = Vector3.Lerp(tops[next], feet[next], 0.14f);
            pen.Beam(lowA, highB, 0.12f, Wood);
            pen.Beam(lowB, highA, 0.11f, Wood);
            pen.Beam(Vector3.Lerp(lowA, highA, 0.5f), Vector3.Lerp(lowB, highB, 0.5f), 0.13f, DarkWood);
        }
    }

    /// <summary> 床のふちに柵を足す。飛び出す前側は開けておき、階段の所にはすき間を空ける </summary>
    private static void AddRailings(MeshPen pen, MeshPen walls, float halfWidth, float stairX)
    {
        const float BackYaw = 180f;
        float edge = halfWidth - 0.10f;
        foreach (float yaw in new[] { 90f, BackYaw, 270f })
        {
            Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);
            pen.Push(Vector3.zero, rotation);
            walls.Push(Vector3.zero, rotation);
            if (yaw == BackYaw)
            {
                AddFence(-edge, stairX - StairHalfWidth - 0.08f);
                AddFence(stairX + StairHalfWidth + 0.08f, edge);
            }

            else AddFence(-edge, edge);

            pen.Pop();
            walls.Pop();
        }

        void AddFence(float from, float to)
        {
            const float Height = 0.95f;
            int postCount = Mathf.Max(1, Mathf.RoundToInt((to - from) / 1.2f));
            for (int i = 0; i <= postCount; i++)
            {
                float x = Mathf.Lerp(from, to, i / (float)postCount);
                pen.Box(new Vector3(x, Height / 2f, edge), new Vector3(0.11f, Height, 0.11f), DarkWood);
            }

            pen.Beam(new Vector3(from - 0.06f, Height, edge), new Vector3(to + 0.06f, Height, edge), 0.10f, 0.08f, Wood);
            pen.Beam(new Vector3(from, Height * 0.52f, edge), new Vector3(to, Height * 0.52f, edge), 0.06f, 0.07f, Wood);
            walls.Box(new Vector3((from + to) / 2f, Height / 2f, edge), new Vector3(to - from, Height, 0.10f), Color.white);
        }
    }

    /// <summary> 床のふち（z = halfWidth）から +z へ下りる階段と、手すりを足す </summary>
    private static void AddStairs(MeshPen pen, MeshPen walls, float halfWidth, float run, float slope)
    {
        const float StepRise = 0.21f;
        float drop = run * slope;
        int count = Mathf.Max(1, Mathf.RoundToInt(drop / StepRise));
        for (int i = 1; i <= count; i++)
        {
            float t = i / (float)count;
            pen.Box(new Vector3(0f, -drop * t + 0.02f, halfWidth + run * t - run / count * 0.5f), new Vector3(StairHalfWidth * 2f, 0.07f, run / count + 0.07f), pen.Vary(Wood));
        }

        var top = new Vector3(0f, 0f, halfWidth);
        // 地面の中まで伸ばし、下の端で段差ができないようにする
        const float Extra = 0.8f;
        Vector3 bottom = top + new Vector3(0f, -(run + Extra) * slope, run + Extra);
        // [重要] : 坂と床を別の箱にすると、床のふちの小さな段差が急な坂とみなされ、登りきる直前で滑り落ちてしまう。横から見た形を1つにして、床の中まで続ける
        const float Thickness = 0.4f;
        float inside = halfWidth - 0.3f;
        walls.Push(Vector3.zero, Quaternion.Euler(0f, -90f, 0f));
        walls.Prism(new[]
        {
            new Vector2(inside, 0f), new Vector2(halfWidth, 0f), new Vector2(bottom.z, bottom.y), new Vector2(bottom.z, bottom.y - Thickness), new Vector2(inside, -Thickness),
        }, -StairHalfWidth, StairHalfWidth, Color.white);
        walls.Pop();

        foreach (float side in new[] { -1f, 1f })
        {
            Vector3 x = Vector3.right * (side * (StairHalfWidth + 0.05f));
            pen.Beam(top + x + Vector3.down * 0.16f, bottom + x + Vector3.down * 0.16f, 0.09f, 0.28f, DarkWood);

            Vector3 railUp = Vector3.up * 0.92f;
            Vector3 foot = top + new Vector3(0f, -drop, run) * 0.94f;
            pen.Beam(top + x + railUp, foot + x + railUp, 0.09f, 0.08f, Wood);
            int postCount = Mathf.Max(1, Mathf.RoundToInt(run / 1.3f));
            for (int i = 0; i <= postCount; i++)
            {
                Vector3 post = Vector3.Lerp(top, foot, i / (float)postCount) + x;
                pen.Box(post + Vector3.up * 0.42f, new Vector3(0.09f, 1.0f, 0.09f), DarkWood);
            }
        }
    }

    /// <summary> 遠くからの目印になる、背の高い旗を、飛び出す時に邪魔にならない後ろの角に立てる </summary>
    private static void AddBanners(MeshPen pen, float halfWidth)
    {
        const float PoleHeight = 5.4f;
        float edge = halfWidth - 0.10f;
        foreach (float outward in new[] { -1f, 1f })
        {
            var corner = new Vector3(outward * edge, 0f, -edge);
            pen.Beam(corner + Vector3.down * 0.3f, corner + Vector3.up * PoleHeight, 0.11f, Brass);
            // 風になびく、先が2つに割れた旗
            pen.Push(corner + Vector3.up * PoleHeight);
            pen.Prism(new[] { new Vector2(0.05f * outward, -0.10f), new Vector2(0.05f * outward, -1.75f), new Vector2(2.45f * outward, -1.35f), new Vector2(2.15f * outward, -0.87f) }, -0.02f, 0.02f, BannerCloth);
            pen.Prism(new[] { new Vector2(0.05f * outward, -0.10f), new Vector2(2.15f * outward, -0.87f), new Vector2(2.6f * outward, -0.31f) }, -0.02f, 0.02f, BannerCloth);
            pen.Prism(new[] { new Vector2(0.05f * outward, -0.73f), new Vector2(0.05f * outward, -1.15f), new Vector2(2.24f * outward, -1.02f), new Vector2(2.15f * outward, -0.80f) }, -0.03f, 0.03f, Cloth);
            pen.Pop();
        }
    }

    /// <summary> レールの軸を、左右から支える木の骨組み </summary>
    private static Mesh CreateFrame()
    {
        var pen = new MeshPen(42);
        foreach (float side in new[] { -1f, 1f })
        {
            float x = side * 0.72f;
            var top = new Vector3(x, AxleHeight, 0f);
            pen.Beam(new Vector3(x * 1.12f, 0.1f, -0.78f), top, 0.15f, Wood);
            pen.Beam(new Vector3(x * 1.12f, 0.1f, 0.78f), top, 0.15f, Wood);
            pen.Beam(new Vector3(x * 1.07f, 0.62f, -0.5f), new Vector3(x * 1.07f, 0.62f, 0.5f), 0.10f, DarkWood);
            pen.Box(top, new Vector3(0.24f, 0.26f, 0.26f), Brass);
        }

        pen.Beam(new Vector3(-1.02f, AxleHeight, 0f), new Vector3(1.0f, AxleHeight, 0f), 0.09f, Brass);
        pen.Beam(new Vector3(-0.8f, 0.3f, -0.66f), new Vector3(0.8f, 0.3f, -0.66f), 0.11f, DarkWood);
        pen.Beam(new Vector3(-0.8f, 0.3f, 0.66f), new Vector3(0.8f, 0.3f, 0.66f), 0.11f, DarkWood);
        return pen.ToMesh("LauncherFrame");
    }

    /// <summary> 原点が軸。+z の先へ向かって飛び出す </summary>
    private static Mesh CreateRail()
    {
        const float Back = -1.45f;
        const float Front = 2.35f;
        var pen = new MeshPen(43);
        foreach (float x in new[] { -0.3f, 0.3f })
        {
            pen.Beam(new Vector3(x, -0.02f, Back), new Vector3(x, -0.02f, Front), 0.10f, 0.15f, Wood);
            pen.Beam(new Vector3(x, 0.068f, Back), new Vector3(x, 0.068f, Front), 0.05f, 0.03f, Brass);
            pen.Box(new Vector3(x, 0f, Front), new Vector3(0.15f, 0.21f, 0.12f), Brass);
            pen.Box(new Vector3(x, 0f, Back), new Vector3(0.15f, 0.21f, 0.12f), Brass);
        }

        for (float z = Back + 0.3f; z < Front - 0.1f; z += 0.5f) pen.Box(new Vector3(0f, -0.07f, z), new Vector3(0.56f, 0.05f, 0.10f), DarkWood);

        // 飛ぶ向きが遠くからでもわかるように、先に青い旗を付ける
        pen.Beam(new Vector3(-0.42f, 0f, Front - 0.1f), new Vector3(-0.42f, 0.95f, Front - 0.1f), 0.045f, Brass);
        pen.Push(new Vector3(-0.42f, 0f, Front - 0.1f), Quaternion.Euler(0f, -90f, 0f));
        pen.Prism(new[] { new Vector2(0.02f, 0.92f), new Vector2(0.02f, 0.55f), new Vector2(0.62f, 0.735f) }, -0.012f, 0.012f, BlueCloth);
        pen.Pop();
        return pen.ToMesh("LauncherRail");
    }

    private static Mesh CreateSled()
    {
        var pen = new MeshPen(44);
        pen.Box(new Vector3(0f, -0.03f, 0f), new Vector3(0.66f, 0.06f, 0.66f), Wood);
        pen.Box(new Vector3(0f, -0.025f, 0.33f), new Vector3(0.72f, 0.09f, 0.05f), Brass);
        pen.Box(new Vector3(0f, -0.025f, -0.33f), new Vector3(0.72f, 0.09f, 0.05f), Brass);
        return pen.ToMesh("LauncherSled");
    }

    /// <summary> 風をためる羽根車。x の向きを軸にして回る </summary>
    private static Mesh CreateWheel()
    {
        const int VaneCount = 8;
        const float Radius = 0.92f;
        var pen = new MeshPen(45);
        pen.Box(Vector3.zero, new Vector3(0.22f, 0.24f, 0.24f), Brass);
        for (int i = 0; i < VaneCount; i++)
        {
            float degree = i * 360f / VaneCount;
            pen.Push(Vector3.zero, Quaternion.Euler(degree, 0f, 0f));
            pen.Beam(Vector3.zero, Vector3.up * Radius, 0.05f, DarkWood);
            pen.Box(new Vector3(0f, 0.58f, 0.13f), new Vector3(0.02f, 0.52f, 0.25f), Quaternion.Euler(0f, 28f, 0f), i % 2 == 0 ? Cloth : BlueCloth);
            pen.Pop();

            // 外側の輪
            pen.Push(Vector3.zero, Quaternion.Euler(degree + 180f / VaneCount, 0f, 0f));
            pen.Box(new Vector3(0f, Radius * Mathf.Cos(Mathf.PI / VaneCount), 0f), new Vector3(0.07f, 0.06f, Radius * Mathf.Sin(Mathf.PI / VaneCount) * 2f + 0.03f), Brass);
            pen.Pop();
        }

        return pen.ToMesh("LauncherWheel");
    }

    private static Mesh CreateGear()
    {
        const int ToothCount = 12;
        var pen = new MeshPen(46);
        pen.Push(Vector3.zero, Quaternion.Euler(0f, 0f, 90f));
        pen.Cylinder(Vector3.down * 0.05f, 0.40f, 0.40f, 0.10f, 24, Brass);
        pen.Cylinder(Vector3.down * 0.08f, 0.14f, 0.14f, 0.16f, 12, DarkWood);
        for (int i = 0; i < ToothCount; i++)
        {
            pen.Push(Vector3.zero, i * 360f / ToothCount);
            pen.Box(new Vector3(0f, 0f, 0.43f), new Vector3(0.09f, 0.09f, 0.11f), Brass);
            pen.Pop();
        }

        pen.Pop();
        return pen.ToMesh("LauncherGear");
    }

    /// <summary> 風の来る方を見定める、丸いレンズの照準 </summary>
    private static Mesh CreateLens()
    {
        const int Segments = 12;
        const float Radius = 0.19f;
        var pen = new MeshPen(47);
        pen.Beam(Vector3.down * 0.12f, Vector3.up * 0.18f, 0.045f, Brass);
        for (int i = 0; i < Segments; i++)
        {
            pen.Push(Vector3.up * 0.36f, Quaternion.Euler(0f, 0f, i * 360f / Segments));
            pen.Box(new Vector3(0f, Radius, 0f), new Vector3(Radius * Mathf.Tan(Mathf.PI / Segments) * 2f + 0.012f, 0.045f, 0.07f), Brass);
            pen.Pop();
        }

        pen.Push(Vector3.up * 0.36f, Quaternion.Euler(90f, 0f, 0f));
        pen.Cylinder(Vector3.down * 0.012f, Radius, Radius, 0.024f, Segments, new Color(0.55f, 0.85f, 0.95f));
        pen.Pop();
        return pen.ToMesh("LauncherLens");
    }

    // ここから下は、Inspector の項目を書き換える処理

    private static void SetValue(Component component, string fieldName, System.Action<SerializedProperty> set)
    {
        var serialized = new SerializedObject(component);
        set(serialized.FindProperty(fieldName));
        serialized.ApplyModifiedPropertiesWithoutUndo();
        // 角度を変えると OnValidate でレールが傾くため、位置を計算する前に反映しておく
        Physics.SyncTransforms();
    }

    private static void SetLines(Component component, string fieldName, params string[] lines)
    {
        SetValue(component, fieldName, property =>
        {
            property.arraySize = lines.Length;
            for (int i = 0; i < lines.Length; i++) property.GetArrayElementAtIndex(i).stringValue = lines[i];
        });
    }
}
