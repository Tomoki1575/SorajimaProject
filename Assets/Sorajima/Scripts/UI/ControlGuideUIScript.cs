using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary> 画面の左下に、操作の説明を出す。始まってしばらくすると消え、ボタンでいつでも出せる </summary>
public class ControlGuideUIScript : MonoBehaviour
{
    [Header("説明をまとめた CanvasGroup をアタッチ")]
    [SerializeField] private CanvasGroup group;

    [Header("説明の Text をアタッチ")]
    [SerializeField] private Text guideText;

    [Header("キーボードとマウスの説明")]
    [TextArea(4, 10)] [SerializeField] private string keyboardGuide = "";

    [Header("ゲームパッドの説明")]
    [TextArea(4, 10)] [SerializeField] private string gamepadGuide = "";

    [Header("始まってから、何秒で消えるか")]
    [SerializeField] private float showTime = 20f;

    private bool isVisible = true;
    private float hideTimer;

    private void Start()
    {
        hideTimer = showTime;
        if (group != null && guideText != null) return;

        Debug.LogError("[Unassigned] ControlGuideUIScript に未割り当ての項目があります。", this);
        enabled = false;
    }

    private void Update()
    {
        InputDeviceChecker.Check();

        if (hideTimer > 0f)
        {
            hideTimer -= Time.deltaTime;
            if (hideTimer <= 0f) isVisible = false;
        }

        if (WasTogglePressed())
        {
            isVisible = !isVisible;
            // 自分で出した時は、もう一度押すまで消さない
            hideTimer = 0f;
        }

        // 会話の窓と重ならないように、会話の間は隠す
        bool isTalking = DialogueUIScript.Instance != null && DialogueUIScript.Instance.IsTalking;
        group.alpha = Mathf.MoveTowards(group.alpha, isVisible && !isTalking ? 1f : 0f, Time.deltaTime * 4f);

        string text = InputDeviceChecker.IsGamepad ? gamepadGuide : keyboardGuide;
        if (guideText.text != text) guideText.text = text;
    }

    private static bool WasTogglePressed()
    {
        if (Keyboard.current != null && Keyboard.current.hKey.wasPressedThisFrame) return true;
        return Gamepad.current != null && Gamepad.current.selectButton.wasPressedThisFrame;
    }
}
