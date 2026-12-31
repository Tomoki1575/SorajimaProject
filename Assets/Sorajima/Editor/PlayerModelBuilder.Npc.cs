using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using static SdfMesher;

/// <summary> 住人の見た目の決まり。色と小物を変えて、別の人に見せる </summary>
public class NpcLook
{
    public string Name;             // メッシュとマテリアルの名前になる
    public Color Hair;
    public Color Coat;
    public Color Trim;              // 縁取りとエプロンの色
    public Color Bottom;            // ズボンやスカートの色
    public Color Accent;            // 首に巻く布の色。麦わら帽子の人は、帽子の色
    public Vector3 Scale = Vector3.one;
    public bool HasSkirt;
    public bool HasApron;
    public bool HasBeard;
    public bool HasBun;             // 髪を後ろでまとめているか
    public bool HasStrawHat;
    public bool HasGlasses;
}

/// <summary> 主人公の体の形を使い回して、服や小物の違う住人を作る部分 </summary>
public static partial class PlayerModelBuilder
{
    private const float NpcVoxelRate = 1.6f;    // 主人公と比べた、住人の作りの粗さ。人数が多いため軽くする

    /// <summary> npc の子に、住人の見た目を作り、NpcVisualScript につなぐ </summary>
    public static void CreateNpcVisual(Transform npc, NpcLook look)
    {
        Transform body = IslandBuilder.CreateGroup("Body", npc, Vector3.zero);
        Transform[] bones = CreateBones(body);

        var model = new GameObject("Model").AddComponent<SkinnedMeshRenderer>();
        model.transform.SetParent(body, worldPositionStays: false);
        model.sharedMesh = IslandBuilder.SaveMesh(CreateMesh("Npc" + look.Name, bones, model.transform, CreateNpcParts(look)));
        model.bones = bones;
        model.rootBone = bones[(int)Bone.Hips];
        model.sharedMaterials = CreateNpcMaterials(look);
        model.localBounds = new Bounds(Vector3.up * 0.1f, new Vector3(1.4f, 2.2f, 1.4f));

        // 腕を少し開き、ひじをゆるめて、力の抜けた立ち方にする
        bones[(int)Bone.RightUpperArm].localRotation = Quaternion.Euler(3f, 0f, look.HasSkirt ? 14f : 8f);
        bones[(int)Bone.LeftUpperArm].localRotation = Quaternion.Euler(3f, 0f, look.HasSkirt ? -14f : -8f);
        bones[(int)Bone.RightLowerArm].localRotation = Quaternion.Euler(-16f, 0f, 0f);
        bones[(int)Bone.LeftLowerArm].localRotation = Quaternion.Euler(-16f, 0f, 0f);
        bones[(int)Bone.RightEyelid].localRotation = Quaternion.Euler(EyelidOpenAngle, 0f, 0f);
        bones[(int)Bone.LeftEyelid].localRotation = Quaternion.Euler(EyelidOpenAngle, 0f, 0f);
        body.localScale = look.Scale;

        // 足元の影。平らな板なので、傾いた地面に埋まらないように少し浮かせる
        GameObject shadow = IslandBuilder.CreateMeshObject("BodyShadow", IslandBuilder.SaveMesh(IslandMeshFactory.CreateGroundQuad()), IslandBuilder.GetMaterial("ContactShadow", "Sorajima/ContactShadow"), npc, hasCollider: false);
        shadow.transform.localPosition = Vector3.up * 0.03f;
        shadow.transform.localScale = new Vector3(0.95f, 1f, 0.95f);
        shadow.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

        var visual = npc.gameObject.AddComponent<NpcVisualScript>();
        IslandBuilder.SetReference(visual, "chest", bones[(int)Bone.Chest]);
        IslandBuilder.SetReference(visual, "head", bones[(int)Bone.Head]);
        IslandBuilder.SetReference(visual, "rightEyelid", bones[(int)Bone.RightEyelid]);
        IslandBuilder.SetReference(visual, "leftEyelid", bones[(int)Bone.LeftEyelid]);
    }

    private static Material[] CreateNpcMaterials(NpcLook look)
    {
        // 順番は Skin の並びと同じにする。肌や目など、変えない所は主人公の物を使う
        Material[] materials = CreateMaterials();
        materials[(int)Skin.Hair] = Copy(Skin.Hair, look.Hair);
        materials[(int)Skin.Coat] = Copy(Skin.Coat, look.Coat);
        materials[(int)Skin.Trim] = Copy(Skin.Trim, look.Trim);
        materials[(int)Skin.Pants] = Copy(Skin.Pants, look.Bottom);
        materials[(int)Skin.Scarf] = Copy(Skin.Scarf, look.Accent);
        return materials;

        Material Copy(Skin skin, Color color)
        {
            Material source = materials[(int)skin];
            return IslandBuilder.GetMaterial($"Npc{look.Name}{skin}", source.shader.name, material =>
            {
                material.CopyPropertiesFromMaterial(source);
                material.SetColor("_BaseColor", color);
            });
        }
    }

    /// <summary> 主人公の部品から、配達人だけの持ち物を外し、住人の服や小物を足して返す </summary>
    private static List<Part> CreateNpcParts(NpcLook look)
    {
        var courierOnly = new HashSet<System.Func<Vector3, float>> { GetHat, GetHatLeather, GetGoggleRing, GetGoggleLens, GetScarfTail, GetBag, GetBagBuckle, GetLetter, GetBelts };
        List<Part> parts = CreateParts().Where(part => !courierOnly.Contains(part.Sdf)).ToList();
        if (look.HasStrawHat) parts.RemoveAll(part => part.Sdf == GetScarfRing);

        // 手袋を外して、素手にする
        Part glove = parts.Find(part => part.Sdf == GetGlove);
        glove.Skin = Skin.Face;
        glove.Tint = _ => Color.white;

        Bounds torso = Range(-0.26f, 0.72f, -0.20f, 0.26f, 1.43f, 0.20f);
        parts.Add(new Part { Skin = Skin.Leather, Voxel = 0.0050f, Bounds = torso, Sdf = GetNpcBelt, Weight = GetTorsoWeight });

        if (look.HasSkirt) parts.Add(new Part { Skin = Skin.Pants, Voxel = 0.0085f, Bounds = Range(-0.34f, 0.10f, -0.32f, 0.34f, 0.95f, 0.32f), Sdf = GetSkirt, Weight = _ => ToWeight(Bone.Hips) });
        if (look.HasApron) parts.Add(new Part { Skin = Skin.Trim, Voxel = 0.0050f, Bounds = torso, Sdf = GetApron, Weight = GetTorsoWeight });
        if (look.HasBeard) parts.Add(new Part { Skin = Skin.Hair, Voxel = 0.0040f, Bounds = Range(-0.11f, 1.34f, -0.03f, 0.11f, 1.54f, 0.13f), Sdf = GetBeard, Weight = _ => ToWeight(Bone.Head) });
        if (look.HasBun) parts.Add(new Part { Skin = Skin.Hair, Voxel = 0.0050f, Bounds = Range(-0.07f, 1.54f, -0.20f, 0.07f, 1.69f, -0.06f), Sdf = GetBun, Weight = _ => ToWeight(Bone.Head) });
        if (look.HasStrawHat) parts.Add(new Part { Skin = Skin.Scarf, Voxel = 0.0050f, Bounds = Range(-0.23f, 1.56f, -0.25f, 0.23f, 1.75f, 0.23f), Sdf = GetStrawHat, Weight = _ => ToWeight(Bone.Head) });
        if (look.HasGlasses) parts.Add(new Part { Skin = Skin.Metal, Voxel = 0.0022f, Bounds = Range(-0.001f, 1.48f, 0.05f, 0.09f, 1.57f, 0.13f), IsMirrored = true, Sdf = GetGlasses, Weight = _ => ToWeight(Bone.Head) });

        // 目や口の細い部品まで粗くすると形が消えるため、大きな部品だけを粗くする
        foreach (Part part in parts)
        {
            if (part.Voxel > 0.0035f) part.Voxel *= NpcVoxelRate;
        }

        return parts;
    }

    private static float GetNpcBelt(Vector3 p) => Cut(Mathf.Abs(GetTorso(p) - 0.004f) - 0.0065f, Mathf.Abs(p.y - 0.985f) - 0.0165f, 0.003f);

    /// <summary> 腰からすねまで広がる、ひだのあるスカート </summary>
    private static float GetSkirt(Vector3 p)
    {
        const float Hem = 0.17f;
        float rate = Mathf.InverseLerp(0.92f, Hem, p.y);
        float width = Mathf.Lerp(0.150f, 0.285f, rate);
        float depth = Mathf.Lerp(0.112f, 0.260f, rate);
        float d = (new Vector2(p.x / width, (p.z + 0.004f) / depth).magnitude - 1f) * depth;
        d += Mathf.Sin(Mathf.Atan2(p.x, p.z) * 13f) * 0.009f * rate;
        // 内側をくり抜き、下からのぞいても板のように見えないようにする
        float inside = Mathf.Max(d + 0.020f, p.y - 0.80f);
        d = Cut(d, Mathf.Max(Hem - p.y, p.y - 0.92f), 0.008f);
        return Cut(d, -inside, 0.004f);
    }

    /// <summary> 胸から上着のすそまでを覆うエプロン </summary>
    private static float GetApron(Vector3 p)
    {
        float halfWidth = Mathf.Lerp(0.130f, 0.078f, Mathf.InverseLerp(0.96f, 1.06f, p.y));
        float edge = Mathf.Max(Mathf.Abs(p.x) - halfWidth, p.y - 1.250f, Mathf.Max(0.750f - p.y, -p.z));
        return Cut(Mathf.Abs(GetTorso(p) - 0.013f) - 0.0065f, edge, 0.004f);
    }

    /// <summary> 耳の前からあごまでを覆うひげ。口の所は開ける </summary>
    private static float GetBeard(Vector3 p)
    {
        // 毛の流れに見える、縦の筋
        float strand = Mathf.Sin(p.x * 260f + p.y * 40f) * 0.0022f;
        p.x = Mathf.Abs(p.x);
        float d = Limb(p, new Vector3(0.080f, 1.512f, 0.012f), new Vector3(0.046f, 1.450f, 0.050f), 0.012f, 0.026f);
        d = Join(d, Ellipsoid(p, new Vector3(0f, 1.425f, 0.058f), new Vector3(0.056f, 0.052f, 0.036f)), 0.025f);
        d = Cut(d, -Ellipsoid(p, new Vector3(0f, 1.470f, 0.095f), new Vector3(0.027f, 0.012f, 0.040f)), 0.006f);
        d = Join(d, Limb(p, new Vector3(0.003f, 1.4860f, 0.086f), new Vector3(0.036f, 1.4760f, 0.072f), 0.0080f, 0.0040f), 0.004f);
        return d + strand;
    }

    private static float GetBun(Vector3 p)
    {
        float strand = Mathf.Sin(Mathf.Atan2(p.x, p.y - 1.615f) * 9f + p.z * 60f) * 0.0018f;
        return Ellipsoid(p, new Vector3(0f, 1.615f, -0.130f), new Vector3(0.046f, 0.046f, 0.042f)) + strand;
    }

    private static float GetStrawHat(Vector3 p)
    {
        float radius = new Vector2(p.x, p.z + 0.012f).magnitude;
        // つばは、外側ほど少し下がる。編み目に見える細い輪を付ける
        float height = 1.626f - radius * radius * 0.7f + Mathf.Sin(radius * 420f) * 0.0012f;
        float brim = Cut(Mathf.Abs(p.y - height) - 0.0065f, radius - 0.205f, 0.004f);
        float crown = Ellipsoid(p, new Vector3(0f, 1.630f, -0.012f), new Vector3(0.108f, 0.092f, 0.120f)) + Mathf.Sin(p.y * 420f) * 0.0010f;
        float d = Join(brim, Cut(crown, 1.612f - p.y, 0.004f), 0.010f);
        // 頭が入る所をくり抜く
        return Cut(d, -Ellipsoid(p, new Vector3(0f, 1.610f, -0.012f), new Vector3(0.094f, 0.090f, 0.106f)), 0.003f);
    }

    /// <summary> 丸い眼鏡の右半分。左は、同じ形を写して作る </summary>
    private static float GetGlasses(Vector3 p)
    {
        Vector3 q = p - new Vector3(EyeCenter.x + 0.002f, EyeCenter.y - 0.002f, 0.101f - Mathf.Max(0f, p.x - 0.02f) * 0.25f);
        float ring = new Vector2(new Vector2(q.x, q.y).magnitude - 0.0265f, q.z).magnitude - 0.0021f;
        float bridge = Limb(p, new Vector3(0f, 1.530f, 0.103f), new Vector3(0.011f, 1.528f, 0.101f), 0.0020f, 0.0020f);
        float temple = Limb(p, new Vector3(0.0635f, 1.526f, 0.090f), new Vector3(0.0880f, 1.540f, 0.055f), 0.0020f, 0.0020f);
        return Mathf.Min(ring, bridge, temple);
    }
}
