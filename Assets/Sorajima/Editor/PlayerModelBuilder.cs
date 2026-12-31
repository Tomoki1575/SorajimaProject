using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static SdfMesher;

/// <summary>
/// 主人公の見た目（体・顔・服・骨・グライダー）を作る場所。IslandBuilder から呼ばれる。<br/>
/// 形は右半分の数値だけを書き、手足や目は左右対称に写して両側を作る。単位は m で、足の裏が y = 0、正面が +z。
/// </summary>
public static partial class PlayerModelBuilder
{
    private const string PlayerPrefabPath = IslandBuilder.PrefabFolder + "/Player.prefab";

    /// <summary> 骨の番号。Left は、Right のすぐ次に並べる（左右を写す時に +1 するため） </summary>
    private enum Bone
    {
        Hips, Spine, Chest, Neck, Head, ScarfUpper, ScarfLower,
        RightUpperArm, LeftUpperArm, RightLowerArm, LeftLowerArm, RightHand, LeftHand, RightFingers, LeftFingers,
        RightUpperLeg, LeftUpperLeg, RightLowerLeg, LeftLowerLeg, RightFoot, LeftFoot, RightEyelid, LeftEyelid,
    }

    private enum Skin
    {
        Face, Hair, Coat, Trim, Pants, Leather, Boots, Scarf, Metal, Eye, Glass,
    }

    /// <summary> 1つの服や体の部品。Sdf は表面までの距離を返す式 </summary>
    private class Part
    {
        public Skin Skin;
        public float Voxel;                             // 細かさ。小さいほどなめらかで、重い
        public Bounds Bounds;
        public bool IsMirrored;                         // 左右に1つずつ作るか
        public bool IsArm;                              // 腕の部品か。腕の影を胴に焼き付けないために使う
        public System.Func<Vector3, float> Sdf;
        public System.Func<Vector3, BoneWeight> Weight;
        public System.Func<Vector3, Color> Tint;        // 場所ごとに色を変えたい時だけ入れる
    }

    /// <summary> 作っている途中のメッシュ </summary>
    private class MeshData
    {
        public readonly List<Vector3> Vertices = new List<Vector3>();
        public readonly List<Vector3> Normals = new List<Vector3>();
        public readonly List<Color> Colors = new List<Color>();
        public readonly List<BoneWeight> Weights = new List<BoneWeight>();
        public readonly List<int>[] Triangles = new List<int>[System.Enum.GetValues(typeof(Skin)).Length];
    }

    // 目の設定
    private static readonly Vector3 EyeCenter = new Vector3(0.0350f, 1.5260f, 0.0470f);
    private const float EyeRadius = 0.0330f;
    private const float EyeOpenWidth = 0.0195f;         // 目の開いた所の、中心から端までの幅
    private const float EyeOpenHeight = 0.0150f;
    private const float EyelidOpenAngle = -78f;         // まぶたを、おでこの中へしまう角度

    private const float HeadScale = 1.07f;              // 頭全体を何倍にするか。少し大きくすると、幼く愛嬌が出る

    private static readonly Dictionary<Bone, Vector3> Joints = new Dictionary<Bone, Vector3>
    {
        { Bone.Hips, new Vector3(0f, 0.86f, 0f) },
        { Bone.Spine, new Vector3(0f, 1f, 0f) },
        { Bone.Chest, new Vector3(0f, 1.14f, 0f) },
        { Bone.Neck, new Vector3(0f, 1.36f, -0.015f) },
        { Bone.Head, new Vector3(0f, 1.43f, -0.01f) },
        { Bone.ScarfUpper, new Vector3(0.03f, 1.375f, -0.085f) },
        { Bone.ScarfLower, new Vector3(0.045f, 1.18f, -0.135f) },
        { Bone.RightUpperArm, new Vector3(0.166f, 1.293f, -0.01f) },
        { Bone.RightLowerArm, new Vector3(0.196f, 1.050f, -0.016f) },
        { Bone.RightHand, new Vector3(0.212f, 0.835f, 0.008f) },
        { Bone.RightFingers, new Vector3(0.211f, 0.764f, 0.010f) },
        { Bone.RightUpperLeg, new Vector3(0.082f, 0.84f, 0f) },
        { Bone.RightLowerLeg, new Vector3(0.09f, 0.455f, 0.006f) },
        { Bone.RightFoot, new Vector3(0.094f, 0.085f, -0.014f) },
        { Bone.RightEyelid, ScaleHead(EyeCenter, 1f) },
    };

    /// <summary> 今の Player.prefab の見た目だけを作り直す。移動の速さなど、Inspector で変えた値は残る </summary>
    [MenuItem("空島/主人公の見た目だけ作り直す")]
    public static void RebuildVisual()
    {
        GameObject player = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);

        Transform old = player.transform.Find("Visual");
        if (old != null) Object.DestroyImmediate(old.gameObject);

        CreateVisual(player.transform);
        PrefabUtility.SaveAsPrefabAsset(player, PlayerPrefabPath);
        PrefabUtility.UnloadPrefabContents(player);
        AssetDatabase.SaveAssets();
        Debug.Log("[Player] 主人公の見た目を作り直しました : " + PlayerPrefabPath);
    }

    /// <summary> player の子に Visual を作り、PlayerVisualScript までつなぐ。player には PlayerMoveScript が付いている必要がある </summary>
    public static void CreateVisual(Transform player)
    {
        Transform visual = IslandBuilder.CreateGroup("Visual", player, Vector3.zero);
        Transform body = IslandBuilder.CreateGroup("Body", visual, Vector3.zero);
        Transform[] bones = CreateBones(body);

        var model = new GameObject("Model").AddComponent<SkinnedMeshRenderer>();
        model.transform.SetParent(body, worldPositionStays: false);
        model.sharedMesh = IslandBuilder.SaveMesh(CreateMesh("PlayerModel", bones, model.transform, CreateParts()));
        model.bones = bones;
        // メッシュは、まぶたを閉じた形で作っている。ふだんは開けておく
        bones[(int)Bone.RightEyelid].localRotation = Quaternion.Euler(EyelidOpenAngle, 0f, 0f);
        bones[(int)Bone.LeftEyelid].localRotation = Quaternion.Euler(EyelidOpenAngle, 0f, 0f);
        model.rootBone = bones[(int)Bone.Hips];
        model.sharedMaterials = CreateMaterials();
        // 手足を伸ばしても、画面の端で急に消えないように広めに取る
        model.localBounds = new Bounds(Vector3.up * 0.1f, new Vector3(2f, 2.4f, 2f));

        var visualScript = visual.gameObject.AddComponent<PlayerVisualScript>();
        IslandBuilder.SetReference(visualScript, "playerMove", player.GetComponent<PlayerMoveScript>());
        IslandBuilder.SetReference(visualScript, "body", body);
        foreach (Bone bone in System.Enum.GetValues(typeof(Bone)))
        {
            // 変数名は、骨の名前の頭文字を小文字にしたもの
            string name = bone.ToString();
            IslandBuilder.SetReference(visualScript, char.ToLowerInvariant(name[0]) + name.Substring(1), bones[(int)bone]);
        }

        CreateGlider(body, visualScript);
        CreateContactShadows(visual, player, bones);
        IslandBattleBuilder.AddSword(player.gameObject);
    }

    /// <summary> 両足と体の下に置く影を作り、ContactShadowScript につなぐ </summary>
    private static void CreateContactShadows(Transform visual, Transform player, Transform[] bones)
    {
        Transform group = IslandBuilder.CreateGroup("ContactShadows", visual, Vector3.zero);
        Material material = IslandBuilder.GetMaterial("ContactShadow", "Sorajima/ContactShadow");
        Mesh mesh = IslandBuilder.SaveMesh(IslandMeshFactory.CreateGroundQuad());

        var script = group.gameObject.AddComponent<ContactShadowScript>();
        IslandBuilder.SetReference(script, "player", player);
        IslandBuilder.SetReference(script, "rightFoot", bones[(int)Bone.RightFoot]);
        IslandBuilder.SetReference(script, "leftFoot", bones[(int)Bone.LeftFoot]);
        IslandBuilder.SetReference(script, "rightFootShadow", CreateShadow("RightFootShadow", new Vector2(0.24f, 0.42f)));
        IslandBuilder.SetReference(script, "leftFootShadow", CreateShadow("LeftFootShadow", new Vector2(0.24f, 0.42f)));
        IslandBuilder.SetReference(script, "bodyShadow", CreateShadow("BodyShadow", new Vector2(0.95f, 0.95f)));

        Renderer CreateShadow(string name, Vector2 size)
        {
            GameObject shadow = IslandBuilder.CreateMeshObject(name, mesh, material, group, hasCollider: false);
            shadow.transform.localPosition = Vector3.up * 0.01f;
            shadow.transform.localScale = new Vector3(size.x, 1f, size.y);
            var renderer = shadow.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return renderer;
        }
    }

    private static Transform[] CreateBones(Transform body)
    {
        var parents = new Dictionary<Bone, Bone>
        {
            { Bone.Spine, Bone.Hips }, { Bone.Chest, Bone.Spine }, { Bone.Neck, Bone.Chest }, { Bone.Head, Bone.Neck },
            { Bone.ScarfUpper, Bone.Chest }, { Bone.ScarfLower, Bone.ScarfUpper },
            { Bone.RightUpperArm, Bone.Chest }, { Bone.RightLowerArm, Bone.RightUpperArm }, { Bone.RightHand, Bone.RightLowerArm }, { Bone.RightFingers, Bone.RightHand },
            { Bone.LeftUpperArm, Bone.Chest }, { Bone.LeftLowerArm, Bone.LeftUpperArm }, { Bone.LeftHand, Bone.LeftLowerArm }, { Bone.LeftFingers, Bone.LeftHand },
            { Bone.RightUpperLeg, Bone.Hips }, { Bone.RightLowerLeg, Bone.RightUpperLeg }, { Bone.RightFoot, Bone.RightLowerLeg },
            { Bone.LeftUpperLeg, Bone.Hips }, { Bone.LeftLowerLeg, Bone.LeftUpperLeg }, { Bone.LeftFoot, Bone.LeftLowerLeg },
            { Bone.RightEyelid, Bone.Head }, { Bone.LeftEyelid, Bone.Head },
        };

        var bones = new Transform[System.Enum.GetValues(typeof(Bone)).Length];
        foreach (Bone bone in System.Enum.GetValues(typeof(Bone))) bones[(int)bone] = new GameObject(bone.ToString()).transform;

        foreach (Bone bone in System.Enum.GetValues(typeof(Bone)))
        {
            Transform parent = parents.TryGetValue(bone, out Bone parentBone) ? bones[(int)parentBone] : body;
            bones[(int)bone].SetParent(parent, worldPositionStays: false);
        }

        // 親から順に並んでいるとは限らないため、親子をつなぎ終えてから位置を入れる
        foreach (Bone bone in System.Enum.GetValues(typeof(Bone)))
        {
            Vector3 position = GetJoint(bone);
            if (parents.TryGetValue(bone, out Bone parentBone)) position -= GetJoint(parentBone);
            bones[(int)bone].localPosition = position;
        }

        return bones;
    }

    private static Vector3 GetJoint(Bone bone)
    {
        if (Joints.TryGetValue(bone, out Vector3 joint)) return joint;
        // 表にない Left の骨は、1つ前の Right を左右に写す
        return Mirror(Joints[bone - 1]);
    }

    /// <summary> 頭の付け根を中心に大きくした位置を返す。rate が 0 なら動かさない </summary>
    private static Vector3 ScaleHead(Vector3 p, float rate)
    {
        var root = new Vector3(0f, 1.43f, -0.01f);      // Joints の Head と同じ位置
        return root + (p - root) * Mathf.Lerp(1f, HeadScale, rate);
    }

    private static Vector3 Mirror(Vector3 p) => new Vector3(-p.x, p.y, p.z);

    private static Material[] CreateMaterials()
    {
        // 順番は Skin の並びと同じにする
        var cloth = new Vector3(420f, 420f, 420f);
        var knit = new Vector3(170f, 330f, 170f);
        var hairGrain = new Vector3(420f, 28f, 420f);
        return new[]
        {
            CreateMaterial("PlayerSkin", new Color(1f, 0.82f, 0.71f), new Color(0.84f, 0.72f, 0.76f), 0.30f, gloss: 0.04f, sharpness: 14f, grain: 0f, cloth),
            CreateMaterial("PlayerHair", new Color(0.47f, 0.28f, 0.16f), new Color(0.58f, 0.48f, 0.58f), 0.22f, gloss: 0.22f, sharpness: 22f, grain: 0.55f, hairGrain),
            CreateMaterial("PlayerCoat", new Color(0.17f, 0.33f, 0.50f), new Color(0.50f, 0.53f, 0.72f), 0.20f, gloss: 0.03f, sharpness: 8f, grain: 0.34f, cloth),
            CreateMaterial("PlayerTrim", new Color(0.85f, 0.79f, 0.66f), new Color(0.56f, 0.56f, 0.70f), 0.20f, gloss: 0.03f, sharpness: 8f, grain: 0.25f, cloth),
            CreateMaterial("PlayerPants", new Color(0.40f, 0.35f, 0.29f), new Color(0.50f, 0.50f, 0.66f), 0.20f, gloss: 0.02f, sharpness: 8f, grain: 0.36f, cloth),
            CreateMaterial("PlayerBag", new Color(0.52f, 0.32f, 0.18f), new Color(0.48f, 0.45f, 0.58f), 0.18f, gloss: 0.22f, sharpness: 26f, grain: 0.42f, cloth * 0.5f),
            CreateMaterial("PlayerBoots", new Color(0.29f, 0.19f, 0.13f), new Color(0.48f, 0.46f, 0.60f), 0.18f, gloss: 0.28f, sharpness: 30f, grain: 0.36f, cloth * 0.5f),
            CreateMaterial("PlayerScarf", new Color(0.70f, 0.20f, 0.16f), new Color(0.52f, 0.44f, 0.58f), 0.20f, gloss: 0.02f, sharpness: 8f, grain: 0.60f, knit),
            CreateMaterial("PlayerMetal", new Color(0.72f, 0.54f, 0.26f), new Color(0.44f, 0.42f, 0.52f), 0.12f, gloss: 1.1f, sharpness: 60f, grain: 0.10f, cloth),
            CreateMaterial("PlayerEye", Color.white, new Color(0.74f, 0.74f, 0.82f), 0.40f, gloss: 0.5f, sharpness: 160f, grain: 0f, cloth),
            CreateMaterial("PlayerGlass", new Color(0.30f, 0.48f, 0.54f), new Color(0.60f, 0.66f, 0.78f), 0.20f, gloss: 1.6f, sharpness: 120f, grain: 0f, cloth),
        };
    }

    private static Material CreateMaterial(string name, Color color, Color shadow, float softness, float gloss, float sharpness, float grain, Vector3 grainScale)
    {
        const string ShaderName = "Sorajima/ToonCharacter";
        Material saved = IslandBuilder.GetMaterial(name, ShaderName, SetUp);

        // 前の仮モデルのマテリアルが残っていた時だけ、新しいシェーダーと色に入れ替える
        if (saved.shader.name != ShaderName)
        {
            saved.shader = Shader.Find(ShaderName);
            SetUp(saved);
            EditorUtility.SetDirty(saved);
        }

        return saved;

        void SetUp(Material material)
        {
            material.SetColor("_BaseColor", color);
            material.SetColor("_ShadowTint", shadow);
            material.SetFloat("_Softness", softness);
            material.SetFloat("_RimStrength", 0.06f);
            material.SetFloat("_Gloss", gloss);
            material.SetFloat("_GlossSharpness", sharpness);
            material.SetFloat("_Grain", grain);
            material.SetVector("_GrainScale", grainScale);
        }
    }

    /// <summary> 全ての部品を1つにまとめたメッシュを返す。サブメッシュの順番は Skin の並びと同じ </summary>
    private static Mesh CreateMesh(string name, Transform[] bones, Transform model, List<Part> parts)
    {
        var data = new MeshData();
        for (int i = 0; i < data.Triangles.Length; i++) data.Triangles[i] = new List<int>();

        foreach (Part part in parts) AddPart(data, part, parts);
        AddEyes(data);

        // 首との継ぎ目がずれないように、頭の骨に付いている割合に合わせて大きくする
        for (int i = 0; i < data.Vertices.Count; i++)
        {
            BoneWeight weight = data.Weights[i];
            float rate = (IsHeadBone(weight.boneIndex0) ? weight.weight0 : 0f) + (IsHeadBone(weight.boneIndex1) ? weight.weight1 : 0f);
            data.Vertices[i] = ScaleHead(data.Vertices[i], rate);
        }

        var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
        mesh.SetVertices(data.Vertices);
        mesh.SetNormals(data.Normals);
        mesh.SetColors(data.Colors);
        // 動く前の位置。シェーダーが、布や革の模様を作るために使う
        mesh.SetUVs(0, data.Vertices);
        mesh.boneWeights = data.Weights.ToArray();
        mesh.subMeshCount = data.Triangles.Length;
        for (int i = 0; i < data.Triangles.Length; i++) mesh.SetTriangles(data.Triangles[i], i);

        mesh.bindposes = System.Array.ConvertAll(bones, bone => bone.worldToLocalMatrix * model.localToWorldMatrix);
        mesh.RecalculateBounds();
        return mesh;
    }

    private static bool IsHeadBone(int bone) => bone == (int)Bone.Head || bone == (int)Bone.RightEyelid || bone == (int)Bone.LeftEyelid;

    /// <summary> 部品のメッシュを data に足す。部品どうしのすき間やくぼみほど、頂点の色が暗くなる </summary>
    private static void AddPart(MeshData data, Part part, List<Part> allParts)
    {
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var triangles = new List<int>();
        SdfMesher.Build(part.Sdf, part.Bounds, part.Voxel, vertices, normals, triangles);

        var colors = new Color[vertices.Count];
        Parallel.For(0, colors.Length, i =>
        {
            float occlusion = GetOcclusion(vertices[i], normals[i], part.IsArm, allParts);
            Color tint = part.Tint != null ? part.Tint(vertices[i]) : Color.white;
            // 顔にくぼみの影を濃く付けると、疲れて見えるため弱める
            if (part.Skin == Skin.Face) occlusion *= 0.5f;
            colors[i] = tint * Color.Lerp(Color.white, new Color(0.34f, 0.30f, 0.36f), occlusion);
        });

        int first = data.Vertices.Count;
        data.Vertices.AddRange(vertices);
        data.Normals.AddRange(normals);
        data.Colors.AddRange(colors);
        foreach (Vector3 vertex in vertices) data.Weights.Add(part.Weight(vertex));
        foreach (int index in triangles) data.Triangles[(int)part.Skin].Add(first + index);

        if (part.IsMirrored) AddMirrored(data, part.Skin, first, triangles);
    }

    /// <summary> data の first 番目から後ろの頂点を左右に写し、左の骨に付けて足す </summary>
    private static void AddMirrored(MeshData data, Skin skin, int first, List<int> triangles)
    {
        int mirroredFirst = data.Vertices.Count;
        for (int i = first; i < mirroredFirst; i++)
        {
            BoneWeight weight = data.Weights[i];
            if (weight.boneIndex0 >= (int)Bone.RightUpperArm) weight.boneIndex0++;
            if (weight.boneIndex1 >= (int)Bone.RightUpperArm) weight.boneIndex1++;

            data.Vertices.Add(Mirror(data.Vertices[i]));
            data.Normals.Add(Mirror(data.Normals[i]));
            data.Colors.Add(data.Colors[i]);
            data.Weights.Add(weight);
        }

        // 左右に写すと面の表裏が入れ替わるため、頂点の順番を逆にして元に戻す
        for (int i = 0; i < triangles.Count; i += 3)
        {
            data.Triangles[(int)skin].Add(mirroredFirst + triangles[i]);
            data.Triangles[(int)skin].Add(mirroredFirst + triangles[i + 2]);
            data.Triangles[(int)skin].Add(mirroredFirst + triangles[i + 1]);
        }
    }

    /// <summary> 周りの部品にどれだけ囲まれているかを、0（開けている）〜1（すき間の奥）で返す </summary>
    private static float GetOcclusion(Vector3 p, Vector3 normal, bool isArm, List<Part> parts)
    {
        float occlusion = 0f;
        foreach (float reach in new[] { 0.01f, 0.028f, 0.07f })
        {
            Vector3 sample = p + normal * reach;
            float distance = reach;
            foreach (Part part in parts)
            {
                // 腕は大きく動くため、下ろしている時の影を胴に付けると、腕を上げても汚れのように残ってしまう
                if (part.IsArm != isArm) continue;

                Vector3 q = part.IsMirrored ? new Vector3(Mathf.Abs(sample.x), sample.y, sample.z) : sample;
                if (part.Bounds.SqrDistance(q) > distance * distance) continue;
                distance = Mathf.Min(distance, part.Sdf(q));
            }

            occlusion += Mathf.Clamp01((reach - distance) / reach) / 3f;
        }

        return Mathf.Clamp01(occlusion * 1.15f);
    }

    // ここから下は、骨の重み

    private static BoneWeight ToWeight(Bone from, Bone to, float t)
    {
        t = Mathf.SmoothStep(0f, 1f, t);
        return new BoneWeight { boneIndex0 = (int)from, weight0 = 1f - t, boneIndex1 = (int)to, weight1 = t };
    }

    private static BoneWeight ToWeight(Bone bone) => new BoneWeight { boneIndex0 = (int)bone, weight0 = 1f };

    /// <summary> 胴体。腰から胸まで、背骨に沿ってなめらかに曲がる。すそは、近い側の太ももに少し付いて動く </summary>
    private static BoneWeight GetTorsoWeight(Vector3 p)
    {
        if (p.y < 0.92f)
        {
            // 付けないと、足を上げた時に、太ももが上着を突き抜けて見える
            float legRate = Mathf.SmoothStep(0f, 0.8f, Mathf.InverseLerp(0.92f, 0.80f, p.y));
            float rightRate = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.07f, 0.07f, p.x));
            return new BoneWeight
            {
                boneIndex0 = (int)Bone.Hips, weight0 = 1f - legRate,
                boneIndex1 = (int)Bone.RightUpperLeg, weight1 = legRate * rightRate,
                boneIndex2 = (int)Bone.LeftUpperLeg, weight2 = legRate * (1f - rightRate),
            };
        }

        if (p.y < 1.07f) return ToWeight(Bone.Hips, Bone.Spine, Mathf.InverseLerp(0.93f, 1.05f, p.y));
        return ToWeight(Bone.Spine, Bone.Chest, Mathf.InverseLerp(1.07f, 1.19f, p.y));
    }

    private static BoneWeight GetArmWeight(Vector3 p)
    {
        if (p.y > 0.92f) return ToWeight(Bone.RightLowerArm, Bone.RightUpperArm, Mathf.InverseLerp(1.01f, 1.10f, p.y));
        // 親指は前側（+z）にあるため、4本の指とは分けて、手のひらと一緒に動かす
        if (p.y < 0.79f && p.z < 0.0455f) return ToWeight(Bone.RightFingers, Bone.RightHand, Mathf.InverseLerp(0.754f, 0.774f, p.y));
        return ToWeight(Bone.RightHand, Bone.RightLowerArm, Mathf.InverseLerp(0.815f, 0.855f, p.y));
    }

    private static BoneWeight GetLegWeight(Vector3 p)
    {
        // お尻まで太ももに付けると、ひざを高く上げた時に、上着の後ろを突き抜ける
        if (p.y > 0.79f) return ToWeight(Bone.RightUpperLeg, Bone.Hips, Mathf.InverseLerp(0.79f, 0.91f, p.y));
        if (p.y > 0.25f) return ToWeight(Bone.RightLowerLeg, Bone.RightUpperLeg, Mathf.InverseLerp(0.40f, 0.51f, p.y));
        return ToWeight(Bone.RightFoot, Bone.RightLowerLeg, Mathf.InverseLerp(0.07f, 0.14f, p.y));
    }

    private static BoneWeight GetScarfWeight(Vector3 p)
    {
        if (p.y > 1.28f) return ToWeight(Bone.ScarfUpper, Bone.Chest, Mathf.InverseLerp(1.33f, 1.39f, p.y));
        return ToWeight(Bone.ScarfLower, Bone.ScarfUpper, Mathf.InverseLerp(1.12f, 1.24f, p.y));
    }

    // ここから下は、部品の一覧

    private static Bounds Range(float minX, float minY, float minZ, float maxX, float maxY, float maxZ)
    {
        var bounds = new Bounds();
        bounds.SetMinMax(new Vector3(minX, minY, minZ), new Vector3(maxX, maxY, maxZ));
        return bounds;
    }

    private static List<Part> CreateParts()
    {
        float[,] locks = CreateHairLocks();
        Bounds torso = Range(-0.26f, 0.75f, -0.20f, 0.26f, 1.43f, 0.20f);
        Bounds head = Range(-0.125f, 1.31f, -0.14f, 0.125f, 1.69f, 0.14f);
        Bounds hat = Range(-0.15f, 1.56f, -0.18f, 0.15f, 1.73f, 0.19f);

        return new List<Part>
        {
            // 頭
            new Part { Skin = Skin.Face, Voxel = 0.0036f, Bounds = head, Sdf = GetHead, Weight = p => ToWeight(Bone.Neck, Bone.Head, Mathf.InverseLerp(1.38f, 1.45f, p.y)), Tint = GetFaceTint },
            new Part { Skin = Skin.Hair, Voxel = 0.0055f, Bounds = Range(-0.14f, 1.38f, -0.16f, 0.14f, 1.70f, 0.15f), Sdf = p => GetHair(p, locks), Weight = _ => ToWeight(Bone.Head), Tint = p => Color.white * Mathf.Lerp(0.75f, 1.2f, Mathf.InverseLerp(1.42f, 1.62f, p.y)) },
            new Part { Skin = Skin.Hair, Voxel = 0.0018f, Bounds = Range(0.010f, 1.522f, 0.03f, 0.064f, 1.572f, 0.10f), IsMirrored = true, Sdf = GetBrowAndLash, Weight = _ => ToWeight(Bone.Head), Tint = _ => Color.white * 0.45f },
            new Part { Skin = Skin.Face, Voxel = 0.0009f, Bounds = Range(-0.001f, 1.466f, 0.055f, 0.022f, 1.480f, 0.092f), IsMirrored = true, Sdf = GetMouthLine, Weight = _ => ToWeight(Bone.Head), Tint = _ => new Color(0.30f, 0.10f, 0.09f) },
            new Part { Skin = Skin.Coat, Voxel = 0.0055f, Bounds = hat, Sdf = GetHat, Weight = _ => ToWeight(Bone.Head) },
            new Part { Skin = Skin.Leather, Voxel = 0.0042f, Bounds = hat, Sdf = GetHatLeather, Weight = _ => ToWeight(Bone.Head), Tint = _ => Color.white * 0.8f },
            new Part { Skin = Skin.Metal, Voxel = 0.0034f, Bounds = Range(0f, 1.60f, 0.06f, 0.08f, 1.70f, 0.15f), IsMirrored = true, Sdf = GetGoggleRing, Weight = _ => ToWeight(Bone.Head) },
            new Part { Skin = Skin.Glass, Voxel = 0.0042f, Bounds = Range(0f, 1.60f, 0.06f, 0.08f, 1.70f, 0.15f), IsMirrored = true, Sdf = GetGoggleLens, Weight = _ => ToWeight(Bone.Head) },

            // 胴
            new Part { Skin = Skin.Coat, Voxel = 0.0075f, Bounds = torso, Sdf = GetCoat, Weight = GetTorsoWeight },
            new Part { Skin = Skin.Trim, Voxel = 0.0044f, Bounds = torso, Sdf = GetTrim, Weight = GetTorsoWeight },
            new Part { Skin = Skin.Leather, Voxel = 0.0050f, Bounds = torso, Sdf = GetBelts, Weight = GetTorsoWeight },
            new Part { Skin = Skin.Metal, Voxel = 0.0030f, Bounds = Range(-0.07f, 0.96f, 0.05f, 0.07f, 1.28f, 0.17f), Sdf = GetButtons, Weight = GetTorsoWeight },
            new Part { Skin = Skin.Scarf, Voxel = 0.0070f, Bounds = Range(-0.15f, 1.28f, -0.15f, 0.15f, 1.47f, 0.16f), Sdf = GetScarfRing, Weight = _ => ToWeight(Bone.Chest) },
            new Part { Skin = Skin.Scarf, Voxel = 0.0070f, Bounds = Range(-0.06f, 0.92f, -0.24f, 0.13f, 1.42f, -0.04f), Sdf = GetScarfTail, Weight = GetScarfWeight },
            new Part { Skin = Skin.Leather, Voxel = 0.0070f, Bounds = Range(-0.32f, 0.72f, -0.30f, 0.04f, 1.02f, 0f), Sdf = GetBag, Weight = _ => ToWeight(Bone.Hips), Tint = GetBagTint },
            new Part { Skin = Skin.Metal, Voxel = 0.0032f, Bounds = Range(-0.24f, 0.80f, -0.26f, -0.06f, 0.92f, -0.12f), Sdf = GetBagBuckle, Weight = _ => ToWeight(Bone.Hips) },
            new Part { Skin = Skin.Trim, Voxel = 0.0045f, Bounds = Range(-0.30f, 0.90f, -0.28f, 0.02f, 1.04f, -0.02f), Sdf = GetLetter, Weight = _ => ToWeight(Bone.Hips), Tint = _ => Color.white * 1.1f },

            // 手足
            new Part { Skin = Skin.Coat, Voxel = 0.0075f, Bounds = Range(0.10f, 0.82f, -0.10f, 0.29f, 1.40f, 0.09f), IsMirrored = true, IsArm = true, Sdf = GetSleeve, Weight = GetArmWeight },
            new Part { Skin = Skin.Trim, Voxel = 0.0055f, Bounds = Range(0.14f, 0.83f, -0.07f, 0.28f, 0.93f, 0.08f), IsMirrored = true, IsArm = true, Sdf = GetCuff, Weight = _ => ToWeight(Bone.RightLowerArm) },
            new Part { Skin = Skin.Leather, Voxel = 0.0048f, Bounds = Range(0.15f, 0.68f, -0.05f, 0.27f, 0.88f, 0.09f), IsMirrored = true, IsArm = true, Sdf = GetGlove, Weight = GetArmWeight, Tint = _ => Color.white * 0.75f },
            new Part { Skin = Skin.Pants, Voxel = 0.0085f, Bounds = Range(-0.01f, 0.26f, -0.13f, 0.20f, 0.96f, 0.13f), IsMirrored = true, Sdf = GetPants, Weight = GetLegWeight },
            new Part { Skin = Skin.Boots, Voxel = 0.0054f, Bounds = Range(0.02f, -0.01f, -0.10f, 0.18f, 0.38f, 0.19f), IsMirrored = true, Sdf = GetBoot, Weight = GetLegWeight, Tint = GetBootTint },
            new Part { Skin = Skin.Metal, Voxel = 0.0032f, Bounds = Range(0.10f, 0.08f, -0.04f, 0.18f, 0.34f, 0.06f), IsMirrored = true, Sdf = GetBootBuckle, Weight = GetLegWeight },
        };
    }

    // ここから下は、顔と髪

    private static float GetHead(Vector3 p)
    {
        // 顔は左右対称なので、右半分だけを考える
        p.x = Mathf.Abs(p.x);

        // 頭と、丸みのある短い顔。ほおをふっくらさせ、あごは小さくする
        float d = Ellipsoid(p, new Vector3(0f, 1.565f, -0.012f), new Vector3(0.088f, 0.098f, 0.100f));
        d = Join(d, Ellipsoid(p, new Vector3(0f, 1.504f, 0.016f), new Vector3(0.065f, 0.064f, 0.068f)), 0.040f);
        d = Join(d, Limb(p, new Vector3(0.043f, 1.490f, 0f), new Vector3(0.007f, 1.449f, 0.047f), 0.020f, 0.013f), 0.035f);
        d = Join(d, Ellipsoid(p, new Vector3(0f, 1.447f, 0.055f), new Vector3(0.015f, 0.011f, 0.014f)), 0.032f);
        d = Join(d, Ellipsoid(p, new Vector3(0.037f, 1.491f, 0.044f), new Vector3(0.029f, 0.025f, 0.030f)), 0.030f);

        // まぶたのゆるいふくらみと、大きく開いた目
        d = Join(d, (p - EyeCenter).magnitude - EyeRadius - 0.0020f, 0.012f);
        d = Cut(d, -Ellipsoid(p, new Vector3(EyeCenter.x, EyeCenter.y, 0.095f), new Vector3(EyeOpenWidth, EyeOpenHeight, 0.045f)), 0.0015f);

        // 小さな鼻。写実的に作り込むと、大きな目と合わずに不気味に見えるため、先だけを少しとがらせる
        d = Join(d, Limb(p, new Vector3(0f, 1.520f, 0.076f), new Vector3(0f, 1.5005f, 0.0885f), 0.0040f, 0.0056f), 0.016f);

        // 唇は、下側だけをわずかにふくらませる
        d = Join(d, Ellipsoid(p, new Vector3(0f, 1.4665f, 0.0745f), new Vector3(0.0105f, 0.0035f, 0.0060f)), 0.010f);

        // 耳
        float ear = Ellipsoid(p, new Vector3(0.090f, 1.527f, -0.010f), new Vector3(0.010f, 0.027f, 0.017f));
        ear = Cut(ear, -Ellipsoid(p, new Vector3(0.101f, 1.530f, -0.006f), new Vector3(0.007f, 0.018f, 0.010f)), 0.004f);
        d = Join(d, ear, 0.007f);

        // 首
        return Join(d, Limb(p, new Vector3(0f, 1.33f, -0.018f), new Vector3(0f, 1.47f, -0.012f), 0.048f, 0.043f), 0.022f);
    }

    /// <summary> ほおと鼻先に赤みを足した色 </summary>
    private static Color GetFaceTint(Vector3 p)
    {
        p.x = Mathf.Abs(p.x);
        var fromCheek = new Vector2((p.x - 0.045f) / 0.017f, (p.y - 1.495f) / 0.011f);
        float blush = p.z > 0.02f ? Mathf.Exp(-fromCheek.sqrMagnitude) * 0.75f : 0f;
        blush += Mathf.Exp(-((p - new Vector3(0f, 1.501f, 0.093f)) / 0.009f).sqrMagnitude) * 0.35f;
        blush += Mathf.Exp(-((p - new Vector3(0.097f, 1.530f, -0.005f)) / 0.020f).sqrMagnitude) * 0.35f;
        blush += Mathf.Exp(-((p - new Vector3(0f, 1.4665f, 0.080f)) / 0.009f).sqrMagnitude) * 0.35f;
        return Color.Lerp(Color.white, new Color(1.02f, 0.62f, 0.62f), Mathf.Clamp01(blush));
    }

    /// <summary> 口の細い線。両端を上げて、にこっとした表情にする </summary>
    private static float GetMouthLine(Vector3 p)
    {
        const float HalfWidth = 0.0185f;
        float rate = p.x / HalfWidth;
        float height = Mathf.Abs(p.y - 1.4705f - rate * rate * 0.0050f);
        float thickness = Mathf.Lerp(0.0013f, 0.0007f, rate);
        return Mathf.Max(Mathf.Abs(GetHead(p)) - 0.0009f, height - thickness, p.x - HalfWidth);
    }

    /// <summary> 眉毛と、上まぶたの太いまつ毛 </summary>
    private static float GetBrowAndLash(Vector3 p)
    {
        // 眉。ゆるい山の形にして、おだやかに見せる。顔の表面に沿わせるため、頭の形との距離で厚みを決める
        float rate = Mathf.InverseLerp(0.016f, 0.056f, p.x);
        float brow = Mathf.Abs(p.y - 1.5570f - Mathf.Sin(rate * 2.5f) * 0.0055f);
        float thickness = Mathf.Lerp(0.0030f, 0.0014f, rate);
        float d = Mathf.Max(brow - thickness, GetHead(p) - 0.0018f, Mathf.Max(0.016f - p.x, p.x - 0.056f));

        // まつ毛。目の開いた所のふちの上側に付け、目じりに近いほど太くする
        var q = new Vector2((p.x - EyeCenter.x) / EyeOpenWidth, (p.y - EyeCenter.y) / EyeOpenHeight);
        float outer = Mathf.InverseLerp(-1f, 1f, q.x);
        float rim = Mathf.Abs(q.magnitude - 1.03f) * EyeOpenHeight - Mathf.Lerp(0.0012f, 0.0026f, outer);
        float upper = (Mathf.Lerp(0.35f, 0.02f, outer) - q.y) * EyeOpenHeight;
        float shell = Mathf.Abs((p - EyeCenter).magnitude - EyeRadius - 0.0022f) - 0.0024f;
        return Mathf.Min(d, Mathf.Max(rim, upper, shell));
    }

    /// <summary> 髪の束を並べて返す。1行が1束で、付け根・途中・毛先の位置と太さが入る </summary>
    private static float[,] CreateHairLocks()
    {
        const int Count = 40;
        var random = new System.Random(7);
        float Next(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());

        var locks = new float[Count, 10];
        for (int i = 0; i < Count; i++)
        {
            // 0度が正面。正面は短い前髪、横は耳の前まで、後ろは首すじまでの長さにする
            float degrees = i * 360f / Count + Next(-4f, 4f);
            float side = Mathf.Abs(Mathf.DeltaAngle(degrees, 0f));
            float end = side < 50f ? Next(1.553f, 1.572f) : side < 80f ? Next(1.498f, 1.520f) : side < 112f ? Next(1.540f, 1.556f) : Next(1.432f, 1.462f);

            float angle = degrees * Mathf.Deg2Rad;
            float endAngle = (degrees + Next(4f, 15f)) * Mathf.Deg2Rad;
            float endOut = side < 50f ? 1.10f : side < 112f ? 1.05f : 0.95f;

            SetPoint(0, angle, 0.86f, 1.632f);
            SetPoint(1, Mathf.Lerp(angle, endAngle, 0.4f), 1.04f, Mathf.Lerp(1.632f, end, 0.5f));
            SetPoint(2, endAngle, endOut + Next(-0.02f, 0.05f), end);
            locks[i, 9] = side < 112f ? Next(0.0120f, 0.0155f) : Next(0.0155f, 0.0195f);

            void SetPoint(int index, float a, float scale, float y)
            {
                locks[i, index * 3] = Mathf.Sin(a) * 0.088f * scale;
                locks[i, index * 3 + 1] = y;
                locks[i, index * 3 + 2] = Mathf.Cos(a) * 0.100f * scale - 0.012f;
            }
        }

        return locks;
    }

    private static float GetHair(Vector3 p, float[,] locks)
    {
        // 頭を覆う土台。顔と耳の所は開ける
        float d = Ellipsoid(p, new Vector3(0f, 1.565f, -0.014f), new Vector3(0.0905f, 0.103f, 0.1045f));
        d = Cut(d, Mathf.Min(1.590f - p.y, p.z + 0.012f), 0.01f);
        d = Cut(d, 1.455f - p.y, 0.01f);

        for (int i = 0; i < locks.GetLength(0); i++)
        {
            var root = new Vector3(locks[i, 0], locks[i, 1], locks[i, 2]);
            var middle = new Vector3(locks[i, 3], locks[i, 4], locks[i, 5]);
            var end = new Vector3(locks[i, 6], locks[i, 7], locks[i, 8]);
            float radius = locks[i, 9];
            float strand = Join(Limb(p, root, middle, radius, radius * 0.92f), Limb(p, middle, end, radius * 0.92f, 0.0032f), 0.004f);
            d = Join(d, strand, 0.0045f);
        }

        return d;
    }

    /// <summary> 目と、まばたき用のまぶたを、球の一部として作る。色の境目に頂点を合わせるため、輪を並べて作る </summary>
    private static void AddEyes(MeshData data)
    {
        // 正面からの角度と、そこから外側の色
        float[] angles = { 0f, 9f, 9.6f, 15f, 21f, 23.5f, 24.3f, 34f, 60f };
        var pupil = new Color(0.010f, 0.014f, 0.030f);
        var iris = new Color(0.050f, 0.260f, 0.420f);
        var edge = new Color(0.012f, 0.040f, 0.085f);
        var white = new Color(0.90f, 0.89f, 0.88f);
        Color[] colors = { pupil, pupil, iris, iris, iris, edge, white, white, white };

        AddDome(data, Skin.Eye, Bone.Head, EyeRadius, Quaternion.Euler(0f, 3f, 0f), new Vector2(1f, 1.20f), angles, (ring, normal) =>
        {
            Color color = colors[ring];
            // 瞳は、上を暗く、下を明るくする。アニメの目の、透き通った感じになる
            if (color == iris) color = Color.Lerp(iris * 0.32f, new Color(0.16f, 0.62f, 0.76f), Mathf.InverseLerp(0.30f, -0.36f, normal.y));
            // 上まぶたの影
            return color * Mathf.Lerp(1f, 0.62f, Mathf.InverseLerp(0.20f, 0.46f, normal.y));
        });

        // 光の点。大きい点と小さい点を、斜めに向かい合わせて置く。左右を写すため、どちらも内側と外側に分かれる
        AddDome(data, Skin.Eye, Bone.Head, EyeRadius + 0.0005f, Quaternion.Euler(-13f, 11f, 0f), Vector2.one, new[] { 0f, 4.5f, 5.6f }, (_, _) => Color.white * 1.1f);
        AddDome(data, Skin.Eye, Bone.Head, EyeRadius + 0.0005f, Quaternion.Euler(12f, -5f, 0f), Vector2.one, new[] { 0f, 1.8f, 2.6f }, (_, _) => Color.white * 0.9f);

        // まぶた。下のふちだけ暗くし、閉じた時に1本の線に見えるようにする
        float[] lidAngles = { 0f, 8f, 16f, 22f, 26f, 28f, 30f, 32f, 36f, 40f, 44f };
        AddDome(data, Skin.Face, Bone.RightEyelid, EyeRadius + 0.0011f, Quaternion.identity, Vector2.one, lidAngles, (_, normal) =>
        {
            float line = Mathf.InverseLerp(-0.36f, -0.40f, normal.y);
            return Color.Lerp(new Color(0.97f, 0.88f, 0.86f), new Color(0.10f, 0.05f, 0.04f), line);
        });
    }

    /// <summary> 目の中心を囲む、おわん形の面を左右に足す。scale で、縦長や横長にできる </summary>
    private static void AddDome(MeshData data, Skin skin, Bone bone, float radius, Quaternion rotation, Vector2 scale, float[] ringAngles, System.Func<int, Vector3, Color> getColor)
    {
        const int Segments = 32;
        int first = data.Vertices.Count;
        var triangles = new List<int>();
        for (int ring = 0; ring < ringAngles.Length; ring++)
        {
            for (int i = 0; i < Segments; i++)
            {
                float around = i * Mathf.PI * 2f / Segments;
                float angle = ringAngles[ring] * Mathf.Deg2Rad;
                Vector3 normal = rotation * new Vector3(Mathf.Sin(angle) * Mathf.Cos(around) * scale.x, Mathf.Sin(angle) * Mathf.Sin(around) * scale.y, Mathf.Cos(angle)).normalized;
                data.Vertices.Add(EyeCenter + normal * radius);
                data.Normals.Add(normal);
                data.Colors.Add(getColor(ring, normal));
                data.Weights.Add(ToWeight(bone));

                if (ring == 0) continue;
                int a = (ring - 1) * Segments + i;
                int b = (ring - 1) * Segments + (i + 1) % Segments;
                triangles.AddRange(new[] { a, a + Segments, b, b, a + Segments, b + Segments });
            }
        }

        foreach (int index in triangles) data.Triangles[(int)skin].Add(first + index);
        AddMirrored(data, skin, first, triangles);
    }

    // ここから下は、帽子とゴーグル

    private static float GetHat(Vector3 p)
    {
        // 前へ少し垂れた、ふくらみのある帽子
        float d = Ellipsoid(p, new Vector3(0f, 1.652f, -0.024f), new Vector3(0.116f, 0.046f, 0.128f));
        d = Join(d, Ellipsoid(p, new Vector3(0f, 1.642f, 0.045f), new Vector3(0.088f, 0.034f, 0.062f)), 0.03f);
        // 8枚の布を縫い合わせた筋
        float seam = Mathf.Abs(Mathf.Sin(Mathf.Atan2(p.x, p.z + 0.02f) * 4f));
        d += 0.0022f * Mathf.SmoothStep(1f, 0f, seam / 0.22f);
        d = Cut(d, 1.622f - p.y, 0.012f);
        d = Join(d, Ellipsoid(p, new Vector3(0f, 1.699f, -0.024f), new Vector3(0.012f, 0.006f, 0.012f)), 0.003f);

        // 頭にはまる帯
        float band = (new Vector2(p.x / 0.100f, (p.z + 0.012f) / 0.115f).magnitude - 1f) * 0.100f;
        d = Join(d, Mathf.Max(band, Mathf.Abs(p.y - 1.618f) - 0.013f), 0.006f);
        // 頭が入る所をくり抜く
        return Cut(d, -Mathf.Max(band + 0.012f, p.y - 1.632f), 0.003f);
    }

    /// <summary> 帽子のつばと、ゴーグルの革ひも </summary>
    private static float GetHatLeather(Vector3 p)
    {
        float brim = (new Vector2(p.x / 0.082f, (p.z - 0.070f) / 0.086f).magnitude - 1f) * 0.082f;
        float height = 1.618f - Mathf.Max(p.z - 0.08f, 0f) * 0.34f - p.x * p.x * 2.6f;
        float d = Cut(brim, Mathf.Abs(p.y - height) - 0.0042f, 0.004f);
        d = Mathf.Max(d, -((new Vector2(p.x / 0.096f, (p.z + 0.012f) / 0.111f).magnitude - 1f) * 0.096f));

        float strap = Mathf.Abs(p.y - 1.643f - p.z * 0.03f) - 0.0085f;
        d = Mathf.Min(d, Cut(Mathf.Abs(GetHat(p) - 0.0005f) - 0.0042f, strap, 0.002f));

        // 左右のレンズをつなぐ部分
        return Mathf.Min(d, Limb(p, new Vector3(-0.014f, 1.650f, 0.114f), new Vector3(0.014f, 1.650f, 0.114f), 0.0045f, 0.0045f));
    }

    /// <summary> p を、レンズの正面が +z になる向きに直す </summary>
    private static Vector3 ToGoggle(Vector3 p) => Quaternion.Inverse(Quaternion.Euler(-14f, 15f, 0f)) * (p - new Vector3(0.037f, 1.650f, 0.106f));

    private static float GetGoggleRing(Vector3 p)
    {
        p = ToGoggle(p);
        float radius = new Vector2(p.x, p.y).magnitude;
        float tube = new Vector2(Mathf.Max(Mathf.Abs(radius - 0.0225f) - 0.002f, 0f), Mathf.Max(Mathf.Abs(p.z) - 0.009f, 0f)).magnitude - 0.0022f;
        return tube;
    }

    private static float GetGoggleLens(Vector3 p) => Ellipsoid(ToGoggle(p), new Vector3(0f, 0f, 0.002f), new Vector3(0.0215f, 0.0215f, 0.0085f));

    // ここから下は、上着と小物

    // 胴の太さ。左から 高さ・横の半径・前後の半径・前後の中心
    private static readonly float[,] TorsoProfile =
    {
        { 0.760f, 0.184f, 0.142f, -0.004f },
        { 0.860f, 0.164f, 0.126f, -0.004f },
        { 0.985f, 0.128f, 0.098f, 0f },
        { 1.110f, 0.142f, 0.106f, 0.003f },
        { 1.220f, 0.158f, 0.110f, 0f },
        { 1.300f, 0.146f, 0.096f, -0.008f },
        { 1.350f, 0.098f, 0.076f, -0.013f },
        { 1.400f, 0.060f, 0.060f, -0.014f },
    };

    /// <summary> 服を着た胴の表面までの距離。ベルトや縁取りも、これを少しふくらませて作る </summary>
    private static float GetTorso(Vector3 p)
    {
        int last = TorsoProfile.GetLength(0) - 1;
        int i = 0;
        while (i < last - 1 && p.y > TorsoProfile[i + 1, 0]) i++;

        // 前後の点も使ってなめらかにつなぐ。直線でつなぐと、胴に角が付いて見える
        float t = Mathf.Clamp01(Mathf.InverseLerp(TorsoProfile[i, 0], TorsoProfile[i + 1, 0], p.y));
        float Sample(int column)
        {
            float a = TorsoProfile[Mathf.Max(i - 1, 0), column];
            float b = TorsoProfile[i, column];
            float c = TorsoProfile[i + 1, column];
            float d = TorsoProfile[Mathf.Min(i + 2, last), column];
            return b + 0.5f * t * (c - a + t * (2f * a - 5f * b + 4f * c - d + t * (3f * (b - c) + d - a)));
        }

        float width = Sample(1);
        float depth = Sample(2);
        var q = new Vector2(p.x / width, (p.z - Sample(3)) / depth);
        float torso = (q.magnitude - 1f) * Mathf.Min(width, depth);
        torso = Cut(torso, p.y - 1.395f, 0.01f);

        // 肩
        p.x = Mathf.Abs(p.x);
        return Join(torso, Limb(p, new Vector3(0.02f, 1.338f, -0.013f), new Vector3(0.146f, 1.303f, -0.010f), 0.054f, 0.050f), 0.045f);
    }

    private static float GetCoat(Vector3 p)
    {
        float d = GetTorso(p);

        // ベルトで絞った所から伸びる、縦のしわ
        float angle = Mathf.Atan2(p.x, p.z);
        float waist = Mathf.Exp(-Mathf.Pow((p.y - 0.985f) / 0.075f, 2f));
        d += Mathf.Sin(angle * 17f + Mathf.Sin(p.y * 40f)) * 0.0028f * waist;
        // すそへ向かって広がる、大きなひだ
        d += Mathf.Sin(angle * 9f + 1f) * 0.0045f * Mathf.InverseLerp(0.95f, 0.79f, p.y);
        // 胸と背中の、斜めのゆるいしわ
        d += Mathf.Sin(p.y * 62f + Mathf.Abs(p.x) * 48f) * 0.0011f * Mathf.InverseLerp(1.02f, 1.12f, p.y);

        // 前の合わせ。片側の布が上に重なって見える段差を付ける
        if (p.z > 0f) d -= 0.0045f * Mathf.InverseLerp(-0.066f, -0.062f, p.x) * Mathf.InverseLerp(0.075f, 0.066f, p.x);

        // すその前を少し割り、下を切る
        float slit = Mathf.Abs(p.x - 0.066f) - (0.875f - p.y) * 0.18f + Mathf.Max(0f, -p.z) * 10f;
        d = Cut(d, -slit, 0.004f);
        d = Cut(d, 0.785f - p.y, 0.006f);
        // すその内側をくり抜き、足が動いても板のように見えないようにする
        return Cut(d, -Mathf.Max(GetTorso(p) + 0.017f, p.y - 0.87f), 0.004f);
    }

    /// <summary> 上着の縁取りと、立てたえり </summary>
    private static float GetTrim(Vector3 p)
    {
        float coat = GetCoat(p);
        float hem = Mathf.Max(Mathf.Abs(coat) - 0.0042f, Mathf.Abs(p.y - 0.799f) - 0.0075f);

        // 前の合わせに沿った線
        float edge = Mathf.Max(Mathf.Abs(GetTorso(p) - 0.0005f) - 0.0055f, Mathf.Abs(p.x - 0.0705f) - 0.0036f);
        edge = Mathf.Max(edge, Mathf.Max(-p.z, p.y - 1.31f, 1.03f - p.y));
        return Mathf.Min(hem, edge);
    }

    /// <summary> 腰のベルトと、かばんの肩ひも </summary>
    private static float GetBelts(Vector3 p)
    {
        float torso = GetTorso(p);
        float belt = Cut(Mathf.Abs(torso - 0.004f) - 0.0055f, Mathf.Abs(p.y - 0.985f) - 0.0165f, 0.003f);

        // 右肩から左の腰へ、斜めにかける
        float across = Mathf.Abs(p.x * 0.865f - p.y * 0.503f + 0.590f) - 0.0145f;
        float strap = Cut(Mathf.Abs(torso - 0.006f) - 0.0060f, across, 0.002f);
        strap = Mathf.Max(strap, 0.93f - p.y);
        return Mathf.Min(belt, strap);
    }

    private static float GetButtons(Vector3 p)
    {
        // バックル。四角い枠の真ん中を抜く
        float torso = GetTorso(p);
        var q = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y - 0.985f));
        float outer = Mathf.Max(q.x - 0.024f, q.y - 0.021f);
        float inner = Mathf.Max(q.x - 0.017f, q.y - 0.014f);
        float d = Mathf.Max(outer, -inner, Mathf.Abs(torso - 0.012f) - 0.0036f);

        // 2列に並んだボタン
        foreach (float y in new[] { 1.075f, 1.145f, 1.215f })
        {
            float across = new Vector2(Mathf.Abs(p.x) - 0.044f, p.y - y).magnitude;
            d = Mathf.Min(d, new Vector2(across, (torso - 0.006f) * 1.5f).magnitude - 0.0088f);
        }

        return p.z < 0f ? 1f : d;
    }

    private static float GetScarfRing(Vector3 p)
    {
        // 首に2周巻いた布。前が低く、後ろが高い
        float angle = Mathf.Atan2(p.x, p.z);
        float Loop(float y, float width, float depth, float radius, float phase)
        {
            float around = (new Vector2(p.x / width, (p.z + 0.012f) / depth).magnitude - 1f) * Mathf.Min(width, depth);
            float height = p.y - y + p.z * 0.20f + Mathf.Sin(angle * 2f + phase) * 0.004f;
            float fold = Mathf.Sin(angle * 5f + height * 260f + phase) * 0.0018f;
            return new Vector2(around, height * 0.80f).magnitude - radius + fold;
        }

        float d = Join(Loop(1.360f, 0.088f, 0.080f, 0.027f, 0f), Loop(1.393f, 0.076f, 0.072f, 0.025f, 2f), 0.005f);
        // 前に垂れた、布のたるみ
        float drape = Ellipsoid(p, new Vector3(0.010f, 1.332f, 0.078f), new Vector3(0.062f, 0.036f, 0.026f));
        drape += Mathf.Sin((p.y - Mathf.Abs(p.x - 0.01f) * 0.6f) * 330f) * 0.0018f;
        return Join(d, drape, 0.010f);
    }

    private static float GetScarfTail(Vector3 p)
    {
        float d = Mathf.Min(
            GetRibbon(p, new Vector3(0.020f, 1.385f, -0.088f), new Vector3(0.040f, 1.180f, -0.142f), new Vector3(0.050f, 0.965f, -0.165f), 0.033f),
            GetRibbon(p, new Vector3(0.050f, 1.380f, -0.078f), new Vector3(0.074f, 1.210f, -0.128f), new Vector3(0.088f, 1.060f, -0.146f), 0.028f));
        return Join(d, Ellipsoid(p, new Vector3(0.034f, 1.385f, -0.088f), new Vector3(0.030f, 0.022f, 0.018f)), 0.008f);
    }

    /// <summary> 3点を通る、波打った平たい布 </summary>
    private static float GetRibbon(Vector3 p, Vector3 from, Vector3 middle, Vector3 to, float halfWidth)
    {
        bool isUpper = p.y > middle.y;
        Vector3 a = isUpper ? from : middle;
        Vector3 b = isUpper ? middle : to;
        float t = Mathf.InverseLerp(a.y, b.y, p.y);
        Vector3 center = Vector3.Lerp(a, b, t);
        float x = p.x - center.x;
        float wave = Mathf.Sin(x * 130f + p.y * 9f) * 0.0045f + Mathf.Sin(p.y * 34f) * 0.004f;
        var q = new Vector3(x, Mathf.Max(p.y - from.y, to.y - p.y, 0f), (p.z - center.z - wave) * 0.9f);
        return RoundBox(q, new Vector3(halfWidth * Mathf.Lerp(0.75f, 1f, Mathf.InverseLerp(from.y, middle.y, p.y)), 0.004f, 0.0050f), 0.004f);
    }

    /// <summary> p を、かばんの中心が原点で、ふたが +z になる向きに直す </summary>
    private static Vector3 ToBag(Vector3 p) => Quaternion.Inverse(Quaternion.Euler(6f, 207f, 0f)) * (p - new Vector3(-0.118f, 0.868f, -0.158f));

    private static float GetBag(Vector3 p)
    {
        p = ToBag(p);
        float bag = RoundBox(p, new Vector3(0.108f, 0.080f, 0.034f), 0.016f);
        // 中身が入って、真ん中がふくらんでいる
        bag -= 0.007f * Mathf.Clamp01(1f - new Vector2(p.x / 0.11f, p.y / 0.085f).sqrMagnitude);

        // ふた。前と上に、もう1枚重ねる。下のふちは丸くする
        float flapEnd = -0.022f - 0.020f * (1f - Mathf.Pow(p.x / 0.11f, 2f));
        float flap = Cut(Mathf.Abs(bag - 0.0035f) - 0.0036f, Mathf.Max(flapEnd - p.y, -p.z - 0.022f), 0.003f);
        float d = Mathf.Min(bag, flap);

        // ふたを留める革帯
        float strap = Mathf.Max(Mathf.Abs(bag - 0.0085f) - 0.0032f, Mathf.Abs(p.x) - 0.0125f, Mathf.Max(-0.060f - p.y, -p.z));
        return Mathf.Min(d, strap);
    }

    private static Color GetBagTint(Vector3 p)
    {
        p = ToBag(p);
        // ふたのふちに、濃い縫い目を付ける
        float flapEnd = -0.022f - 0.020f * (1f - Mathf.Pow(p.x / 0.11f, 2f));
        float edge = Mathf.Abs(p.y - flapEnd - 0.006f);
        return Color.white * (p.z > 0f && edge < 0.0022f ? 0.55f : 1f);
    }

    private static float GetBagBuckle(Vector3 p)
    {
        p = ToBag(p);
        var q = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y + 0.030f));
        float frame = Mathf.Max(Mathf.Max(q.x - 0.019f, q.y - 0.014f), -Mathf.Max(q.x - 0.0135f, q.y - 0.0085f));
        return Mathf.Max(frame, Mathf.Abs(p.z - 0.052f) - 0.0035f);
    }

    /// <summary> かばんの口からのぞく手紙。配達人のしるし </summary>
    private static float GetLetter(Vector3 p)
    {
        p = ToBag(p) - new Vector3(0.022f, 0.078f, -0.026f);
        return RoundBox(Quaternion.Euler(0f, 0f, 9f) * p, new Vector3(0.052f, 0.040f, 0.0045f), 0.002f);
    }

    // ここから下は、手足

    private static float GetSleeve(Vector3 p)
    {
        Vector3 shoulder = Joints[Bone.RightUpperArm];
        Vector3 elbow = Joints[Bone.RightLowerArm];
        Vector3 wrist = Joints[Bone.RightHand] + Vector3.up * 0.018f;

        float d = Join(Limb(p, shoulder, elbow, 0.0545f, 0.041f), Limb(p, elbow, wrist, 0.041f, 0.034f), 0.02f);
        // ひじと、袖口の近くにできるしわ
        float elbowFold = Mathf.Exp(-Mathf.Pow((p.y - 1.05f) / 0.06f, 2f));
        float wristFold = Mathf.Exp(-Mathf.Pow((p.y - 0.91f) / 0.04f, 2f));
        d += Mathf.Sin(p.y * 210f + p.z * 60f + Mathf.Sin(p.x * 90f)) * 0.0021f * Mathf.Max(elbowFold, wristFold * 0.8f);
        d += Mathf.Sin(p.y * 70f - p.z * 45f) * 0.0013f;
        return Cut(d, 0.846f - p.y, 0.005f);
    }

    private static float GetCuff(Vector3 p)
    {
        Vector3 wrist = Joints[Bone.RightHand];
        float d = Limb(p, wrist + Vector3.up * 0.09f, wrist, 0.0415f, 0.0425f);
        return Cut(d, Mathf.Abs(p.y - 0.866f) - 0.021f, 0.004f);
    }

    private static float GetGlove(Vector3 p)
    {
        // 手のひらと手首
        float d = RoundBox(p - new Vector3(0.213f, 0.790f, 0.010f), new Vector3(0.0165f, 0.036f, 0.0335f), 0.015f);
        d = Join(d, Limb(p, new Vector3(0.212f, 0.870f, 0.006f), new Vector3(0.213f, 0.815f, 0.009f), 0.029f, 0.021f), 0.014f);

        // 4本の指。力を抜いて、内側へ軽く曲げる
        for (int i = 0; i < 4; i++)
        {
            float z = 0.0335f - i * 0.0158f;
            float length = i == 1 || i == 2 ? 1f : i == 0 ? 0.92f : 0.78f;
            var root = new Vector3(0.214f, 0.763f, z);
            Vector3 knuckle = root + new Vector3(-0.003f, -0.034f, 0.001f) * length;
            Vector3 joint = knuckle + new Vector3(-0.011f, -0.021f, 0f) * length;
            Vector3 tip = joint + new Vector3(-0.014f, -0.011f, 0f) * length;
            float finger = Join(Limb(p, root, knuckle, 0.0090f, 0.0084f), Limb(p, knuckle, joint, 0.0084f, 0.0078f), 0.003f);
            finger = Join(finger, Limb(p, joint, tip, 0.0078f, 0.0068f), 0.003f);
            d = Join(d, finger, 0.0045f);
        }

        // 親指
        var thumbRoot = new Vector3(0.207f, 0.806f, 0.034f);
        var thumbJoint = new Vector3(0.197f, 0.772f, 0.055f);
        var thumbTip = new Vector3(0.190f, 0.744f, 0.057f);
        d = Join(d, Limb(p, thumbRoot, thumbJoint, 0.0125f, 0.0098f), 0.012f);
        return Join(d, Limb(p, thumbJoint, thumbTip, 0.0098f, 0.0078f), 0.004f);
    }

    private static float GetPants(Vector3 p)
    {
        Vector3 hip = Joints[Bone.RightUpperLeg];
        Vector3 knee = Joints[Bone.RightLowerLeg];
        var end = new Vector3(0.092f, 0.31f, -0.006f);

        // 太もも・尻・ひざ
        float d = Join(Limb(p, hip, knee, 0.073f, 0.054f), Limb(p, knee, end, 0.055f, 0.056f), 0.03f);
        d = Join(d, Ellipsoid(p, new Vector3(0.062f, 0.845f, -0.016f), new Vector3(0.076f, 0.075f, 0.084f)), 0.03f);
        d = Join(d, Ellipsoid(p, new Vector3(0.090f, 0.462f, 0.034f), new Vector3(0.036f, 0.044f, 0.028f)), 0.02f);

        // ひざの裏と、ブーツに押し込んだ所のしわ
        float kneeFold = Mathf.Exp(-Mathf.Pow((p.y - 0.45f) / 0.055f, 2f));
        float bootFold = Mathf.Exp(-Mathf.Pow((p.y - 0.355f) / 0.035f, 2f));
        d -= 0.006f * bootFold;
        d += Mathf.Sin(p.y * 170f + Mathf.Sin(Mathf.Atan2(p.x - 0.09f, p.z) * 2f) * 1.6f) * 0.0026f * Mathf.Max(kneeFold * 0.8f, bootFold);
        d += Mathf.Sin(p.y * 46f + p.x * 60f) * 0.0014f;
        return Cut(d, -0.002f - p.x, 0.004f);
    }

    private static float GetBoot(Vector3 p)
    {
        var ankle = new Vector3(0.094f, 0.090f, -0.014f);
        // すね・かかと・つま先
        float d = Limb(p, new Vector3(0.092f, 0.32f, -0.008f), new Vector3(0.093f, 0.20f, -0.014f), 0.060f, 0.054f);
        d = Join(d, Limb(p, new Vector3(0.093f, 0.20f, -0.014f), ankle, 0.054f, 0.043f), 0.02f);
        d = Join(d, Ellipsoid(p, new Vector3(0.094f, 0.046f, -0.026f), new Vector3(0.037f, 0.046f, 0.044f)), 0.02f);
        d = Join(d, Ellipsoid(p, new Vector3(0.098f, 0.034f, 0.066f), new Vector3(0.042f, 0.038f, 0.080f)), 0.05f);
        // 足首のしわ
        d += Mathf.Sin(p.y * 190f - p.z * 70f) * 0.0019f * Mathf.Exp(-Mathf.Pow((p.y - 0.125f) / 0.04f, 2f));

        // 折り返した履き口
        float shaft = Limb(p, new Vector3(0.092f, 0.36f, -0.007f), new Vector3(0.092f, 0.27f, -0.010f), 0.0665f, 0.0635f);
        d = Join(d, Cut(shaft, Mathf.Abs(p.y - 0.318f) - 0.024f, 0.006f), 0.003f);
        d = Cut(d, p.y - 0.342f, 0.005f);

        // 足首と履き口の革帯
        float body = d;
        d = Mathf.Min(d, Cut(body - 0.0045f, Mathf.Abs(p.y - 0.105f + (p.z + 0.01f) * 0.45f) - 0.0105f, 0.002f));

        // 靴底。上より少し張り出し、かかとの前を浮かせる
        var flat = new Vector3(p.x, 0.036f, p.z);
        float outline = Mathf.Min(Ellipsoid(flat, new Vector3(0.098f, 0.036f, 0.080f), new Vector3(0.046f, 0.036f, 0.069f)), Ellipsoid(flat, new Vector3(0.094f, 0.036f, -0.026f), new Vector3(0.040f, 0.046f, 0.047f)));
        outline = Join(outline, Limb(flat, new Vector3(0.095f, 0.036f, -0.02f), new Vector3(0.098f, 0.036f, 0.08f), 0.033f, 0.038f), 0.02f);
        float arch = Mathf.Max(0f, 0.012f - Mathf.Abs(p.z - 0.016f)) * 0.8f;
        float sole = Cut(outline, Mathf.Max(p.y - 0.020f, arch - p.y), 0.003f);
        d = Mathf.Min(d, sole);
        return Cut(d, -p.y, 0.002f);
    }

    private static Color GetBootTint(Vector3 p)
    {
        if (p.y < 0.021f) return Color.white * 0.42f;
        return p.y > 0.293f ? new Color(1.7f, 1.55f, 1.4f) : Color.white;
    }

    private static float GetBootBuckle(Vector3 p)
    {
        // 足首の外側に付く、小さな留め具
        float body = GetBoot(p);
        var q = new Vector2(Mathf.Abs(p.z - 0.004f), Mathf.Abs(p.y - 0.099f));
        return Mathf.Max(Mathf.Max(q.x, q.y) - 0.0105f, -(Mathf.Max(q.x, q.y) - 0.0062f), Mathf.Abs(body - 0.001f) - 0.0032f);
    }

    // ここから下は、グライダー

    /// <summary> 頭の上に広がるグライダーを作り、visualScript につなぐ。ふだんは閉じて見えない </summary>
    private static void CreateGlider(Transform body, PlayerVisualScript visualScript)
    {
        Material wood = IslandBuilder.GetColorMaterial("Wood", new Color(0.62f, 0.43f, 0.28f));

        // 腕を上に伸ばした時の、手の高さを原点にする。開閉で大きさを変えても、持ち手が手から離れないため
        Transform glider = IslandBuilder.CreateGroup("Glider", body, new Vector3(0f, 1.8f, 0.045f));
        GameObject cloth = IslandBuilder.CreateMeshObject("Cloth", IslandMeshFactory.CreateGliderCloth(), IslandBuilder.GetMaterial("Solid", "Sorajima/ToonLit"), glider, hasCollider: false);
        cloth.transform.localPosition = new Vector3(0f, 0.95f, 0f);

        CreateStick("Handle", glider, new Vector3(-0.42f, 0f, 0f), new Vector3(0.42f, 0f, 0f), wood);
        CreateStick("Spar", glider, new Vector3(-0.85f, 0.86f, 0.05f), new Vector3(0.85f, 0.86f, 0.05f), wood);
        foreach (float side in new[] { -1f, 1f })
        {
            CreateStick("Frame", glider, new Vector3(side * 0.40f, 0f, 0f), new Vector3(side * 0.62f, 0.86f, 0.35f), wood);
            CreateStick("Frame", glider, new Vector3(side * 0.40f, 0f, 0f), new Vector3(side * 0.62f, 0.86f, -0.35f), wood);
        }

        var trails = new TrailRenderer[2];
        for (int i = 0; i < trails.Length; i++)
        {
            float side = i == 0 ? -1f : 1f;
            Transform tip = IslandBuilder.CreateGroup("WindTrail", glider, new Vector3(side * 1.68f, 0.42f, -0.8f));
            trails[i] = tip.gameObject.AddComponent<TrailRenderer>();
            trails[i].sharedMaterial = IslandBuilder.GetMaterial("WindTrail", "Sprites/Default");
            trails[i].time = 0.55f;
            trails[i].widthCurve = AnimationCurve.Linear(0f, 0.07f, 1f, 0f);
            trails[i].startColor = new Color(1f, 1f, 1f, 0.7f);
            trails[i].endColor = new Color(1f, 1f, 1f, 0f);
            trails[i].shadowCastingMode = ShadowCastingMode.Off;
            trails[i].emitting = false;
        }

        glider.gameObject.SetActive(false);

        var serialized = new SerializedObject(visualScript);
        serialized.FindProperty("glider").objectReferenceValue = glider;
        SerializedProperty trailArray = serialized.FindProperty("windTrails");
        trailArray.arraySize = trails.Length;
        for (int i = 0; i < trails.Length; i++) trailArray.GetArrayElementAtIndex(i).objectReferenceValue = trails[i];
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary> 2点をつなぐ、当たり判定のない細い棒を足す。位置は parent から見た値 </summary>
    private static void CreateStick(string name, Transform parent, Vector3 from, Vector3 to, Material material)
    {
        const float Width = 0.045f;
        // 円柱はもともと高さが 2m あるため、長さの半分を y の倍率にする
        CreatePart(PrimitiveType.Cylinder, name, parent, (from + to) / 2f, new Vector3(Width, Vector3.Distance(from, to) / 2f, Width), material);
        parent.GetChild(parent.childCount - 1).localRotation = Quaternion.FromToRotation(Vector3.up, to - from);
    }

    /// <summary> 当たり判定のない部品を足す。当たり判定は CharacterController に任せるため </summary>
    private static void CreatePart(PrimitiveType type, string name, Transform parent, Vector3 position, Vector3 scale, Material material)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        Object.DestroyImmediate(part.GetComponent<Collider>());
        part.name = name;
        part.transform.SetParent(parent);
        part.transform.localPosition = position;
        part.transform.localScale = scale;
        part.GetComponent<MeshRenderer>().sharedMaterial = material;
    }
}
