using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(AudioSource), typeof(AudioLowPassFilter))]
public sealed class ChuckFootsteps : MonoBehaviour
{
    [SerializeField] private AudioClip[] clips;
    [SerializeField, Min(0.1f)] private float patrolStepDistance = 1.3f;
    [SerializeField, Min(0.1f)] private float chaseStepDistance = 2.2f;
    [SerializeField, Range(0f, 1f)] private float openVolume = 0.68f;
    [SerializeField, Range(0f, 1f)] private float closedDoorVolume = 0.35f;
    [SerializeField, Range(10f, 22000f)] private float closedDoorCutoff = 650f;

    [Header("Floor occlusion (optional)")]
    [SerializeField] private Collider[] slabs;
    [SerializeField, Min(0f)] private float floorHeight = 4f;
    [SerializeField, Range(0f, 1f)] private float slabTransmission = 0.06f;
    [SerializeField, Range(10f, 22000f)] private float slabCutoff = 420f;
    private bool behindSlab;
    private bool beyondAdjacentFloor;

    private readonly RaycastHit[] doorHits = new RaycastHit[16];
    private AudioSource source;
    private AudioLowPassFilter lowPass;
    private ChuckAI chuck;
    private NavMeshAgent agent;
    private Transform listener;
    private float stepProgress = 0.65f;
    private int nextClip;
    private float nextOcclusionCheck;
    private bool muffled;

    private void Awake()
    {
        source = GetComponent<AudioSource>();
        lowPass = GetComponent<AudioLowPassFilter>();
        chuck = GetComponentInParent<ChuckAI>();
        agent = GetComponentInParent<NavMeshAgent>();
    }

    private void Start()
    {
        if (chuck == null || chuck.playerTransform == null) return;

        var ears = chuck.playerTransform.GetComponentInChildren<AudioListener>();
        listener = ears != null ? ears.transform : chuck.playerTransform;
    }

    private void LateUpdate()
    {
        if (agent == null || !agent.isOnNavMesh || clips == null || clips.Length == 0) return;

        if (listener != null && Time.time >= nextOcclusionCheck)
        {
            muffled = HasClosedDoorBetween(transform.position, listener.position);
            if (slabs != null && slabs.Length > 0 && floorHeight > 0f)
            {
                float feet = chuck.transform.position.y - agent.baseOffset;
                float height = Mathf.Abs(feet - chuck.playerTransform.position.y);
                beyondAdjacentFloor = height > 1.5f * floorHeight;
                behindSlab = !beyondAdjacentFloor && height > floorHeight * 0.5f &&
                             CrossesSlab(transform.position, listener.position);
            }
            nextOcclusionCheck = Time.time + 0.1f;
        }

        float smoothing = 1f - Mathf.Exp(-14f * Time.deltaTime);
        float gain = muffled ? closedDoorVolume : 1f;
        if (behindSlab) gain *= slabTransmission;
        source.volume = beyondAdjacentFloor ? 0f : Mathf.Lerp(source.volume, openVolume * gain, smoothing);
        float cutoff = behindSlab ? slabCutoff : muffled ? closedDoorCutoff : 22000f;
        lowPass.cutoffFrequency = Mathf.Lerp(lowPass.cutoffFrequency, cutoff, smoothing);
        if (beyondAdjacentFloor) return;

        Vector3 velocity = agent.velocity;
        velocity.y = 0f;
        float speed = velocity.magnitude;
        if (speed < 0.2f)
        {
            stepProgress = 0.65f;
            return;
        }

        bool chasing = chuck != null && chuck.IsPursuing;
        float stepDistance = chasing ? chaseStepDistance : patrolStepDistance;
        stepProgress += speed * Time.deltaTime / stepDistance;
        if (stepProgress < 1f) return;

        stepProgress %= 1f;
        AudioClip clip = clips[nextClip];
        nextClip = (nextClip + 1) % clips.Length;
        if (clip == null) return;

        source.pitch = Random.Range(0.94f, 1.06f) * (chasing ? 1.07f : 1f);
        source.PlayOneShot(clip, chasing ? 1f : 0.76f);
    }

    private bool CrossesSlab(Vector3 from, Vector3 to)
    {
        var ray = new Ray(from, to - from);
        float distance = Vector3.Distance(from, to);
        foreach (var slab in slabs)
            if (slab != null && slab.Raycast(ray, out _, distance)) return true;
        return false;
    }

    private bool HasClosedDoorBetween(Vector3 from, Vector3 to)
    {
        Vector3 ray = to - from;
        int count = Physics.RaycastNonAlloc(from, ray, doorHits, ray.magnitude,
            chuck.doorLayer, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            if (doorHits[i].collider.GetComponentInParent<DoorController>() is { isOpen: false })
                return true;
        }

        return false;
    }
}
