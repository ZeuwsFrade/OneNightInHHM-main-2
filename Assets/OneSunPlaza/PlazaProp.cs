using UnityEngine;

public sealed class PlazaProp : MonoBehaviour
{
    public enum Kind { Torch, Keys, Ball, Paper, Original, Door, Cabinet, Window, Trap, Copier, Exit }
    public Kind kind;
    public PlazaRun run;
    public Transform panel;
    public Vector3 travel;
    public bool Open { get; private set; }
    public bool Locked { get; private set; }
    public bool Broken { get; private set; }
    public bool Portable => kind <= Kind.Original;
    public bool Lockable => (kind == Kind.Door || kind == Kind.Cabinet) && !Broken;
    Vector3 closed;
    float windAt;
    bool thrown;
    Vector3 home;

    void Awake()
    {
        if (panel) closed = panel.localPosition;
        home = transform.position;
    }

    void Update()
    {
        // Recover dropped equipment if physics carries it below the building.
        if (Portable && transform.position.y < -3f)
        {
            var body = GetComponent<Rigidbody>();
            body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            body.isKinematic = true;
            transform.position = kind == Kind.Keys || kind == Kind.Torch
                ? new Vector3(kind == Kind.Keys ? -1 : 1, 5.32f, 2.2f) : home;
            thrown = false;
        }
        if (!panel) return;
        panel.localPosition = Vector3.MoveTowards(panel.localPosition,
            Open ? closed + travel : closed, Time.deltaTime * travel.magnitude * 3);
        if (kind == Kind.Window && Open && Time.time >= windAt)
        {
            windAt = Time.time + 4f;
            run.Sound(transform.position, 19, run.wind, true);
        }
    }

    public void Move(bool breakLock = false, bool player = true)
    {
        if (Broken || (Locked && !breakLock)) return;
        Broken = breakLock;
        Locked = false;
        Open = !Open;
        windAt = Time.time + 4;
        bool window = kind == Kind.Window;
        run.Sound(transform.position, window ? 19 : 10, window ? run.wind : run.door,
            window, player);
    }

    public void ToggleLock()
    {
        if (!Lockable || Open) return;
        Locked = !Locked;
        run.Sound(transform.position, 5, run.click);
    }

    public void Throw(Vector3 origin, Vector3 velocity)
    {
        transform.SetPositionAndRotation(origin, Quaternion.identity);
        gameObject.SetActive(true);
        var body = GetComponent<Rigidbody>();
        body.isKinematic = false;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        body.linearVelocity = velocity;
        thrown = true;
    }

    void OnCollisionEnter(Collision collision)
    {
        if (!thrown || collision.transform.IsChildOf(run.transform)) return;
        thrown = false;
        bool lure = kind == Kind.Ball || kind == Kind.Paper;
        run.Sound(transform.position, kind == Kind.Ball ? 24 : lure ? 16 : 9, run.impact, lure);
    }

    void OnTriggerEnter(Collider other)
    {
        if (kind != Kind.Trap || !other.transform.IsChildOf(run.transform)) return;
        run.Snare();
        gameObject.SetActive(false);
    }
}
