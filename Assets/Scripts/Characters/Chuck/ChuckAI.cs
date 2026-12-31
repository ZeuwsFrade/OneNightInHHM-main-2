using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public partial class ChuckAI : MonoBehaviour
{
    private enum State { Patrol, Alert, Pursuit }

    private static readonly int LocomotionSpeed = Animator.StringToHash("LocomotionSpeed");
    private const float ChaseRepathInterval = 0.12f;
    private const float SearchRetryInterval = 0.45f;

    public Transform playerTransform;
    public AudioSource yellingAudioSource;
    public AudioClip YellingSound;
    [SerializeField] private Animator locomotionAnimator;

    [Header("Обнаружение")]
    [Min(0.1f)] public float sightRange = 18f;
    [Range(1f, 360f)] public float fieldOfView = 110f;
    [SerializeField, Min(0.01f)] private float detectionTime = 0.35f;
    [SerializeField, Min(0.01f)] private float detectionFadeTime = 0.25f;
    [SerializeField, Min(0.01f)] private float alertDuration = 0.45f;
    [SerializeField, Min(0f)] private float eyeHeight = 0.65f;

    [Header("Преследование")]
    [SerializeField, Min(0.1f)] private float chaseSpeed = 8.5f;
    [Min(0f)] public float chaseTimeAfterLostSight = 5f;

    [Header("Патрулирование")]
    public Transform[] patrolPoints;
    [SerializeField, Min(0.1f)] private float patrolSpeed = 3.2f;
    public float waitTimeAtPoint = 2f;

    [Header("Двери")]
    public float doorDetectionRange = 3f;
    public float doorInteractionAngle = 45f;
    public LayerMask doorLayer;

    private NavMeshAgent agent;
    private NavMeshPath searchPath;
    private readonly ReusableOverlapSphere doorSearch = new ReusableOverlapSphere();
    private Collider playerCollider;
    private State state;
    private float detection;
    private float alertRemaining;
    private bool previousUpdateRotation;
    private float chaseRemaining;
    private float nextPathUpdate;
    private Vector3 lastKnownPlayerPosition;
    private bool sawPlayerLastFrame;
    private int currentPatrolIndex;
    private bool patrolDestinationSet;
    private float waitCounter;

    internal bool IsPursuing => state == State.Pursuit;

    private void Start()
    {
        agent = GetComponent<NavMeshAgent>();
        agent.speed = PatrolSpeed;
        searchPath = new NavMeshPath();
        playerCollider = playerTransform != null ? playerTransform.GetComponent<Collider>() : null;

        if (yellingAudioSource != null && YellingSound != null)
        {
            yellingAudioSource.clip = YellingSound;
            yellingAudioSource.loop = false;
        }

        if (doorLayer.value == 0)
            doorLayer = LayerMask.GetMask("Interactables");
    }

    private void Update()
    {
        if (Time.timeScale == 0f || playerTransform == null || !agent.isOnNavMesh) return;

        if (IsStunned) return;
        if (plaza) agent.isStopped = state == State.Alert;
        bool canSeePlayer = IsPlayerInSight();
        if (canSeePlayer)
            lastKnownPlayerPosition = playerTransform.position;

        switch (state)
        {
            case State.Patrol:
                float detectionRate = canSeePlayer ? 1f / (plaza ? Profile.detection : detectionTime) : -1f / detectionFadeTime;
                detection = Mathf.Clamp01(detection + detectionRate * Time.deltaTime);
                if (detection >= 1f)
                    BeginAlert();
                else if (!Investigate())
                    Patrol();
                break;
            case State.Alert:
                UpdateAlert(canSeePlayer);
                break;
            case State.Pursuit:
                Pursue(canSeePlayer);
                break;
        }

        if (plaza && state != State.Alert) ApproachDoor();
        sawPlayerLastFrame = canSeePlayer;
    }

    private void LateUpdate()
    {
        if (locomotionAnimator == null || agent == null) return;

        Vector3 velocity = agent.isOnNavMesh ? agent.velocity : Vector3.zero;
        velocity.y = 0f;
        float speed = velocity.magnitude;
        float pace = Mathf.Clamp01(speed / patrolSpeed) + Mathf.InverseLerp(patrolSpeed, chaseSpeed, speed);
        locomotionAnimator.SetFloat(LocomotionSpeed, speed < 0.1f ? 0f : pace, 0.09f, Time.deltaTime);
    }

    private bool IsPlayerInSight()
    {
        Vector3 eye = transform.position + Vector3.up * eyeHeight;
        Vector3 target = playerCollider != null ? playerCollider.bounds.center : playerTransform.position;
        Vector3 toPlayer = target - eye;
        Vector3 horizontal = Vector3.ProjectOnPlane(toPlayer, Vector3.up);
        if (toPlayer.sqrMagnitude > sightRange * sightRange ||
            Vector3.Angle(transform.forward, horizontal) > fieldOfView * 0.5f)
            return false;

        return Physics.Raycast(eye, toPlayer, out RaycastHit hit, toPlayer.magnitude + 0.05f,
                   Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
               hit.transform.IsChildOf(playerTransform);
    }

    private void BeginAlert()
    {
        investigating = false;
        state = State.Alert;
        alertRemaining = alertDuration;
        previousUpdateRotation = agent.updateRotation;
        agent.updateRotation = false;
        agent.isStopped = true;
        if (yellingAudioSource != null && YellingSound != null)
            yellingAudioSource.Play();
    }

    private void UpdateAlert(bool canSeePlayer)
    {
        Vector3 direction = lastKnownPlayerPosition - transform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude > 0.001f)
        {
            transform.rotation = Quaternion.RotateTowards(transform.rotation,
                Quaternion.LookRotation(direction), 360f * Time.deltaTime);
        }

        alertRemaining -= Time.deltaTime;
        if (alertRemaining > 0f) return;

        state = State.Pursuit;
        agent.updateRotation = previousUpdateRotation;
        agent.isStopped = false;
        agent.speed = plaza ? Profile.speed : chaseSpeed;
        agent.ResetPath();
        chaseRemaining = plaza ? Profile.search : chaseTimeAfterLostSight;
        nextPathUpdate = 0f;
        if (!canSeePlayer)
            SetSearchDestination(lastKnownPlayerPosition);
    }

    private void Pursue(bool canSeePlayer)
    {
        if (canSeePlayer)
        {
            chaseRemaining = plaza ? Profile.search : chaseTimeAfterLostSight;
            if (!sawPlayerLastFrame || Time.time >= nextPathUpdate)
            {
                agent.SetDestination(lastKnownPlayerPosition);
                nextPathUpdate = Time.time + ChaseRepathInterval;
            }
        }
        else
        {
            chaseRemaining -= Time.deltaTime;
            if (chaseRemaining <= 0f)
            {
                ResumePatrol();
                return;
            }

            if (sawPlayerLastFrame)
            {
                if (!SetSearchDestination(lastKnownPlayerPosition))
                    agent.ResetPath();
                nextPathUpdate = Time.time + SearchRetryInterval;
            }
            else if (Time.time >= nextPathUpdate && HasArrived())
            {
                Vector3 offset = Random.insideUnitSphere * 3f;
                offset.y = 0f;
                SetSearchDestination(lastKnownPlayerPosition + offset);
                nextPathUpdate = Time.time + SearchRetryInterval;
            }
        }

        if (!plaza) CheckForDoors();
    }

    private void ResumePatrol()
    {
        state = State.Patrol;
        detection = 0f;
        agent.speed = PatrolSpeed;
        agent.ResetPath();
        patrolDestinationSet = false;
        waitCounter = 0f;
        if (yellingAudioSource != null)
            yellingAudioSource.Stop();
    }

    private bool SetSearchDestination(Vector3 destination)
    {
        var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
        return NavMesh.SamplePosition(destination, out var hit, 1.5f, filter)
            && agent.CalculatePath(hit.position, searchPath)
            && searchPath.status == NavMeshPathStatus.PathComplete
            && agent.SetPath(searchPath);
    }

    private bool HasArrived()
    {
        return !agent.pathPending && (!agent.hasPath ||
            agent.remainingDistance <= Mathf.Max(agent.stoppingDistance, 0.15f));
    }

    private void Patrol()
    {
        if (patrolPoints == null || patrolPoints.Length == 0) return;

        if (!patrolDestinationSet)
        {
            Transform point = patrolPoints[currentPatrolIndex];
            patrolDestinationSet = point != null && agent.SetDestination(point.position);
            if (!patrolDestinationSet)
                currentPatrolIndex = (currentPatrolIndex + 1) % patrolPoints.Length;
            waitCounter = waitTimeAtPoint;
            return;
        }

        if (!HasArrived()) return;

        waitCounter -= Time.deltaTime;
        if (waitCounter > 0f) return;

        currentPatrolIndex = (currentPatrolIndex + 1) % patrolPoints.Length;
        patrolDestinationSet = false;
    }

    private void CheckForDoors()
    {
        int doorCount = doorSearch.Query(transform.position, doorDetectionRange, doorLayer);
        DoorController closestDoor = null;
        float closestDistance = float.MaxValue;
        Vector3 travelDirection = agent.desiredVelocity;
        if (travelDirection.sqrMagnitude < 0.01f) travelDirection = transform.forward;

        for (int i = 0; i < doorCount; i++)
        {
            Collider doorCollider = doorSearch.Hits[i];
            DoorController door = doorCollider.GetComponentInParent<DoorController>();
            if (door == null || door.isOpen || door is LockedDoorController { isLocked: true }) continue;

            Vector3 toDoor = doorCollider.bounds.center - transform.position;
            toDoor.y = 0f;
            float distance = toDoor.sqrMagnitude;
            if (distance < closestDistance && Vector3.Angle(travelDirection, toDoor) <= doorInteractionAngle)
            {
                closestDistance = distance;
                closestDoor = door;
            }
        }
        doorSearch.Clear(doorCount);

        if (closestDoor != null) closestDoor.OpenDoor();
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (collision.gameObject.CompareTag("Player") &&
            collision.gameObject.TryGetComponent(out PlayerInteraction player))
            player.Death();
    }
}
