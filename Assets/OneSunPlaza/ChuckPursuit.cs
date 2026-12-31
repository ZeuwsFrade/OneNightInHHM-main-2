using UnityEngine;
using UnityEngine.AI;

public partial class ChuckAI
{
    public enum Threat { Calm, Alarm, Rage }

    [System.Serializable]
    public struct Response
    {
        public float detection, hearing, speed, search, doorDelay;
        public Response(float detection, float hearing, float speed, float search, float doorDelay)
        {
            this.detection = detection;
            this.hearing = hearing;
            this.speed = speed;
            this.search = search;
            this.doorDelay = doorDelay;
        }
    }

    [Header("One Sun Plaza")]
    public PlazaRun plaza;
    public Response calm = new(.65f, .8f, 6.7f, 3f, 1.15f);
    public Response alarm = new(.35f, 1f, 8f, 5f, .65f);
    public Response rage = new(.18f, 1.4f, 9.3f, 8f, .25f);
    public Threat Mood { get; private set; }
    Response Profile => Mood == Threat.Rage ? rage : Mood == Threat.Alarm ? alarm : calm;
    float PatrolSpeed => plaza ? patrolSpeed * Profile.speed / calm.speed : patrolSpeed;
    float stunEnd, searchEnd, noisePriorityUntil, doorReady;
    bool investigating;
    PlazaProp waitingDoor;
    public bool IsStunned => Time.time < stunEnd;

    public void Escalate(Threat next)
    {
        if (next <= Mood) return;
        Mood = next;
        agent.speed = IsPursuing ? Profile.speed : PatrolSpeed;
        if (IsPursuing) chaseRemaining = Profile.search;
        if (investigating) ResumePatrol();
        investigating = false;
        waitingDoor = null;
    }

    public bool Hear(Vector3 source, float radius, bool lure = false)
    {
        if (!plaza || !agent || !agent.isOnNavMesh || IsStunned || state == State.Alert ||
            (lure && Mood == Threat.Rage) || IsPlayerInSight() ||
            (Time.time < noisePriorityUntil && radius < 10)) return false;

        Vector3 delta = source - transform.position;
        // A slab attenuates ordinary sounds much more than an office partition.
        float floors = Mathf.Floor((Mathf.Abs(delta.y) + 1.8f) / 4f);
        float reach = radius * Profile.hearing * (plaza.Thundering ? .22f : 1f);
        if (delta.magnitude + floors * 9f > reach) return false;

        var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
        if (!NavMesh.SamplePosition(source, out var hit, 2f, filter) ||
            !agent.CalculatePath(hit.position, searchPath) || searchPath.status != NavMeshPathStatus.PathComplete)
            return false;

        if (IsPursuing) ResumePatrol();
        if (!agent.SetPath(searchPath)) return false;
        investigating = true;
        patrolDestinationSet = false;
        searchEnd = Time.time + Profile.search + Mathf.Min(25, agent.remainingDistance / PatrolSpeed);
        noisePriorityUntil = Time.time + (radius >= 10 ? 1.5f : 0f);
        return true;
    }

    bool Investigate()
    {
        if (!investigating) return false;
        if (Time.time >= searchEnd)
        {
            investigating = false;
            ResumePatrol();
            return false;
        }
        if (HasArrived()) transform.Rotate(0, 100 * Time.deltaTime, 0);
        return true;
    }

    public bool Flash(Transform camera)
    {
        Vector3 target = transform.position + Vector3.up * eyeHeight;
        Vector3 ray = target - camera.position;
        if (ray.magnitude > 11 || Vector3.Angle(camera.forward, ray) > 24 ||
            !Physics.Raycast(camera.position, ray, out var hit, ray.magnitude + .1f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
            hit.collider.GetComponentInParent<ChuckAI>() != this) return false;

        if (state == State.Alert) agent.updateRotation = previousUpdateRotation;
        investigating = false;
        ResumePatrol();
        stunEnd = Time.time + 2.8f;
        agent.isStopped = true;
        return true;
    }

    void ApproachDoor()
    {
        Vector3 direction = agent.steeringTarget - transform.position;
        direction.y = 0;
        if (!agent.hasPath || !Physics.Raycast(transform.position, direction, out var hit,
                1.65f, doorLayer, QueryTriggerInteraction.Ignore) ||
            !hit.collider.TryGetComponent<PlazaProp>(out var door) || door.kind != PlazaProp.Kind.Door)
        {
            waitingDoor = null;
            return;
        }
        if (waitingDoor != door)
        {
            waitingDoor = door;
            doorReady = Time.time + Profile.doorDelay + (door.Locked ? .9f : 0);
        }
        agent.isStopped = true;
        if (door.Open || Time.time < doorReady) return;
        if (door.Locked && Mood != Threat.Rage)
        {
            investigating = false;
            ResumePatrol();
            if (patrolPoints.Length > 0) currentPatrolIndex = (currentPatrolIndex + 1) % patrolPoints.Length;
            return;
        }
        door.Move(door.Locked, false);
    }
}
