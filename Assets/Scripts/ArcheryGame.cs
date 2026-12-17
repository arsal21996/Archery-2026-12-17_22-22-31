using System.Collections.Generic;
using UnityEngine;

// One-screen archery game. Builds the whole scene at runtime (no manual setup).
// Drag back from the bow, release to fire. 5 arrows per round.
public class ArcheryGame : MonoBehaviour
{
    // ---- Tunables ----
    const float MaxSpeed = 18f;          // arrow speed at full power
    const float MaxDragFraction = 0.35f; // max drag length as a fraction of screen height
    const float Gravity = -9.8f;
    const int ArrowsPerRound = 5;

    // ---- World layout ----
    static readonly Vector2 BowPos = new Vector2(-6f, -1f);
    const float GroundY = -3f;
    const float TargetX = 6f;
    const float TargetY = -1f;
    const float TargetThickness = 0.5f;
    const float OuterHalf = 1.5f, MiddleHalf = 1.0f, BullsHalf = 0.5f;

    enum State { Ready, Flying, Waiting, GameOver }

    State state;
    int score, arrowsLeft;
    Sprite box;
    Transform arrow;
    Vector2 arrowVel;
    readonly List<GameObject> arrows = new List<GameObject>();
    GameObject bow;
    float waitTimer;
    bool dragging;
    Vector2 dragStart;
    string lastShot = "";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (FindObjectOfType<ArcheryGame>() != null) return;
        new GameObject("ArcheryGame").AddComponent<ArcheryGame>();
    }

    void Start()
    {
        Application.targetFrameRate = 60;
        Screen.orientation = ScreenOrientation.LandscapeLeft;

        var tex = new Texture2D(1, 1);
        tex.SetPixel(0, 0, Color.white);
        tex.Apply();
        box = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);

        SetupCamera();
        BuildScene();
        NewRound();
    }

    // ---------- Scene ----------
    void SetupCamera()
    {
        var cam = Camera.main;
        if (cam == null)
        {
            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            cam = go.AddComponent<Camera>();
        }
        cam.orthographic = true;
        cam.orthographicSize = 5f;
        cam.transform.position = new Vector3(0, 1, -10);
        cam.transform.rotation = Quaternion.identity;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.55f, 0.8f, 0.95f);
    }

    GameObject Rect(string name, Vector2 pos, Vector2 size, Color c, int order)
    {
        var go = new GameObject(name);
        go.transform.position = pos;
        go.transform.localScale = new Vector3(size.x, size.y, 1);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = box;
        sr.color = c;
        sr.sortingOrder = order;
        return go;
    }

    void BuildScene()
    {
        // Ground
        Rect("Ground", new Vector2(0, GroundY - 2f), new Vector2(40, 4), new Color(0.3f, 0.6f, 0.25f), 0);
        // Target stand + 3 rings (side-on view: nested vertical bars)
        float standH = (TargetY - OuterHalf) - GroundY;
        Rect("Stand", new Vector2(TargetX, GroundY + standH / 2f), new Vector2(0.2f, standH), new Color(0.4f, 0.25f, 0.1f), 1);
        Rect("Outer", new Vector2(TargetX, TargetY), new Vector2(TargetThickness, OuterHalf * 2), Color.white, 2);
        Rect("Middle", new Vector2(TargetX + 0.001f, TargetY), new Vector2(TargetThickness, MiddleHalf * 2), new Color(0.15f, 0.35f, 0.9f), 3);
        Rect("Bullseye", new Vector2(TargetX + 0.002f, TargetY), new Vector2(TargetThickness, BullsHalf * 2), new Color(0.9f, 0.15f, 0.15f), 4);
        // Bow
        bow = Rect("Bow", BowPos, new Vector2(0.15f, 2.2f), new Color(0.45f, 0.28f, 0.1f), 5);
    }

    // ---------- Round flow ----------
    void NewRound()
    {
        foreach (var a in arrows) Destroy(a);
        arrows.Clear();
        score = 0;
        arrowsLeft = ArrowsPerRound;
        lastShot = "";
        SpawnArrow();
    }

    void SpawnArrow()
    {
        var go = Rect("Arrow", BowPos, new Vector2(1.4f, 0.08f), new Color(0.2f, 0.2f, 0.2f), 6);
        arrows.Add(go);
        arrow = go.transform;
        arrow.rotation = Quaternion.identity;
        state = State.Ready;
        dragging = false;
    }

    // ---------- Input ----------
    bool ReadPointer(out Vector2 pos, out bool down, out bool held, out bool up)
    {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        pos = Vector2.zero; down = held = up = false;
        var p = UnityEngine.InputSystem.Pointer.current;
        if (p == null) return false;
        pos = p.position.ReadValue();
        down = p.press.wasPressedThisFrame;
        held = p.press.isPressed;
        up = p.press.wasReleasedThisFrame;
        return true;
#else
        pos = Input.mousePosition;
        down = Input.GetMouseButtonDown(0);
        held = Input.GetMouseButton(0);
        up = Input.GetMouseButtonUp(0);
        return true;
#endif
    }

    void Update()
    {
        if (state == State.Ready) HandleAim();
        else if (state == State.Flying) StepArrow(Time.deltaTime);
        else if (state == State.Waiting)
        {
            waitTimer -= Time.deltaTime;
            if (waitTimer <= 0f)
            {
                if (arrowsLeft > 0) SpawnArrow();
                else state = State.GameOver;
            }
        }
    }

    Vector2 DragVector(Vector2 current)
    {
        // Pull back = drag away from the direction of fire. Fire direction = start - current.
        return dragStart - current;
    }

    void HandleAim()
    {
        if (!ReadPointer(out var pos, out var down, out var held, out var up)) return;

        if (down) { dragging = true; dragStart = pos; }
        if (!dragging) return;

        Vector2 d = DragVector(pos);
        float maxPx = Screen.height * MaxDragFraction;
        float power = Mathf.Clamp01(d.magnitude / maxPx);

        if (d.sqrMagnitude > 4f)
        {
            float ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            arrow.rotation = Quaternion.Euler(0, 0, ang);
            // Visual pull-back: slide arrow backwards along its axis.
            arrow.position = BowPos - (Vector2)(arrow.right) * (0.6f * power);
        }

        if (up)
        {
            dragging = false;
            if (power < 0.05f) { arrow.position = BowPos; arrow.rotation = Quaternion.identity; return; }
            arrowVel = d.normalized * (MaxSpeed * power);
            arrow.position = BowPos;
            arrowsLeft--;
            state = State.Flying;
        }
    }

    // ---------- Flight & hit ----------
    Vector2 Tip(Transform t) => (Vector2)t.position + (Vector2)t.right * 0.7f;

    void StepArrow(float dt)
    {
        const int sub = 4;
        float h = dt / sub;
        for (int i = 0; i < sub && state == State.Flying; i++)
        {
            Vector2 prevTip = Tip(arrow);
            arrowVel.y += Gravity * h;
            arrow.position += (Vector3)(arrowVel * h);
            float ang = Mathf.Atan2(arrowVel.y, arrowVel.x) * Mathf.Rad2Deg;
            arrow.rotation = Quaternion.Euler(0, 0, ang);
            Vector2 tip = Tip(arrow);

            float front = TargetX - TargetThickness / 2f;
            // Target face crossing
            if (prevTip.x < front && tip.x >= front)
            {
                float t = (front - prevTip.x) / (tip.x - prevTip.x);
                float hitY = Mathf.Lerp(prevTip.y, tip.y, t);
                if (hitY <= TargetY + OuterHalf && hitY >= GroundY)
                {
                    Stick(new Vector2(front + 0.2f, hitY), Score(hitY));
                    return;
                }
            }
            if (tip.y <= GroundY) { Stick(new Vector2(tip.x, GroundY), -1); return; }
            if (tip.x > 14f || tip.x < -12f) { Stick(tip, -1); return; }
        }
    }

    int Score(float y)
    {
        float d = Mathf.Abs(y - TargetY);
        if (d <= BullsHalf) return 10;
        if (d <= MiddleHalf) return 5;
        if (d <= OuterHalf) return 1;
        return 0;
    }

    void Stick(Vector2 tipPos, int points)
    {
        // Place arrow so its tip sits at tipPos, keep current rotation, stop forever.
        arrow.position = tipPos - (Vector2)arrow.right * 0.7f;
        arrowVel = Vector2.zero;
        if (points > 0) score += points;
        lastShot = points < 0 ? "Missed!" : points == 0 ? "Stand: 0" : "+" + points;
        state = State.Waiting;
        waitTimer = 0.8f;
    }

    // ---------- UI (IMGUI: no Canvas setup needed) ----------
    void OnGUI()
    {
        float s = Screen.height / 540f;
        GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1));
        float w = Screen.width / s;

        var big = new GUIStyle(GUI.skin.label) { fontSize = 34, fontStyle = FontStyle.Bold };
        big.normal.textColor = Color.black;
        var right = new GUIStyle(big) { alignment = TextAnchor.UpperRight };
        var mid = new GUIStyle(big) { alignment = TextAnchor.UpperCenter, fontSize = 28 };

        GUI.Label(new Rect(20, 10, 400, 50), "Score: " + score, big);
        GUI.Label(new Rect(w - 420, 10, 400, 50), "Arrows: " + arrowsLeft, right);
        GUI.Label(new Rect(w / 2 - 150, 10, 300, 50), lastShot, mid);

        if (state == State.GameOver)
        {
            float pw = 420, ph = 260, px = (w - pw) / 2, py = (540 - ph) / 2;
            GUI.Box(new Rect(px, py, pw, ph), "");
            var title = new GUIStyle(big) { alignment = TextAnchor.MiddleCenter, fontSize = 40 };
            title.normal.textColor = Color.white;
            GUI.Label(new Rect(px, py + 20, pw, 60), "Round Over", title);
            GUI.Label(new Rect(px, py + 85, pw, 60), "Final Score: " + score, title);
            var btn = new GUIStyle(GUI.skin.button) { fontSize = 32 };
            if (GUI.Button(new Rect(px + 110, py + 160, 200, 70), "Retry", btn)) NewRound();
        }
    }
}
