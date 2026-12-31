using UnityEngine;

/// <summary> 家1軒の形と色 </summary>
public struct HouseStyle
{
    public float Width, Depth;      // 正面の幅と奥行き（m）
    public int Floors;
    public bool IsRidgeAcross;      // true なら、屋根の低い側が正面を向く。false なら、三角の壁が正面を向く
    public bool HasStoneFloor;      // 1階を石積みにするか
    public Color Wall, Roof, Shutter;
}

/// <summary>
/// 町の家・時計塔・風車・山小屋と、小物のメッシュを作る計算だけを集めた場所。<br/>
/// どれも +z が正面で、原点が足元の中心。置く場所は IslandTownBuilder が決める。
/// </summary>
public static class BuildingMeshFactory
{
    // 中に入れるようにした時、カメラが天井に当たりにくい高さにしてある
    private const float FloorHeight = 3.1f;
    private const float BaseHeight = 0.45f;     // 石の土台の高さ
    private const float BaseDepth = 2.5f;       // 坂に建てても浮かないように、土台を地面の下へ伸ばす長さ
    private const float RoofSlope = 1.05f;      // 屋根の急さ。横へ1m進むごとに何m上がるか
    private const float Overhang = 0.55f;       // 屋根が壁より外へ出る長さ

    private static readonly Color Stone = new Color(0.62f, 0.60f, 0.58f);
    private static readonly Color DarkStone = new Color(0.48f, 0.47f, 0.49f);
    private static readonly Color Timber = new Color(0.40f, 0.26f, 0.17f);
    private static readonly Color Wood = new Color(0.62f, 0.43f, 0.28f);
    private static readonly Color LightWood = new Color(0.76f, 0.57f, 0.37f);
    private static readonly Color Plaster = new Color(0.95f, 0.91f, 0.82f);
    private static readonly Color Iron = new Color(0.22f, 0.22f, 0.27f);
    private static readonly Color Leaf = new Color(0.36f, 0.62f, 0.26f);
    private static readonly Color[] Flowers = { new Color(0.95f, 0.45f, 0.50f), new Color(0.98f, 0.82f, 0.35f), new Color(0.97f, 0.95f, 0.95f), new Color(0.70f, 0.52f, 0.90f) };

    /// <summary> 木組みの家を足す。2階より上は、中世の町のように少し外へ張り出す </summary>
    public static void AddHouse(MeshPen pen, HouseStyle style)
    {
        const float Jetty = 0.28f;      // 階が上がるごとに張り出す長さ

        AddStoneBlock(pen, style.Width + 0.24f, style.Depth + 0.24f, -BaseDepth, BaseHeight);

        float width = style.Width;
        float depth = style.Depth;
        for (int floor = 0; floor < style.Floors; floor++)
        {
            float y = BaseHeight + floor * FloorHeight;
            if (floor > 0)
            {
                width += Jetty * 2f;
                depth += Jetty * 2f;
                pen.Box(new Vector3(0f, y, 0f), new Vector3(width + 0.14f, 0.26f, depth + 0.14f), Timber);
            }

            bool isStone = floor == 0 && style.HasStoneFloor;
            pen.Box(new Vector3(0f, y + FloorHeight / 2f, 0f), new Vector3(width, FloorHeight, depth), isStone ? Stone : style.Wall);
            for (int side = 0; side < 4; side++)
            {
                bool isWide = side % 2 == 0;
                pen.Push(Vector3.up * y, side * 90f);
                pen.Push(Vector3.forward * ((isWide ? depth : width) / 2f));
                AddWall(pen, isWide ? width : depth, floor, isFront: side == 0, isStone, style.Shutter);
                pen.Pop();
                pen.Pop();
            }
        }

        float top = BaseHeight + style.Floors * FloorHeight;
        pen.Push(Vector3.up * top, style.IsRidgeAcross ? 90f : 0f);
        float span = style.IsRidgeAcross ? depth : width;
        float length = style.IsRidgeAcross ? width : depth;
        AddGableRoof(pen, span, length, style.Roof, style.Wall);
        AddChimney(pen, new Vector3(span * 0.24f, 0f, -length * 0.26f), span * 0.5f * RoofSlope + 0.55f);
        pen.Pop();
    }

    /// <summary> AddHouse の家の、煙突の口の位置を返す。煙を出す場所に使う </summary>
    public static Vector3 GetChimneyTop(HouseStyle style)
    {
        float extra = (style.Floors - 1) * 0.56f;
        float span = (style.IsRidgeAcross ? style.Depth : style.Width) + extra;
        float length = (style.IsRidgeAcross ? style.Width : style.Depth) + extra;
        var local = new Vector3(span * 0.24f, BaseHeight + style.Floors * FloorHeight + span * 0.5f * RoofSlope + 0.75f, -length * 0.26f);
        return Quaternion.Euler(0f, style.IsRidgeAcross ? 90f : 0f, 0f) * local;
    }

    /// <summary> 家の当たり判定に使う、壁と屋根だけの簡単な形を足す </summary>
    public static void AddHouseCollider(MeshPen pen, HouseStyle style)
    {
        float extra = (style.Floors - 1) * 0.56f;
        float width = style.Width + extra;
        float depth = style.Depth + extra;
        float top = BaseHeight + style.Floors * FloorHeight;

        pen.Box(new Vector3(0f, (BaseHeight + FloorHeight - BaseDepth) / 2f, 0f), new Vector3(style.Width + 0.24f, BaseHeight + FloorHeight + BaseDepth, style.Depth + 0.24f), Color.white);
        if (style.Floors > 1)
        {
            float bottom = BaseHeight + FloorHeight;
            pen.Box(new Vector3(0f, (bottom + top) / 2f, 0f), new Vector3(width, top - bottom, depth), Color.white);
        }

        float span = (style.IsRidgeAcross ? depth : width) / 2f + Overhang;
        float length = (style.IsRidgeAcross ? width : depth) / 2f + Overhang;
        pen.Push(Vector3.up * top, style.IsRidgeAcross ? 90f : 0f);
        pen.Prism(new[] { new Vector2(-span, -Overhang * RoofSlope), new Vector2(span, -Overhang * RoofSlope), new Vector2(0f, (span - Overhang) * RoofSlope + 0.15f) }, -length, length, Color.white);
        pen.Pop();
    }

    /// <summary> 石積みの四角い土台を足す。ところどころに、色の違う石を出っ張らせる </summary>
    private static void AddStoneBlock(MeshPen pen, float width, float depth, float bottom, float top)
    {
        pen.Box(new Vector3(0f, (bottom + top) / 2f, 0f), new Vector3(width, top - bottom, depth), Stone);
        for (int side = 0; side < 4; side++)
        {
            float length = side % 2 == 0 ? width : depth;
            pen.Push(Vector3.zero, side * 90f);
            AddStoneSpots(pen, length, (side % 2 == 0 ? depth : width) / 2f, 0f, top, 0.7f);
            pen.Pop();
        }
    }

    private static void AddStoneSpots(MeshPen pen, float length, float z, float bottom, float top, float density)
    {
        int count = Mathf.RoundToInt(length * (top - bottom) * density * 2f);
        for (int i = 0; i < count; i++)
        {
            var size = new Vector3(pen.Range(0.35f, 0.7f), pen.Range(0.18f, 0.3f), 0.08f);
            var center = new Vector3(pen.Range(-length / 2f + 0.4f, length / 2f - 0.4f), pen.Range(bottom + 0.12f, top - 0.14f), z);
            pen.Box(center, size, pen.Vary(pen.Range(0f, 1f) < 0.5f ? DarkStone : Stone, 0.12f));
        }
    }

    /// <summary> 壁1面分の柱・窓・ドアを足す。壁の下の真ん中が原点で、+z が外側 </summary>
    private static void AddWall(MeshPen pen, float width, int floor, bool isFront, bool isStone, Color shutter)
    {
        const float PostWidth = 0.2f;
        int bays = Mathf.Max(2, Mathf.RoundToInt(width / 1.75f));       // 柱と柱の間の数
        float bay = width / bays;
        int doorBay = isFront && floor == 0 ? bays / 2 : -1;

        if (isStone) AddStoneSpots(pen, width, 0f, 0f, FloorHeight, 0.8f);

        else
        {
            for (int i = 0; i <= bays; i++) pen.Box(new Vector3(-width / 2f + i * bay, FloorHeight / 2f, 0f), new Vector3(PostWidth, FloorHeight, 0.14f), Timber);
            pen.Box(new Vector3(0f, FloorHeight - 0.1f, 0f), new Vector3(width, 0.2f, 0.13f), Timber);
            pen.Box(new Vector3(0f, 0.08f, 0f), new Vector3(width, 0.16f, 0.13f), Timber);
        }

        for (int i = 0; i < bays; i++)
        {
            float x = -width / 2f + (i + 0.5f) * bay;
            if (i == doorBay)
            {
                AddDoor(pen, x, shutter);
                continue;
            }

            bool hasWindow = bays <= 3 ? i != 1 || isFront : i % 2 == (isFront ? 0 : 1);
            // 柱の間が4つの正面は、両端を窓にする。1つおきだと、窓が片側に寄って見える
            if (isFront && bays == 4) hasWindow = i == 0 || i == 3;
            if (hasWindow)
            {
                AddWindow(pen, new Vector3(x, 1.65f, 0f), hasShutter: bay > 1.6f, hasFlowers: isFront || floor > 0, shutter);
                continue;
            }

            // 窓のない所は、斜めの柱を交差させる
            if (isStone) continue;
            float sign = i % 2 == 0 ? 1f : -1f;
            pen.Beam(new Vector3(x - bay * 0.45f * sign, 0.15f, 0f), new Vector3(x + bay * 0.45f * sign, FloorHeight - 0.2f, 0f), 0.15f, 0.11f, Timber);
        }
    }

    private static void AddWindow(MeshPen pen, Vector3 center, bool hasShutter, bool hasFlowers, Color shutter)
    {
        const float Width = 0.78f;
        const float Height = 1.05f;
        pen.Push(center);
        pen.Box(Vector3.zero, new Vector3(Width + 0.18f, Height + 0.18f, 0.17f), LightWood);
        pen.Glass(Vector3.zero, new Vector3(Width, Height, 0.2f));
        pen.Box(Vector3.zero, new Vector3(0.055f, Height, 0.23f), LightWood);
        pen.Box(Vector3.up * 0.12f, new Vector3(Width, 0.055f, 0.23f), LightWood);

        if (hasShutter)
        {
            foreach (float side in new[] { -1f, 1f })
            {
                float x = side * (Width / 2f + 0.27f);
                pen.Box(new Vector3(x, 0f, 0.09f), new Vector3(0.34f, Height + 0.1f, 0.05f), shutter);
                pen.Box(new Vector3(x, 0.3f, 0.12f), new Vector3(0.3f, 0.07f, 0.03f), pen.Vary(shutter * 0.8f, 0f));
                pen.Box(new Vector3(x, -0.3f, 0.12f), new Vector3(0.3f, 0.07f, 0.03f), pen.Vary(shutter * 0.8f, 0f));
            }
        }

        if (hasFlowers)
        {
            float bottom = -Height / 2f - 0.16f;
            pen.Box(new Vector3(0f, bottom, 0.2f), new Vector3(Width + 0.15f, 0.18f, 0.24f), Wood);
            for (int i = 0; i < 6; i++) AddFlower(pen, new Vector3(-0.38f + i * 0.152f, bottom + 0.12f, 0.2f + pen.Range(-0.05f, 0.05f)), 0.13f);
        }

        pen.Pop();
    }

    private static void AddFlower(MeshPen pen, Vector3 position, float size)
    {
        Quaternion rotation = Quaternion.Euler(pen.Range(0f, 60f), pen.Range(0f, 90f), pen.Range(0f, 60f));
        pen.Box(position, Vector3.one * size * 1.2f, rotation, pen.Vary(Leaf, 0.12f));
        pen.Box(position + Vector3.up * size * 0.7f, Vector3.one * size * 0.75f, rotation, Flowers[(int)pen.Range(0f, Flowers.Length - 0.01f)]);
    }

    /// <summary> 幅 1.15m、高さ 2.2m のドアを足す。主人公が帽子をかぶったまま通れる大きさ </summary>
    private static void AddDoor(MeshPen pen, float x, Color color)
    {
        pen.Push(new Vector3(x, 0f, 0f));
        pen.Box(new Vector3(0f, 1.19f, 0f), new Vector3(1.47f, 2.42f, 0.2f), LightWood);
        for (int i = 0; i < 4; i++) pen.Box(new Vector3(-0.4305f + i * 0.287f, 1.12f, 0f), new Vector3(0.272f, 2.2f, 0.25f), pen.Vary(color, 0.05f));
        foreach (float y in new[] { 0.5f, 1.8f }) pen.Box(new Vector3(-0.12f, y, 0f), new Vector3(0.86f, 0.07f, 0.28f), Iron);
        pen.Box(new Vector3(0.42f, 1.05f, 0.16f), new Vector3(0.08f, 0.08f, 0.1f), new Color(0.85f, 0.68f, 0.30f));

        // 入口の石段と、小さなひさし
        pen.Box(new Vector3(0f, -0.72f, 0.42f), new Vector3(1.9f, 1.3f, 0.6f), Stone);
        pen.Box(new Vector3(0f, -0.95f, 0.85f), new Vector3(2.2f, 1.3f, 0.5f), DarkStone);
        pen.Box(new Vector3(0f, 2.58f, 0.36f), new Vector3(1.9f, 0.09f, 0.85f), Quaternion.Euler(18f, 0f, 0f), Wood);
        pen.Pop();
    }

    /// <summary> 三角の壁と、かわらを1枚ずつ重ねた屋根を足す。棟（一番高い線）は z 軸に沿う </summary>
    private static void AddGableRoof(MeshPen pen, float span, float length, Color roof, Color wall)
    {
        float half = span / 2f;
        float height = half * RoofSlope;
        pen.Prism(new[] { new Vector2(-half, 0f), new Vector2(half, 0f), new Vector2(0f, height) }, -length / 2f, length / 2f, wall);

        // 三角の壁の木組みと、屋根裏の小窓
        foreach (float yaw in new[] { 0f, 180f })
        {
            pen.Push(Vector3.zero, yaw);
            pen.Push(Vector3.forward * (length / 2f));
            pen.Box(new Vector3(0f, 0.06f, 0f), new Vector3(span, 0.24f, 0.15f), Timber);
            pen.Beam(new Vector3(-half * 0.5f, 0f, 0f), new Vector3(-half * 0.5f, height * 0.5f, 0f), 0.16f, 0.12f, Timber);
            pen.Beam(new Vector3(half * 0.5f, 0f, 0f), new Vector3(half * 0.5f, height * 0.5f, 0f), 0.16f, 0.12f, Timber);
            pen.Box(new Vector3(0f, height * 0.52f, 0f), new Vector3(span * 0.48f, 0.16f, 0.12f), Timber);
            pen.Beam(new Vector3(0f, height * 0.52f, 0f), new Vector3(0f, height, 0f), 0.16f, 0.12f, Timber);
            if (height > 2.2f)
            {
                pen.Box(new Vector3(0f, height * 0.27f, 0f), new Vector3(0.76f, 0.86f, 0.17f), LightWood);
                pen.Glass(new Vector3(0f, height * 0.27f, 0f), new Vector3(0.6f, 0.7f, 0.2f));
                pen.Box(new Vector3(0f, height * 0.27f, 0f), new Vector3(0.05f, 0.7f, 0.23f), LightWood);
            }

            pen.Pop();
            pen.Pop();
        }

        AddRoofTiles(pen, half, length + Overhang * 2f, height, roof);
    }

    private static void AddRoofTiles(MeshPen pen, float half, float length, float height, Color roof)
    {
        const float RowHeight = 0.46f;      // かわら1段の長さ
        const float TileWidth = 0.58f;

        foreach (float side in new[] { -1f, 1f })
        {
            var eave = new Vector3(side * (half + Overhang), -Overhang * RoofSlope, 0f);
            var ridge = new Vector3(0f, height, 0f);
            Vector3 up = ridge - eave;
            Vector3 normal = new Vector3(side * height, half, 0f).normalized;
            Quaternion rotation = Quaternion.LookRotation(Vector3.forward, normal);

            pen.Box((eave + ridge) / 2f + normal * 0.05f, new Vector3(up.magnitude, 0.1f, length), rotation, Timber);

            // 下の端を少し浮かせて、上の段が下の段に重なって見えるようにする
            Quaternion tilted = Quaternion.AngleAxis(side * 5f, Vector3.forward) * rotation;
            int rows = Mathf.CeilToInt(up.magnitude / RowHeight);
            int columns = Mathf.CeilToInt(length / TileWidth);
            for (int row = 0; row < rows; row++)
            {
                Vector3 center = eave + up * ((row + 0.5f) / rows) + normal * 0.14f;
                float shift = row % 2 == 0 ? 0f : 0.5f;
                for (int column = 0; column < columns; column++)
                {
                    float z = ((column + 0.25f + shift * 0.5f) / columns - 0.5f + 0.125f / columns) * length;
                    var size = new Vector3(up.magnitude / rows * 1.22f, 0.07f, length / columns * 0.95f);
                    pen.Box(center + Vector3.forward * z, size, tilted, pen.Vary(roof, 0.1f));
                }
            }

            // 屋根の横のふちの板
            foreach (float end in new[] { -1f, 1f })
            {
                Vector3 offset = Vector3.forward * (end * (length / 2f + 0.03f)) + normal * 0.04f;
                pen.Beam(eave + offset, ridge + offset, 0.1f, 0.26f, Timber);
            }
        }

        pen.Box(new Vector3(0f, height + 0.17f, 0f), new Vector3(0.34f, 0.2f, length + 0.1f), roof * 0.82f + new Color(0f, 0f, 0f, 1f));
    }

    private static void AddChimney(MeshPen pen, Vector3 position, float top)
    {
        pen.Box(position + Vector3.up * (top / 2f), new Vector3(0.75f, top, 0.75f), Stone);
        for (int i = 0; i < 6; i++)
        {
            float angle = (i % 4) * 90f;
            pen.Push(position, angle);
            pen.Box(new Vector3(pen.Range(-0.18f, 0.18f), top - 0.2f - i * 0.22f, 0.37f), new Vector3(0.3f, 0.17f, 0.06f), pen.Vary(DarkStone, 0.1f));
            pen.Pop();
        }

        pen.Box(position + Vector3.up * top, new Vector3(0.98f, 0.18f, 0.98f), DarkStone);
        pen.Box(position + Vector3.up * (top + 0.12f), new Vector3(0.5f, 0.12f, 0.5f), Iron);
    }

    /// <summary> 重ねた輪で、とがった屋根を足す。segments が 4 なら四角い屋根になる </summary>
    private static void AddPointedRoof(MeshPen pen, float y, float radius, float height, int segments, Color color)
    {
        int rows = Mathf.CeilToInt(height / 0.55f);
        for (int i = 0; i < rows; i++)
        {
            // 下ほど広がる曲線にすると、まっすぐな円すいより柔らかい形に見える
            float GetRadius(float t) => radius * Mathf.Pow(1f - t, 1.25f);
            float from = i / (float)rows;
            float to = (i + 1) / (float)rows;
            pen.Cylinder(Vector3.up * (y + from * height), GetRadius(from) + 0.09f, GetRadius(to) + (i == rows - 1 ? 0.05f : 0.02f), height / rows * 1.05f, segments, color, varyAmount: 0.09f);
        }

        pen.Box(Vector3.up * (y + height + 0.35f), new Vector3(0.09f, 0.9f, 0.09f), Iron);
        pen.Cylinder(Vector3.up * (y + height + 0.62f), 0.13f, 0.13f, 0.22f, 6, new Color(0.88f, 0.70f, 0.30f));
    }

    // 時計塔の設定
    public const float ClockHeight = 12.6f;     // 文字盤の中心の高さ
    public const float ClockOffset = 2.42f;     // 塔の中心から文字盤までの距離

    /// <summary> 広場に立つ時計塔を足す。針は時刻に合わせて動くため、ここには含まない </summary>
    public static void AddClockTower(MeshPen pen)
    {
        AddStoneBlock(pen, 6f, 6f, -BaseDepth, 0.7f);
        pen.Box(new Vector3(0f, 5.3f, 0f), new Vector3(4.6f, 9.4f, 4.6f), Stone);
        pen.Box(new Vector3(0f, 10.2f, 0f), new Vector3(5.2f, 0.4f, 5.2f), DarkStone);
        pen.Box(new Vector3(0f, 12.5f, 0f), new Vector3(4.4f, 4.4f, 4.4f), Plaster);
        pen.Box(new Vector3(0f, 14.8f, 0f), new Vector3(5.1f, 0.3f, 5.1f), Timber);

        for (int side = 0; side < 4; side++)
        {
            pen.Push(Vector3.zero, side * 90f);
            AddStoneSpots(pen, 4.4f, 2.3f, 0.9f, 9.8f, 0.55f);
            foreach (float x in new[] { -2.15f, 2.15f })
            {
                pen.Box(new Vector3(x, 5.3f, 2.2f), new Vector3(0.55f, 9.4f, 0.4f), DarkStone);
                pen.Box(new Vector3(x, 12.5f, 2.2f), new Vector3(0.26f, 4.4f, 0.16f), Timber);
            }

            // 縦に長い窓
            foreach (float y in new[] { 4.4f, 7.8f })
            {
                pen.Box(new Vector3(0f, y, 2.3f), new Vector3(0.86f, 1.7f, 0.18f), DarkStone);
                pen.Glass(new Vector3(0f, y, 2.3f), new Vector3(0.55f, 1.4f, 0.24f));
            }

            // 文字盤
            pen.Push(new Vector3(0f, ClockHeight, 2.2f), Quaternion.Euler(90f, 0f, 0f));
            pen.Cylinder(Vector3.zero, 1.62f, 1.62f, 0.1f, 24, Timber);
            pen.Cylinder(Vector3.zero, 1.42f, 1.42f, 0.16f, 24, new Color(0.98f, 0.95f, 0.86f, 0.05f), isGlow: true);
            pen.Pop();
            for (int hour = 0; hour < 12; hour++)
            {
                Quaternion rotation = Quaternion.Euler(0f, 0f, hour * 30f);
                float length = hour % 3 == 0 ? 0.32f : 0.18f;
                pen.Box(new Vector3(0f, ClockHeight, 2.37f) + rotation * Vector3.up * 1.18f, new Vector3(0.09f, length, 0.04f), rotation, Iron);
            }

            pen.Pop();
        }

        pen.Push(Vector3.forward * 2.3f + Vector3.up * 0.7f);
        AddDoor(pen, 0f, new Color(0.28f, 0.42f, 0.58f));
        pen.Pop();
        // 四角い筒は、角ではなく面を正面へ向けるため 45 度回さず使う（Cylinder が半分ずらして作るため）
        AddPointedRoof(pen, 14.95f, 3.95f, 6.6f, 4, new Color(0.30f, 0.44f, 0.62f));
    }

    /// <summary> 時計の針を足す。原点が回転の中心で、+y を指している時が 0 時 </summary>
    public static void AddClockHand(MeshPen pen, float length, float width)
    {
        pen.Box(new Vector3(0f, length / 2f - 0.1f, 0f), new Vector3(width, length + 0.2f, 0.05f), Iron);
        pen.Box(new Vector3(0f, length * 0.72f, 0f), new Vector3(width * 2f, width * 2f, 0.05f), Quaternion.Euler(0f, 0f, 45f), Iron);
    }

    // 風車の設定
    public static readonly Vector3 SailCenter = new Vector3(0f, 9.4f, 4.05f);   // 羽根の回転の中心

    /// <summary> 風車小屋の塔を足す。回る羽根は AddSails で別に作る </summary>
    public static void AddWindmill(MeshPen pen)
    {
        const int Segments = 12;
        pen.Cylinder(Vector3.down * BaseDepth, 3.75f, 3.6f, BaseDepth + 1.7f, Segments, Stone, varyAmount: 0.05f);
        pen.Cylinder(Vector3.up * 1.7f, 3.35f, 2.35f, 7.9f, Segments, Plaster);
        for (int i = 0; i < 26; i++)
        {
            pen.Push(Vector3.zero, i * 137f);
            pen.Box(new Vector3(0f, pen.Range(0.2f, 1.5f), 3.56f), new Vector3(pen.Range(0.45f, 0.8f), 0.24f, 0.12f), pen.Vary(DarkStone, 0.15f));
            pen.Pop();
        }

        foreach (float y in new[] { 1.7f, 5.4f, 9.4f })
        {
            float radius = Mathf.Lerp(3.35f, 2.35f, (y - 1.7f) / 7.9f) + 0.1f;
            pen.Cylinder(Vector3.up * y, radius, radius - 0.03f, 0.24f, Segments, Timber);
        }

        for (int i = 0; i < Segments; i++)
        {
            Quaternion rotation = Quaternion.Euler(0f, i * 360f / Segments, 0f);
            pen.Beam(rotation * new Vector3(0f, 1.7f, 3.37f), rotation * new Vector3(0f, 9.5f, 2.38f), 0.17f, 0.17f, Timber);
        }

        // 窓は、柱と重ならないように半分ずらした向きに付ける
        foreach (Vector2 window in new[] { new Vector2(45f, 3.4f), new Vector2(-45f, 3.4f), new Vector2(15f, 7f), new Vector2(105f, 7.2f), new Vector2(-135f, 3.6f), new Vector2(165f, 6.8f), new Vector2(-75f, 7f) })
        {
            float radius = Mathf.Lerp(3.35f, 2.35f, (window.y - 1.7f) / 7.9f) - 0.02f;
            pen.Push(Vector3.zero, window.x);
            pen.Push(new Vector3(0f, window.y, radius * 0.972f), Quaternion.Euler(-7f, 0f, 0f));
            AddWindow(pen, Vector3.zero, hasShutter: false, hasFlowers: window.y < 5f, Wood);
            pen.Pop();
            pen.Pop();
        }

        pen.Push(new Vector3(0f, 0.25f, 3.52f));
        AddDoor(pen, 0f, new Color(0.72f, 0.33f, 0.24f));
        pen.Pop();

        AddPointedRoof(pen, 9.6f, 3f, 3.6f, Segments, new Color(0.76f, 0.36f, 0.25f));
        pen.Beam(new Vector3(0f, SailCenter.y, 0f), SailCenter, 0.42f, Timber);
        pen.Box(new Vector3(0f, SailCenter.y, 2.2f), new Vector3(1.5f, 1.4f, 1.2f), Wood);
    }

    /// <summary> 風車の当たり判定に使う簡単な形を足す </summary>
    public static void AddWindmillCollider(MeshPen pen)
    {
        pen.Cylinder(Vector3.down * BaseDepth, 3.7f, 3.6f, BaseDepth + 1.7f, 12, Color.white);
        pen.Cylinder(Vector3.up * 1.7f, 3.4f, 2.4f, 7.9f, 12, Color.white);
        pen.Cylinder(Vector3.up * 9.6f, 3.05f, 0f, 3.7f, 12, Color.white);
    }

    /// <summary> 風車の4枚の羽根を足す。原点が回転の中心で、z 軸の周りに回す </summary>
    public static void AddSails(MeshPen pen)
    {
        const float Length = 7f;
        const float ClothWidth = 1.55f;
        for (int i = 0; i < 4; i++)
        {
            pen.Push(Vector3.zero, Quaternion.Euler(0f, 0f, i * 90f + 20f));
            pen.Beam(Vector3.zero, Vector3.up * Length, 0.2f, 0.2f, Timber);
            pen.Box(new Vector3(ClothWidth / 2f + 0.06f, 4.1f, 0.03f), new Vector3(ClothWidth, 5.4f, 0.04f), i % 2 == 0 ? new Color(0.97f, 0.93f, 0.84f) : new Color(0.90f, 0.52f, 0.38f));
            for (int slat = 0; slat < 7; slat++) pen.Box(new Vector3(ClothWidth / 2f, 1.4f + slat * 0.9f, 0f), new Vector3(ClothWidth + 0.15f, 0.09f, 0.13f), Wood);
            pen.Box(new Vector3(ClothWidth + 0.06f, 4.1f, 0f), new Vector3(0.09f, 5.5f, 0.13f), Wood);
            pen.Pop();
        }

        pen.Push(Vector3.back * 0.2f, Quaternion.Euler(90f, 0f, 0f));
        pen.Cylinder(Vector3.zero, 0.42f, 0.32f, 0.5f, 8, Timber);
        pen.Pop();
    }

    // 山小屋の設定
    private const float HutWidth = 6.4f;
    private const float HutDepth = 5f;
    private const float HutWallHeight = 2.7f;
    public static readonly Vector3 HutChimneyTop = new Vector3(HutWidth / 2f + 0.35f, 5.9f, -0.4f);

    /// <summary> 丸太を積んだ山小屋を足す。正面に屋根付きの縁側がある </summary>
    public static void AddMountainHut(MeshPen pen)
    {
        var log = new Color(0.60f, 0.41f, 0.26f);
        var roof = new Color(0.40f, 0.50f, 0.38f);
        const float LogRadius = 0.19f;

        AddStoneBlock(pen, HutWidth + 0.3f, HutDepth + 0.3f, -BaseDepth, 0.35f);
        pen.Box(new Vector3(0f, 0.35f + HutWallHeight / 2f, 0f), new Vector3(HutWidth - 0.1f, HutWallHeight, HutDepth - 0.1f), log * 0.7f + new Color(0f, 0f, 0f, 1f));

        // 丸太は、横の壁を半段ずらして、角で互い違いに組む
        int rows = Mathf.RoundToInt(HutWallHeight / (LogRadius * 1.9f));
        for (int side = 0; side < 4; side++)
        {
            bool isWide = side % 2 == 0;
            float length = (isWide ? HutWidth : HutDepth) + 0.8f;
            for (int row = 0; row < rows; row++)
            {
                float y = 0.35f + (row + (isWide ? 0.5f : 0.98f)) * HutWallHeight / rows;
                pen.Push(new Vector3(0f, y, 0f), side * 90f);
                pen.Push(new Vector3(length / 2f, 0f, (isWide ? HutDepth : HutWidth) / 2f), Quaternion.Euler(0f, 0f, 90f));
                pen.Cylinder(Vector3.zero, LogRadius, LogRadius, length, 8, pen.Vary(log, 0.1f));
                pen.Pop();
                pen.Pop();
            }
        }

        pen.Push(new Vector3(0f, 0.35f, HutDepth / 2f + 0.14f));
        AddDoor(pen, -0.9f, new Color(0.35f, 0.48f, 0.40f));
        AddWindow(pen, new Vector3(1.5f, 1.5f, 0.04f), hasShutter: true, hasFlowers: true, new Color(0.35f, 0.48f, 0.40f));
        pen.Pop();
        foreach (float yaw in new[] { -90f, 180f })
        {
            pen.Push(Vector3.up * 0.35f, yaw);
            AddWindow(pen, new Vector3(0f, 1.5f, (yaw == 180f ? HutDepth : HutWidth) / 2f + 0.18f), hasShutter: true, hasFlowers: false, new Color(0.35f, 0.48f, 0.40f));
            pen.Pop();
        }

        pen.Push(Vector3.up * (0.35f + HutWallHeight), 90f);
        AddGableRoof(pen, HutDepth + 0.3f, HutWidth, roof, log);
        pen.Pop();

        // 縁側
        const float PorchDepth = 1.9f;
        float front = HutDepth / 2f + 0.25f;
        pen.Box(new Vector3(0f, 0.12f, front + PorchDepth / 2f), new Vector3(HutWidth, 0.2f, PorchDepth), Wood);
        for (int i = 0; i < 5; i++) pen.Box(new Vector3(0f, 0.235f, front + (i + 0.5f) * PorchDepth / 5f), new Vector3(HutWidth, 0.03f, PorchDepth / 5f - 0.04f), pen.Vary(LightWood, 0.08f));
        foreach (float x in new[] { -HutWidth / 2f + 0.15f, HutWidth / 2f - 0.15f })
        {
            pen.Box(new Vector3(x, 0.45f, front + PorchDepth - 0.15f), new Vector3(0.22f, 4.4f, 0.22f), Timber);
        }

        pen.Box(new Vector3(0f, 2.96f, front + PorchDepth / 2f - 0.1f), new Vector3(HutWidth + 0.5f, 0.12f, PorchDepth + 0.6f), Quaternion.Euler(13f, 0f, 0f), pen.Vary(roof, 0.05f));

        // 石を積んだ煙突
        pen.Box(new Vector3(HutChimneyTop.x, 2f, HutChimneyTop.z), new Vector3(1f, 7.6f, 1.3f), Stone);
        pen.Box(HutChimneyTop - Vector3.up * 0.1f, new Vector3(1.2f, 0.2f, 1.5f), DarkStone);
        for (int i = 0; i < 26; i++)
        {
            pen.Box(new Vector3(HutChimneyTop.x + 0.5f, 0.2f + i * 0.21f, HutChimneyTop.z + pen.Range(-0.4f, 0.4f)), new Vector3(0.08f, 0.17f, pen.Range(0.25f, 0.45f)), pen.Vary(DarkStone, 0.15f));
        }

        // 薪の山と、薪割りの台
        pen.Push(new Vector3(-HutWidth / 2f - 0.75f, 0f, -0.4f));
        for (int row = 0; row < 4; row++)
        {
            for (int i = 0; i < 9 - row; i++)
            {
                pen.Push(new Vector3(-0.45f, 0.14f + row * 0.23f, (i - (8 - row) / 2f) * 0.27f), Quaternion.Euler(0f, 0f, -90f));
                pen.Cylinder(Vector3.zero, 0.13f, 0.13f, 0.9f, 6, pen.Vary(LightWood, 0.15f));
                pen.Pop();
            }
        }

        pen.Pop();
        pen.Cylinder(new Vector3(-HutWidth / 2f - 1f, -0.3f, 2.6f), 0.36f, 0.33f, 0.8f, 9, Wood);
        pen.Beam(new Vector3(-HutWidth / 2f - 1f, 0.52f, 2.6f), new Vector3(-HutWidth / 2f - 0.45f, 1.15f, 2.6f), 0.06f, LightWood);
        pen.Box(new Vector3(-HutWidth / 2f - 0.95f, 0.6f, 2.6f), new Vector3(0.12f, 0.26f, 0.05f), DarkStone);
    }

    public static void AddMountainHutCollider(MeshPen pen)
    {
        pen.Box(new Vector3(0f, 0.3f, 0f), new Vector3(HutWidth + 0.4f, 5.6f, HutDepth + 0.4f), Color.white);
        pen.Box(new Vector3(0f, -1f, HutDepth / 2f + 1.2f), new Vector3(HutWidth, 2.5f, 1.9f), Color.white);
        pen.Box(new Vector3(HutChimneyTop.x, 2f, HutChimneyTop.z), new Vector3(1f, 7.6f, 1.3f), Color.white);
        pen.Box(new Vector3(-HutWidth / 2f - 0.75f, 0.4f, -0.4f), new Vector3(0.95f, 1f, 2.4f), Color.white);
        pen.Push(Vector3.up * (0.35f + HutWallHeight), 90f);
        float half = HutDepth / 2f + 0.15f;
        pen.Prism(new[] { new Vector2(-half - Overhang, -Overhang * RoofSlope), new Vector2(half + Overhang, -Overhang * RoofSlope), new Vector2(0f, half * RoofSlope + 0.15f) }, -HutWidth / 2f - Overhang, HutWidth / 2f + Overhang, Color.white);
        pen.Pop();
    }

    // ここから下は、町に置く小物

    public const float PlazaRadius = 20f;
    public const float PlazaHeight = 0.05f;     // 石畳の厚み

    /// <summary> 広場の石畳を足す。真ん中から輪の形に並び、外側ほど石がまばらになる </summary>
    public static void AddPlaza(MeshPen pen)
    {
        const float RowWidth = 0.92f;
        for (float radius = 3.2f; radius < PlazaRadius; radius += RowWidth)
        {
            int count = Mathf.RoundToInt(radius * Mathf.PI * 2f / 1.25f);
            for (int i = 0; i < count; i++)
            {
                if (pen.Range(0f, 1f) < Mathf.InverseLerp(PlazaRadius * 0.72f, PlazaRadius * 1.15f, radius)) continue;

                pen.Push(Vector3.zero, (i + radius * 0.37f) * 360f / count);
                Color color = pen.Range(0f, 1f) < 0.3f ? new Color(0.73f, 0.64f, 0.55f) : new Color(0.78f, 0.74f, 0.67f);
                pen.RingStone(radius - RowWidth / 2f + 0.045f, radius + RowWidth / 2f - 0.045f, -PlazaHeight, PlazaHeight, 360f / count, gap: 0.09f, pen.Vary(color, 0.06f));
                pen.Pop();
            }
        }
    }

    public const float FountainWaterHeight = 0.62f;

    /// <summary> 噴水の石の部分を足す。水面は別に作る </summary>
    public static void AddFountain(MeshPen pen)
    {
        const int Segments = 16;
        for (int i = 0; i < Segments; i++)
        {
            pen.Push(Vector3.zero, i * 360f / Segments);
            pen.RingStone(2.29f, 2.71f, -0.3f, 0.72f, 360f / Segments, gap: 0f, pen.Vary(Stone, 0.07f));
            pen.RingStone(2.2f, 2.8f, 0.68f, 0.84f, 360f / Segments, gap: 0f, pen.Vary(new Color(0.78f, 0.76f, 0.72f), 0.05f));
            pen.Pop();
        }

        pen.Cylinder(Vector3.zero, 2.4f, 2.4f, 0.12f, Segments, DarkStone);
        pen.Cylinder(Vector3.zero, 0.5f, 0.34f, 2f, 8, Stone);
        pen.Cylinder(Vector3.up * 1.85f, 0.35f, 1.15f, 0.35f, 12, Stone);
        pen.Cylinder(Vector3.up * 2.2f, 1.2f, 1.2f, 0.1f, 12, new Color(0.78f, 0.76f, 0.72f));

        // 真ん中の飾り。羽根の形をした、町のしるし
        pen.Cylinder(Vector3.up * 2.3f, 0.22f, 0.14f, 0.7f, 8, Stone);
        for (int i = 0; i < 5; i++)
        {
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 root = Vector3.up * (2.95f + i * 0.12f);
                pen.Beam(root, root + new Vector3(side * (0.75f - i * 0.1f), 0.35f + i * 0.13f, 0f), 0.16f, 0.07f, new Color(0.88f, 0.72f, 0.34f));
            }
        }
    }

    /// <summary> しま模様の屋根の屋台を足す </summary>
    public static void AddStall(MeshPen pen, Color cloth)
    {
        pen.Box(new Vector3(0f, 0.45f, 0.4f), new Vector3(2.8f, 0.9f, 0.9f), Wood);
        pen.Box(new Vector3(0f, 0.93f, 0.4f), new Vector3(3f, 0.08f, 1.1f), LightWood);
        foreach (float x in new[] { -1.4f, 1.4f })
        {
            pen.Box(new Vector3(x, 1.25f, 0.85f), new Vector3(0.1f, 2.5f, 0.1f), Timber);
            pen.Box(new Vector3(x, 1.45f, -0.85f), new Vector3(0.1f, 2.9f, 0.1f), Timber);
        }

        for (int i = 0; i < 8; i++)
        {
            Color color = i % 2 == 0 ? cloth : new Color(0.97f, 0.94f, 0.87f);
            float x = (i - 3.5f) * 0.4f;
            pen.Box(new Vector3(x, 2.72f, 0.05f), new Vector3(0.4f, 0.06f, 2.3f), Quaternion.Euler(12f, 0f, 0f), color);
            pen.Box(new Vector3(x, 2.33f, 1.2f), new Vector3(0.36f, 0.32f, 0.04f), color);
        }

        // 台の上の果物や野菜
        Color[] goods = { new Color(0.90f, 0.32f, 0.26f), new Color(0.96f, 0.66f, 0.24f), new Color(0.52f, 0.74f, 0.30f) };
        for (int box = 0; box < 3; box++)
        {
            float x = (box - 1f) * 0.92f;
            pen.Box(new Vector3(x, 1.04f, 0.45f), new Vector3(0.8f, 0.16f, 0.7f), Wood);
            for (int i = 0; i < 12; i++)
            {
                Quaternion rotation = Quaternion.Euler(pen.Range(0f, 90f), pen.Range(0f, 90f), 0f);
                pen.Box(new Vector3(x - 0.27f + i % 4 * 0.18f, 1.16f, 0.25f + i / 4 * 0.2f), Vector3.one * 0.17f, rotation, pen.Vary(goods[box], 0.08f));
            }
        }
    }

    public const float LampHeight = 3.35f;      // 街灯の明かりの高さ

    public static void AddLampPost(MeshPen pen)
    {
        pen.Cylinder(Vector3.down * 0.4f, 0.24f, 0.2f, 0.7f, 8, DarkStone);
        pen.Cylinder(Vector3.zero, 0.08f, 0.06f, LampHeight - 0.25f, 6, Iron);
        pen.Cylinder(Vector3.up * (LampHeight - 0.28f), 0.1f, 0.22f, 0.08f, 6, Iron);
        pen.Cylinder(Vector3.up * (LampHeight - 0.2f), 0.15f, 0.21f, 0.42f, 6, new Color(0.95f, 0.88f, 0.70f, 0f), isGlow: true);
        pen.Cylinder(Vector3.up * (LampHeight + 0.22f), 0.3f, 0.05f, 0.24f, 6, Iron);
    }

    public static void AddBarrel(MeshPen pen)
    {
        pen.Cylinder(Vector3.zero, 0.3f, 0.38f, 0.45f, 10, Wood, varyAmount: 0.08f);
        pen.Cylinder(Vector3.up * 0.45f, 0.38f, 0.3f, 0.45f, 10, Wood, varyAmount: 0.08f);
        foreach (float y in new[] { 0.16f, 0.66f }) pen.Cylinder(Vector3.up * y, 0.37f, 0.37f, 0.07f, 10, Iron);
    }

    public static void AddCrate(MeshPen pen)
    {
        pen.Box(Vector3.up * 0.38f, Vector3.one * 0.72f, LightWood);
        foreach (float x in new[] { -0.36f, 0.36f })
        {
            foreach (float z in new[] { -0.36f, 0.36f }) pen.Box(new Vector3(x, 0.38f, z), new Vector3(0.1f, 0.78f, 0.1f), Wood);
            foreach (float y in new[] { 0.04f, 0.74f })
            {
                pen.Box(new Vector3(x, y, 0f), new Vector3(0.1f, 0.1f, 0.72f), Wood);
                pen.Box(new Vector3(0f, y, x), new Vector3(0.72f, 0.1f, 0.1f), Wood);
            }
        }
    }

    public static void AddBench(MeshPen pen)
    {
        for (int i = 0; i < 3; i++) pen.Box(new Vector3(0f, 0.47f, -0.17f + i * 0.17f), new Vector3(1.8f, 0.06f, 0.15f), pen.Vary(LightWood, 0.06f));
        for (int i = 0; i < 2; i++) pen.Box(new Vector3(0f, 0.72f + i * 0.2f, -0.28f), new Vector3(1.8f, 0.15f, 0.05f), pen.Vary(LightWood, 0.06f));
        foreach (float x in new[] { -0.75f, 0.75f })
        {
            pen.Box(new Vector3(x, 0.22f, 0f), new Vector3(0.09f, 0.45f, 0.48f), Iron);
            pen.Box(new Vector3(x, 0.7f, -0.25f), new Vector3(0.09f, 0.6f, 0.06f), Iron);
        }
    }

    /// <summary> 長さ 3m の木の柵を足す </summary>
    public static void AddFence(MeshPen pen)
    {
        for (int i = 0; i < 7; i++)
        {
            float x = -1.29f + i * 0.43f;
            pen.Box(new Vector3(x, 0.4f, 0f), new Vector3(0.15f, 1f + pen.Range(-0.05f, 0.05f), 0.06f), pen.Vary(new Color(0.92f, 0.88f, 0.80f), 0.04f));
        }

        foreach (float y in new[] { 0.3f, 0.68f }) pen.Box(new Vector3(0f, y, -0.05f), new Vector3(3f, 0.1f, 0.06f), new Color(0.85f, 0.80f, 0.72f));
    }

    /// <summary> 花壇を足す </summary>
    public static void AddFlowerBed(MeshPen pen)
    {
        pen.Box(new Vector3(0f, 0.12f, 0f), new Vector3(2.4f, 0.4f, 0.9f), Stone);
        pen.Box(new Vector3(0f, 0.3f, 0f), new Vector3(2.2f, 0.1f, 0.7f), new Color(0.40f, 0.28f, 0.20f));
        for (int i = 0; i < 26; i++) AddFlower(pen, new Vector3(pen.Range(-1f, 1f), 0.42f, pen.Range(-0.28f, 0.28f)), pen.Range(0.16f, 0.24f));
    }

    /// <summary> 木の道しるべを足す。板には字を書いていない </summary>
    public static void AddSignpost(MeshPen pen)
    {
        pen.Box(new Vector3(0f, 1f, 0f), new Vector3(0.14f, 2.8f, 0.14f), Timber);
        foreach (Vector2 board in new[] { new Vector2(2.05f, 12f), new Vector2(1.6f, 172f) })
        {
            pen.Push(Vector3.up * board.x, board.y);
            pen.Prism(new[] { new Vector2(-0.25f, -0.15f), new Vector2(0.85f, -0.15f), new Vector2(1.05f, 0f), new Vector2(0.85f, 0.15f), new Vector2(-0.25f, 0.15f) }, 0.07f, 0.13f, LightWood);
            pen.Pop();
        }
    }

    /// <summary> 街灯の間に張る、三角の旗の飾りを足す。原点から +x へ length だけ伸びる </summary>
    public static void AddFlagLine(MeshPen pen, float length)
    {
        const int Count = 15;
        const float Sag = 0.75f;
        Vector3 GetPoint(float t) => new Vector3(t * length, -4f * t * (1f - t) * Sag, 0f);
        Color[] flags = { new Color(0.86f, 0.32f, 0.28f), new Color(0.98f, 0.82f, 0.38f), new Color(0.33f, 0.55f, 0.78f), new Color(0.97f, 0.95f, 0.90f) };

        for (int i = 0; i < Count; i++)
        {
            Vector3 from = GetPoint(i / (float)Count);
            Vector3 to = GetPoint((i + 1f) / Count);
            pen.Beam(from, to, 0.03f, Timber);
            Vector3 center = (from + to) / 2f;
            var shape = new[] { new Vector2(center.x - 0.21f, center.y), new Vector2(center.x + 0.21f, center.y), new Vector2(center.x, center.y - 0.48f) };
            pen.Prism(shape, -0.008f, 0.008f, flags[i % flags.Length]);
        }
    }

    /// <summary> 配達屋の看板（封筒の絵）を足す。壁に付ける所が原点で、+z へ突き出る </summary>
    public static void AddPostSign(MeshPen pen)
    {
        pen.Beam(Vector3.zero, Vector3.forward * 1.5f, 0.08f, Iron);
        pen.Push(new Vector3(0f, -0.62f, 0.95f), 90f);
        pen.Box(Vector3.zero, new Vector3(1.15f, 0.85f, 0.1f), new Color(0.28f, 0.42f, 0.58f));
        foreach (float z in new[] { -1f, 1f })
        {
            pen.Box(new Vector3(0f, 0f, z * 0.05f), new Vector3(0.84f, 0.54f, 0.04f), new Color(0.98f, 0.96f, 0.90f));
            pen.Beam(new Vector3(-0.4f, 0.25f, z * 0.075f), new Vector3(0f, -0.04f, z * 0.075f), 0.05f, 0.02f, new Color(0.80f, 0.34f, 0.28f));
            pen.Beam(new Vector3(0.4f, 0.25f, z * 0.075f), new Vector3(0f, -0.04f, z * 0.075f), 0.05f, 0.02f, new Color(0.80f, 0.34f, 0.28f));
        }

        pen.Pop();
    }
}
