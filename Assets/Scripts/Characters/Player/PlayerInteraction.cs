using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public class PlayerInteraction : MonoBehaviour
{
    [Header("Interaction Settings")]
    public float interactionDistance = 3f;
    public KeyCode interactionKey = KeyCode.E;
    public LayerMask interactionLayer;

    [Header("References")]
    public Transform itemDropPoint;
    [SerializeField] private GameObject interactionPrompt;

    [Header("Death Menu")]
    public string gameSceneName = "DeathMenu";


    private readonly RaycastHit[] interactionHits = new RaycastHit[16];
    private TMP_Text promptText;
    private Camera playerCamera;
    private DoorController currentDoor;
    private CollectableItem currentCollectable;
    private Inventory inventory;
    private bool endingRun;
    private KeyCode? promptKey;
    private string promptAction;
    private string promptDetail;
    private string cachedPrompt;
    private static readonly string BallZonePrompt = $"[{Inventory.DropKey}] Бросить мяч в зону у двери";

    public bool IsEndingRun => endingRun;

    void Start()
    {
        if (interactionPrompt != null)
            promptText = interactionPrompt.GetComponentInChildren<TMP_Text>(true);

        playerCamera = GetComponentInChildren<Camera>();
        if (playerCamera == null)
        {
            playerCamera = Camera.main;
            Debug.LogWarning("PlayerInteraction: Камера не найдена на игроке, используется Main Camera");
        }
        GameObject inventoryManager = GameObject.Find("InventoryManager");
        if (inventoryManager != null)
        {
            inventory = inventoryManager.GetComponent<Inventory>();
        }
        else
        {
            Debug.LogError("PlayerInteraction: Не найден InventoryManager на сцене!");
        }
        if (itemDropPoint == null)
        {
            GameObject dropPoint = new GameObject("ItemDropPoint");
            dropPoint.transform.parent = transform;
            dropPoint.transform.localPosition = new Vector3(0, 1, 2);
            itemDropPoint = dropPoint.transform;
        }
    }

    void Update()
    {
        if (endingRun || Time.timeScale == 0f)
        {
            SetPrompt(null);
            return;
        }

        CheckForInteractable();
        HandleInteractionInput();
        if (!endingRun) SetPrompt(GetPrompt());
    }

    void CheckForInteractable()
    {
        currentDoor = null;
        currentCollectable = null;
        if (playerCamera == null) return;

        Ray ray = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        int hitCount = Physics.RaycastNonAlloc(ray, interactionHits, interactionDistance,
            Physics.DefaultRaycastLayers | interactionLayer.value, QueryTriggerInteraction.Ignore);

        Collider closest = null;
        float closestDistance = float.PositiveInfinity;
        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit hit = interactionHits[i];
            if (hit.distance >= closestDistance || hit.transform.IsChildOf(transform)) continue;

            closest = hit.collider;
            closestDistance = hit.distance;
        }

        if (closest == null || (interactionLayer.value & (1 << closest.gameObject.layer)) == 0) return;

        currentDoor = closest.GetComponentInParent<DoorController>();
        if (currentDoor == null)
            currentCollectable = closest.GetComponentInParent<CollectableItem>();
    }

    void HandleInteractionInput()
    {
        if (Input.GetKeyDown(interactionKey))
        {
            if (currentDoor != null)
            {
                InteractWithDoor(currentDoor);
            }
            else if (currentCollectable != null && inventory != null)
            {
                if (inventory.AddItem(currentCollectable))
                {
                    Debug.Log($"Подобран предмет: {currentCollectable.itemName}");
                    currentCollectable = null;
                }
                else
                {
                    Debug.Log("Не удалось подобрать предмет.");
                }
            }
        }
    }

    private void InteractWithDoor(DoorController door)
    {
        bool opensExit = door is KeyLockedDoor { CompletesEscape: true, isLocked: true };
        door.Interact();

        if (opensExit && door is KeyLockedDoor { isLocked: false, isOpen: true })
        {
            EndRun("VictoryMenu", door.animationTime);
        }
    }

    private string GetPrompt()
    {
        if (currentDoor == null && currentCollectable == null) return null;

        if (currentDoor is KeyLockedDoor { isLocked: true } keyDoor)
        {
            if (HasKey(keyDoor.requiredKeyName))
                return FormatPrompt(interactionKey, "Открыть ключом");

            return keyDoor.requiredKeyName == "Key"
                ? "Нужен ключ"
                : FormatPrompt(null, "Нужен ключ:", keyDoor.requiredKeyName ?? "");
        }

        if (currentDoor is ItemTriggerDoor { isLocked: true } itemDoor)
        {
            return itemDoor.IsTriggerItemReady
                ? FormatPrompt(interactionKey, "Открыть дверь")
                : BallZonePrompt;
        }

        if (currentDoor is LockedDoorController { isLocked: true }) return "Дверь заперта";

        if (currentDoor != null)
            return FormatPrompt(interactionKey, currentDoor.isOpen ? "Закрыть дверь" : "Открыть дверь");

        string itemName = currentCollectable.itemName switch
        {
            "Key" => "ключ",
            "RugbyBall" => "мяч",
            _ => currentCollectable.itemName
        };
        return FormatPrompt(interactionKey, "Подобрать", itemName ?? "");
    }

    private string FormatPrompt(KeyCode? key, string action, string detail = null)
    {
        if (cachedPrompt != null && promptKey == key && promptAction == action && promptDetail == detail)
            return cachedPrompt;

        promptKey = key;
        promptAction = action;
        promptDetail = detail;
        cachedPrompt = key.HasValue ? $"[{key.Value}] {action}" : action;
        if (detail != null) cachedPrompt += " " + detail;
        return cachedPrompt;
    }

    private bool HasKey(string keyName)
    {
        if (inventory == null) return false;

        foreach (InventoryItem item in inventory.GetItems())
        {
            if (item.itemName == keyName) return true;
        }

        return false;
    }

    private void SetPrompt(string text)
    {
        if (promptText == null) return;

        bool show = !string.IsNullOrEmpty(text);
        if (show && promptText.text != text)
            promptText.text = text;
        if (interactionPrompt.activeSelf != show)
            interactionPrompt.SetActive(show);
    }

    private void OnDisable()
    {
        SetPrompt(null);
    }

    public void Death()
    {
        EndRun(gameSceneName, 0f);
    }

    public void ReturnToMenu(string sceneName)
    {
        EndRun(sceneName, 0f);
    }

    private void EndRun(string sceneName, float delay)
    {
        if (endingRun) return;

        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError($"Scene is missing from the build: {sceneName}", this);
            return;
        }

        endingRun = true;
        SetPrompt(null);
        if (TryGetComponent(out FirstPersonController controller))
        {
            controller.playerCanMove = false;
            controller.cameraCanMove = false;
        }

        if (inventory != null) inventory.enabled = false;
        StartCoroutine(LoadGameScene(sceneName, delay));
    }

    private System.Collections.IEnumerator LoadGameScene(string sceneName, float delay)
    {
        if (delay > 0f) yield return new WaitForSeconds(delay);

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        SceneManager.LoadScene(sceneName);
    }
}
