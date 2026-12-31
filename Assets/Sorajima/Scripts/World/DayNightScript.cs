using UnityEngine;

/// <summary> ある時刻の、空と光の色。時刻と時刻の間は、2つの色を混ぜて使う </summary>
[System.Serializable]
public class SkyMood
{
    public string Name;
    [Range(0f, 24f)] public float Hour;
    public Color SkyTop, SkyMiddle, Horizon;
    public Color SunLight;          // 太陽（夜は月）の光の色
    public Color CloudLight, CloudShadow;
    public Color Ambient;           // 影の中まで届く、空全体の明るさ
}

/// <summary>
/// 時刻を進めて、太陽・月・空・雲・霧の色を変える。夜の深さは NightRate で読める。<br/>
/// 再生中に Hour を動かすと、その時刻の景色をすぐに確かめられる。
/// </summary>
public class DayNightScript : MonoBehaviour
{
    public static DayNightScript Instance { get; private set; }

    /// <summary> 今の時刻（0〜24）。12.5 なら 12 時 30 分 </summary>
    public float Hour => hour;

    /// <summary> 夜の深さ。昼は 0、日が沈むにつれて増え、夜は 1 </summary>
    public float NightRate { get; private set; }

    [Header("今の時刻（0〜24）。再生前の値が、始まりの時刻になる")]
    [Range(0f, 24f)] [SerializeField] private float hour = 9f;

    [Header("ゲームの中の1日が、現実の何秒か")]
    [SerializeField] private float dayLength = 720f;

    [Header("夜の間、時間を何倍の速さで進めるか")]
    [SerializeField] private float nightSpeed = 1.5f;

    [Header("真昼の太陽の高さ（度）")]
    [SerializeField] private float noonAngle = 62f;

    [Header("太陽のライトをアタッチ。夜は月の光として使う")]
    [SerializeField] private Light sun;

    [Header("雲海の Renderer をアタッチ")]
    [SerializeField] private Renderer cloudSea;

    [Header("時刻ごとの色。Hour の小さい順に並べる")]
    [SerializeField] private SkyMood[] moods = CreateDefaultMoods();

    private static readonly int NightRateId = Shader.PropertyToID("_NightRate");
    private static readonly int SunDirectionId = Shader.PropertyToID("_SkySunDirection");

    private Material sky;           // 再生中だけ使う、空のマテリアルのコピー
    private Material sea;
    private float lightIntensity;   // 元のライトの明るさ

    private void Awake()
    {
        // シングルトンの処理
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    /// <summary> 時刻が value（0〜24）になる。景色は次のフレームで変わる </summary>
    public void SetHour(float value) => hour = Mathf.Repeat(value, 24f);

    private void Start()
    {
        if (sun == null || cloudSea == null || RenderSettings.skybox == null || moods.Length == 0)
        {
            Debug.LogError("[Unassigned] DayNightScript に未割り当ての項目があります。メニュー「空島/町と昼夜だけ作り直す」で直せます。", this);
            enabled = false;
            return;
        }

        // コピーを使わないと、再生中に変えた色が元のマテリアルに保存されてしまう
        sky = new Material(RenderSettings.skybox);
        RenderSettings.skybox = sky;
        sea = cloudSea.material;
        lightIntensity = sun.intensity;
        Apply();
    }

    private void Update()
    {
        float speed = Mathf.Lerp(1f, nightSpeed, NightRate);
        hour = Mathf.Repeat(hour + Time.deltaTime * speed * 24f / Mathf.Max(dayLength, 1f), 24f);
        Apply();
    }

    private void OnDestroy()
    {
        if (Instance != this) return;

        Instance = null;
        // 戻さないと、再生を止めた後も、エディターの画面で窓が光ったままになる
        Shader.SetGlobalFloat(NightRateId, 0f);
        Shader.SetGlobalVector(SunDirectionId, Vector4.zero);
        if (sky != null) Destroy(sky);
        if (sea != null) Destroy(sea);
    }

    /// <summary> 今の hour に合わせて、光と色が全て変わる </summary>
    private void Apply()
    {
        Vector3 toSun = GetSunDirection();
        NightRate = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.12f, -0.14f, toSun.y));
        Shader.SetGlobalFloat(NightRateId, NightRate);
        Shader.SetGlobalVector(SunDirectionId, toSun);

        SkyMood mood = GetMood();

        // 太陽が沈んだら、同じライトを反対側の空へ移して月の光にする
        // 地平線の近くで一度暗くするため、影の向きが急に変わるのが見えない
        bool isMoon = toSun.y < 0f;
        sun.transform.rotation = Quaternion.LookRotation(isMoon ? toSun : -toSun);
        sun.color = mood.SunLight;
        sun.intensity = lightIntensity * Mathf.SmoothStep(0f, 1f, Mathf.Abs(toSun.y) / 0.13f);

        sky.SetColor("_TopColor", mood.SkyTop);
        sky.SetColor("_MiddleColor", mood.SkyMiddle);
        sky.SetColor("_HorizonColor", mood.Horizon);
        sky.SetColor("_CloudColor", mood.CloudLight);
        sky.SetColor("_CloudShadowColor", mood.CloudShadow);

        sea.SetColor("_LightColor", mood.CloudLight);
        sea.SetColor("_ShadowColor", mood.CloudShadow * new Color(0.86f, 0.93f, 0.99f));
        sea.SetColor("_HorizonColor", mood.Horizon);

        // 影の中の色は、上が空の色、下へ行くほど地面の色に近づける
        RenderSettings.ambientSkyColor = mood.Ambient;
        RenderSettings.ambientEquatorColor = mood.Ambient * new Color(1f, 0.92f, 0.84f);
        RenderSettings.ambientGroundColor = mood.Ambient * new Color(0.73f, 0.58f, 0.56f);
        RenderSettings.fogColor = mood.Horizon * new Color(0.88f, 0.94f, 1f);
    }

    /// <summary> 太陽のある方向を返す。6時に東から昇り、12時に南の空で一番高くなり、18時に西へ沈む </summary>
    private Vector3 GetSunDirection()
    {
        float angle = (hour - 6f) / 12f * Mathf.PI;
        float noon = noonAngle * Mathf.Deg2Rad;
        var high = new Vector3(0f, Mathf.Sin(noon), -Mathf.Cos(noon));
        return Vector3.right * Mathf.Cos(angle) + high * Mathf.Sin(angle);
    }

    /// <summary> 前後の時刻の色を混ぜた、今の時刻の色を返す </summary>
    private SkyMood GetMood()
    {
        int next = System.Array.FindIndex(moods, mood => mood.Hour > hour);
        // 最後の時刻より後と、最初の時刻より前は、日付をまたいでつなぐ
        SkyMood to = moods[next < 0 ? 0 : next];
        SkyMood from = moods[next <= 0 ? moods.Length - 1 : next - 1];

        float length = Mathf.Repeat(to.Hour - from.Hour, 24f);
        float t = length > 0f ? Mathf.Repeat(hour - from.Hour, 24f) / length : 0f;
        return new SkyMood
        {
            SkyTop = Color.Lerp(from.SkyTop, to.SkyTop, t),
            SkyMiddle = Color.Lerp(from.SkyMiddle, to.SkyMiddle, t),
            Horizon = Color.Lerp(from.Horizon, to.Horizon, t),
            SunLight = Color.Lerp(from.SunLight, to.SunLight, t),
            CloudLight = Color.Lerp(from.CloudLight, to.CloudLight, t),
            CloudShadow = Color.Lerp(from.CloudShadow, to.CloudShadow, t),
            Ambient = Color.Lerp(from.Ambient, to.Ambient, t),
        };
    }

    private static SkyMood[] CreateDefaultMoods()
    {
        return new[]
        {
            CreateNight("夜明け前", 4.6f),
            new SkyMood
            {
                Name = "朝焼け", Hour = 6.2f, SkyTop = new Color(0.22f, 0.38f, 0.68f), SkyMiddle = new Color(0.66f, 0.64f, 0.80f), Horizon = new Color(1f, 0.77f, 0.60f),
                SunLight = new Color(1f, 0.74f, 0.54f), CloudLight = new Color(1f, 0.86f, 0.78f), CloudShadow = new Color(0.70f, 0.64f, 0.80f), Ambient = new Color(0.58f, 0.60f, 0.76f),
            },
            CreateDay("朝", 8.2f, new Color(1f, 0.93f, 0.80f)),
            CreateDay("昼", 10.5f, new Color(1f, 0.96f, 0.87f)),
            CreateDay("午後", 15.8f, new Color(1f, 0.94f, 0.82f)),
            new SkyMood
            {
                Name = "夕焼け", Hour = 17.5f, SkyTop = new Color(0.24f, 0.36f, 0.68f), SkyMiddle = new Color(0.88f, 0.62f, 0.58f), Horizon = new Color(1f, 0.66f, 0.40f),
                SunLight = new Color(1f, 0.62f, 0.36f), CloudLight = new Color(1f, 0.79f, 0.62f), CloudShadow = new Color(0.76f, 0.52f, 0.62f), Ambient = new Color(0.62f, 0.55f, 0.68f),
            },
            new SkyMood
            {
                Name = "宵", Hour = 18.9f, SkyTop = new Color(0.08f, 0.13f, 0.34f), SkyMiddle = new Color(0.30f, 0.28f, 0.52f), Horizon = new Color(0.66f, 0.44f, 0.52f),
                SunLight = new Color(0.42f, 0.45f, 0.70f), CloudLight = new Color(0.55f, 0.46f, 0.62f), CloudShadow = new Color(0.27f, 0.25f, 0.44f), Ambient = new Color(0.38f, 0.40f, 0.62f),
            },
            CreateNight("夜", 20.4f),
        };
    }

    private static SkyMood CreateDay(string name, float hour, Color light)
    {
        return new SkyMood
        {
            Name = name, Hour = hour, SkyTop = new Color(0.13f, 0.42f, 0.85f), SkyMiddle = new Color(0.38f, 0.72f, 0.97f), Horizon = new Color(0.82f, 0.94f, 1f),
            SunLight = light, CloudLight = Color.white, CloudShadow = new Color(0.72f, 0.84f, 0.96f), Ambient = new Color(0.62f, 0.78f, 0.98f),
        };
    }

    /// <summary> 真っ暗だと歩けないため、夜は青く明るい月夜にする </summary>
    private static SkyMood CreateNight(string name, float hour)
    {
        return new SkyMood
        {
            Name = name, Hour = hour, SkyTop = new Color(0.03f, 0.06f, 0.20f), SkyMiddle = new Color(0.09f, 0.16f, 0.36f), Horizon = new Color(0.20f, 0.30f, 0.50f),
            SunLight = new Color(0.40f, 0.50f, 0.78f), CloudLight = new Color(0.34f, 0.43f, 0.64f), CloudShadow = new Color(0.16f, 0.22f, 0.42f), Ambient = new Color(0.30f, 0.38f, 0.62f),
        };
    }
}
