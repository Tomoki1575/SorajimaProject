using UnityEngine;

/// <summary> 時計塔の針が、DayNightScript の時刻に合わせて回る </summary>
public class ClockScript : MonoBehaviour
{
    [Header("短い針をアタッチ（文字盤の数だけ）")]
    [SerializeField] private Transform[] hourHands;

    [Header("長い針をアタッチ（文字盤の数だけ）")]
    [SerializeField] private Transform[] minuteHands;

    private void Update()
    {
        if (DayNightScript.Instance == null) return;

        float hour = DayNightScript.Instance.Hour;
        // 短い針は12時間で、長い針は1時間で1周する
        foreach (Transform hand in hourHands) hand.localRotation = Quaternion.Euler(0f, 0f, hour / 12f * 360f);
        foreach (Transform hand in minuteHands) hand.localRotation = Quaternion.Euler(0f, 0f, hour * 360f);
    }
}
