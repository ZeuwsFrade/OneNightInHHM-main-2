using UnityEngine;

public class TorchController : MonoBehaviour
{
    [SerializeField] private Transform playerCamera;
    [SerializeField] private Vector3 positionOffset = new Vector3(0.14f, -0.12f, 0.04f);
    [SerializeField] private bool smoothFollow = true;
    [SerializeField, Min(0f)] private float smoothSpeed = 24f;

    private Light torch;

    void Awake()
    {
        torch = GetComponent<Light>();
        if (torch == null) torch = GetComponentInChildren<Light>();
        if (torch != null) torch.enabled = false;
    }

    void Start()
    {
        if (playerCamera == null) playerCamera = Camera.main?.transform;
    }

    void Update()
    {
        if (Time.timeScale > 0f && torch != null && Input.GetKeyDown(KeyCode.F))
            SetTorchEnabled(!torch.enabled);
    }

    void LateUpdate()
    {
        if (Time.timeScale > 0f && torch != null && torch.enabled && playerCamera != null)
            AlignBeam(smoothFollow ? 1f - Mathf.Exp(-smoothSpeed * Time.deltaTime) : 1f);
    }

    public void SetTorchEnabled(bool enabled)
    {
        if (torch == null || playerCamera == null) return;
        if (enabled) AlignBeam(1f);
        torch.enabled = enabled;
    }

    private void AlignBeam(float turnWeight)
    {
        Vector3 offset = playerCamera.TransformDirection(positionOffset);
        Vector3 cameraPosition = playerCamera.position;
        Vector3 targetPosition = cameraPosition + offset;
        if (Physics.Raycast(cameraPosition, offset, out RaycastHit hit, offset.magnitude,
                            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            targetPosition = hit.point - offset.normalized * 0.025f;

        Quaternion direction = Quaternion.Slerp(torch.transform.rotation, playerCamera.rotation, turnWeight);
        torch.transform.SetPositionAndRotation(targetPosition, direction);
    }
}


