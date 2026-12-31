using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// 「表面までの距離」を返す式から、なめらかなメッシュを作る場所。<br/>
/// 距離は、形の外側で＋、内側で−、表面で 0 になる（SDF と呼ばれる表し方）。
/// 丸い形どうしを継ぎ目なくつなげられるため、人の体や服に向いている。
/// </summary>
public static class SdfMesher
{
    /// <summary> bounds の範囲を voxel の細かさで調べ、表面の頂点・外向きの法線・三角形をリストの後ろに足す </summary>
    public static void Build(System.Func<Vector3, float> sdf, Bounds bounds, float voxel, List<Vector3> vertices, List<Vector3> normals, List<int> triangles)
    {
        var count = new Vector3Int(Mathf.CeilToInt(bounds.size.x / voxel) + 1, Mathf.CeilToInt(bounds.size.y / voxel) + 1, Mathf.CeilToInt(bounds.size.z / voxel) + 1);
        Vector3 min = bounds.min;
        int stepY = count.x;
        int stepZ = count.x * count.y;

        // ① 全ての格子点で距離を調べる。数が多いため、並列に計算する
        var values = new float[stepZ * count.z];
        Parallel.For(0, count.z, z =>
        {
            for (int y = 0; y < count.y; y++)
            {
                for (int x = 0; x < count.x; x++) values[x + y * stepY + z * stepZ] = sdf(min + new Vector3(x, y, z) * voxel);
            }
        });

        // ② 表面が通るマスに、頂点を1つずつ置く
        int firstVertex = vertices.Count;
        var cellVertices = new int[values.Length];
        var corners = new float[8];
        for (int z = 0; z < count.z - 1; z++)
        {
            for (int y = 0; y < count.y - 1; y++)
            {
                for (int x = 0; x < count.x - 1; x++)
                {
                    int index = x + y * stepY + z * stepZ;
                    cellVertices[index] = -1;

                    int insideCount = 0;
                    for (int i = 0; i < 8; i++)
                    {
                        corners[i] = values[index + (i & 1) + (i >> 1 & 1) * stepY + (i >> 2 & 1) * stepZ];
                        if (corners[i] < 0f) insideCount++;
                    }

                    if (insideCount == 0 || insideCount == 8) continue;

                    cellVertices[index] = vertices.Count;
                    vertices.Add(min + (new Vector3(x, y, z) + GetCrossingCenter(corners)) * voxel);
                }
            }
        }

        // ③ 頂点を本当の表面へ寄せ、法線を求める。寄せないと、格子の形がうっすら段になって見える
        var points = vertices.GetRange(firstVertex, vertices.Count - firstVertex).ToArray();
        var pointNormals = new Vector3[points.Length];
        Parallel.For(0, points.Length, i =>
        {
            Vector3 p = points[i];
            for (int j = 0; j < 2; j++) p -= GetNormal(sdf, p, voxel * 0.3f) * Mathf.Clamp(sdf(p), -voxel * 0.5f, voxel * 0.5f);
            points[i] = p;
            pointNormals[i] = GetNormal(sdf, p, voxel * 0.5f);
        });

        for (int i = 0; i < points.Length; i++) vertices[firstVertex + i] = points[i];
        normals.AddRange(pointNormals);

        // ④ 内側と外側の境目になっている格子の辺ごとに、周りの4マスの頂点をつないで面を張る
        int[] steps = { 1, stepY, stepZ };
        for (int z = 1; z < count.z - 1; z++)
        {
            for (int y = 1; y < count.y - 1; y++)
            {
                for (int x = 1; x < count.x - 1; x++)
                {
                    int index = x + y * stepY + z * stepZ;
                    bool isInside = values[index] < 0f;
                    for (int axis = 0; axis < 3; axis++)
                    {
                        if (isInside == values[index + steps[axis]] < 0f) continue;

                        int u = steps[(axis + 1) % 3];
                        int v = steps[(axis + 2) % 3];
                        int a = cellVertices[index - u - v];
                        int b = cellVertices[index - v];
                        int c = cellVertices[index];
                        int d = cellVertices[index - u];

                        // [重要] : 面の表が、必ず外側を向く順番にする。逆にすると、外側が透けて内側が見えてしまう
                        if (isInside) triangles.AddRange(new[] { a, b, c, a, c, d });

                        else triangles.AddRange(new[] { a, c, b, a, d, c });
                    }
                }
            }
        }
    }

    /// <summary> マスの12本の辺のうち、表面と交わる点の平均を返す。値は 0〜1 </summary>
    private static Vector3 GetCrossingCenter(float[] corners)
    {
        Vector3 sum = Vector3.zero;
        int crossingCount = 0;
        for (int i = 0; i < 8; i++)
        {
            for (int axis = 0; axis < 3; axis++)
            {
                int j = i | 1 << axis;
                if (j == i || corners[i] < 0f == corners[j] < 0f) continue;

                var from = new Vector3(i & 1, i >> 1 & 1, i >> 2 & 1);
                from[axis] = corners[i] / (corners[i] - corners[j]);
                sum += from;
                crossingCount++;
            }
        }

        return sum / crossingCount;
    }

    /// <summary> 表面から外へ向かう、長さ1の向きを返す </summary>
    public static Vector3 GetNormal(System.Func<Vector3, float> sdf, Vector3 p, float step)
    {
        return new Vector3(
            sdf(new Vector3(p.x + step, p.y, p.z)) - sdf(new Vector3(p.x - step, p.y, p.z)),
            sdf(new Vector3(p.x, p.y + step, p.z)) - sdf(new Vector3(p.x, p.y - step, p.z)),
            sdf(new Vector3(p.x, p.y, p.z + step)) - sdf(new Vector3(p.x, p.y, p.z - step))).normalized;
    }

    // ここから下は、形の部品とつなぎ方

    /// <summary> 2点をつなぐ、両端の太さが違う丸い棒 </summary>
    public static float Limb(Vector3 p, Vector3 from, Vector3 to, float fromRadius, float toRadius)
    {
        Vector3 axis = to - from;
        float t = Mathf.Clamp01(Vector3.Dot(p - from, axis) / axis.sqrMagnitude);
        return (p - from - axis * t).magnitude - Mathf.Lerp(fromRadius, toRadius, t);
    }

    /// <summary> 縦・横・奥行きの半径が違う球 </summary>
    public static float Ellipsoid(Vector3 p, Vector3 center, Vector3 radius)
    {
        p -= center;
        float near = new Vector3(p.x / radius.x, p.y / radius.y, p.z / radius.z).magnitude;
        float slope = new Vector3(p.x / (radius.x * radius.x), p.y / (radius.y * radius.y), p.z / (radius.z * radius.z)).magnitude;
        return slope < 0.0001f ? -Mathf.Min(radius.x, radius.y, radius.z) : near * (near - 1f) / slope;
    }

    /// <summary> 角を round の半径で丸めた箱。size は中心から面までの長さで、丸みの分も含む </summary>
    public static float RoundBox(Vector3 p, Vector3 size, float round)
    {
        float x = Mathf.Abs(p.x) - size.x + round;
        float y = Mathf.Abs(p.y) - size.y + round;
        float z = Mathf.Abs(p.z) - size.z + round;
        float outside = new Vector3(Mathf.Max(x, 0f), Mathf.Max(y, 0f), Mathf.Max(z, 0f)).magnitude;
        return outside + Mathf.Min(Mathf.Max(x, y, z), 0f) - round;
    }

    /// <summary> 2つの形を足す。つなぎ目が blend の幅だけなめらかになる </summary>
    public static float Join(float a, float b, float blend)
    {
        float h = Mathf.Max(blend - Mathf.Abs(a - b), 0f) / blend;
        return Mathf.Min(a, b) - h * h * blend * 0.25f;
    }

    /// <summary> 2つの形が重なった所だけを残す。「a から b をくり抜く」時は、b の符号を逆にして渡す </summary>
    public static float Cut(float a, float b, float blend) => -Join(-a, -b, blend);
}
