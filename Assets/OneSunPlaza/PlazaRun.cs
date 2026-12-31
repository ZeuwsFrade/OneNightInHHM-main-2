using UnityEngine;
using UnityEngine.SceneManagement;
using static PlazaProp;

[RequireComponent(typeof(FirstPersonController), typeof(PlayerTrapEffects))]
public sealed class PlazaRun : MonoBehaviour
{
    public ChuckAI chuck;
    public TorchController torch;
    public PlazaProp[] pockets = new PlazaProp[5];
    public AudioClip door, impact, wind, thunder, click, printer, flash;
    [Min(0)] public int batteries = 3;
    public bool Copied { get; private set; }
    public bool Thundering => Time.time < stormEnd;
    FirstPersonController motor;
    PlazaMap map;
    AudioSource weather;
    Transform view;
    PlazaProp target, locking;
    float stormAt = 16, stormEnd, stride, lockStart, noticeEnd, flashReady;
    int slot;
    Vector3 previous;
    string notice;
    PlazaProp Held => pockets[slot];
    static readonly string[] Names = { "Фонарь", "Связка ключей", "Мяч", "Комок бумаги", "Оригинал" };
    static string Label(PlazaProp item) => item ? Names[(int)item.kind] : "Пусто";

    void Awake()
    {
        motor = GetComponent<FirstPersonController>();
        map = GetComponent<PlazaMap>();
        weather = gameObject.AddComponent<AudioSource>();
        weather.spatialBlend = 0;
        weather.playOnAwake = false;
        view = motor.playerCamera.transform;
        torch.ExternalControl = true;
        previous = transform.position;
        stormAt = Time.time + 16;
        Tell("Кабинет Чака на 4-м этаже.   M — карта    Tab — карманы", 6);
    }

    public void Sound(Vector3 point, float radius, AudioClip clip, bool lure = false, bool notify = true)
    {
        if (clip) AudioSource.PlayClipAtPoint(clip, point, .85f);
        if (notify) chuck.Hear(point, radius, lure);
    }

    public void Snare()
    {
        GetComponent<PlayerTrapEffects>().ApplySlowEffect(.3f, 3, true, true);
        Sound(transform.position, 16, impact);
        Tell("Нога застряла!");
    }

    void Footsteps()
    {
        Vector3 delta = transform.position - previous;
        previous = transform.position;
        delta.y = 0;
        if (delta.sqrMagnitude > 4 || !Physics.Raycast(previous + Vector3.up * .1f,
                Vector3.down, .3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return;
        if (motor.footstepAudioSource)
        {
            motor.footstepAudioSource.volume = motor.IsCrouched ? .09f : motor.IsSprinting ? .75f : .4f;
            motor.footstepAudioSource.pitch = motor.IsCrouched ? .75f : motor.IsSprinting ? 1.3f : 1f;
        }
        stride += delta.magnitude;
        if (stride < (motor.IsSprinting ? 2 : 1.45f)) return;
        stride = 0;
        chuck.Hear(previous, motor.IsCrouched ? 1.2f : motor.IsSprinting ? 15 : 6);
    }

    void Update()
    {
        if (Time.timeScale == 0) return;
        if (Time.time >= stormAt)
        {
            stormEnd = Time.time + thunder.length;
            stormAt = Time.time + Random.Range(21, 33);
            weather.PlayOneShot(thunder, .9f);
            Tell("Гром заглушает шаги", thunder.length);
        }
        Footsteps();
        if (map.Visible)
        {
            locking = null;
            return;
        }
        if (Input.GetKeyDown(KeyCode.Tab)) motor.InspectingPockets = !motor.InspectingPockets;
        float wheel = Input.mouseScrollDelta.y;
        if (wheel != 0) slot = (slot + pockets.Length - (int)Mathf.Sign(wheel)) % pockets.Length;
        for (int i = 0; i < pockets.Length; i++)
            if (Input.GetKeyDown(KeyCode.Alpha1 + i)) slot = i;

        if (motor.InspectingPockets)
        {
            locking = null;
            return;
        }
        target = Aim();
        bool keys = Held && Held.kind == Kind.Keys;
        bool canLock = keys && target && target.Lockable && !target.Open;
        if (!canLock || locking != target || !Input.GetMouseButton(0)) locking = null;
        if (Input.GetKeyDown(KeyCode.Q)) Drop(false);
        else if (Input.GetKeyDown(KeyCode.F)) ToggleLight();
        else if (Input.GetMouseButtonDown(1) && Held && Held.kind == Kind.Torch) Flash();
        else if (Input.GetKeyDown(KeyCode.E) && target && !target.Portable) Use(target);
        else if (Input.GetMouseButtonDown(0))
        {
            if (target && target.Portable) Take(target);
            else if (canLock) { locking = target; lockStart = Time.time; }
            else if (keys && target && target.kind == Kind.Trap)
            {
                target.gameObject.SetActive(false);
                Sound(target.transform.position, 3, click);
                Tell("Ловушка обезврежена");
            }
            else if (Held && Held.kind == Kind.Torch) ToggleLight();
            else if (Held && (Held.kind == Kind.Ball || Held.kind == Kind.Paper)) Drop(true);
        }
        if (locking && Time.time - lockStart >= 1.25f)
        {
            locking.ToggleLock();
            Tell(locking.Locked ? "Заперто" : "Замок открыт");
            locking = null;
        }
    }

    PlazaProp Aim()
    {
        if (!Physics.Raycast(view.position, view.forward, out var hit, 3f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide)) return null;
        return hit.collider.GetComponentInParent<PlazaProp>();
    }

    bool Has(Kind kind)
    {
        foreach (var item in pockets) if (item && item.kind == kind) return true;
        return false;
    }

    public void Take(PlazaProp item)
    {
        int free = System.Array.IndexOf(pockets, null);
        if (free < 0) { Tell("Карманы полны. Q — выбросить предмет"); return; }
        pockets[slot = free] = item;
        item.gameObject.SetActive(false);
        target = null;
        AudioSource.PlayClipAtPoint(click, view.position);
        if (item.kind == Kind.Original && !Copied)
        {
            chuck.Escalate(ChuckAI.Threat.Alarm);
            Tell("Оригинал у меня. Копир на первом этаже, корпус B", 5);
        }
    }

    void Drop(bool strong)
    {
        if (!Held) return;
        float radius = Held.kind == Kind.Ball ? .27f : .23f;
        Vector3 start = view.position + view.forward * .75f;
        if (Physics.SphereCast(view.position, radius, view.forward, out _, .75f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            Tell("Слишком близко к стене");
            return;
        }
        if (Held.kind == Kind.Torch) torch.CancelPulse();
        Held.Throw(start, view.forward * (strong ? 12 : 3.5f));
        pockets[slot] = null;
        locking = null;
    }

    void ToggleLight()
    {
        if (!Has(Kind.Torch)) { Tell("Фонаря нет в карманах"); return; }
        if (Time.time >= flashReady) torch.SetTorchEnabled(!torch.Lit);
    }

    public void Flash()
    {
        if (Time.time < flashReady || !Held || Held.kind != Kind.Torch) return;
        if (batteries <= 0) { Tell("Батарейки кончились"); return; }
        batteries--;
        flashReady = Time.time + .75f;
        torch.Pulse();
        AudioSource.PlayClipAtPoint(flash, view.position);
        chuck.Flash(view);
    }

    public void Use(PlazaProp prop)
    {
        switch (prop.kind)
        {
            case Kind.Copier:
                if (Copied) { Tell("Копия готова. Выход в атриуме на втором этаже"); return; }
                if (!Has(Kind.Original)) { Tell("Нужен оригинал из кабинета Чака"); return; }
                Copied = true;
                chuck.Escalate(ChuckAI.Threat.Rage);
                Sound(prop.transform.position, 65, printer);
                Tell("Копия готова. К выходу на втором этаже!", 5);
                break;
            case Kind.Exit:
                if (!Copied) { Tell("Сначала нужно скопировать документ"); return; }
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                SceneManager.LoadScene("VictoryMenu");
                break;
            case Kind.Trap:
                Tell("Выбери связку ключей и нажми ЛКМ");
                break;
            default:
                if (prop.Locked) Tell("Заперто. Нужна связка ключей");
                else prop.Move();
                break;
        }
    }

    void Tell(string text, float duration = 2)
    {
        notice = text;
        noticeEnd = Time.time + duration;
    }

    string Prompt()
    {
        if (locking) return $"Замок   {Mathf.Clamp01((Time.time - lockStart) / 1.25f):P0}";
        if (!target || !target.gameObject.activeSelf || target.Broken) return "";
        if (target.Portable) return "ЛКМ   Подобрать   " + Label(target);
        if (target.kind == Kind.Copier) return Copied ? "Копия готова" : "E   Запустить копир";
        if (target.kind == Kind.Exit) return "E   Выход";
        if (target.kind == Kind.Trap) return Held && Held.kind == Kind.Keys ?
            "ЛКМ   Обезвредить" : "Ловушка   /   Нужна связка ключей";
        if (target.Open) return "E   Закрыть";
        if (target.Lockable && Held && Held.kind == Kind.Keys)
            return target.Locked ? "Удерживай ЛКМ   Отпереть" : "E   Открыть     /     Удерживай ЛКМ   Запереть";
        return target.Locked ? "Заперто" : "E   Открыть";
    }

    GUIStyle textStyle;
    void OnGUI()
    {
        if (Time.timeScale == 0 || map.Visible) return;
        textStyle ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 17 };
        var old = GUI.matrix;
        float scale = Mathf.Min(Screen.width / 1024f, Screen.height / 640f);
        GUI.matrix = Matrix4x4.TRS(new Vector3(Screen.width / 2f, Screen.height / 2f), Quaternion.identity, Vector3.one * scale);
        void Row(float y, string text, bool selected = false)
        {
            if (string.IsNullOrEmpty(text)) return;
            float w = textStyle.CalcSize(new GUIContent(text)).x + 36;
            var rect = new Rect(-w/2, y, w, 32);
            GUI.color = selected ? new Color(.53f,.31f,.1f,.96f) : new Color(.02f,.06f,.08f,.86f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(rect, text, textStyle);
        }
        if (motor.InspectingPockets)
        {
            Row(-162, "КАРМАНЫ     /     Колесо или 1–5");
            for (int i = 0; i < pockets.Length; i++) Row(-108 + i * 36, $"{i+1}     {Label(pockets[i])}", i == slot);
            Row(100, $"Батареек осталось   {batteries}     /     Tab — закрыть");
            Row(140, "WASD — идти    Shift — бежать    Ctrl — красться    M — карта");
            Row(180, "ЛКМ — предмет    ПКМ — вспышка    E — окружение    Q — выбросить    F — свет");
        }
        else
        {
            if (!motor.crosshair) GUI.DrawTexture(new Rect(-1.5f,-1.5f,3,3),Texture2D.whiteTexture);
            Row(52, Prompt());
            if (Time.time < noticeEnd) Row(198, notice);
            string hint = Held ? Held.kind switch {
                Kind.Torch => $"   /   F — свет    ПКМ — вспышка   {batteries}",
                Kind.Paper or Kind.Ball => "   /   ЛКМ — бросить",
                Kind.Keys => "   /   ЛКМ — замок или ловушка",
                _ => "" } : "";
            Row(254, $"{slot+1}    {Label(Held)}{hint}     /     Tab" + (Held ? "    Q" : ""));
        }
        GUI.matrix = old;
    }
}
