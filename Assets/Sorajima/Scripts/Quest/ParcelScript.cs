using UnityEngine;

/// <summary> 島のどこかに落ちている配達品。拾うと消えて、持っている状態になる </summary>
public class ParcelScript : InteractableScript
{
    [Header("どの配達の品物かをアタッチ")]
    [SerializeField] private QuestData quest;

    [Header("目印の光の柱をアタッチ。頼まれた後にだけ光る")]
    [SerializeField] private GameObject beam;

    public override string ActionName => "拾う";

    private void Start()
    {
        if (quest == null || beam == null)
        {
            Debug.LogError("[Unassigned] ParcelScript に未割り当ての項目があります。", this);
            enabled = false;
        }
    }

    private void Update()
    {
        QuestManagerScript manager = QuestManagerScript.Instance;
        if (manager == null) return;

        // 前に拾っていた時は、始まってすぐに消える
        if (manager.HasItem(quest))
        {
            gameObject.SetActive(false);
            return;
        }

        beam.SetActive(manager.GetState(quest) == QuestState.Searching);
    }

    public override void Interact(Transform player)
    {
        if (QuestManagerScript.Instance != null) QuestManagerScript.Instance.FindItem(quest);
    }
}
