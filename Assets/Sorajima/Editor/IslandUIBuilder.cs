using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary> ハート・スタミナの輪・画面を覆う白を作る場所。IslandBuilder から呼ばれる </summary>
public static class IslandUIBuilder
{
    private const int HeartCount = 5;       // Player の PlayerHealthScript の最大の数と合わせる
    private const int SpriteSize = 128;

    /// <summary> 全ての UI をシーンに作り、主人公とカメラにつなぐ。主人公とカメラを作った後に呼ぶ </summary>
    public static void CreateAll(GameObject player, Camera camera)
    {
        CreateStatusUI(player, camera);
        CreateScreenFade();
    }

    private static void CreateStatusUI(GameObject player, Camera camera)
    {
        GameObject canvas = CreateCanvas("PlayerStatusCanvas", sortingOrder: 0);

        // ハート。左上から横に並べる
        RectTransform hearts = CreateRect("Hearts", canvas.transform, Vector2.zero, Vector2.zero);
        hearts.anchorMin = hearts.anchorMax = new Vector2(0f, 1f);
        hearts.anchoredPosition = new Vector2(70f, -66f);

        Sprite heartSprite = CreateSprite("Heart", IsInsideHeart);
        for (int i = 0; i < HeartCount; i++)
        {
            Image heart = CreateImage("Heart", hearts, new Vector2(i * 56f, 0f), 50f, heartSprite, Color.white);
            AddShadow(heart.gameObject);
        }

        // スタミナの輪。暗い輪の上に、減っていく輪を重ねる
        RectTransform staminaObject = CreateRect("Stamina", canvas.transform, Vector2.zero, new Vector2(62f, 62f));
        CanvasGroup staminaGroup = staminaObject.gameObject.AddComponent<CanvasGroup>();
        staminaGroup.alpha = 0f;

        Sprite ringSprite = CreateSprite("StaminaRing", IsInsideRing);
        CreateImage("RingBack", staminaObject, Vector2.zero, 62f, ringSprite, new Color(0.06f, 0.12f, 0.22f, 0.6f));
        Image ring = CreateImage("Ring", staminaObject, Vector2.zero, 62f, ringSprite, Color.white);
        ring.type = Image.Type.Filled;
        ring.fillMethod = Image.FillMethod.Radial360;
        ring.fillOrigin = (int)Image.Origin360.Top;
        ring.fillClockwise = false;

        var ui = canvas.AddComponent<PlayerStatusUIScript>();
        IslandBuilder.SetReference(ui, "health", player.GetComponent<PlayerHealthScript>());
        IslandBuilder.SetReference(ui, "stamina", player.GetComponent<PlayerStaminaScript>());
        IslandBuilder.SetReference(ui, "playerCamera", camera);
        IslandBuilder.SetReference(ui, "heartParent", hearts);
        IslandBuilder.SetReference(ui, "staminaGroup", staminaGroup);
        IslandBuilder.SetReference(ui, "staminaRing", ring);
    }

    /// <summary> 風の羽根の数と、短い知らせを出す UI を作って、その Canvas を返す </summary>
    public static GameObject CreateGameUI()
    {
        GameObject canvas = CreateCanvas("GameCanvas", sortingOrder: 1);

        // 羽根の数。ハートの下に置く
        RectTransform counter = CreateRect("FeatherCount", canvas.transform, Vector2.zero, Vector2.zero);
        counter.anchorMin = counter.anchorMax = new Vector2(0f, 1f);
        counter.anchoredPosition = new Vector2(70f, -128f);
        Image icon = CreateImage("Icon", counter, Vector2.zero, 48f, CreateSprite("FeatherIcon", IsInsideFeather), new Color(0.62f, 0.95f, 1f));
        AddShadow(icon.gameObject);
        Text count = CreateText("CountText", counter, new Vector2(136f, 0f), new Vector2(200f, 50f), 32, TextAnchor.MiddleLeft);
        var countUI = counter.gameObject.AddComponent<FeatherCountUIScript>();
        IslandBuilder.SetReference(countUI, "countText", count);
        IslandBuilder.SetReference(countUI, "icon", icon.rectTransform);

        // 短い知らせ。画面の下側に、暗い帯を敷いて出す
        RectTransform message = CreateRect("Message", canvas.transform, Vector2.zero, new Vector2(760f, 124f));
        message.anchorMin = message.anchorMax = new Vector2(0.5f, 0f);
        message.anchoredPosition = new Vector2(0f, 190f);
        Image back = message.gameObject.AddComponent<Image>();
        back.color = new Color(0.05f, 0.11f, 0.22f, 0.62f);
        back.raycastTarget = false;
        CanvasGroup group = message.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        var messageUI = canvas.AddComponent<MessageUIScript>();
        IslandBuilder.SetReference(messageUI, "group", group);
        IslandBuilder.SetReference(messageUI, "titleText", CreateText("TitleText", message, new Vector2(0f, 24f), new Vector2(740f, 60f), 38, TextAnchor.MiddleCenter));
        IslandBuilder.SetReference(messageUI, "bodyText", CreateText("BodyText", message, new Vector2(0f, -28f), new Vector2(740f, 44f), 26, TextAnchor.MiddleCenter));
        return canvas;
    }

    /// <summary> 会話の窓・ボタンの案内・やることの一覧・終わりの画面を、canvas の中に作る </summary>
    public static void CreateQuestUI(GameObject canvas, GameObject player)
    {
        var move = player.GetComponent<PlayerMoveScript>();
        var backColor = new Color(0.05f, 0.11f, 0.22f, 0.72f);

        // やることの一覧。右上に置く
        RectTransform list = CreatePanel("QuestList", canvas.transform, new Vector2(-40f, -40f), new Vector2(500f, 80f), new Color(0.05f, 0.11f, 0.22f, 0.55f));
        list.GetComponent<CanvasGroup>().alpha = 1f;
        list.anchorMin = list.anchorMax = list.pivot = new Vector2(1f, 1f);
        Text listText = CreateText("ListText", list, new Vector2(0f, -18f), new Vector2(456f, 400f), 25, TextAnchor.UpperLeft);
        listText.rectTransform.anchorMin = listText.rectTransform.anchorMax = listText.rectTransform.pivot = new Vector2(0.5f, 1f);
        listText.lineSpacing = 1.15f;
        // 板を隠しても動き続けるように、板ではなく canvas に付ける
        var listUI = canvas.AddComponent<QuestListUIScript>();
        IslandBuilder.SetReference(listUI, "panel", list);
        IslandBuilder.SetReference(listUI, "listText", listText);

        // 操作の説明。左下に置く
        RectTransform guide = CreatePanel("ControlGuide", canvas.transform, new Vector2(40f, 40f), new Vector2(400f, 292f), new Color(0.05f, 0.11f, 0.22f, 0.55f));
        guide.anchorMin = guide.anchorMax = guide.pivot = Vector2.zero;
        Text guideText = CreateText("GuideText", guide, Vector2.zero, new Vector2(356f, 260f), 24, TextAnchor.UpperLeft);
        guideText.lineSpacing = 1.15f;
        var guideUI = canvas.AddComponent<ControlGuideUIScript>();
        IslandBuilder.SetReference(guideUI, "group", guide.GetComponent<CanvasGroup>());
        IslandBuilder.SetReference(guideUI, "guideText", guideText);
        SetText(guideUI, "keyboardGuide", "移動　　WASD\n視点　　マウス\n走る　　左Shift\nジャンプ・滑空　Space\n剣　　　左クリック\n回避　　右クリック / C\n話す・拾う　E\nこの説明　H");
        SetText(guideUI, "gamepadGuide", "移動　　左スティック\n視点　　右スティック\n走る　　左スティックを押し込む\nジャンプ・滑空　A\n剣　　　X\n回避　　B\n話す・拾う　Y\nこの説明　SELECT");

        // ボタンの案内。主人公の少し下に置く
        RectTransform prompt = CreatePanel("Prompt", canvas.transform, new Vector2(0f, -190f), new Vector2(230f, 58f), backColor);
        var interact = canvas.AddComponent<PlayerInteractScript>();
        IslandBuilder.SetReference(interact, "player", move);
        IslandBuilder.SetReference(interact, "promptGroup", prompt.GetComponent<CanvasGroup>());
        IslandBuilder.SetReference(interact, "promptText", CreateText("PromptText", prompt, Vector2.zero, new Vector2(230f, 58f), 30, TextAnchor.MiddleCenter));

        // 会話の窓。画面の下に置く
        RectTransform window = CreatePanel("Dialogue", canvas.transform, new Vector2(0f, 170f), new Vector2(1160f, 236f), new Color(0.05f, 0.11f, 0.22f, 0.88f));
        window.anchorMin = window.anchorMax = new Vector2(0.5f, 0f);
        Text nameText = CreateText("NameText", window, new Vector2(0f, 82f), new Vector2(1060f, 46f), 31, TextAnchor.MiddleLeft);
        nameText.color = new Color(1f, 0.87f, 0.55f);
        Text bodyText = CreateText("BodyText", window, new Vector2(0f, -28f), new Vector2(1060f, 150f), 32, TextAnchor.UpperLeft);
        bodyText.lineSpacing = 1.15f;
        Text mark = CreateText("NextMark", window, new Vector2(536f, -88f), new Vector2(50f, 40f), 26, TextAnchor.MiddleCenter);
        mark.text = "▼";
        var dialogue = canvas.AddComponent<DialogueUIScript>();
        IslandBuilder.SetReference(dialogue, "group", window.GetComponent<CanvasGroup>());
        IslandBuilder.SetReference(dialogue, "nameText", nameText);
        IslandBuilder.SetReference(dialogue, "bodyText", bodyText);
        IslandBuilder.SetReference(dialogue, "nextMark", mark.gameObject);
        IslandBuilder.SetReference(dialogue, "player", move);
        IslandBuilder.SetReference(dialogue, "followCamera", Object.FindAnyObjectByType<ThirdPersonCameraScript>());

        // 終わりの画面。裏で主人公を山頂へ戻すため、全体を隠す
        RectTransform ending = CreatePanel("Ending", canvas.transform, Vector2.zero, Vector2.zero, new Color(0.04f, 0.09f, 0.19f, 1f));
        ending.anchorMin = Vector2.zero;
        ending.anchorMax = Vector2.one;
        CreateText("TitleText", ending, new Vector2(0f, 60f), new Vector2(1400f, 100f), 62, TextAnchor.MiddleCenter).text = "風は、次の島へ";
        CreateText("BodyText", ending, new Vector2(0f, -50f), new Vector2(1400f, 120f), 30, TextAnchor.MiddleCenter).text = "遊んでくれて、ありがとうございました。\n残りの風の羽根を探して、このまま島を歩けます。";
        var endingUI = canvas.AddComponent<EndingUIScript>();
        IslandBuilder.SetReference(endingUI, "group", ending.GetComponent<CanvasGroup>());
        IslandBuilder.SetReference(endingUI, "player", move);
    }

    private static void SetText(Component component, string fieldName, string value)
    {
        var serialized = new SerializedObject(component);
        serialized.FindProperty(fieldName).stringValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary> 色の付いた四角い板を作る。最初は見えないようにしておく </summary>
    private static RectTransform CreatePanel(string name, Transform parent, Vector2 position, Vector2 size, Color color)
    {
        RectTransform panel = CreateRect(name, parent, position, size);
        Image back = panel.gameObject.AddComponent<Image>();
        back.color = color;
        back.raycastTarget = false;
        panel.gameObject.AddComponent<CanvasGroup>().alpha = 0f;
        return panel;
    }

    private static void CreateScreenFade()
    {
        // 他の UI も一緒に隠すため、一番手前に出す
        GameObject canvas = CreateCanvas("ScreenFadeCanvas", sortingOrder: 100);

        Image cover = CreateImage("Cover", canvas.transform, Vector2.zero, 0f, null, new Color(0.95f, 0.98f, 1f));
        cover.rectTransform.anchorMin = Vector2.zero;
        cover.rectTransform.anchorMax = Vector2.one;
        CanvasGroup group = cover.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;

        IslandBuilder.SetReference(canvas.AddComponent<ScreenFadeScript>(), "group", group);
    }

    // ここから下は、上の処理で何度も使う小さな部品

    public static GameObject CreateCanvas(string name, int sortingOrder)
    {
        var canvasObject = new GameObject(name);
        var canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;

        var scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        return canvasObject;
    }

    public static RectTransform CreateRect(string name, Transform parent, Vector2 position, Vector2 size)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, worldPositionStays: false);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    public static Image CreateImage(string name, Transform parent, Vector2 position, float size, Sprite sprite, Color color)
    {
        Image image = CreateRect(name, parent, position, Vector2.one * size).gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    /// <summary> 影付きの文字を作る。パソコンに入っているフォントで表示する </summary>
    public static Text CreateText(string name, Transform parent, Vector2 position, Vector2 size, int fontSize, TextAnchor alignment)
    {
        // [Memo] : TextMeshPro は日本語フォントの準備が必要なため、パソコンのフォントで表示できる Text を使う
        Text text = CreateRect(name, parent, position, size).gameObject.AddComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.color = Color.white;
        text.raycastTarget = false;
        AddShadow(text.gameObject);
        return text;
    }

    public static void AddShadow(GameObject target)
    {
        // 空や雪の白い背景でも、形が見えるようにする
        Shadow shadow = target.AddComponent<Shadow>();
        shadow.effectColor = new Color(0.05f, 0.15f, 0.3f, 0.6f);
        shadow.effectDistance = new Vector2(2f, -2f);
    }

    /// <summary> isInside が true を返す所を白く塗った絵を作り、PNG として保存して Sprite で返す。引数の x と y は -1〜1 </summary>
    public static Sprite CreateSprite(string name, System.Func<float, float, bool> isInside)
    {
        const int SampleCount = 4;      // 1ピクセルを縦横いくつに分けて調べるか。多いほど、ふちがなめらかになる

        var texture = new Texture2D(SpriteSize, SpriteSize, TextureFormat.RGBA32, false);
        for (int y = 0; y < SpriteSize; y++)
        {
            for (int x = 0; x < SpriteSize; x++)
            {
                int hitCount = 0;
                for (int i = 0; i < SampleCount * SampleCount; i++)
                {
                    float u = (x + (i % SampleCount + 0.5f) / SampleCount) / SpriteSize * 2f - 1f;
                    float v = (y + (i / SampleCount + 0.5f) / SampleCount) / SpriteSize * 2f - 1f;
                    if (isInside(u, v)) hitCount++;
                }

                texture.SetPixel(x, y, new Color(1f, 1f, 1f, hitCount / (float)(SampleCount * SampleCount)));
            }
        }

        string path = $"{IslandBuilder.GeneratedFolder}/{name}.png";
        File.WriteAllBytes(path, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path);

        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = true;      // 小さく表示した時に、ふちがギザギザになるのを防ぐ
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    /// <summary> ハートの形の内側なら true を返す。式は (x² + y² − 1)³ − x²y³ ≦ 0 </summary>
    private static bool IsInsideHeart(float x, float y)
    {
        // 式のハートは -1〜1 から少しはみ出すため、縮めて中央に寄せる
        x *= 1.22f;
        y = y * 1.22f + 0.12f;
        float a = x * x + y * y - 1f;
        return a * a * a - x * x * y * y * y <= 0f;
    }

    private static bool IsInsideRing(float x, float y)
    {
        float radius = Mathf.Sqrt(x * x + y * y);
        return radius > 0.62f && radius < 0.96f;
    }

    /// <summary> 右上がりに傾いた羽根の形の内側なら true を返す </summary>
    private static bool IsInsideFeather(float x, float y)
    {
        // 羽根の軸に沿った向きを a（-1 が根元、1 が先）、軸から離れる向きを b とする
        float a = (x + y) * 0.72f;
        float b = (y - x) * 0.72f + 0.10f * (1f - a * a);
        if (a < -0.98f || a > 0.95f) return false;
        if (a < -0.55f) return Mathf.Abs(b) < 0.05f;

        // 左右の毛の幅。先を丸く、根元を細くする。切れ込みを2か所入れる
        float t = (a + 0.55f) / 1.5f;
        float width = 0.40f * Mathf.Sqrt(Mathf.Clamp01(1f - t)) * Mathf.SmoothStep(0f, 1f, t * 5f + 0.35f);
        if (Mathf.Abs(b) > 0.03f && Mathf.Abs(a - Mathf.Abs(b) * 0.7f + 0.12f) < 0.028f) return false;
        return Mathf.Abs(b) < width && Mathf.Abs(b) > 0.018f;
    }
}
