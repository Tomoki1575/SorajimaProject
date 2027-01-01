using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 島の形を決める計算だけを集めた場所。座標は島の中心が (0, 0) で、単位は m。<br/>
/// ここの数値を変えて「島を作り直す」を実行すると、島の形が変わる。<br/>
/// 同じ数値なら、何度作り直しても必ず同じ形になる。
/// </summary>
public static class IslandShape
{
    // 島全体の設定
    public const float TerrainSize = 640f;      // Terrain の一辺の長さ
    public const float TerrainHeight = 220f;    // Terrain が表せる高さの上限
    public const float GroundHeight = 42f;      // 平地の基本の高さ
    private const float IslandRadius = 255f;    // 島の平均の半径
    private const float CoastRoughness = 70f;   // 島のふちの凸凹の大きさ
    public const float CliffWidth = 9f;         // ふちから何m内側で崖が始まるか

    // 島の東に張り出した岬の設定。始まりの高台を町と山から離して、全部が1画面に収まるようにする
    private const float CapeDegree = -19.5f;    // 岬の向き。0 が東、-90 が南
    private const float CapeLength = 66f;       // 岬が張り出す長さ
    private const float CapeHalfAngle = 16.5f;  // 一番張り出している部分の広さの半分（度）

    // 町の設定
    public static readonly Vector2 TownCenter = new Vector2(-125f, -100f);
    public const float TownRadius = 62f;        // 地面を完全に平らにする半径。この外側も、10m ほどはほぼ平らになる
    public const float TownAreaRadius = 76f;    // 町として使う半径。この中は道を塗り直し、自然の木と岩を置かない

    // 町の道。広場の外側を回る輪の道と、そこから4方向へ伸びる道
    private const float TownRingRadius = 46f;
    private const float TownRoadLength = 65f;
    private static readonly float[] TownRoadAngles = { 10f, 100f, 190f, 280f };     // 0 が東、90 が北

    // 平原にある、風車を建てる丘の設定
    public static readonly Vector2 WindmillHill = new Vector2(120f, -80f);
    public static readonly Vector2 Windmill = WindmillHill + new Vector2(6.5f, -1f);    // 道の終点をふさがないように、少し奥へずらす
    private const float WindmillHillRadius = 55f;
    private const float WindmillHillHeight = 13f;

    // 山の設定
    public static readonly Vector2 MountainCenter = new Vector2(30f, 95f);
    private const float MountainRadius = 140f;
    private const float MountainHeight = 105f;
    public const float SnowHeight = 126f;       // この高さから上に雪が積もる

    // 川の設定
    public const float WaterHeight = 38.8f;     // 水面の高さ
    private const float RiverBedHeight = 37.2f; // 川底の高さ
    private const float RiverHalfWidth = 6f;    // 川の中心から水辺までの幅
    private const float RiverBankWidth = 11f;   // 水辺から土手の上までの幅

    // 道の設定
    public const float PathHalfWidth = 2.2f;
    private const float PathBlendWidth = 8f;    // 道の横の斜面をなじませる幅

    /// <summary> 川の中心線。先頭が水源の池で、最後は島の外まで続く </summary>
    public static readonly Vector2[] River =
    {
        new Vector2(-95f, 20f), new Vector2(-70f, -10f), new Vector2(-38f, -38f), new Vector2(-28f, -75f),
        new Vector2(-42f, -130f), new Vector2(-22f, -200f), new Vector2(-10f, -310f),
    };

    // 橋の両端。町から平原へ向かう道が川を渡る所
    public static readonly Vector2 BridgeStart = new Vector2(-47f, -79f);
    public static readonly Vector2 BridgeEnd = new Vector2(-9f, -71f);

    /// <summary> 町 → 橋 → 分かれ道 → 風車の丘 の道 </summary>
    public static readonly Vector2[] PlainPath =
    {
        TownCenter, new Vector2(-80f, -92f), BridgeStart, BridgeEnd, new Vector2(35f, -62f), new Vector2(80f, -72f), WindmillHill,
    };

    // 谷の設定。先頭が滝つぼで、最後は島の外まで続く。y は谷底の高さ
    private const float GorgeFloorHalfWidth = 5f;   // 谷底の中心から壁までの幅
    private const float GorgeWallWidth = 9f;        // 壁の厚み。小さいほど切り立つ
    public static readonly Vector3[] Gorge = CreateCurve(new[]
    {
        FromMountain(38f, 50f, 57f), FromMountain(44f, 75f, 51f), FromMountain(40f, 100f, 46f),
        FromMountain(42f, 130f, 42.5f), FromMountain(43f, 185f, 41f),
    });

    // 滝の裏の洞窟。先頭が入口の外で、最後が奥の広間の中心。y は床の高さ
    private static readonly Vector3 CaveForward = Vector3.ProjectOnPlane(new Vector3(MountainCenter.x, 0f, MountainCenter.y) - Gorge[0], Vector3.up).normalized;
    public const float CaveMouthDistance = 4f;      // 滝つぼの中心から、入口の岩の門までの距離
    public const float CaveGateHeight = 17f;        // 入口の岩の門の高さ。穴を開けた崖のすき間が、全て隠れる高さにする
    public const float CaveChamberRadius = 9f;
    public static readonly Vector3[] CavePath = CreateCurve(new[] { IntoCave(3f, 0f, 56.88f), IntoCave(14f, 0f, 57.3f), IntoCave(24f, 5f, 58.2f), IntoCave(37f, 3f, 58.6f) });
    public static Vector3 CaveChamber => CavePath[CavePath.Length - 1];

    // 谷を渡る吊り橋の両端
    public static readonly Vector3 GorgeBridgeStart = FromMountain(30f, 90f, 74f);
    public static readonly Vector3 GorgeBridgeEnd = FromMountain(54f, 90f, 74f);

    // 寄り道の場所。y は地面の高さ
    public static readonly Vector3 GiantTree = FromMountain(-38f, 146f, 44f);   // 森の奥の巨木
    public static readonly Vector3 Lake = FromMountain(100f, 92f, 80f);         // 中腹の池
    public static readonly Vector3 Spire = FromMountain(134f, 118f, 86f);       // 離れて立つ岩の塔
    public static readonly Vector3 Camp = FromMountain(227f, 54f, 119f);        // 町を見下ろす野営地
    public static readonly Vector3 Arch = FromMountain(152f, 43f, 119f);        // 道をまたぐ岩のアーチ
    public const float LakeRadius = 14f;
    public const float LakeWaterHeight = 79.5f;

    // 池のほとりの山小屋。遺跡の柱と柱の間に建てる
    public static readonly Vector2 MountainHut = GetLakeSide(degree: 34f, distance: 21.5f);

    // 池から岩の塔へ渡る吊り橋の両端
    public static readonly Vector3 SpireBridgeStart = FromMountain(114f, 91f, 80f);
    public static readonly Vector3 SpireBridgeEnd = Vector3.MoveTowards(Spire, SpireBridgeStart + Vector3.up * 6f, 4.5f);

    // 物語の始まりの場所。森の小道を抜けると、町と山を一望できる高台に出る
    public static readonly Vector3 Lookout = new Vector3(228f, 70.2f, -125f);
    /// <summary> 始まりの場所から高台までの、森の中の小道。最後だけ坂を急にして、登りきるまで景色が見えないようにする </summary>
    public static readonly Vector3[] StartPath = CreateCurve(new[]
    {
        new Vector3(240f, 62f, -34f), new Vector3(247f, 62.6f, -53f), new Vector3(251f, 63.6f, -73f), new Vector3(253f, 65f, -92f),
        new Vector3(251f, 66.6f, -109f), new Vector3(243f, 68f, -122f), Lookout,
    });
    private static readonly float[] LookoutDistances = GetLookoutDistances();     // 始まりの小道の点ごとの、高台までの道のり
    public static readonly Vector2 LookoutDirection = new Vector2(-0.84f, 0.54f);     // 高台から見て、町と山のちょうど間の向き

    // 森の中心と半径。x と z が中心、w が半径
    private static readonly Vector4[] Forests =
    {
        ToCircle(FromMountain(-62f, 124f, 0f), 36f), ToCircle(FromMountain(-28f, 128f, 0f), 44f),
    };

    /// <summary> 山と高台の道。それぞれが1本の線で、y は道の高さ。吊り橋の所は、谷を埋めないように線を分けてある </summary>
    public static readonly Vector3[][] MountainPaths =
    {
        // ① ふもと → 森 → 谷の手前
        CreateCurve(new[]
        {
            new Vector3(35f, 42f, -62f), FromMountain(-88f, 128f, 46f), FromMountain(-70f, 118f, 48f), FromMountain(-52f, 122f, 50f),
            FromMountain(-35f, 108f, 55f), FromMountain(-18f, 112f, 58f), FromMountain(0f, 100f, 63f), FromMountain(15f, 98f, 69f), GorgeBridgeStart,
        }),
        // ② 谷の向こう → 池 → 折り返しの登り → アーチ → 山頂
        CreateCurve(new[]
        {
            GorgeBridgeEnd, FromMountain(68f, 84f, 77f), FromMountain(84f, 80f, 80f), FromMountain(98f, 72f, 81f), FromMountain(114f, 72f, 83.5f),
            // 折り返しは大きく回して、坂もゆるめる。急だと内側へ滑り落ちて登れなくなる
            FromMountain(122f, 70f, 87f), FromMountain(130f, 63f, 89.5f), FromMountain(122f, 56f, 91.5f), FromMountain(106f, 56f, 95.5f), FromMountain(84f, 56f, 100f), FromMountain(74f, 48f, 104f),
            FromMountain(96f, 42f, 109f), FromMountain(126f, 43f, 114f), Arch, FromMountain(178f, 39f, 124f), FromMountain(205f, 34f, 129f),
            FromMountain(232f, 27f, 134f), FromMountain(262f, 20f, 139f), FromMountain(295f, 14f, 143f), FromMountain(330f, 5f, 146.5f),
        }),
        // ③ 脇道：森 → 巨木の広場 → 島のふち → 谷底
        CreateCurve(new[]
        {
            FromMountain(-52f, 122f, 50f), FromMountain(-46f, 134f, 46.5f), GiantTree, FromMountain(-14f, 148f, 43f),
            FromMountain(10f, 138f, 43f), FromMountain(30f, 128f, 43f), FromMountain(41f, 112f, 44.5f),
        }),
        // ④ 脇道：池 → 岩の塔へ渡る吊り橋
        CreateCurve(new[] { FromMountain(98f, 72f, 81f), FromMountain(108f, 77f, 80f), SpireBridgeStart }),
        // ⑤ 脇道：山頂の手前 → 野営地
        CreateCurve(new[] { FromMountain(205f, 34f, 129f), FromMountain(214f, 43f, 123.5f), Camp }),
        // ⑥ 始まりの小道 → 高台
        StartPath,
        // ⑦ 高台 → 風車の丘の道。崖の中ほどを削って下りる。滑空しなくても、歩いて町へ向かえるようにする
        CreateCurve(new[]
        {
            // [重要] : 始まりの小道から約25mの所を通す。離すと崖との間に、落ちたら出られない溝ができる。近づけると小道の岩壁が削れる
            Lookout, new Vector3(222f, 68.6f, -115f), new Vector3(227.5f, 65f, -101f), new Vector3(228f, 61f, -84f), new Vector3(226f, 57f, -67f),
            new Vector3(218.5f, 52.5f, -50f), new Vector3(205.5f, 48f, -39f), new Vector3(188f, 45.5f, -42f), new Vector3(165f, 45f, -56f), new Vector3(146f, 51.5f, -65f), new Vector3(130f, 54.7f, -67f), new Vector3(117f, 55f, -69.5f), new Vector3(108f, 54.7f, -77.6f),
        }),
    };

    /// <summary> 山の中心から見た角度と距離で、場所を指定する。角度は -90 が南（ふもと側）、0 が東、90 が北、180 が西 </summary>
    private static Vector3 FromMountain(float degree, float distance, float height)
    {
        float angle = degree * Mathf.Deg2Rad;
        return new Vector3(MountainCenter.x + Mathf.Cos(angle) * distance, height, MountainCenter.y + Mathf.Sin(angle) * distance);
    }

    /// <summary> 滝つぼの中心から、山の中心へ向かって depth、右へ side だけ進んだ場所を返す </summary>
    private static Vector3 IntoCave(float depth, float side, float height)
    {
        Vector3 p = Gorge[0] + CaveForward * depth + Vector3.Cross(Vector3.up, CaveForward) * side;
        return new Vector3(p.x, height, p.z);
    }

    private static Vector2 GetLakeSide(float degree, float distance)
    {
        float angle = degree * Mathf.Deg2Rad;
        return new Vector2(Lake.x + Mathf.Cos(angle) * distance, Lake.z + Mathf.Sin(angle) * distance);
    }

    private static Vector4 ToCircle(Vector3 center, float radius) => new Vector4(center.x, 0f, center.z, radius);

    /// <summary> 全ての点を通るなめらかな曲線を、約2m刻みの点の並びにして返す </summary>
    private static Vector3[] CreateCurve(Vector3[] points)
    {
        var curve = new List<Vector3>();
        for (int i = 0; i < points.Length - 1; i++)
        {
            Vector3 before = points[Mathf.Max(i - 1, 0)];
            Vector3 after = points[Mathf.Min(i + 2, points.Length - 1)];
            int steps = Mathf.CeilToInt(Vector3.Distance(points[i], points[i + 1]) / 2f);

            for (int s = 0; s < steps; s++)
            {
                // Catmull-Rom 曲線。前後の点も使うことで、つなぎ目が折れ曲がらない
                float t = s / (float)steps;
                Vector3 a = 2f * points[i];
                Vector3 b = points[i + 1] - before;
                Vector3 c = 2f * before - 5f * points[i] + 4f * points[i + 1] - after;
                Vector3 d = -before + 3f * points[i] - 3f * points[i + 1] + after;
                curve.Add((a + b * t + c * t * t + d * t * t * t) * 0.5f);
            }
        }

        curve.Add(points[points.Length - 1]);
        return curve.ToArray();
    }

    /// <summary> その角度（ラジアン）での、島の中心からふちまでの距離を返す </summary>
    public static float GetEdgeRadius(float angle)
    {
        // 円周上の点でノイズを読む。角度をそのまま使うと、0度と360度のつなぎ目に段差ができてしまうため
        float x = Mathf.Cos(angle);
        float y = Mathf.Sin(angle);
        float large = Mathf.PerlinNoise(x * 1.3f + 10.3f, y * 1.3f + 20.7f) - 0.5f;
        float small = Mathf.PerlinNoise(x * 5f + 40.1f, y * 5f + 31.9f) - 0.5f;
        return IslandRadius + large * CoastRoughness + small * CoastRoughness * 0.3f + GetCapeRate(angle) * CapeLength;
    }

    /// <summary> 岬が一番張り出している向きで 1、岬のない向きで 0 になる割合を返す </summary>
    private static float GetCapeRate(float angle)
    {
        const float BlendAngle = 13f;       // 何度かけて、元のふちへ戻すか
        float degree = Mathf.Abs(Mathf.DeltaAngle(angle * Mathf.Rad2Deg, CapeDegree));
        return 1f - Mathf.SmoothStep(0f, 1f, (degree - CapeHalfAngle) / BlendAngle);
    }

    /// <summary> 島のふちまでの距離を返す。島の外なら − になる </summary>
    public static float GetEdgeDistance(Vector2 p)
    {
        return GetEdgeRadius(Mathf.Atan2(p.y, p.x)) - p.magnitude;
    }

    /// <summary> 地面の高さを返す。町・山・道・川・崖の全てを反映した最終的な値 </summary>
    public static float GetHeight(Vector2 p)
    {
        float edge = GetEdgeDistance(p);
        float height = GetBaseHeight(p);
        float town = GetTownRate(p);
        GetLookoutHill(p, out float lookoutRate);

        // ① 平地のゆるやかな起伏。町の中は建物を建てやすいように平らにする。始まりの小道は、岩壁の高さがそろうように平らにする
        height += (GetFbm(p * 0.011f) - 0.5f) * 13f * (1f - town) * (1f - lookoutRate);

        // ② 山のゴツゴツした尾根
        float mountain = GetMountainRate(p);
        float ridge = 1f - Mathf.Abs(GetFbm(p * 0.022f + new Vector2(50f, 50f)) * 2f - 1f);
        height += (ridge - 0.7f) * 34f * Mathf.Sin(mountain * Mathf.PI * 0.85f) * Mathf.SmoothStep(0f, 1f, edge / 50f);

        // ③ 山を段々にする。平らな棚と切り立った崖が交互に並び、棚が寄り道の足場になる
        const float StepHeight = 13f;
        float step = (height - GroundHeight) / StepHeight;
        // 段の高さを場所ごとにずらす。これをしないと、山全体が規則正しい階段に見える
        step += (GetFbm(p * 0.014f + new Vector2(130f, 60f)) - 0.5f) * 3f;
        float inStep = step - Mathf.Floor(step);
        float terrace = height + (Mathf.SmoothStep(0f, 1f, (inStep - 0.45f) / 0.55f) - inStep) * StepHeight;
        height = Mathf.Lerp(height, terrace, Mathf.SmoothStep(0f, 1f, mountain / 0.2f) * 0.65f);

        // ④ 寄り道の場所を平らにならす
        height = Flatten(height, p, Lake, radius: 25f, blendWidth: 13f);
        height = Flatten(height, p, GiantTree, radius: 13f, blendWidth: 14f);
        height = Flatten(height, p, Camp, radius: 7f, blendWidth: 6f);
        height = Flatten(height, p, Spire, radius: 5.5f, blendWidth: 8f);
        height = Flatten(height, p, Lookout, radius: 4.5f, blendWidth: 3f);

        // ⑤ 道。道の中心と同じ高さにならすことで、斜面を横切る道も水平になる
        float plainDistance = GetDistanceToLine(p, PlainPath, out Vector2 nearest);
        height = Mathf.Lerp(height, GetBaseHeight(nearest), GetPathRate(plainDistance));
        height = ApplyMountainPaths(height, p);

        // ⑥ 池と谷。道より後に掘る。逆にすると道が谷を埋めてしまう
        float lakeRate = 1f - Mathf.SmoothStep(0f, 1f, (GetDistance(p, Lake) - LakeRadius + 5f) / 6f);
        height = Mathf.Min(height, Mathf.Lerp(height, Lake.y - 2.2f, lakeRate));
        height = CarveGorge(height, p);

        // ⑦ 川。谷と同じ理由で、道より後に掘る
        float riverRate = 1f - Mathf.SmoothStep(0f, 1f, (GetRiverDistance(p) - RiverHalfWidth) / RiverBankWidth);
        height = Mathf.Lerp(height, RiverBedHeight, riverRate);

        // ⑧ 島のふち。地面を下げて、岩の崖（別のメッシュ）の中へ潜り込ませる
        float cliff = Mathf.Clamp01((CliffWidth - edge) / CliffWidth);
        return height - cliff * cliff * 12f;
    }

    private static float GetPathRate(float distance) => 1f - Mathf.SmoothStep(0f, 1f, (distance - PathHalfWidth) / PathBlendWidth);

    private static float GetDistance(Vector2 p, Vector3 place) => Vector2.Distance(p, new Vector2(place.x, place.z));

    /// <summary> place の周りを、place.y の高さで平らにした値を返す </summary>
    private static float Flatten(float height, Vector2 p, Vector3 place, float radius, float blendWidth)
    {
        float rate = 1f - Mathf.SmoothStep(0f, 1f, (GetDistance(p, place) - radius) / blendWidth);
        return Mathf.Lerp(height, place.y, rate);
    }

    /// <summary>
    /// 山道の高さに合わせてならした値を返す。<br/>
    /// 折り返しで2本の道が近づく所は、近い方を強めに混ぜて、間の斜面をなめらかにつなぐ。
    /// </summary>
    private static float ApplyMountainPaths(float height, Vector2 p)
    {
        const float Shoulder = 1.3f;    // 塗ってある道の外側に足す余裕。狭いと曲がり角で崖へ滑り落ちやすい
        float totalWeight = 0f;
        float totalHeight = 0f;
        float nearest = float.MaxValue;

        foreach (Vector3[] path in MountainPaths)
        {
            foreach (Vector3 point in path)
            {
                float dx = p.x - point.x;
                float dz = p.y - point.z;
                float square = dx * dx + dz * dz;
                if (square > 200f) continue;    // 約14m より遠い点は影響しないため飛ばす

                float weight = 1f / ((square + 0.5f) * (square + 0.5f));
                totalWeight += weight;
                totalHeight += weight * point.y;
                nearest = Mathf.Min(nearest, square);
            }
        }

        if (totalWeight <= 0f) return height;
        return Mathf.Lerp(height, totalHeight / totalWeight, GetPathRate(Mathf.Sqrt(nearest) - Shoulder));
    }

    /// <summary> 谷を掘った後の高さを返す。谷底の真ん中には、小川の溝も掘る </summary>
    private static float CarveGorge(float height, Vector2 p)
    {
        float distance = GetGorgeDistance(p, out float floor);

        // 壁の位置を揺らして、岩を割ったような形にする
        float wobble = (GetFbm(p * 0.09f + new Vector2(20f, 70f)) - 0.5f) * 5f;
        float wall = Mathf.SmoothStep(0f, 1f, (distance + wobble - GorgeFloorHalfWidth) / GorgeWallWidth);
        float groove = Mathf.Clamp01(1f - distance / 3f) * 1f;
        return Mathf.Lerp(Mathf.Min(height, floor) - groove, height, wall);
    }

    /// <summary> 谷の中心線までの距離を返す。floor には、一番近い所の谷底の高さが入る </summary>
    public static float GetGorgeDistance(Vector2 p, out float floor)
    {
        float best = float.MaxValue;
        floor = 0f;
        foreach (Vector3 point in Gorge)
        {
            float dx = p.x - point.x;
            float dz = p.y - point.z;
            float square = dx * dx + dz * dz;
            if (square >= best) continue;

            best = square;
            floor = point.y;
        }

        return Mathf.Sqrt(best);
    }

    /// <summary> 滝つぼの中心から見て、山の中心の方へ何m入った所かを返す </summary>
    public static float GetCaveDepth(Vector3 p) => Vector3.Dot(p - Gorge[0], CaveForward);

    /// <summary> 洞窟の中の、その場所の床の高さを返す </summary>
    public static float GetCaveFloor(Vector3 p)
    {
        GetCaveSide(p, out float floor);
        return floor;
    }

    /// <summary> 洞窟の入口の岩の門までの距離を返す。門の中ではマイナスになる </summary>
    public static float GetCaveGate(Vector3 p)
    {
        float up = p.y - CavePath[0].y;
        float depth = GetCaveDepth(p);
        float side = Mathf.Abs(Vector3.Dot(p - Gorge[0], Vector3.Cross(Vector3.up, CaveForward)));
        float distance = Mathf.Max(GetCaveGateDistance(up) - depth, depth - 13f);
        distance = Mathf.Max(distance, side - 10f + Mathf.Max(0f, up) * 0.22f);
        distance = Mathf.Max(distance, Mathf.Max(up - CaveGateHeight, -3f - up));
        return distance + (Mathf.PerlinNoise(p.x * 0.4f + p.z * 0.3f + 20f, p.y * 0.35f + 60f) - 0.5f) * 1.1f;
    }

    /// <summary> 洞窟の通り道の中心線から、横にどれだけ離れているかを返す。floor には床の高さが入る </summary>
    private static float GetCaveSide(Vector3 p, out float floor)
    {
        float totalWeight = 0f;
        float totalHeight = 0f;
        float nearest = float.MaxValue;
        for (int i = 0; i < CavePath.Length - 1; i++)
        {
            Vector3 from = CavePath[i];
            Vector3 line = CavePath[i + 1] - from;
            float t = Mathf.Clamp01(((p.x - from.x) * line.x + (p.z - from.z) * line.z) / (line.x * line.x + line.z * line.z));
            Vector3 point = from + line * t;
            float square = (p.x - point.x) * (p.x - point.x) + (p.z - point.z) * (p.z - point.z);
            float weight = 1f / ((square + 0.5f) * (square + 0.5f));
            totalWeight += weight;
            totalHeight += weight * point.y;
            nearest = Mathf.Min(nearest, square);
        }

        floor = totalHeight / totalWeight;
        return Mathf.Sqrt(nearest);
    }

    /// <summary> 入口の岩の門の表が、滝つぼの中心から何mの所にあるかを返す。up は床からの高さ。崖に合わせて、上ほど奥へ傾ける </summary>
    public static float GetCaveGateDistance(float up) => CaveMouthDistance + 1f + Mathf.Max(0f, up) * 0.24f;

    /// <summary> 洞窟の空洞の壁までの距離を返す。空洞の中ではマイナスになる </summary>
    public static float GetCaveDistance(Vector3 p)
    {
        float side = GetCaveSide(p, out float floor);
        float up = p.y - floor;

        // 通路は縦に長い丸、広間は平たい丸。つなぎ目をなめらかにして、壁に凸凹を付ける
        float tunnel = (new Vector2(side / 2.9f, (up - 1.4f) / 3.3f).magnitude - 1f) * 2.9f;
        Vector3 fromChamber = p - CaveChamber;
        float chamber = (new Vector3(fromChamber.x / CaveChamberRadius, (up - 1.5f) / 7.5f, fromChamber.z / CaveChamberRadius).magnitude - 1f) * 7.5f;
        float blend = Mathf.Clamp01(0.5f + 0.5f * (chamber - tunnel) / 2f);
        float distance = Mathf.Lerp(chamber, tunnel, blend) - 2f * blend * (1f - blend);
        distance += (Mathf.PerlinNoise(p.x * 0.33f + p.y * 0.21f + 50f, p.z * 0.33f - p.y * 0.17f + 80f) - 0.5f) * 1.3f;

        // 床は平らに切る
        return Mathf.Max(distance, -up);
    }

    /// <summary> 地面のうち、洞窟の入口をふさいでいる所なら true を返す。cellSize は、穴を開けるマスの一辺の長さ </summary>
    public static bool IsCaveMouth(Vector2 p, float cellSize)
    {
        var point = new Vector3(p.x, 0f, p.y);
        float side = GetCaveSide(point, out float floor);
        // 手前すぎる所まで開けると、岩の床が届かず、すき間から空が見えてしまう
        float depth = GetCaveDepth(point);
        if (side > 4.2f || depth < 3.2f || depth > 30f) return false;

        // マスの四隅のどこかが床より上に出て、どこかが天井より下にあれば、入口をふさぐ壁になっている
        float min = float.MaxValue;
        float max = float.MinValue;
        for (int i = 0; i < 4; i++)
        {
            float height = GetHeight(p + new Vector2(i % 2 - 0.5f, i / 2 - 0.5f) * cellSize);
            min = Mathf.Min(min, height);
            max = Mathf.Max(max, height);
        }

        // 残った地面が床より高いと、出る時に段差で引っかかるため、少しでも高い所は開ける
        return max > floor + 0.1f && min < floor + 5.2f;
    }

    /// <summary> 深い森の中で 1、森の外で 0 になる割合を返す </summary>
    public static float GetForestRate(Vector2 p)
    {
        float rate = 0f;
        foreach (Vector4 forest in Forests)
        {
            float distance = Vector2.Distance(p, new Vector2(forest.x, forest.z));
            rate = Mathf.Max(rate, 1f - Mathf.SmoothStep(0f, 1f, (distance - forest.w + 6f) / 6f));
        }

        return rate;
    }

    /// <summary> 木や岩を置いてはいけない、寄り道の場所の中なら true を返す </summary>
    public static bool IsLandmarkArea(Vector2 p)
    {
        if (GetDistance(p, GiantTree) < 13f) return true;
        if (GetDistance(p, Lake) < 24f) return true;
        if (GetDistance(p, Spire) < 9f) return true;
        if (GetDistance(p, Camp) < 9f) return true;
        if (GetDistance(p, Arch) < 9f) return true;
        if (GetDistance(p, Lookout) < 9f || IsLookoutView(p)) return true;
        return GetGorgeDistance(p, out _) < 15f;
    }

    /// <summary> 高台から町と山を見る時に、手前で景色をふさぐ場所なら true を返す </summary>
    private static bool IsLookoutView(Vector2 p)
    {
        Vector2 local = p - new Vector2(Lookout.x, Lookout.z);
        return local.magnitude < 60f && Vector2.Dot(local.normalized, LookoutDirection) > 0.45f;
    }

    /// <summary> 始まりの小道を囲む森の中なら true を返す。高台の周りだけは木をなくして、登りきった所で景色が開けるようにする </summary>
    public static bool IsStartForest(Vector2 p)
    {
        const float Width = 21f;            // 小道から何m先まで木を生やすか。岩壁の上まで届かせる
        const float ClearingRadius = 10f;   // 始まりの場所の周りを開けておく広さ。木が近いと、最初の画面をふさぐ
        if (GetDistance(p, StartPath[0]) < ClearingRadius || GetEdgeDistance(p) < CliffWidth + 4f) return false;

        int nearest = 0;
        for (int i = 1; i < StartPath.Length; i++)
        {
            if (GetDistance(p, StartPath[i]) < GetDistance(p, StartPath[nearest])) nearest = i;
        }

        return GetWallRate(p, LookoutDistances[nearest]) > 0.5f && GetDistance(p, StartPath[nearest]) < Width;
    }

    /// <summary>
    /// 始まりの小道と高台を乗せる岩山が、平地から何m盛り上がるかを返す。周りは断崖絶壁になる。<br/>
    /// rate には、岩山の上で 1、外で 0 になる割合が入る
    /// </summary>
    private static float GetLookoutHill(Vector2 p, out float rate)
    {
        const float FloorWidth = 10f;       // 小道の中心から、岩壁のふもとまでの幅
        const float WallWidth = 4.5f;       // 岩壁の厚み。小さいほど切り立つ
        const float WallHeight = 8f;        // 岩壁の高さ。跳んでも登れず、外の景色も見えない高さにする
        const float CliffSlopeWidth = 10f;  // 外側の断崖の厚み
        float totalWeight = 0f;
        float totalHeight = 0f;
        float totalDistance = 0f;
        float nearest = float.MaxValue;
        for (int i = 0; i < StartPath.Length; i++)
        {
            // 近い点ほど強く混ぜる。一番近い点の値だけを使うと、小道の曲がりの内側に段差ができる
            float distance = GetDistance(p, StartPath[i]);
            float weight = 1f / ((distance * distance + 25f) * (distance * distance + 25f));
            totalWeight += weight;
            totalHeight += weight * StartPath[i].y;
            totalDistance += weight * LookoutDistances[i];
            nearest = Mathf.Min(nearest, distance);
        }

        rate = 0f;
        if (nearest > 40f) return 0f;

        // 崖の線を揺らして、まっすぐな壁に見えないようにする
        nearest += (GetFbm(p * 0.11f + new Vector2(40f, 90f)) - 0.5f) * 4f;

        float wall = GetWallRate(p, totalDistance / totalWeight);
        float height = totalHeight / totalWeight + WallHeight * wall * Mathf.SmoothStep(0f, 1f, (nearest - FloorWidth) / WallWidth);

        // 町と山の側だけ、崖のふちを高台の近くに寄せる。遠いと、足元の地面が町を隠してしまう
        Vector2 local = p - new Vector2(Lookout.x, Lookout.z);
        float front = Mathf.SmoothStep(0f, 1f, (Vector2.Dot(local.normalized, LookoutDirection) - 0.2f) / 0.5f);
        float cliffStart = Mathf.Lerp(Mathf.Lerp(13f, 5f, front), 21f, wall);
        rate = 1f - Mathf.SmoothStep(0f, 1f, (nearest - cliffStart) / CliffSlopeWidth);
        // 島のふちの崖にかからないように、手前で平地の高さへ戻す。かかると、島の岩の形まで変わってしまう
        rate *= Mathf.SmoothStep(0f, 1f, (GetEdgeDistance(p) - CliffWidth - 3f) / 8f);
        return (height - GroundHeight) * rate;
    }

    /// <summary> 始まりの岬と、その付け根なら true を返す </summary>
    public static bool IsCape(Vector2 p)
    {
        const float RootWidth = 65f;        // 元の島のふちから何m内側までを、岬に含めるか。高台からの下り道も含める
        return GetCapeRate(Mathf.Atan2(p.y, p.x)) > 0f && p.magnitude > IslandRadius - RootWidth;
    }

    /// <summary>
    /// 始まりの小道を囲む岩壁の高さの割合を返す。高台に出る所で 0 になる。lookoutDistance は、近くの小道から高台までの道のり。<br/>
    /// 山のある右側は、高台のすぐ手前まで壁を残す。先に町だけが見え、進むと風車と山が見えてくるようにするため
    /// </summary>
    private static float GetWallRate(Vector2 p, float lookoutDistance)
    {
        // 小道は東から高台に着くため、右側は北になる
        float right = Mathf.SmoothStep(0f, 1f, (p.y - Lookout.z) / 8f);
        float wall = Mathf.SmoothStep(0f, 1f, (lookoutDistance - Mathf.Lerp(12f, 5f, right)) / 5f);
        // 高台の近くでは、高台より西に壁を作らない。町と風車が隠れてしまうため
        float near = 1f - Mathf.SmoothStep(0f, 1f, (GetDistance(p, Lookout) - 32f) / 12f);
        return wall * Mathf.Lerp(1f, Mathf.SmoothStep(0f, 1f, (p.x - Lookout.x - 1f) / 5f), near);
    }

    /// <summary> 始まりの小道の点ごとに、小道に沿って高台まで歩く距離を返す </summary>
    private static float[] GetLookoutDistances()
    {
        var distances = new float[StartPath.Length];
        for (int i = StartPath.Length - 2; i >= 0; i--) distances[i] = distances[i + 1] + Vector3.Distance(StartPath[i], StartPath[i + 1]);
        return distances;
    }

    /// <summary> 細かい凸凹を除いた、大まかな高さを返す。道の高さの基準になる </summary>
    private static float GetBaseHeight(Vector2 p)
    {
        float mountain = Mathf.Pow(GetMountainRate(p), 1.35f) * MountainHeight;
        // 山のすそが島のふちより外へはみ出さないように、ふちに近いほど低くする
        mountain *= Mathf.SmoothStep(0f, 1f, GetEdgeDistance(p) / 55f);

        float hill = 1f - Mathf.Clamp01((Vector2.Distance(p, WindmillHill) - 10f) / WindmillHillRadius);
        return GroundHeight + mountain + Mathf.SmoothStep(0f, 1f, hill) * WindmillHillHeight + GetLookoutHill(p, out _);
    }

    /// <summary> 山のふもとで 0、山頂の平らな広場で 1 になる割合を返す </summary>
    private static float GetMountainRate(Vector2 p)
    {
        const float SummitRadius = 7f;
        float distance = Mathf.Max(0f, Vector2.Distance(p, MountainCenter) - SummitRadius);
        return Mathf.Clamp01(1f - distance / (MountainRadius - SummitRadius));
    }

    /// <summary> 町の中で 1、町から離れるほど 0 に近づく割合を返す </summary>
    public static float GetTownRate(Vector2 p)
    {
        return 1f - Mathf.SmoothStep(0f, 1f, (Vector2.Distance(p, TownCenter) - TownRadius) / 30f);
    }

    /// <summary> 町の中の道までの距離を返す。広場そのものは含まない </summary>
    public static float GetTownRoadDistance(Vector2 p)
    {
        Vector2 local = p - TownCenter;
        float best = Mathf.Abs(local.magnitude - TownRingRadius);
        foreach (float degree in TownRoadAngles)
        {
            var direction = new Vector2(Mathf.Cos(degree * Mathf.Deg2Rad), Mathf.Sin(degree * Mathf.Deg2Rad));
            float along = Mathf.Clamp(Vector2.Dot(local, direction), 0f, TownRoadLength);
            best = Mathf.Min(best, Vector2.Distance(local, direction * along));
        }

        return best;
    }

    /// <summary> 川の中心線までの距離を返す。水源の池では、池の広さの分だけ短くなる </summary>
    public static float GetRiverDistance(Vector2 p)
    {
        const float PondRadius = 13f;
        float pond = Vector2.Distance(p, River[0]) - PondRadius;
        return Mathf.Max(0f, Mathf.Min(GetDistanceToLine(p, River, out _), pond));
    }

    /// <summary> 一番近い道までの距離を返す。平原の道と山の道の両方を調べる </summary>
    public static float GetPathDistance(Vector2 p)
    {
        float best = GetDistanceToLine(p, PlainPath, out _);
        best *= best;

        foreach (Vector3[] path in MountainPaths)
        {
            foreach (Vector3 point in path)
            {
                float dx = p.x - point.x;
                float dz = p.y - point.z;
                best = Mathf.Min(best, dx * dx + dz * dz);
            }
        }

        return Mathf.Sqrt(best);
    }

    private static float GetDistanceToLine(Vector2 p, Vector2[] line, out Vector2 nearest)
    {
        float best = float.MaxValue;
        nearest = line[0];

        for (int i = 0; i < line.Length - 1; i++)
        {
            Vector2 segment = line[i + 1] - line[i];
            float t = Mathf.Clamp01(Vector2.Dot(p - line[i], segment) / segment.sqrMagnitude);
            Vector2 point = line[i] + segment * t;
            float distance = (p - point).sqrMagnitude;
            if (distance >= best) continue;

            best = distance;
            nearest = point;
        }

        return Mathf.Sqrt(best);
    }

    /// <summary> 大きな起伏に細かい起伏を重ねた、0〜1 くらいの値を返す </summary>
    public static float GetFbm(Vector2 p)
    {
        float value = 0f;
        float amplitude = 0.5f;

        for (int i = 0; i < 4; i++)
        {
            // PerlinNoise は − の座標で左右対称の模様になるため、大きな値を足して避ける
            value += Mathf.PerlinNoise(p.x + 500f, p.y + 500f) * amplitude;
            p = p * 2.03f + new Vector2(17.1f, 9.2f);
            amplitude *= 0.5f;
        }

        return value / 0.9375f;
    }
}
