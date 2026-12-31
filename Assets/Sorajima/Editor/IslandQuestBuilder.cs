using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 住人・配達品・最後の荷物・会話の UI を、シーンに置く場所。IslandGameBuilder.CreateAll から呼ばれる。<br/>
/// 配達の文章は Assets/Sorajima/Quests のファイルに、住人のいつもの会話はシーンの Residents の中にある。
/// </summary>
public static class IslandQuestBuilder
{
    private const string QuestFolder = IslandBuilder.Root + "/Quests";
    private const string NpcFolder = IslandBuilder.PrefabFolder + "/Npc";
    private const string ResidentsName = "Residents";
    private const string ParcelsName = "Parcels";

    // 住人の見た目。1つにつき、プレハブが1つできる
    private static readonly NpcLook[] Looks =
    {
        new NpcLook { Name = "Postmaster", Hair = new Color(0.62f, 0.60f, 0.60f), Coat = new Color(0.20f, 0.30f, 0.47f), Trim = new Color(0.86f, 0.74f, 0.42f), Bottom = new Color(0.25f, 0.27f, 0.36f), Accent = new Color(0.82f, 0.80f, 0.74f), HasSkirt = true, HasBun = true, HasGlasses = true, Scale = Vector3.one * 0.97f },
        new NpcLook { Name = "Clockmaker", Hair = new Color(0.25f, 0.19f, 0.17f), Coat = new Color(0.45f, 0.24f, 0.21f), Trim = new Color(0.50f, 0.37f, 0.24f), Bottom = new Color(0.27f, 0.25f, 0.26f), Accent = new Color(0.33f, 0.46f, 0.40f), HasApron = true, HasGlasses = true, HasBeard = true, Scale = new Vector3(1.02f, 1.02f, 1.02f) },
        new NpcLook { Name = "Miller", Hair = new Color(0.66f, 0.42f, 0.22f), Coat = new Color(0.44f, 0.51f, 0.35f), Trim = new Color(0.87f, 0.83f, 0.73f), Bottom = new Color(0.45f, 0.36f, 0.28f), Accent = new Color(0.86f, 0.70f, 0.38f), HasApron = true, HasBeard = true, HasStrawHat = true, Scale = new Vector3(1.16f, 1.06f, 1.16f) },
        new NpcLook { Name = "HutKeeper", Hair = new Color(0.83f, 0.81f, 0.78f), Coat = new Color(0.40f, 0.27f, 0.41f), Trim = new Color(0.80f, 0.74f, 0.66f), Bottom = new Color(0.34f, 0.30f, 0.33f), Accent = new Color(0.72f, 0.45f, 0.30f), HasSkirt = true, HasBun = true, Scale = Vector3.one * 0.93f },
        new NpcLook { Name = "Florist", Hair = new Color(0.72f, 0.38f, 0.24f), Coat = new Color(0.80f, 0.55f, 0.48f), Trim = new Color(0.93f, 0.90f, 0.82f), Bottom = new Color(0.45f, 0.56f, 0.44f), Accent = new Color(0.90f, 0.76f, 0.40f), HasSkirt = true, HasApron = true, HasBun = true, Scale = Vector3.one * 0.95f },
        new NpcLook { Name = "Child", Hair = new Color(0.36f, 0.24f, 0.16f), Coat = new Color(0.36f, 0.55f, 0.62f), Trim = new Color(0.90f, 0.86f, 0.74f), Bottom = new Color(0.42f, 0.34f, 0.27f), Accent = new Color(0.86f, 0.52f, 0.26f), Scale = Vector3.one * 0.72f },
    };

    /// <summary> 確認の後、住人と配達品を元の場所と会話に戻す </summary>
    [MenuItem("空島/住人と配達品だけ置き直す")]
    private static void OnReplaceResidents()
    {
        Terrain terrain = Object.FindAnyObjectByType<Terrain>();
        if (terrain == null)
        {
            EditorUtility.DisplayDialog("住人と配達品だけ置き直す", "Terrain が見つかりません。SorajimaScene を開いてください。", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog("住人と配達品だけ置き直す", "Residents と Parcels の中を作り直します。\n手で動かした住人や、シーンで書き換えた会話は元に戻ります。\nQuests フォルダーの文章は、そのまま残ります。", "置き直す", "やめる")) return;

        PlaceAll(terrain, CreateQuests());
        EditorSceneManager.MarkSceneDirty(terrain.gameObject.scene);
    }

    /// <summary> 住人・配達品・UI がシーンに置かれ、配達の仕組みが manager に付く </summary>
    public static void CreateAll(Terrain terrain, GameObject player, GameObject manager, GameObject canvas)
    {
        QuestData[] quests = CreateQuests();
        SetReferences(manager.AddComponent<QuestManagerScript>(), "quests", quests);
        IslandUIBuilder.CreateQuestUI(canvas, player);
        PlaceAll(terrain, quests);
    }

    private static void PlaceAll(Terrain terrain, QuestData[] quests)
    {
        foreach (string name in new[] { ResidentsName, ParcelsName })
        {
            GameObject old = GameObject.Find(name);
            if (old != null) Object.DestroyImmediate(old);
        }

        Physics.SyncTransforms();
        PlaceResidents(terrain, quests);
        PlaceParcels(terrain, quests);
    }

    // ここから下は、配達の文章

    /// <summary> 配達のファイルを順番に返す。なければ作る。すでにあるファイルの文章は変えない </summary>
    private static QuestData[] CreateQuests()
    {
        Directory.CreateDirectory(QuestFolder);
        AssetDatabase.Refresh();

        // [Memo] : 物語の内容は仮。決まったら、Quests フォルダーのファイルを書き換える
        return new[]
        {
            GetQuest("Quest_ClockGear", quest =>
            {
                quest.Title = "時計塔の歯車";
                quest.ItemName = "真ちゅうの歯車";
                quest.PartName = "大歯車";
                quest.Hint = "森の奥の、大樹の広場";
                quest.ReturnHint = "時計塔の前の、ロイに届ける";
                quest.RequestLines = new[]
                {
                    "おや、その帽子……あの配達人の弟子かい。\n私はロイ。この時計塔の番をしている。",
                    "君の師匠に、歯車の配達を頼んでいたんだ。\nところが嵐の夜に、荷物がかばんごと飛ばされてしまってね。",
                    "山のふもとの森に、とびきり大きな木がある。\nその根元で、光る物を見たという人がいるんだ。探してくれないか。",
                };
                quest.WaitingLines = new[] { "大きな木は、山のふもとの森の奥だよ。\n森の中からでも、頭ひとつ高く見えるはずだ。" };
                quest.ThanksLines = new[]
                {
                    "おお、この歯車だ！ これで鐘の音が、また正しくなる。",
                    "お礼に、君の師匠の話をしよう。\nあの人は、荷物を一度も遅らせなかった。……なのに、必ず寄り道をしていたんだ。",
                    "「近道は、早く着くだけだ」が口ぐせでね。\n島の高い所から、いつも空の向こうを見ていたよ。",
                    "そうだ、これを預かっていたんだ。山頂の大飛射機に使う、大歯車。\n「弟子が荷物を届けに来たら、渡してほしい」とね。",
                };
                quest.AfterLines = new[] { "鐘の音が聞こえるたびに、あの人を思い出すよ。\n君も、寄り道は得意かい？" };
            }),
            GetQuest("Quest_WheatSeed", quest =>
            {
                quest.Title = "風車小屋の種麦";
                quest.ItemName = "種麦の袋";
                quest.PartName = "風の羽根車";
                quest.Hint = "滝つぼの谷の、滝の裏";
                quest.ReturnHint = "風車の丘の、ガンツに届ける";
                quest.RequestLines = new[]
                {
                    "よう、旅の人！ おれは粉ひきのガンツだ。\nあんた、配達人か。ちょうどよかった！",
                    "来年まく種麦を、配達人に預けてたんだがな。\nあの嵐で、谷へ落っこちたらしい。",
                    "山の谷川をさかのぼると、でっかい滝がある。\nあの滝の裏には、ほら穴があるんだ。流れ着くなら、あそこだろうよ。",
                };
                quest.WaitingLines = new[] { "滝は、吊り橋の下の谷川をさかのぼった所だ。\n水をくぐるのを、こわがるなよ！" };
                quest.ThanksLines = new[]
                {
                    "おお、ぬれてねえ！ これで来年も、うまいパンが焼けるぞ。",
                    "あんたの師匠はな、よくこの丘で、風車を眺めてたんだ。\n「風は、どこから来ると思う？」なんて聞いてきてよ。",
                    "おれは、海の向こうだろって答えた。\nそしたら、うれしそうに笑ってたな。「ああ、次の島からだ」ってよ。",
                    "で、こいつが預かり物の、風の羽根車だ。\nでっけえ飛射機の部品らしいが……あの人、どこまで飛ぶ気だったのかねえ。",
                };
                quest.AfterLines = new[] { "今日もいい風だ！\nこの風も、次の島とやらから来てるのかねえ。" };
            }),
            GetQuest("Quest_Telescope", quest =>
            {
                quest.Title = "山小屋の望遠鏡";
                quest.ItemName = "古い望遠鏡";
                quest.PartName = "風見のレンズ";
                quest.Hint = "見張り岩の先の、離れた小島";
                quest.ReturnHint = "山小屋の、マーサに届ける";
                quest.RequestLines = new[]
                {
                    "まあ、お客さんとは珍しいね。私はマーサ。\nその首巻きの色……あの子の弟子だね。すぐわかったよ。",
                    "あの子に修理を頼んだ望遠鏡が、まだ戻らなくてね。\nここから見える岩の塔の、もっと先。空のはずれの小島で、何かが光るんだよ。",
                    "浮いている石を、跳んで渡るんだ。\n危ないと思ったら、すぐにグライダーを開くんだよ。",
                };
                quest.WaitingLines = new[] { "池のほとりの吊り橋を渡って、岩の塔へお行き。\nその先に、石が浮かんでいるよ。" };
                quest.ThanksLines = new[]
                {
                    "ああ、これだよ。レンズまで、ぴかぴかに磨いてある。\nあの子らしいねえ。",
                    "嵐の次の晩、あの子はうちに泊まったんだ。\n「もうすぐ弟子が来る。道は教えずに、寄り道を教えてやって」ってね。",
                    "夜明け前に、山頂の方へ登っていったよ。\nそれきり、下りてくるのを見ていないんだ。",
                    "これは、あの子の忘れ物……いや、わざと置いていったんだろうね。\n大飛射機の、風見のレンズ。持っておいき。",
                };
                quest.AfterLines = new[] { "望遠鏡をのぞくと、雲の海の向こうに、小さな影が見えるんだよ。\nあれも、島なのかねえ。" };
            }),
        };
    }

    private static QuestData GetQuest(string name, System.Action<QuestData> setUp)
    {
        string path = $"{QuestFolder}/{name}.asset";
        var quest = AssetDatabase.LoadAssetAtPath<QuestData>(path);
        if (quest != null) return quest;

        quest = ScriptableObject.CreateInstance<QuestData>();
        setUp(quest);
        AssetDatabase.CreateAsset(quest, path);
        return quest;
    }

    // ここから下は、住人を置く処理

    private static void PlaceResidents(Terrain terrain, QuestData[] quests)
    {
        Dictionary<string, GameObject> prefabs = CreateNpcPrefabs();
        Transform root = new GameObject(ResidentsName).transform;

        Vector2 town = IslandShape.TownCenter;

        // 配達屋の局長。扉をふさがないように、少し横に立つ
        Transform office = FindInTown("PostOffice");
        GameObject postmaster = Place("Postmaster", office.TransformPoint(new Vector3(-2.6f, 0f, 6.3f)), lookAt: office.TransformPoint(new Vector3(-2.6f, 0f, 20f)));
        var script = postmaster.AddComponent<PostmasterScript>();
        SetText(script, "npcName", "局長ハンナ");
        SetLines(script, "arrivalLines",
            "いらっしゃい。……あら、その帽子とかばん。\nもしかして、あなたが、あの人の弟子？",
            "私はハンナ。この島の配達屋の局長よ。\nあなたの師匠は、半年前からここで働いてくれていたの。",
            "でも、10日前の嵐の夜に、荷物が島じゅうに散らばってしまって。\nあの人はそれを拾い集めたあと、どこかへ消えてしまったのよ。",
            "見つからなかった荷物が、あと3つあるの。\n時計塔のロイ、風車の丘のガンツ、山小屋のマーサが待っているわ。",
            "届けてあげれば、みんな、あの人の話をしてくれるはずよ。\n急がなくていいわ。この島は、寄り道したくなる所ばかりだもの。",
            "そうそう、町はずれに飛射機（ひしゃき）があるの。風の力で、人を遠くへ飛ばす機械よ。\n風車の丘へ行くなら、使ってみて。",
            "ほかの飛射機は、嵐で壊れてしまって。\n配達が片づくたびに、町のみんなで直していくわ。");
        SetLines(script, "deliveryLines",
            "待っているのは、時計塔のロイ、風車の丘のガンツ、山小屋のマーサよ。\n風車は橋を渡った先、山小屋は山の中腹の池のほとり。",
            "そうそう、島には「風の羽根」が落ちているの。\n集めるほど、長く走れて、遠くまで飛べるようになるそうよ。");
        SetLines(script, "lastParcelLines",
            "3つとも届けてくれたのね。本当にありがとう！\n……それは、大飛射機の部品？ あの人、みんなに預けていたのね。",
            "山頂に、とびきり大きな飛射機があるの。\n昔の配達人は、あれで島から島へ飛んでいたそうよ。",
            "それと、もう1つだけ、荷物が残っているの。\nあの人が最後に「これは山頂に置いておく」と言っていた荷物よ。",
            "宛名は教えてくれなかった。「行けばわかる」って笑うだけで。\nただ、強い風が吹いていて、だれも近づけないの。",
            "風の羽根を10個ほど集めれば、風が道を開けてくれるはずよ。\n行ってらっしゃい、配達人さん。");
        SetLines(script, "summitLines", "最後の荷物も大飛射機も、山頂にあるわ。\n風の羽根が10個あれば、荷物を包む風の中へ入れるはずよ。");
        SetLines(script, "endingLines",
            "読んだのね。……いい顔になったわ。",
            "次の島へ行く前に、もう少しこの島を歩いていって。\nまだ見つけていない景色が、きっとあるから。");

        // 配達を頼む3人
        Transform tower = FindInTown("ClockTower");
        AddNpc(Place("Clockmaker", GetFrontOf(tower, 7.5f)), "時計番のロイ", quests[0], "やあ、いらっしゃい。旅の人かな。\n配達屋なら、噴水の広場に面した、青い屋根の建物だよ。");
        AddNpc(Place("Miller", GetFree(IslandShape.Windmill + new Vector2(-7f, -5f))), "粉ひきのガンツ", quests[1], "よう！ いい風だろう。\n町の配達屋のハンナが、だれかを待ってるみたいだったぞ。");
        AddNpc(Place("HutKeeper", GetFrontOf(FindObject("MountainHut"), 5f)), "山小屋のマーサ", quests[2], "おや、よくここまで登ってきたねえ。\nゆっくり休んでおいき。町の配達屋には、もう寄ったのかい？");

        // 頼み事のない人。寄り道の手がかりを話す
        AddNpc(Place("Florist", GetFree(town + new Vector2(9f, -7f))), "花屋のリゼ", null, "いらっしゃい！ 町の時計塔には登った？\nてっぺんに、きらっと光る物が見えるのよ。", "高い所からグライダーで飛べば、届くかもしれないわね。");
        AddNpc(Place("Child", GetFree(town + new Vector2(-8f, 6f))), "トム", null, "ねえねえ、知ってる？ 川の石橋の下に、青い羽根が落ちてるんだよ。", "川に近づくと怒られるから、ぼくは取りに行けないんだ。\nだから、とくべつに教えてあげる！");

        GameObject Place(string look, Vector3 position, Vector3? lookAt = null)
        {
            var npc = (GameObject)PrefabUtility.InstantiatePrefab(prefabs[look], root);
            npc.name = look;
            Vector3 ground = IslandGameBuilder.GetTop(position) - Vector3.up * IslandGameBuilder.FloatHeight;
            Vector3 direction = (lookAt ?? new Vector3(town.x, 0f, town.y)) - ground;
            npc.transform.SetPositionAndRotation(ground, Quaternion.Euler(0f, Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg, 0f));
            Physics.SyncTransforms();
            return npc;
        }

        Vector3 GetFree(Vector2 p) => IslandGameBuilder.FindFreeSpot(terrain, p);

        // 建物の正面で、空いている所
        Vector3 GetFrontOf(Transform building, float distance)
        {
            Vector3 front = building.TransformPoint(new Vector3(2f, 0f, distance));
            return GetFree(new Vector2(front.x, front.z));
        }
    }

    private static void AddNpc(GameObject npc, string npcName, QuestData quest, params string[] lines)
    {
        var script = npc.AddComponent<NpcScript>();
        SetText(script, "npcName", npcName);
        SetLines(script, "normalLines", lines);
        IslandBuilder.SetReference(script, "quest", quest);
    }

    /// <summary> 見た目ごとに住人のプレハブを保存して返す。プレハブを直すと、置いてある住人にも反映される </summary>
    private static Dictionary<string, GameObject> CreateNpcPrefabs()
    {
        Directory.CreateDirectory(NpcFolder);
        AssetDatabase.Refresh();

        var prefabs = new Dictionary<string, GameObject>();
        foreach (NpcLook look in Looks)
        {
            var npc = new GameObject(look.Name);
            var body = npc.AddComponent<CapsuleCollider>();
            body.height = 1.8f * look.Scale.y;
            body.radius = 0.34f * look.Scale.x;
            body.center = Vector3.up * body.height / 2f;
            PlayerModelBuilder.CreateNpcVisual(npc.transform, look);

            prefabs[look.Name] = PrefabUtility.SaveAsPrefabAsset(npc, $"{NpcFolder}/{look.Name}.prefab");
            Object.DestroyImmediate(npc);
        }

        return prefabs;
    }

    private static Transform FindInTown(string name)
    {
        foreach (Transform building in GameObject.Find("Houses").transform)
        {
            if (building.name == name) return building;
        }

        return FindObject(name);
    }

    private static Transform FindObject(string name) => GameObject.Find(name).transform;

    // ここから下は、配達品を置く処理

    private static void PlaceParcels(Terrain terrain, QuestData[] quests)
    {
        Transform root = new GameObject(ParcelsName).transform;
        Vector3 tree = IslandShape.GiantTree;
        Vector3 cave = IslandShape.CaveChamber;

        PlaceParcel("Parcel_ClockGear", quests[0], CreateGear(), IslandGameBuilder.FindFreeSpot(terrain, new Vector2(tree.x - 9f, tree.z + 7f)));
        PlaceParcel("Parcel_WheatSeed", quests[1], CreateSack(), cave + Quaternion.Euler(0f, 60f, 0f) * Vector3.forward * 4.5f + Vector3.up * 2f);
        PlaceParcel("Parcel_Telescope", quests[2], CreateTelescope(), IslandGameBuilder.GetTop(IslandLandmarkBuilder.HiddenIslet + new Vector3(1.8f, 0f, 1.2f)));
        PlaceLastParcel(root, IslandGameBuilder.FindFreeSpot(terrain, IslandShape.MountainCenter + new Vector2(-3.5f, -2f)));

        void PlaceParcel(string name, QuestData quest, Mesh mesh, Vector3 position)
        {
            Transform parcel = IslandBuilder.CreateGroup(name, root, FindFloor(position));
            CreateSolid("Model", mesh, parcel);

            GameObject beam = IslandBuilder.CreateMeshObject("Beam", IslandGameBuilder.CreateBeamMesh(), GetBeamMaterial(), parcel, hasCollider: false);
            beam.transform.localScale = new Vector3(0.8f, 22f, 0.8f);
            SetEffectOnly(beam);

            var script = parcel.gameObject.AddComponent<ParcelScript>();
            IslandBuilder.SetReference(script, "quest", quest);
            IslandBuilder.SetReference(script, "beam", beam);
        }
    }

    private static void PlaceLastParcel(Transform root, Vector3 position)
    {
        Transform parcel = IslandBuilder.CreateGroup("LastParcel", root, FindFloor(position));
        GameObject model = CreateSolid("Model", CreateBox(), parcel);
        GameObject wind = IslandBuilder.CreateMeshObject("Wind", CreateWind(), GetWindMaterial(), parcel, hasCollider: false);
        SetEffectOnly(wind);

        var script = parcel.gameObject.AddComponent<LastParcelScript>();
        IslandBuilder.SetReference(script, "model", model);
        IslandBuilder.SetReference(script, "wind", wind.transform);
        SetLines(script, "openLines",
            "風が、ふっと止んだ。",
            "包みの宛名を見る。\n……そこに書いてあったのは、自分の名前だった。");
        SetLines(script, "letterLines",
            "よくここまで来たな。\n町からまっすぐ登ってきたのなら、もう一度やり直しだ。",
            "……冗談だよ。3人の荷物を届けて、風の羽根を集めて、\nたっぷり寄り道をして来たんだろう。",
            "黙って行って、すまなかった。\n道を教えたら、きっとお前は、その道だけを歩いてしまうから。",
            "この島の風は、次の島から吹いている。\n私は先に行って、向こうの空を見てくる。",
            "お前はもう、見習いじゃない。\n大飛射機を直したら、次の島まで飛んでおいで。待っている。　――師匠より");
    }

    /// <summary> p のすぐ下にある床を返す。洞窟の中でも使えるように、上空からではなく p から調べる </summary>
    private static Vector3 FindFloor(Vector3 p)
    {
        if (Physics.Raycast(p + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 20f, ~0, QueryTriggerInteraction.Ignore)) return hit.point;

        Debug.LogWarning($"[Quest] {p} の下に床がないため、そのまま置きます。");
        return p;
    }

    private static Material GetBeamMaterial() => IslandBuilder.GetMaterial("ParcelBeam", "Sorajima/LightBeam", material => material.SetColor("_Color", new Color(1f, 0.72f, 0.28f, 0.55f)));

    private static Material GetWindMaterial() => IslandBuilder.GetMaterial("ParcelWind", "Sorajima/LightBeam", material =>
    {
        material.SetColor("_Color", new Color(1.6f, 2.0f, 2.1f));
        // 光の柱と違い、すぐ近くでも見えるようにする
        material.SetFloat("_NearDistance", -1f);
        material.SetFloat("_FullDistance", 0f);
    });

    private static GameObject CreateSolid(string name, Mesh mesh, Transform parent)
    {
        return IslandBuilder.CreateMeshObject(name, mesh, IslandBuilder.GetMaterial("Solid", "Sorajima/ToonLit"), parent, hasCollider: false);
    }

    /// <summary> 光や風の板が、影を落とさないようにする </summary>
    private static void SetEffectOnly(GameObject effect)
    {
        var renderer = effect.GetComponent<MeshRenderer>();
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }

    private static Mesh CreateGear()
    {
        var brass = new Color(0.85f, 0.62f, 0.24f);
        var pen = new MeshPen(21);
        // 地面に斜めに刺さっているように見せる
        pen.Push(new Vector3(0f, 0.30f, 0f), Quaternion.Euler(68f, 20f, 0f));
        pen.Cylinder(Vector3.down * 0.05f, 0.30f, 0.30f, 0.10f, 20, brass);
        pen.Cylinder(Vector3.down * 0.08f, 0.10f, 0.10f, 0.16f, 12, brass * 0.7f);
        for (int i = 0; i < 10; i++)
        {
            Quaternion rotation = Quaternion.Euler(0f, i * 36f, 0f);
            pen.Box(rotation * Vector3.forward * 0.33f, new Vector3(0.10f, 0.09f, 0.12f), rotation, brass);
        }

        pen.Pop();
        return pen.ToMesh("ParcelGear");
    }

    private static Mesh CreateSack()
    {
        var cloth = new Color(0.80f, 0.68f, 0.47f);
        var pen = new MeshPen(22);
        pen.Cylinder(Vector3.zero, 0.24f, 0.31f, 0.18f, 14, cloth);
        pen.Cylinder(Vector3.up * 0.18f, 0.31f, 0.25f, 0.26f, 14, cloth);
        pen.Cylinder(Vector3.up * 0.44f, 0.25f, 0.09f, 0.12f, 14, cloth);
        pen.Cylinder(Vector3.up * 0.55f, 0.10f, 0.10f, 0.05f, 12, new Color(0.62f, 0.24f, 0.18f));
        pen.Cylinder(Vector3.up * 0.60f, 0.08f, 0.17f, 0.12f, 12, cloth);
        return pen.ToMesh("ParcelSack");
    }

    private static Mesh CreateTelescope()
    {
        var leather = new Color(0.42f, 0.25f, 0.15f);
        var brass = new Color(0.85f, 0.62f, 0.24f);
        var pen = new MeshPen(23);
        pen.Push(new Vector3(-0.34f, 0.11f, 0f), Quaternion.Euler(0f, 0f, -84f));
        pen.Cylinder(Vector3.zero, 0.10f, 0.10f, 0.36f, 14, leather);
        pen.Cylinder(Vector3.up * -0.03f, 0.115f, 0.115f, 0.07f, 14, brass);
        pen.Cylinder(Vector3.up * 0.34f, 0.105f, 0.105f, 0.04f, 14, brass);
        pen.Cylinder(Vector3.up * 0.38f, 0.075f, 0.075f, 0.24f, 14, leather);
        pen.Cylinder(Vector3.up * 0.62f, 0.085f, 0.085f, 0.05f, 14, brass);
        pen.Pop();
        return pen.ToMesh("ParcelTelescope");
    }

    private static Mesh CreateBox()
    {
        var paper = new Color(0.78f, 0.62f, 0.42f);
        var ribbon = new Color(0.70f, 0.20f, 0.16f);
        var pen = new MeshPen(24);
        pen.Box(Vector3.up * 0.24f, new Vector3(0.72f, 0.48f, 0.52f), paper);
        pen.Box(Vector3.up * 0.24f, new Vector3(0.10f, 0.50f, 0.54f), ribbon);
        pen.Box(Vector3.up * 0.24f, new Vector3(0.74f, 0.50f, 0.10f), ribbon);
        pen.Box(new Vector3(0.20f, 0.49f, 0.15f), new Vector3(0.22f, 0.02f, 0.14f), new Color(0.95f, 0.93f, 0.86f));
        return pen.ToMesh("ParcelBox");
    }

    /// <summary> 荷物の周りを回りながら上る、4本の風の帯を作る </summary>
    private static Mesh CreateWind()
    {
        const int RibbonCount = 4;
        const int StepCount = 24;
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var uvs = new List<Vector2>();
        var triangles = new List<int>();

        for (int ribbon = 0; ribbon < RibbonCount; ribbon++)
        {
            for (int i = 0; i <= StepCount; i++)
            {
                float t = i / (float)StepCount;
                float angle = ribbon * Mathf.PI * 2f / RibbonCount + t * Mathf.PI * 1.5f;
                var direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                float width = 0.34f * Mathf.Sin(t * Mathf.PI);
                Vector3 center = direction * (0.95f + 0.35f * t) + Vector3.up * (0.15f + t * 2.3f);
                for (int side = 0; side < 2; side++)
                {
                    vertices.Add(center + Vector3.up * (side - 0.5f) * width);
                    normals.Add(direction);
                    uvs.Add(new Vector2(t, side * 0.5f));
                }

                if (i == StepCount) continue;
                int v = vertices.Count - 2;
                triangles.AddRange(new[] { v, v + 1, v + 2, v + 2, v + 1, v + 3 });
            }
        }

        var mesh = new Mesh { name = "ParcelWind" };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    // ここから下は、Inspector で入力するのと同じように、private な [SerializeField] へ値を入れる処理

    private static void SetText(Component component, string fieldName, string value)
    {
        var serialized = new SerializedObject(component);
        serialized.FindProperty(fieldName).stringValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetLines(Component component, string fieldName, params string[] lines)
    {
        var serialized = new SerializedObject(component);
        SerializedProperty property = serialized.FindProperty(fieldName);
        property.arraySize = lines.Length;
        for (int i = 0; i < lines.Length; i++) property.GetArrayElementAtIndex(i).stringValue = lines[i];
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetReferences(Component component, string fieldName, Object[] values)
    {
        var serialized = new SerializedObject(component);
        SerializedProperty property = serialized.FindProperty(fieldName);
        property.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }
}
