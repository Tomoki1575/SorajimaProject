using System.Collections.Generic;
using UnityEngine;

/// <summary> 島の岩肌・木・岩・水などのメッシュを作る場所。作るだけで、保存や配置はしない </summary>
public static class IslandMeshFactory
{
    private const float FallSpeedRate = 2.5f;       // 滝の水が、川の何倍の速さで流れて見えるか
    private const float EdgeFallStart = IslandShape.CliffWidth + 3f;     // ふちから何m内側で、水が岩に沿って下り始めるか
    private static readonly Color RockLight = new Color(0.66f, 0.60f, 0.56f);
    private static readonly Color RockDark = new Color(0.40f, 0.38f, 0.46f);
    private static readonly Color GrassColor = new Color(0.45f, 0.74f, 0.30f);
    private static readonly Color TrunkColor = new Color(0.45f, 0.31f, 0.22f);

    /// <summary> 本島の下側の、逆三角形にとがった岩のメッシュを返す </summary>
    public static Mesh CreateMainRock()
    {
        const int Segments = 200;
        const float Depth = 125f;

        var rings = new List<Vector3[]>();

        // ① 地面の内側に隠れる輪。ここと②の間の斜面が、地面の切れ目を覆い隠す
        rings.Add(CreateRing(Segments, angle => ToEdgePoint(angle, -IslandShape.CliffWidth, heightOffset: -3f)));
        // ② 島のふちから少し張り出す輪
        rings.Add(CreateRing(Segments, angle =>
        {
            // 細かいノイズで出っ張りを変えて、岩らしくゴツゴツさせる
            float noise = Mathf.PerlinNoise(Mathf.Cos(angle) * 30f + 60f, Mathf.Sin(angle) * 30f + 60f);
            return ToEdgePoint(angle, 1.5f + noise * 3f, heightOffset: -5f - noise * 2f);
        }));

        // ③ 下へ行くほど細くなる輪を重ねる
        const int LayerCount = 9;
        for (int i = 1; i <= LayerCount; i++)
        {
            float t = i / (float)LayerCount;
            rings.Add(CreateRing(Segments, angle =>
            {
                float noise = SampleRockNoise(angle, i * 1.7f);
                float radius = IslandShape.GetEdgeRadius(angle) * Mathf.Pow(1f - t * 0.97f, 0.75f) * (0.9f + noise * 0.22f);
                float y = IslandShape.GroundHeight - 6f - t * Depth - noise * 12f;
                return new Vector3(Mathf.Cos(angle) * radius, y, Mathf.Sin(angle) * radius);
            }));
        }

        return CreateFlatMesh("MainRock", rings, hasTop: false);
    }

    /// <summary> 周りに浮かぶ小島のメッシュを返す。上面は草の色で、原点が上面の中心 </summary>
    public static Mesh CreateIslet(int seed)
    {
        const int Segments = 22;
        var rings = new List<Vector3[]>();
        float[] radii = { 0.55f, 1f, 1.04f, 0.8f, 0.5f, 0.22f, 0.04f };
        float[] heights = { 0.08f, 0f, -0.12f, -0.45f, -0.85f, -1.3f, -1.7f };

        for (int i = 0; i < radii.Length; i++)
        {
            int ringIndex = i;
            rings.Add(CreateRing(Segments, angle =>
            {
                float noise = SampleRockNoise(angle, seed * 3.1f + ringIndex * 0.35f);
                float radius = radii[ringIndex] * (0.75f + noise * 0.5f);
                return new Vector3(Mathf.Cos(angle) * radius, heights[ringIndex], Mathf.Sin(angle) * radius);
            }));
        }

        return CreateFlatMesh("Islet" + seed, rings, hasTop: true);
    }

    /// <summary> 半径が約1mの、角ばった岩のメッシュを返す </summary>
    public static Mesh CreateBoulder(int seed)
    {
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        AddSphere(vertices, triangles, subdivisions: 1);

        for (int i = 0; i < vertices.Count; i++)
        {
            Vector3 v = vertices[i];
            float noise = Mathf.PerlinNoise(v.x * 1.4f + seed * 7.3f + 50f, v.z * 1.4f + v.y * 1.9f + 50f);
            vertices[i] = Vector3.Scale(v, new Vector3(1f, 0.75f, 1f)) * (0.65f + noise * 0.7f);
        }

        return Flatten("Boulder" + seed, vertices, triangles, center => Color.Lerp(RockDark, RockLight, center.y * 0.6f + 0.6f));
    }

    /// <summary> 平原に生える、丸い葉の木のメッシュを返す。原点が根元 </summary>
    public static Mesh CreateRoundTree(int seed)
    {
        var random = new System.Random(seed);
        var builder = new SmoothMeshBuilder();
        builder.AddCone(Vector3.down * 0.5f, 0.32f, 0.2f, 3.4f, TrunkColor, TrunkColor);

        Color dark = new Color(0.20f, 0.52f, 0.25f);
        Color light = new Color(0.52f, 0.80f, 0.30f);
        builder.AddBlob(new Vector3(0f, 4.3f, 0f), 1.9f, seed, dark, light);

        for (int i = 0; i < 4; i++)
        {
            float angle = (i + (float)random.NextDouble() * 0.6f) * Mathf.PI * 0.5f;
            float height = 3.4f + (float)random.NextDouble() * 1.4f;
            float radius = 1.1f + (float)random.NextDouble() * 0.4f;
            builder.AddBlob(new Vector3(Mathf.Cos(angle) * 1.3f, height, Mathf.Sin(angle) * 1.3f), radius, seed + i + 1, dark, light);
        }

        return builder.ToMesh("RoundTree" + seed);
    }

    /// <summary> 山に生える、とがった木のメッシュを返す。原点が根元 </summary>
    public static Mesh CreatePineTree()
    {
        var builder = new SmoothMeshBuilder();
        builder.AddCone(Vector3.down * 0.5f, 0.28f, 0.2f, 2.2f, TrunkColor, TrunkColor);

        Color dark = new Color(0.10f, 0.36f, 0.30f);
        Color light = new Color(0.25f, 0.58f, 0.38f);
        builder.AddCone(new Vector3(0f, 1.2f, 0f), 1.9f, 0.5f, 2.2f, dark, light);
        builder.AddCone(new Vector3(0f, 2.7f, 0f), 1.5f, 0.35f, 2.0f, dark, light);
        builder.AddCone(new Vector3(0f, 4.1f, 0f), 1.1f, 0.02f, 2.4f, dark, light);
        return builder.ToMesh("PineTree");
    }

    /// <summary> 川の水面と、島のふちから落ちる滝がつながったメッシュを返す。getSurfaceHeight は、地面か岩の高さを返す </summary>
    public static Mesh CreateRiver(System.Func<Vector2, float> getSurfaceHeight)
    {
        const float HalfWidth = 14f;        // 土手の中まで広げておく。余った部分は地面に埋まって見えない
        const float PondWaterRadius = 30f;  // 水源の池の水面の半径。池のくぼみ（水辺と土手の幅を足した広さ）より大きくする
        var centers = new List<Vector3>();
        Vector2[] river = IslandShape.River;

        // ① 島の中の川。地面が下がり始める手前まで、水平に並べる
        Vector2 last = river[0];
        Vector2 back = (river[0] - river[1]).normalized;
        // [重要] : 池の奥の端まで並べないと、水面が途中でまっすぐ切れて、底の砂が見えてしまう
        for (float d = PondWaterRadius; d > 0f; d -= 2f) centers.Add(ToWater(river[0] + back * d));
        bool isAtEdge = false;

        for (int i = 0; i < river.Length - 1 && !isAtEdge; i++)
        {
            int steps = Mathf.CeilToInt(Vector2.Distance(river[i], river[i + 1]) / 2f);
            for (int s = 0; s < steps; s++)
            {
                last = Vector2.Lerp(river[i], river[i + 1], s / (float)steps);
                centers.Add(ToWater(last));
                isAtEdge = IslandShape.GetEdgeDistance(last) < EdgeFallStart;
                if (isAtEdge) break;
            }
        }

        // [重要] : 角を丸めないと、曲がり角の内側で水面が折り重なり、模様がちらつく
        centers = SmoothCorners(centers);

        // 水源の池では、丸い池の形に合わせて広げる
        return CreateRibbon("River", centers, i =>
        {
            float distance = Vector3.Distance(centers[i], ToWater(river[0]));
            return Mathf.Max(HalfWidth, Mathf.Sqrt(Mathf.Max(0f, PondWaterRadius * PondWaterRadius - distance * distance)));
        }, getSurfaceHeight);
    }

    /// <summary> 谷の奥の滝から谷底を流れて、島のふちから落ちる小川のメッシュを返す。水面は地面の高さに沿う </summary>
    public static Mesh CreateGorgeStream(System.Func<Vector2, float> getGroundHeight, System.Func<Vector2, float> getSurfaceHeight)
    {
        var centers = new List<Vector3>();
        Vector3 head = IslandShape.Gorge[0];
        var top = new Vector3(IslandShape.MountainCenter.x, 0f, IslandShape.MountainCenter.y);
        Vector3 toTop = Vector3.ProjectOnPlane(top - head, Vector3.up).normalized;

        // ① 崖の上から滝つぼまで。崖の面から少し浮かせて流す
        const float CliffLength = 19f;
        const float GateGap = 0.75f;     // 洞窟の入口の岩の門から、何m手前を水が落ちるか
        for (float d = CliffLength; d > IslandShape.GetCaveGateDistance(IslandShape.CaveGateHeight); d -= 0.8f)
        {
            Vector3 point = head + toTop * d;
            // 滝の幅の中で一番高い所に合わせる。中心だけに合わせると、岩の凸凹で水が途切れて見える
            Vector3 side = Vector3.Cross(Vector3.up, toTop) * 2.2f;
            float left = getGroundHeight(new Vector2(point.x - side.x, point.z - side.z));
            float middle = getGroundHeight(new Vector2(point.x, point.z));
            float right = getGroundHeight(new Vector2(point.x + side.x, point.z + side.z));
            point.y = Mathf.Max(left, middle, right) + 0.3f;
            centers.Add(point);
        }

        // 入口の岩の門の上から、水面まで。門の表に沿って、洞窟の入口を隠すカーテンのように落とす
        const int CurtainCount = 14;
        for (int i = 0; i <= CurtainCount; i++)
        {
            float up = Mathf.Lerp(IslandShape.CaveGateHeight, 0f, i / (float)CurtainCount);
            Vector3 point = head + toTop * (IslandShape.GetCaveGateDistance(up) - GateGap);
            point.y = IslandShape.CavePath[0].y + up - 0.35f * (1f - up / IslandShape.CaveGateHeight);
            centers.Add(point);
        }

        // 滝が落ちた所から滝つぼまで。地面のすぐ上を流して、小川とつなげる
        for (float d = IslandShape.CaveMouthDistance - 0.6f; d > 0.8f; d -= 0.7f)
        {
            Vector3 point = head + toTop * d;
            point.y = Mathf.Max(getGroundHeight(new Vector2(point.x, point.z)), IslandShape.CavePath[0].y) + 0.12f;
            centers.Add(point);
        }

        int streamStart = centers.Count;

        // ② 谷底の小川
        foreach (Vector3 point in IslandShape.Gorge)
        {
            centers.Add(point + Vector3.down * 0.35f);
            if (IslandShape.GetEdgeDistance(new Vector2(point.x, point.z)) < EdgeFallStart) break;
        }

        return CreateRibbon("GorgeStream", centers, i => i < streamStart ? 2.2f : 2f, getSurfaceHeight);
    }

    /// <summary> 中腹の池の水面のメッシュを返す。ふちは地面に埋まって見えない </summary>
    public static Mesh CreateLake()
    {
        const int Segments = 32;
        var vertices = new List<Vector3> { Vector3.zero };
        var triangles = new List<int>();
        for (int i = 0; i < Segments; i++)
        {
            float angle = i * Mathf.PI * 2f / Segments;
            vertices.Add(new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (IslandShape.LakeRadius + 2f));
            triangles.AddRange(new[] { 0, (i + 1) % Segments + 1, i + 1 });
        }

        Mesh mesh = ToSimpleMesh("Lake", vertices, triangles);
        SetWaterUv(mesh);
        return mesh;
    }

    /// <summary> 池や噴水のメッシュに、ToonWater が使う uv が入る。平らな面はたまった水、立っている面は下へ流れる水になる </summary>
    public static void SetWaterUv(Mesh mesh)
    {
        Vector3[] vertices = mesh.vertices;
        Vector3[] normals = mesh.normals;
        var uvs = new List<Vector3>();
        for (int i = 0; i < vertices.Length; i++)
        {
            Vector3 v = vertices[i];
            bool isFlat = Mathf.Abs(normals[i].y) > 0.7f;
            uvs.Add(isFlat ? new Vector3(v.x, v.z, 0f) : new Vector3(v.x + v.z, -v.y / FallSpeedRate, 1f));
        }

        mesh.SetUVs(0, uvs);
    }

    /// <summary> 吊り橋の歩ける面だけのメッシュを返す。床板のすき間で足が引っかからないよう、当たり判定に使う </summary>
    public static Mesh CreateBridgeCollider(string name, List<Vector3> centers, float halfWidth) => CreateRibbon(name, centers, _ => halfWidth);

    /// <summary> 道をまたぐ岩のアーチのメッシュを返す。原点が道の中心で、道は z 方向に通る </summary>
    public static Mesh CreateArch()
    {
        const int Segments = 9;
        const int ArcCount = 13;
        var rings = new List<Vector3[]>();

        // [重要] : 左の足 → 頂上 → 右の足 の順に並べる。逆にすると面の表裏が入れ替わり、外側が透けて内側が見えてしまう
        // 足は内側へ曲げながら長く下ろす。短いと、谷側の足が崖から浮いて見える
        rings.Add(CreateArchRing(Segments, new Vector3(-1.5f, -17f, 0f), Vector3.left, 2.2f, 0f));
        rings.Add(CreateArchRing(Segments, new Vector3(-4.6f, -9f, 0f), Vector3.left, 2.6f, 1f));

        for (int i = 0; i < ArcCount; i++)
        {
            float arc = Mathf.Lerp(Mathf.PI + 0.2f, -0.2f, i / (ArcCount - 1f));
            var outward = new Vector3(Mathf.Cos(arc), Mathf.Sin(arc), 0f);
            var center = new Vector3(outward.x * 6.2f, outward.y * 6.8f, 0f);
            float thickness = Mathf.Lerp(2.4f, 1.3f, Mathf.Sin(Mathf.Clamp(arc, 0f, Mathf.PI)));
            rings.Add(CreateArchRing(Segments, center, outward, thickness, i + 2f));
        }

        rings.Add(CreateArchRing(Segments, new Vector3(4.6f, -9f, 0f), Vector3.right, 2.6f, ArcCount + 2f));
        rings.Add(CreateArchRing(Segments, new Vector3(1.5f, -17f, 0f), Vector3.right, 2.2f, ArcCount + 3f));

        return CreateFlatMesh("Arch", rings, hasTop: false);
    }

    private static Vector3[] CreateArchRing(int segments, Vector3 center, Vector3 outward, float thickness, float noiseOffset)
    {
        return CreateRing(segments, angle =>
        {
            float noise = 0.8f + SampleRockNoise(angle, noiseOffset * 0.9f) * 0.5f;
            return center + (outward * Mathf.Cos(angle) + Vector3.forward * Mathf.Sin(angle) * 1.2f) * thickness * noise;
        });
    }

    /// <summary> 上に乗れる、平たい浮き石のメッシュを返す。原点が上面の中心で、半径は約1m </summary>
    public static Mesh CreateFloatingStone()
    {
        var rings = new List<Vector3[]>();
        float[] radii = { 0.9f, 1f, 0.75f, 0.1f };
        float[] heights = { 0f, -0.15f, -0.5f, -1f };
        for (int i = 0; i < radii.Length; i++)
        {
            int index = i;
            rings.Add(CreateRing(9, angle => new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radii[index] * (0.9f + SampleRockNoise(angle, 3f) * 0.2f) + Vector3.up * heights[index]));
        }

        return CreateFlatMesh("FloatingStone", rings, hasTop: true);
    }

    /// <summary> 煙の粒に使う、直径 1m の丸いメッシュを返す </summary>
    public static Mesh CreateSmokePuff()
    {
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        AddSphere(vertices, triangles, subdivisions: 1);
        Mesh mesh = ToSimpleMesh("SmokePuff", vertices.ConvertAll(v => v * 0.5f), triangles);
        // 粒子は Color32 の色しか正しく読めない。Color で渡すと、紺色になってしまう
        mesh.SetColors(vertices.ConvertAll(_ => new Color32(255, 255, 255, 255)));
        return mesh;
    }

    /// <summary> 上を向いた、一辺 1m の板のメッシュを返す。原点が中心 </summary>
    public static Mesh CreateGroundQuad()
    {
        var mesh = new Mesh { name = "GroundQuad" };
        mesh.vertices = new[] { new Vector3(-0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, -0.5f) };
        mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) };
        mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary> グライダーの布のメッシュを返す。原点が布の中央で、x が横幅、z が前後。横幅は約3.4m </summary>
    public static Mesh CreateGliderCloth()
    {
        const int StripCount = 8;           // 横に並ぶ、しま模様の数
        const float HalfWidth = 1.7f;
        const float Thickness = 0.02f;      // 裏の面を少し下げる幅。同じ高さだと、表と裏がちらつく

        var cream = new Color(0.97f, 0.93f, 0.82f);
        var red = new Color(0.93f, 0.38f, 0.27f);
        var vertices = new List<Vector3>();
        var triangles = new List<int>();

        // 1列に「前・中央・後ろ」の3点を、表と裏の2枚分作る
        for (int side = 0; side < 2; side++)
        {
            for (int i = 0; i <= StripCount; i++)
            {
                float x = Mathf.Lerp(-1f, 1f, i / (float)StripCount);
                // 両端ほど下がり、後ろへ流れる形にする
                float y = -0.5f * x * x - side * Thickness;
                float back = -0.55f * x * x;
                // しまの境目ごとに、後ろのふちを出し入れして、布らしくする
                float wave = i % 2 == 0 ? 0f : 0.14f;
                vertices.Add(new Vector3(x * HalfWidth, y - 0.06f, 0.62f + back));
                vertices.Add(new Vector3(x * HalfWidth, y + 0.08f, 0.15f + back * 0.9f));
                vertices.Add(new Vector3(x * HalfWidth, y - 0.08f, -0.62f + back * 0.6f + wave));
            }
        }

        const int BackOffset = (StripCount + 1) * 3;
        for (int i = 0; i < StripCount; i++)
        {
            for (int row = 0; row < 2; row++)
            {
                int a = i * 3 + row;            // 左前
                int b = a + 3;                  // 右前
                int c = a + 1;                  // 左後ろ
                int d = b + 1;                  // 右後ろ
                triangles.AddRange(new[] { a, b, c, b, d, c });
                // 裏の面は、順番を逆にして下に向ける
                triangles.AddRange(new[] { a + BackOffset, c + BackOffset, b + BackOffset, b + BackOffset, c + BackOffset, d + BackOffset });
            }
        }

        return Flatten("GliderCloth", vertices, triangles, center =>
        {
            int strip = Mathf.FloorToInt((center.x / HalfWidth + 1f) / 2f * StripCount);
            return strip % 2 == 0 ? red : cream;
        });
    }

    /// <summary> 森の足元に生える、低い茂みのメッシュを返す </summary>
    public static Mesh CreateBush()
    {
        var builder = new SmoothMeshBuilder();
        Color dark = new Color(0.13f, 0.40f, 0.22f);
        Color light = new Color(0.40f, 0.68f, 0.28f);
        builder.AddBlob(new Vector3(0f, 0.3f, 0f), 0.7f, 11, dark, light);
        builder.AddBlob(new Vector3(0.6f, 0.2f, 0.15f), 0.5f, 12, dark, light);
        builder.AddBlob(new Vector3(-0.45f, 0.2f, 0.35f), 0.5f, 13, dark, light);
        return builder.ToMesh("Bush");
    }

    /// <summary> 折れ線の角を丸めた点の並びを返す。点の数と両端の位置は変わらない </summary>
    private static List<Vector3> SmoothCorners(List<Vector3> points)
    {
        const int Range = 5;        // 前後の何点と平均を取るか。大きいほどゆるやかに曲がる
        var smoothed = new List<Vector3>();
        for (int i = 0; i < points.Count; i++)
        {
            // 両端に近い所は、平均を取る範囲を狭めて、端の位置と向きを保つ
            int range = Mathf.Min(Range, i, points.Count - 1 - i);
            Vector3 sum = Vector3.zero;
            for (int offset = -range; offset <= range; offset++) sum += points[i + offset];
            smoothed.Add(sum / (range * 2 + 1));
        }

        return smoothed;
    }

    /// <summary>
    /// 流れの最後の点から、島のふちの岩に沿って下り、雲海の下まで落ちる水を足す。<br/>
    /// 水平なまま島の外へ出すと、先に下がり始める地面との間にすき間ができて、水が浮いて見える
    /// </summary>
    private static void AddEdgeFall(List<Vector3> vertices, List<Vector3> uvs, List<int> triangles, Vector3 start, Vector3 flow, float halfWidth, float startAlong,
        System.Func<Vector2, float> getSurfaceHeight)
    {
        const int Columns = 24;         // 横に何列に分けるか。細かいほど、でこぼこした岩のふちに沿う
        const int SlopeRows = 24;       // 岩に沿って下る部分の行の数
        const int FallRows = 16;        // 空中を落ちる部分の行の数
        const float LipThickness = 0.35f;   // ふちでの水の厚み（m）

        Vector3 side = Vector3.Cross(Vector3.up, flow);
        float GetSurface(float lateral, float along)
        {
            Vector3 p = start + side * lateral + flow * along;
            return getSurfaceHeight(new Vector2(p.x, p.z));
        }

        // ① 列ごとに、岩が途切れる所（ふち）までの距離を調べる
        float GetLip(float lateral)
        {
            const float Step = 0.2f;
            const float MaxLength = 40f;
            float previous = GetSurface(lateral, 0f);
            float lip = 0f;
            while (lip < MaxLength)
            {
                float next = GetSurface(lateral, lip + Step);
                // 張り出した岩の下にある、別の岩まで下りないようにする
                if (next < previous - 2f) break;

                previous = next;
                lip += Step;
            }

            return lip;
        }

        // ② 行ごとの水面の高さ。川の真ん中の地面に合わせて下げる。先に高い岩があれば、水はそれを越える高さまでたまる
        var levels = new float[SlopeRows + 1];
        float firstThickness = start.y - GetSurface(0f, 0f);
        float highest = float.NegativeInfinity;
        float centerLip = GetLip(0f);
        for (int row = SlopeRows; row >= 0; row--)
        {
            float t = row / (float)SlopeRows;
            for (int i = -2; i <= 2; i++) highest = Mathf.Max(highest, GetSurface(halfWidth * 0.16f * i, centerLip * t));
            levels[row] = row == 0 ? start.y : Mathf.Min(start.y, highest + Mathf.Lerp(firstThickness, LipThickness, Mathf.SmoothStep(0f, 1f, t * 1.6f)));
        }

        // ③ 左右の幅。両側の地面が水面より高くなる所まで広げて、岸に水の端を埋める
        float GetSideWidth(float direction, int row)
        {
            const float Step = 0.25f;
            for (float width = halfWidth * 0.3f; width < halfWidth; width += Step)
            {
                float surface = GetSurface(width * direction, GetLip(width * direction) * row / SlopeRows);
                if (surface > levels[row] + 0.15f) return width;
            }

            return halfWidth;
        }

        var left = new float[SlopeRows + 1];
        var right = new float[SlopeRows + 1];
        for (int row = 0; row <= SlopeRows; row++)
        {
            // 最初の行は、上流の水面とすき間なくつなぐ
            left[row] = row == 0 ? halfWidth : GetSideWidth(-1f, row);
            right[row] = row == 0 ? halfWidth : GetSideWidth(1f, row);
        }

        // ④ 列ごとに、上流から順に点を並べる
        int first = vertices.Count;
        const int Rows = SlopeRows + FallRows + 1;
        for (int column = 0; column <= Columns; column++)
        {
            float rate = column / (float)Columns;
            var line = new List<Vector3>();
            float columnHighest = float.NegativeInfinity;
            for (int row = SlopeRows; row >= 0; row--)
            {
                float t = row / (float)SlopeRows;
                float lateral = Mathf.Lerp(-left[row], right[row], rate);
                float along = GetLip(lateral) * t;
                float surface = GetSurface(lateral, along);
                columnHighest = Mathf.Max(columnHighest, surface);

                float height = Mathf.Min(levels[row], columnHighest + Mathf.Lerp(firstThickness, LipThickness, t * 1.6f));
                // 両端は岩の中へ埋めて、水の板の切れ目が見えないようにする
                if (row > 0 && (column == 0 || column == Columns)) height = Mathf.Min(height, surface - 0.15f);
                Vector3 point = start + side * lateral + flow * along;
                line.Insert(0, new Vector3(point.x, height, point.z));
            }

            // ふちから先は、それまでの傾きのまま飛び出して、放物線を描いて落ちる
            Vector3 lip = line[SlopeRows];
            Vector3 slope = lip - line[SlopeRows - 2];
            float drop = Mathf.Clamp(-slope.y / Mathf.Max(0.1f, Vector3.ProjectOnPlane(slope, Vector3.up).magnitude), 0f, 1.5f);
            for (int i = 1; i <= FallRows; i++)
            {
                float forward = Mathf.Sqrt(i) * 1.1f;
                line.Add(lip + flow * forward + Vector3.down * (Mathf.Min(forward, 2f) * drop + i * i * 0.7f));
            }

            float distance = startAlong;
            for (int row = 0; row < Rows; row++)
            {
                if (row > 0) distance += GetFlowLength(line[row - 1], line[row]);
                vertices.Add(line[row]);
                uvs.Add(new Vector3(Vector3.Dot(line[row] - start, side), distance, 1f));
                if (row == 0 || column == 0) continue;

                int n = first + column * Rows + row;
                triangles.AddRange(new[] { n - Rows - 1, n - Rows, n - 1, n - 1, n - Rows, n });
            }
        }
    }

    /// <summary> 水の模様を流すための長さを返す。急な所ほど短く数えると、模様が縦に伸びて、速く落ちて見える </summary>
    private static float GetFlowLength(Vector3 from, Vector3 to)
    {
        Vector3 step = to - from;
        return step.magnitude / Mathf.Lerp(1f, FallSpeedRate, Mathf.Abs(step.normalized.y));
    }

    /// <summary>
    /// 点の並びに沿った、帯のようなメッシュを返す。getHalfWidth は、点の番号から幅の半分を返す。<br/>
    /// getSurfaceHeight を渡すと、最後の点の先に、島のふちから落ちる滝がつながる
    /// </summary>
    private static Mesh CreateRibbon(string name, List<Vector3> centers, System.Func<int, float> getHalfWidth, System.Func<Vector2, float> getSurfaceHeight = null)
    {
        var vertices = new List<Vector3>();
        var uvs = new List<Vector3>();
        var triangles = new List<int>();
        float along = 0f;       // 流れに沿って進んだ距離。水の模様を流すために使う
        for (int i = 0; i < centers.Count; i++)
        {
            if (i > 0) along += GetFlowLength(centers[i - 1], centers[i]);

            Vector3 direction = centers[Mathf.Min(i + 1, centers.Count - 1)] - centers[Mathf.Max(i - 1, 0)];
            direction.y = 0f;
            Vector3 side = Vector3.Cross(Vector3.up, direction.normalized);

            float width = getHalfWidth(i);
            vertices.Add(centers[i] - side * width);
            vertices.Add(centers[i] + side * width);
            uvs.Add(new Vector3(-width, along, 1f));
            uvs.Add(new Vector3(width, along, 1f));
            if (i == 0) continue;

            int n = i * 2;
            triangles.AddRange(new[] { n - 2, n, n - 1, n - 1, n, n + 1 });
        }

        if (getSurfaceHeight != null)
        {
            int last = centers.Count - 1;
            Vector3 flow = Vector3.ProjectOnPlane(centers[last] - centers[last - 1], Vector3.up).normalized;
            AddEdgeFall(vertices, uvs, triangles, centers[last], flow, getHalfWidth(last), along, getSurfaceHeight);
        }

        Mesh mesh = ToSimpleMesh(name, vertices, triangles);
        mesh.SetUVs(0, uvs);
        return mesh;
    }

    private static Mesh ToSimpleMesh(string name, List<Vector3> vertices, List<int> triangles)
    {
        var mesh = new Mesh { name = name };
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary> 雲海に使う、細かいマス目の板のメッシュを返す </summary>
    public static Mesh CreateCloudSea()
    {
        const int Cells = 180;
        const float CellSize = 25f;
        var vertices = new List<Vector3>();
        var triangles = new List<int>();

        for (int z = 0; z <= Cells; z++)
        {
            for (int x = 0; x <= Cells; x++)
            {
                vertices.Add(new Vector3((x - Cells / 2) * CellSize, 0f, (z - Cells / 2) * CellSize));
                if (x == Cells || z == Cells) continue;

                int n = z * (Cells + 1) + x;
                triangles.AddRange(new[] { n, n + Cells + 1, n + 1, n + 1, n + Cells + 1, n + Cells + 2 });
            }
        }

        var mesh = new Mesh { name = "CloudSea" };
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        // 高さはシェーダーで変わるため、起伏の分まで見える範囲を広げる。これをしないと視界の端で急に消える
        mesh.bounds = new Bounds(Vector3.zero, new Vector3(Cells * CellSize, 200f, Cells * CellSize));
        return mesh;
    }

    private static Vector3 ToWater(Vector2 p) => new Vector3(p.x, IslandShape.WaterHeight, p.y);

    private static Vector3 ToEdgePoint(float angle, float outward, float heightOffset)
    {
        float edge = IslandShape.GetEdgeRadius(angle);
        var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        // 高さは、崖で下がり始める直前の地面に合わせる
        float height = IslandShape.GetHeight(direction * (edge - IslandShape.CliffWidth)) + heightOffset;
        Vector2 p = direction * (edge + outward);
        return new Vector3(p.x, height, p.y);
    }

    private static float SampleRockNoise(float angle, float offset)
    {
        float x = Mathf.Cos(angle) * 4f + 20f;
        float y = Mathf.Sin(angle) * 4f + 20f;
        return Mathf.PerlinNoise(x + offset, y + offset * 0.7f);
    }

    private static Vector3[] CreateRing(int segments, System.Func<float, Vector3> getPoint)
    {
        var ring = new Vector3[segments];
        for (int i = 0; i < segments; i++) ring[i] = getPoint(i * Mathf.PI * 2f / segments);
        return ring;
    }

    /// <summary> 上から順に並んだ輪の間を面でつないだ、角ばった見た目のメッシュを返す </summary>
    private static Mesh CreateFlatMesh(string name, List<Vector3[]> rings, bool hasTop)
    {
        int segments = rings[0].Length;
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        foreach (Vector3[] ring in rings) vertices.AddRange(ring);

        for (int r = 0; r < rings.Count - 1; r++)
        {
            for (int s = 0; s < segments; s++)
            {
                int a = r * segments + s;
                int b = r * segments + (s + 1) % segments;
                triangles.AddRange(new[] { a, b, a + segments, b, b + segments, a + segments });
            }
        }

        if (hasTop)
        {
            int center = vertices.Count;
            vertices.Add(new Vector3(0f, rings[0][0].y * 1.2f, 0f));
            for (int s = 0; s < segments; s++) triangles.AddRange(new[] { center, (s + 1) % segments, s });
        }

        float top = rings[0][0].y;
        float bottom = rings[rings.Count - 1][0].y;
        return Flatten(name, vertices, triangles, center =>
        {
            if (hasTop && center.y > -0.02f) return GrassColor;

            // 高さごとに色を少し変えて、地層のしま模様を付ける
            float depth = Mathf.InverseLerp(bottom, top, center.y);
            float stripe = Mathf.PerlinNoise(0.5f, center.y * (hasTop ? 6f : 0.13f) + 100f);
            return Color.Lerp(RockDark, RockLight, depth * 0.6f + stripe * 0.5f);
        });
    }

    /// <summary> 三角形ごとに頂点を分けて、面がカクカクして見えるメッシュを返す </summary>
    private static Mesh Flatten(string name, List<Vector3> source, List<int> triangles, System.Func<Vector3, Color> getColor)
    {
        var vertices = new List<Vector3>();
        var colors = new List<Color>();
        var indices = new List<int>();

        for (int i = 0; i < triangles.Count; i += 3)
        {
            Vector3 a = source[triangles[i]];
            Vector3 b = source[triangles[i + 1]];
            Vector3 c = source[triangles[i + 2]];
            Color color = getColor((a + b + c) / 3f);

            foreach (Vector3 v in new[] { a, b, c })
            {
                indices.Add(vertices.Count);
                vertices.Add(v);
                colors.Add(color);
            }
        }

        var mesh = new Mesh { name = name };
        mesh.SetVertices(vertices);
        mesh.SetColors(ToLinear(colors));
        mesh.SetTriangles(indices, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>
    /// 見た目通りの色を、シェーダーの計算用の色に直して返す。<br/>
    /// マテリアルの色は Unity が自動で直すが、頂点カラーは直されず、そのままだと白っぽく見えるため。
    /// </summary>
    private static List<Color> ToLinear(List<Color> colors) => colors.ConvertAll(color => color.linear);

    /// <summary> 半径1の球を、正20面体を細かく分けて作り、リストの後ろに足す </summary>
    private static void AddSphere(List<Vector3> vertices, List<int> triangles, int subdivisions)
    {
        float g = (1f + Mathf.Sqrt(5f)) / 2f;
        var points = new List<Vector3>
        {
            new Vector3(-1, g, 0), new Vector3(1, g, 0), new Vector3(-1, -g, 0), new Vector3(1, -g, 0),
            new Vector3(0, -1, g), new Vector3(0, 1, g), new Vector3(0, -1, -g), new Vector3(0, 1, -g),
            new Vector3(g, 0, -1), new Vector3(g, 0, 1), new Vector3(-g, 0, -1), new Vector3(-g, 0, 1),
        };
        var faces = new List<int>
        {
            0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
            3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
        };

        for (int level = 0; level < subdivisions; level++)
        {
            var next = new List<int>();
            var middles = new Dictionary<(int, int), int>();

            // 隣の三角形と頂点を共有するため、同じ辺の中点は1回しか作らない
            int GetMiddle(int a, int b)
            {
                var key = a < b ? (a, b) : (b, a);
                if (middles.TryGetValue(key, out int index)) return index;

                points.Add((points[a].normalized + points[b].normalized) * 0.5f);
                return middles[key] = points.Count - 1;
            }

            for (int i = 0; i < faces.Count; i += 3)
            {
                int a = faces[i], b = faces[i + 1], c = faces[i + 2];
                int ab = GetMiddle(a, b), bc = GetMiddle(b, c), ca = GetMiddle(c, a);
                next.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
            }

            faces = next;
        }

        int start = vertices.Count;
        foreach (Vector3 p in points) vertices.Add(p.normalized);
        foreach (int f in faces) triangles.Add(start + f);
    }

    /// <summary> なめらかな見た目の部品を足していき、最後に1つのメッシュにまとめる </summary>
    private class SmoothMeshBuilder
    {
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector3> normals = new List<Vector3>();
        private readonly List<Color> colors = new List<Color>();
        private readonly List<int> triangles = new List<int>();

        /// <summary> 少しいびつな球を足す。下が bottomColor、上が topColor になる </summary>
        public void AddBlob(Vector3 center, float radius, int seed, Color bottomColor, Color topColor)
        {
            var points = new List<Vector3>();
            AddSphereAt(points);

            foreach (Vector3 p in points)
            {
                float noise = Mathf.PerlinNoise(p.x * 2f + seed * 3.7f + 50f, p.y * 2f + p.z * 1.3f + 50f);
                vertices.Add(center + p * radius * (0.85f + noise * 0.3f));
                normals.Add(p);
                colors.Add(Color.Lerp(bottomColor, topColor, p.y * 0.5f + 0.5f));
            }
        }

        private void AddSphereAt(List<Vector3> points)
        {
            var faces = new List<int>();
            AddSphere(points, faces, subdivisions: 2);
            foreach (int f in faces) triangles.Add(vertices.Count + f);
        }

        /// <summary> 円すい台を足す。topRadius をほぼ 0 にすると、先のとがった形になる </summary>
        public void AddCone(Vector3 bottom, float bottomRadius, float topRadius, float height, Color bottomColor, Color topColor)
        {
            const int Segments = 12;
            int start = vertices.Count;

            for (int i = 0; i < Segments; i++)
            {
                float angle = i * Mathf.PI * 2f / Segments;
                var direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                Vector3 normal = (direction * height + Vector3.up * (bottomRadius - topRadius)).normalized;

                vertices.Add(bottom + direction * bottomRadius);
                vertices.Add(bottom + direction * topRadius + Vector3.up * height);
                normals.Add(normal);
                normals.Add(normal);
                colors.Add(bottomColor);
                colors.Add(topColor);

                int a = start + i * 2;
                int b = start + (i + 1) % Segments * 2;
                triangles.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 });
            }

            // 底のふた。見上げた時に中が透けて見えるのを防ぐ
            int center = vertices.Count;
            vertices.Add(bottom);
            normals.Add(Vector3.down);
            colors.Add(bottomColor);
            for (int i = 0; i < Segments; i++) triangles.AddRange(new[] { center, start + i * 2, start + (i + 1) % Segments * 2 });
        }

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(ToLinear(colors));
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
