using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 箱や円柱を次々に足して、1つのメッシュにまとめる道具。建物や小物を作るために使う。<br/>
/// 面ごとに頂点を分けるので、角のくっきりした見た目になる。
/// </summary>
public class MeshPen
{
    /// <summary> 足し終えた面。同じ平面に重なる面を探すために覚えておく </summary>
    private struct Face
    {
        public Vector3 Normal;
        public float Distance;      // 原点から平面までの距離
        public Vector3[] Points;
        public Color Color;
    }

    private const float LayerGap = 0.003f;      // 重なった面を手前にずらす長さ（m）。見た目では分からず、ちらつきは止まる幅

    private readonly Dictionary<Vector3Int, List<Face>> facesByNormal = new Dictionary<Vector3Int, List<Face>>();
    private readonly List<Vector3> vertices = new List<Vector3>();
    private readonly List<Color> colors = new List<Color>();
    private readonly List<int> solidTriangles = new List<int>();
    private readonly List<int> glowTriangles = new List<int>();     // 窓など、夜に光る面
    private readonly Stack<Matrix4x4> matrices = new Stack<Matrix4x4>();
    private readonly System.Random random;
    private Matrix4x4 matrix = Matrix4x4.identity;

    public MeshPen(int seed) => random = new System.Random(seed);

    /// <summary> 光る面を1つでも足していれば true。true の時は、マテリアルが2つ必要になる </summary>
    public bool HasGlow => glowTriangles.Count > 0;

    public float Range(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());

    /// <summary> この後に足す形が、position と rotation の分だけ動いた所に置かれる。使い終わったら Pop を呼ぶこと </summary>
    public void Push(Vector3 position, Quaternion rotation)
    {
        matrices.Push(matrix);
        matrix *= Matrix4x4.TRS(position, rotation, Vector3.one);
    }

    public void Push(Vector3 position, float yaw = 0f) => Push(position, Quaternion.Euler(0f, yaw, 0f));

    public void Pop() => matrix = matrices.Pop();

    /// <summary> 明るさを少しだけばらつかせた色を返す。同じ色が並ぶと、のっぺりして見えるため </summary>
    public Color Vary(Color color, float amount = 0.08f)
    {
        float rate = 1f + Range(-amount, amount);
        return new Color(color.r * rate, color.g * rate, color.b * rate, 1f);
    }

    public void Box(Vector3 center, Vector3 size, Color color) => Box(center, size, Quaternion.identity, color);

    public void Box(Vector3 center, Vector3 size, Quaternion rotation, Color color, bool isGlow = false)
    {
        Vector3 x = rotation * Vector3.right * (size.x / 2f);
        Vector3 y = rotation * Vector3.up * (size.y / 2f);
        Vector3 z = rotation * Vector3.forward * (size.z / 2f);
        foreach (float s in new[] { -1f, 1f })
        {
            AddFace(center, color, isGlow, center + x * s - y - z, center + x * s + y - z, center + x * s + y + z, center + x * s - y + z);
            AddFace(center, color, isGlow, center + y * s - x - z, center + y * s + x - z, center + y * s + x + z, center + y * s - x + z);
            AddFace(center, color, isGlow, center + z * s - x - y, center + z * s + x - y, center + z * s + x + y, center + z * s - x + y);
        }
    }

    /// <summary> 夜に光るガラスを足す。1枚ごとに、明かりがつく時刻が少しずつ変わる </summary>
    public void Glass(Vector3 center, Vector3 size)
    {
        // シェーダーが a の値を、明かりがつく順番として使う
        Box(center, size, Quaternion.identity, new Color(0.46f, 0.64f, 0.76f, Range(0f, 1f)), isGlow: true);
    }

    /// <summary> 2点をつなぐ角材を足す </summary>
    public void Beam(Vector3 from, Vector3 to, float width, Color color) => Beam(from, to, width, width, color);

    public void Beam(Vector3 from, Vector3 to, float width, float thickness, Color color)
    {
        Vector3 direction = to - from;
        Vector3 up = Mathf.Abs(direction.normalized.z) > 0.9f ? Vector3.up : Vector3.forward;
        Box((from + to) / 2f, new Vector3(width, thickness, direction.magnitude), Quaternion.LookRotation(direction, up), color);
    }

    /// <summary> xy 平面に描いた、へこみのない多角形を、z0 から z1 まで押し出した形を足す </summary>
    public void Prism(Vector2[] polygon, float z0, float z1, Color color)
    {
        Vector3 center = Vector3.zero;
        foreach (Vector2 p in polygon) center += new Vector3(p.x, p.y, (z0 + z1) / 2f) / polygon.Length;

        AddFace(center, color, false, System.Array.ConvertAll(polygon, p => new Vector3(p.x, p.y, z0)));
        AddFace(center, color, false, System.Array.ConvertAll(polygon, p => new Vector3(p.x, p.y, z1)));
        for (int i = 0; i < polygon.Length; i++)
        {
            Vector2 a = polygon[i];
            Vector2 b = polygon[(i + 1) % polygon.Length];
            AddFace(center, color, false, new Vector3(a.x, a.y, z0), new Vector3(b.x, b.y, z0), new Vector3(b.x, b.y, z1), new Vector3(a.x, a.y, z1));
        }
    }

    /// <summary>
    /// 円く並べる石を1つ足す。中心から見て degree 度の幅を持つ台形で、+z の方向に置く。<br/>
    /// 隣の石とぴったり合うので、四角い石を並べた時のように角が重ならない。gap は隣の石とのすき間（m）
    /// </summary>
    public void RingStone(float innerRadius, float outerRadius, float bottom, float top, float degree, float gap, Color color)
    {
        float slope = Mathf.Tan(degree / 2f * Mathf.Deg2Rad);
        float inner = innerRadius * slope - gap / 2f;
        float outer = outerRadius * slope - gap / 2f;
        // 横に倒して、多角形の y を外へ向かう方向として使う
        Push(Vector3.zero, Quaternion.Euler(90f, 0f, 0f));
        Prism(new[] { new Vector2(-inner, innerRadius), new Vector2(inner, innerRadius), new Vector2(outer, outerRadius), new Vector2(-outer, outerRadius) }, -top, -bottom, color);
        Pop();
    }

    /// <summary> 上下で太さの違う円柱を足す。segments を 4 にすると四角い塔、topRadius を 0 にすると、とがった屋根になる </summary>
    public void Cylinder(Vector3 bottom, float bottomRadius, float topRadius, float height, int segments, Color color, float varyAmount = 0f, bool isGlow = false)
    {
        var low = new Vector3[segments];
        var high = new Vector3[segments];
        for (int i = 0; i < segments; i++)
        {
            float angle = (i + 0.5f) * Mathf.PI * 2f / segments;
            var direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            low[i] = bottom + direction * bottomRadius;
            high[i] = bottom + direction * topRadius + Vector3.up * height;
        }

        Vector3 center = bottom + Vector3.up * (height / 2f);
        for (int i = 0; i < segments; i++)
        {
            int next = (i + 1) % segments;
            Color side = varyAmount > 0f ? Vary(color, varyAmount) : color;
            if (topRadius < 0.001f) AddFace(center, side, isGlow, low[i], low[next], high[i]);

            else AddFace(center, side, isGlow, low[i], low[next], high[next], high[i]);
        }

        AddFace(center, color, isGlow, low);
        if (topRadius >= 0.001f) AddFace(center, color, isGlow, high);
    }

    /// <summary> 平らな面を1枚足す。solidCenter から見て外側が表になる </summary>
    private void AddFace(Vector3 solidCenter, Color color, bool isGlow, params Vector3[] points)
    {
        Vector3 normal = Vector3.Cross(points[1] - points[0], points[2] - points[0]);
        // 点の並びの向きを気にせず呼べるように、裏向きなら逆にする
        if (Vector3.Dot(normal, points[0] - solidCenter) < 0f) System.Array.Reverse(points);

        for (int i = 0; i < points.Length; i++) points[i] = matrix.MultiplyPoint3x4(points[i]);
        SeparateFromOverlap(points, color);

        int first = vertices.Count;
        foreach (Vector3 point in points)
        {
            vertices.Add(point);
            // 頂点カラーは、マテリアルの色と違って自動では計算用の色に直されない
            Color linear = color.linear;
            linear.a = color.a;
            colors.Add(linear);
        }

        List<int> triangles = isGlow ? glowTriangles : solidTriangles;
        for (int i = 1; i < points.Length - 1; i++) triangles.AddRange(new[] { first, first + i, first + i + 1 });
    }

    /// <summary>
    /// 同じ平面に、色の違う面が先にあって重なる時は、points が少し手前へずれる。<br/>
    /// ずらさないと、どちらが手前か決まらず、視点を動かした時に2つの色がちらつく
    /// </summary>
    private void SeparateFromOverlap(Vector3[] points, Color color)
    {
        Vector3 normal = Vector3.Cross(points[1] - points[0], points[2] - points[0]).normalized;
        Vector3Int key = Vector3Int.RoundToInt(normal * 40f + Vector3.one * 0.137f);
        if (!facesByNormal.TryGetValue(key, out List<Face> faces)) facesByNormal[key] = faces = new List<Face>();

        // ずらした先でまた別の面と重なることがあるため、空いている所まで繰り返す
        const int MaxLayers = 12;
        float distance = Vector3.Dot(normal, points[0]);
        for (int layer = 0; layer < MaxLayers; layer++)
        {
            bool isHidden = faces.Exists(face => Mathf.Abs(face.Distance - distance) < LayerGap * 0.9f && face.Color != color
                && Vector3.Dot(face.Normal, normal) > 0.9999f && IsOverlapping(face.Points, points, normal));
            if (!isHidden) break;

            for (int i = 0; i < points.Length; i++) points[i] += normal * LayerGap;
            distance += LayerGap;
        }

        faces.Add(new Face { Normal = normal, Distance = distance, Points = points, Color = color });
    }

    /// <summary> 同じ平面にある、へこみのない2つの多角形が重なっていれば true。ふちが触れているだけなら false </summary>
    private static bool IsOverlapping(Vector3[] a, Vector3[] b, Vector3 normal)
    {
        const float Tolerance = 0.002f;
        foreach (Vector3[] polygon in new[] { a, b })
        {
            for (int i = 0; i < polygon.Length; i++)
            {
                // どれか1つの辺の外側に、相手が全て出ていれば、重なっていない
                Vector3 outward = Vector3.Cross(polygon[(i + 1) % polygon.Length] - polygon[i], normal).normalized;
                if (outward == Vector3.zero) continue;

                Vector3[] other = polygon == a ? b : a;
                float edge = Vector3.Dot(outward, polygon[i]);
                if (System.Array.TrueForAll(other, point => Vector3.Dot(outward, point) > edge - Tolerance)) return false;
            }
        }

        return true;
    }

    /// <summary> ここまでに足した形をまとめたメッシュを返す。光る面があれば、2番目のサブメッシュに入る </summary>
    public Mesh ToMesh(string name)
    {
        var mesh = new Mesh { name = name };
        if (vertices.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(vertices);
        mesh.SetColors(colors);
        mesh.subMeshCount = HasGlow ? 2 : 1;
        mesh.SetTriangles(solidTriangles, 0);
        if (HasGlow) mesh.SetTriangles(glowTriangles, 1);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}
