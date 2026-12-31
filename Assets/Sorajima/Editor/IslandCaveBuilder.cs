using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 滝の裏の洞窟を作る場所。通り道は IslandShape.CavePath、入口の穴は IslandBuilder.SetHoles で開けている。<br/>
/// IslandLandmarkBuilder.CreateAll から呼ばれる。
/// </summary>
public static class IslandCaveBuilder
{
    private const string RootName = "Cave";
    private const float ShellThickness = 2.2f;      // 洞窟を囲む岩の厚み。入口では、この分が岩の門として見える
    private static readonly Color RockColor = new Color(0.43f, 0.41f, 0.45f);
    private static readonly Color DeepColor = new Color(0.13f, 0.15f, 0.27f);

    /// <summary> 洞窟の岩・水晶・明かり・場所の名前が parent の下に置かれる。前に置いた洞窟は消える。地形に穴を開けた後に呼ぶこと </summary>
    public static void CreateAll(Transform parent, Material rock)
    {
        GameObject old = GameObject.Find(RootName);
        if (old != null) Object.DestroyImmediate(old);

        Transform root = IslandBuilder.CreateGroup(RootName, parent, Vector3.zero);
        GameObject wall = IslandBuilder.CreateMeshObject("CaveRock", CreateRockMesh(), rock, root, hasCollider: true);
        // 外の太陽の光が、壁を通り抜けて中に差し込まないようにする
        wall.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.TwoSided;

        PlaceCrystals(root);
        IslandLandmarkBuilder.CreatePlaceName(root, "PlaceName_Cave", "滝裏の洞窟", IslandShape.CavePath[IslandShape.CavePath.Length / 3], 4f);
    }

    /// <summary> 空洞をくり抜いた岩のメッシュを返す。奥へ行くほど、色が青く暗くなる </summary>
    private static Mesh CreateRockMesh()
    {
        var bounds = new Bounds(IslandShape.CavePath[0], Vector3.zero);
        foreach (Vector3 point in IslandShape.CavePath) bounds.Encapsulate(point);
        bounds.Expand(2f * (IslandShape.CaveChamberRadius + ShellThickness + 2f));
        bounds.Encapsulate(IslandShape.CavePath[0] + Vector3.up * (IslandShape.CaveGateHeight + 1f));

        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var triangles = new List<int>();
        SdfMesher.Build(GetRockDistance, bounds, 0.55f, vertices, normals, triangles);

        Vector3 mouth = IslandShape.CavePath[0];
        var colors = new Color[vertices.Count];
        for (int i = 0; i < colors.Length; i++)
        {
            // 入口からの距離で暗くする。太陽の影だけだと、奥まで同じ明るさに見えてしまうため
            float depth = Mathf.SmoothStep(0f, 1f, (Vector3.Distance(vertices[i], mouth) - 9f) / 20f);
            float spot = Mathf.PerlinNoise(vertices[i].x * 0.5f + 30f, vertices[i].z * 0.5f + vertices[i].y * 0.4f) * 0.16f - 0.08f;
            colors[i] = Color.Lerp(RockColor, DeepColor, depth) * (1f + spot);
        }

        var mesh = new Mesh { name = "CaveRock", indexFormat = IndexFormat.UInt32 };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetColors(colors);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary> 洞窟を囲む岩の表面までの距離を返す。岩の中ではマイナスになる </summary>
    private static float GetRockDistance(Vector3 p)
    {
        float hollow = IslandShape.GetCaveDistance(p);
        float shell = Mathf.Max(Mathf.Min(hollow - ShellThickness, IslandShape.GetCaveGate(p)), -hollow);

        // 入口の手前を、門の表に沿って切り落として、空洞を外とつなげる。床だけは、外の地面の下まで伸ばしてすき間をなくす
        float up = p.y - IslandShape.CavePath[0].y;
        float depth = IslandShape.GetCaveDepth(p);
        if (up > 0.05f) return Mathf.Max(shell, IslandShape.GetCaveGateDistance(up) - 0.3f - depth);

        // 床の先は坂にして、外の地面へなだらかにつなげる。段差のままだと、引っかかって入れない
        float edge = depth - (IslandShape.CaveMouthDistance - 2.2f);
        return Mathf.Max(shell, Mathf.Max(-edge, up + 0.5f - edge * 0.4f));
    }

    /// <summary> 広間と通路に、光る水晶のかたまりを置く </summary>
    private static void PlaceCrystals(Transform root)
    {
        Material material = IslandBuilder.GetMaterial("Crystal", "Sorajima/WindFeather", m =>
        {
            m.SetColor("_RimColor", new Color(0.5f, 0.75f, 1.3f));
            m.SetFloat("_Brightness", 1.15f);
        });

        Vector3 center = IslandShape.CaveChamber;
        for (int i = 0; i < 7; i++)
        {
            // 入口から見て正面と左右の壁ぎわに並べる
            Vector3 toMouth = Vector3.ProjectOnPlane(IslandShape.CavePath[0] - center, Vector3.up).normalized;
            Vector3 direction = Quaternion.Euler(0f, 180f + (i - 3) * 40f, 0f) * toMouth;
            CreateCrystal(root, center + direction * (IslandShape.CaveChamberRadius - 1.6f), direction, 0.85f + i % 3 * 0.3f, i, material, hasLight: i % 2 == 1);
        }

        // 通路の途中に1つ置いて、奥に何かあると気付けるようにする
        Vector3[] path = IslandShape.CavePath;
        int middle = path.Length / 2;
        Vector3 side = Vector3.Cross(Vector3.up, (path[middle + 1] - path[middle]).normalized);
        CreateCrystal(root, path[middle] + side * 2.1f, side, 0.6f, 9, material, hasLight: true);
    }

    /// <summary> direction（壁の方）へ少し傾いた、水晶の束を1つ置く </summary>
    private static void CreateCrystal(Transform parent, Vector3 position, Vector3 direction, float size, int seed, Material material, bool hasLight)
    {
        var pen = new MeshPen(seed + 50);
        for (int i = 0; i < 6; i++)
        {
            float height = (i == 0 ? 2.1f : pen.Range(0.7f, 1.5f)) * size;
            float radius = height * 0.15f;
            Color color = Color.Lerp(new Color(0.30f, 0.62f, 0.95f), new Color(0.66f, 0.48f, 0.95f), pen.Range(0f, 1f));
            Quaternion tilt = i == 0 ? Quaternion.identity : Quaternion.Euler(pen.Range(14f, 38f), 0f, 0f);
            pen.Push(Vector3.down * 0.25f, Quaternion.Euler(0f, i * 72f, 0f) * tilt);
            pen.Cylinder(Vector3.zero, radius * 0.8f, radius, height * 0.72f, 6, color, 0.12f);
            pen.Cylinder(Vector3.up * height * 0.72f, radius, 0.01f, height * 0.28f, 6, Color.Lerp(color, Color.white, 0.35f), 0.12f);
            pen.Pop();
        }

        GameObject crystal = IslandBuilder.CreateMeshObject("Crystal", pen.ToMesh("Crystal" + seed), material, parent, hasCollider: true);
        position.y = IslandShape.GetCaveFloor(position);
        crystal.transform.SetPositionAndRotation(position, Quaternion.LookRotation(direction) * Quaternion.Euler(-8f, 0f, 0f));
        if (!hasLight) return;

        Transform lightObject = IslandBuilder.CreateGroup("CrystalLight", crystal.transform, Vector3.zero);
        lightObject.position = position + Vector3.up * 1.8f - direction * 0.8f;
        var light = lightObject.gameObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(0.55f, 0.75f, 1f);
        light.range = 8f;
        light.intensity = 6f;
        light.shadows = LightShadows.None;
    }
}
