using UnityEngine;

public class ItemTriggerDoor : LockedDoorController
{
    [Header("Item Trigger Settings")]
    public string requiredTag = "Useful";
    public Transform triggerZone;
    public float triggerRadius = 2f;

    private GameObject currentTriggerItem;
    private readonly ReusableOverlapSphere triggerSearch = new ReusableOverlapSphere();

    public bool IsTriggerItemReady => FindTriggerItem() != null;

    protected override bool CanUnlock()
    {
        currentTriggerItem = FindTriggerItem();
        return currentTriggerItem != null;
    }

    private GameObject FindTriggerItem()
    {
        if (triggerZone == null) return null;

        int count = triggerSearch.Query(triggerZone.position, triggerRadius);
        GameObject item = null;
        for (int i = 0; i < count; i++)
        {
            Collider collider = triggerSearch.Hits[i];
            if (!collider.CompareTag(requiredTag)) continue;
            item = collider.gameObject;
            break;
        }

        triggerSearch.Clear(count);
        return item;
    }

    protected override void OnUnlocked()
    {
        base.OnUnlocked();

        if (currentTriggerItem != null)
        {
            Destroy(currentTriggerItem);
            currentTriggerItem = null;
        }

        OpenDoor();
    }

    void OnDrawGizmosSelected()
    {
        if (triggerZone != null)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(triggerZone.position, triggerRadius);
        }

        base.OnDrawGizmosSelected();
    }
}
