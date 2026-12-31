using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary> 主人公に一番近い、話せる人や拾える物を探し、ボタンの案内を出す。押すと、その相手の処理が動く </summary>
public class PlayerInteractScript : MonoBehaviour
{
    [Header("主人公の PlayerMoveScript をアタッチ")]
    [SerializeField] private PlayerMoveScript player;

    [Header("案内をまとめた CanvasGroup をアタッチ")]
    [SerializeField] private CanvasGroup promptGroup;

    [Header("「E 話す」などを出す Text をアタッチ")]
    [SerializeField] private Text promptText;

    private InteractableScript[] interactables;
    private InputAction interactAction;

    private const float MinPromptWidth = 230f;      // ボタンの案内の、一番短い時の幅

    private void Start()
    {
        if (player == null || promptGroup == null || promptText == null)
        {
            Debug.LogError("[Unassigned] PlayerInteractScript に未割り当ての項目があります。", this);
            enabled = false;
            return;
        }

        interactables = FindObjectsByType<InteractableScript>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        interactAction = InputSystem.actions.FindAction("Player/Interact");
    }

    private void Update()
    {
        InteractableScript target = CanInteract() ? FindNearest() : null;
        promptGroup.alpha = Mathf.MoveTowards(promptGroup.alpha, target != null ? 1f : 0f, Time.deltaTime * 8f);
        if (target == null) return;

        string text = $"{InputDeviceChecker.InteractButton}　{target.ActionName}";
        if (promptText.text != text)
        {
            promptText.text = text;
            // 「飛び立つ（風車の丘へ）」のような長い言葉も、切れずに入る幅にする
            const float Padding = 48f;
            float width = promptText.preferredWidth;
            promptText.rectTransform.sizeDelta = new Vector2(width + 4f, promptText.rectTransform.sizeDelta.y);
            var panel = (RectTransform)promptGroup.transform;
            panel.sizeDelta = new Vector2(Mathf.Max(MinPromptWidth, width + Padding), panel.sizeDelta.y);
        }

        if (interactAction.WasPressedThisFrame()) target.Interact(player.transform);
    }

    /// <summary> 空中や会話の途中では、押せないようにする </summary>
    private bool CanInteract()
    {
        return player.IsControllable && player.State == PlayerMoveState.Ground;
    }

    /// <summary> 届く範囲にある、一番近い相手を返す。いなければ null </summary>
    private InteractableScript FindNearest()
    {
        InteractableScript nearest = null;
        float nearestDistance = float.MaxValue;
        foreach (InteractableScript interactable in interactables)
        {
            if (interactable == null || !interactable.isActiveAndEnabled || string.IsNullOrEmpty(interactable.ActionName)) continue;

            float distance = Vector3.Distance(interactable.transform.position, player.transform.position);
            if (distance > interactable.Reach || distance >= nearestDistance) continue;

            nearest = interactable;
            nearestDistance = distance;
        }

        return nearest;
    }
}
