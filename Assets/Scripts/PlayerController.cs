using UnityEngine;
using UnityEngine.EventSystems;

public enum MoveMode { ClickToMove, WASD }

// PC controls, two schemes (chosen in Settings):
//  Click to move (default, classic Diablo): hold left mouse on the ground to walk, click an enemy to attack it,
//  Shift + left click attacks in place. Right mouse, 1 and 2 cast skills at the cursor.
//  WASD: keys move, left mouse attacks toward the cursor, right mouse / 1 / 2 cast skills.
// W A S D (and the arrows) move the hero in both schemes: in click to move, a held key simply takes over from the mouse
// for as long as it is held. Keys are ignored while the player types in a text box.
// A skill that is aimed first (the grenade) shows its preview while right mouse is held and goes off when it is let go;
// X or Esc calls it off.
[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    public static MoveMode Mode = MoveMode.ClickToMove;

    public float moveSpeed = 6f;
    public float turnSpeed = 15f;
    public float mass = 1f;          // see HeroDef.mass
    Vector3 planar;                  // the speed the body really has along the ground: it builds up and bleeds off, it does not jump
    public Transform cam;
    public float lockedUntil;   // set by dashes so input doesn't fight them

    CharacterController cc;
    PlayerCombat combat;
    float verticalVelocity;
    Vector3? destination;
    EnemyAI attackTarget;

    // Walking into something that cannot be passed: when the hero stops getting closer to where he is going,
    // he stands still instead of shuffling back and forth against the obstacle.
    Vector3 goal;
    float bestDistance = float.MaxValue, stuckTime;
    Vector3? blockedPoint;      // the spot that could not be reached; holding the mouse there does not restart the walk
    const float StuckAfter = 0.3f;

    public EnemyAI Hovered { get; private set; }

    public static bool Aiming { get; private set; }     // a grenade throw is being aimed
    public static int AimEndedFrame = -1;               // so the Esc that calls a throw off does not also open the menu
    bool aimCalledOff;                                  // right mouse must be let go before the next throw can be aimed
#if UNITY_EDITOR
    public static Vector2? TestKeys;                    // development checks stand in for the keyboard and the mouse
    public static bool? TestRightMouse;
    public static EnemyAI TestHover;
#endif

    static Vector2 MoveKeys()
    {
#if UNITY_EDITOR
        if (TestKeys.HasValue) return TestKeys.Value;
#endif
        if (UIKit.Typing) return Vector2.zero;
        return Vector2.ClampMagnitude(new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical")), 1f);
    }

#if UNITY_EDITOR
    static bool TestingMouse => TestRightMouse.HasValue;
#else
    const bool TestingMouse = false;
#endif

    static bool RightMouse()
    {
#if UNITY_EDITOR
        if (TestRightMouse.HasValue) return TestRightMouse.Value;
#endif
        return Input.GetMouseButton(1);
    }

    void EndAim()
    {
        if (Aiming) AimEndedFrame = Time.frameCount;
        Aiming = false;
        GrenadePreview.Hide();
    }

    // Right mouse held: the preview follows the cursor. Let go: the throw. X or Esc: no throw.
    void AimSkill(int skill, bool overUI)
    {
        bool held = RightMouse();
        if (!held) aimCalledOff = false;
        if (!Aiming)
        {
#if UNITY_EDITOR
            if (TestRightMouse.HasValue) overUI = false;
#endif
            if (!held || overUI || aimCalledOff || !combat.CanUse(skill)) return;
            Aiming = true;
        }
        Stop();
        if (!combat.CanUse(skill)) { EndAim(); return; }
        if (Input.GetKeyDown(KeyCode.X) || Input.GetKeyDown(KeyCode.Escape)) { aimCalledOff = true; EndAim(); return; }
        if (!held) { EndAim(); combat.UseSkill(skill); return; }
        // While aiming, the wheel picks the grenade: frag, smoke, flash.
        float wheel = Input.mouseScrollDelta.y;
        if (wheel > 0.01f) combat.CycleGrenade(1); else if (wheel < -0.01f) combat.CycleGrenade(-1);
        combat.ShowGrenadePreview();
    }

    void OnDisable() { EndAim(); TargetMarker.Show(null); }

    // For the development log: what the hero is trying to do right now.
    int clicks, stops;
    Vector3 lastMove;
    public string DebugState => "dest " + (destination.HasValue ? destination.Value.ToString("F1") : "none") + " target " + (attackTarget ? attackTarget.name : "none")
        + " blocked " + (blockedPoint.HasValue ? blockedPoint.Value.ToString("F1") : "none") + " move " + lastMove.ToString("F2") + " clicks " + clicks + " stuckStops " + stops
        + " locked " + (Time.time < lockedUntil) + " ccEnabled " + (cc && cc.enabled) + " timeScale " + Time.timeScale + " overUI " + (EventSystem.current && EventSystem.current.IsPointerOverGameObject());

    void Awake() => cc = GetComponent<CharacterController>();

    public void MoveTo(Vector3 point)
    {
        attackTarget = null;
        destination = point;
    }

    // Instantly moves the hero (portals, new stages).
    public void Teleport(Vector3 point)
    {
        Stop();
        bool was = cc.enabled;
        cc.enabled = false;
        transform.position = point;
        cc.enabled = was;
        planar = Vector3.zero;
        verticalVelocity = 0f;
    }

    public void Stop()
    {
        destination = null;
        attackTarget = null;
    }

    void Update()
    {
        if (!combat) combat = GetComponent<PlayerCombat>();
        bool paused = Time.timeScale == 0f;
        bool overUI = EventSystem.current && EventSystem.current.IsPointerOverGameObject();

        bool hasMouse = MouseOnGround(out Vector3 mouseGround);
        Hovered = hasMouse && !overUI ? EnemyUnderMouse(mouseGround) : null;
#if UNITY_EDITOR
        if (TestHover) Hovered = TestHover;
#endif
        // The enemy under the mouse is marked (TargetMarker), and it is what a click goes for: attacks and skills are aimed
        // at the enemy itself, not at the spot of ground the cursor happens to be over. No Shift needed.
        TargetMarker.Show(paused ? null : Hovered);
        if (combat)
        {
            combat.aimPoint = Hovered ? Hovered.transform.position : hasMouse ? mouseGround : transform.position + transform.forward * 5f;
            combat.aimTarget = Hovered;
        }

        Vector3 move = Vector3.zero;
        bool locked = paused || Time.time < lockedUntil;

        if (!locked && combat)
        {
            // Skills on right mouse and 1 to 5 work the same in both schemes.
            if (combat.AimsBeforeUse(1)) AimSkill(1, overUI);
            else if ((!overUI || TestingMouse) && RightMouse()) { combat.UseSkill(1); Stop(); }
            if (Input.GetKeyDown(KeyCode.Alpha1)) { combat.UseSkill(2); Stop(); }
            if (Input.GetKeyDown(KeyCode.Alpha2)) { combat.UseSkill(3); Stop(); }
            // The combos on 3, 4 and 5.
            if (Input.GetKeyDown(KeyCode.Alpha3)) { combat.UseSkill(4); Stop(); }
            if (Input.GetKeyDown(KeyCode.Alpha4)) { combat.UseSkill(5); Stop(); }
            if (Input.GetKeyDown(KeyCode.Alpha5)) { combat.UseSkill(6); Stop(); }
            if (Input.GetKeyDown(KeyCode.Q)) combat.DrinkPotion();
            // The rest of the kit: the knife, a reload, the grenade type, the bazooka.
            if (Input.GetKeyDown(KeyCode.F)) combat.KnifeAttack();
            if (Input.GetKeyDown(KeyCode.R)) combat.Reload();
            if (Input.GetKeyDown(KeyCode.C)) combat.CycleGrenade();
            if (Input.GetKeyDown(KeyCode.E)) combat.FireBazooka();

            Vector2 keys = MoveKeys();
            if (Mode == MoveMode.ClickToMove && keys == Vector2.zero) move = ClickToMove(overUI, hasMouse, mouseGround);
            else
            {
                if (Mode == MoveMode.ClickToMove) { Stop(); blockedPoint = null; }   // the keys take over from the mouse
                move = Wasd(overUI, keys);
            }
        }
        else if (Aiming) EndAim();   // a pause or a dash ends the aiming

        if (attackTarget && attackTarget.IsDead) attackTarget = null;
        lastMove = move;
        if (Input.GetMouseButtonDown(0)) clicks++;

        // Weight: a heavy hero needs a moment to get up to speed, slides a little when he stops and swings round more slowly;
        // a light one starts, stops and turns on the spot.
        float heavy = Mathf.Sqrt(Mathf.Max(mass, 0.3f));
        if (move.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(move), turnSpeed / heavy * Time.deltaTime);

        Vector3 want = move * moveSpeed;
        if (locked) planar = Vector3.zero;      // a dash or a pause owns the movement
        else
        {
            bool speedingUp = want.sqrMagnitude > planar.sqrMagnitude;
            float rate = moveSpeed / ((speedingUp ? 0.14f : 0.10f) * Mathf.Max(mass, 0.3f));
            planar = Vector3.MoveTowards(planar, want, rate * Time.deltaTime);
        }

        verticalVelocity = cc.isGrounded ? -1f : verticalVelocity + Physics.gravity.y * Time.deltaTime;
        if (cc.enabled) cc.Move((planar + Vector3.up * verticalVelocity) * Time.deltaTime);
        if (!locked) WatchForObstacle(move);
    }

    Vector3 windowStart;
    float windowTime;

    void WatchForObstacle(Vector3 move)
    {
        bool chasing = attackTarget && move.sqrMagnitude > 0.001f;
        if (!destination.HasValue && !chasing) { bestDistance = float.MaxValue; stuckTime = 0f; windowTime = 0f; return; }

        if (chasing)
        {
            // An enemy may be running away, so "not getting closer" proves nothing: look at how far the hero really got.
            if (windowTime <= 0f) windowStart = transform.position;
            windowTime += Time.deltaTime;
            if (windowTime < StuckAfter) return;
            Vector3 moved = transform.position - windowStart;
            moved.y = 0f;
            bool blocked = moved.magnitude < moveSpeed * windowTime * 0.2f;
            windowTime = 0f;
            if (blocked) { stops++; Stop(); }
            return;
        }

        Vector3 target = destination.Value;
        if ((target - goal).sqrMagnitude > 0.25f) { goal = target; bestDistance = float.MaxValue; stuckTime = 0f; }   // a new place to go
        Vector3 to = target - transform.position;
        to.y = 0f;
        float d = to.magnitude;
        if (d < bestDistance - 0.03f) { bestDistance = d; stuckTime = 0f; return; }
        stuckTime += Time.deltaTime;
        if (stuckTime < StuckAfter) return;
        blockedPoint = target;
        stops++;
        Stop();
        bestDistance = float.MaxValue;
        stuckTime = 0f;
    }

    Vector3 ClickToMove(bool overUI, bool hasMouse, Vector3 mouseGround)
    {
        bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);

        if (!overUI && Input.GetMouseButtonDown(0))
        {
            if (shift) { Stop(); combat.UseSkill(0); }
            else if (Hovered) { attackTarget = Hovered; destination = null; blockedPoint = null; }
            else if (hasMouse) { attackTarget = null; destination = mouseGround; blockedPoint = null; }
        }
        else if (!overUI && Input.GetMouseButton(0))
        {
            if (shift) combat.UseSkill(0);
            else if (!attackTarget && hasMouse)
            {
                // Hold to keep walking toward the cursor, unless that spot just proved unreachable.
                if (blockedPoint.HasValue && (mouseGround - blockedPoint.Value).sqrMagnitude < 2.25f) { }
                else { destination = mouseGround; blockedPoint = null; }
            }
        }

        if (Input.GetKey(KeyCode.Space)) { Stop(); combat.UseSkill(0); }

        if (attackTarget)
        {
            Vector3 to = attackTarget.transform.position - transform.position;
            to.y = 0f;
            float reach = combat.PrimaryRange - 0.3f, gap = to.magnitude - reach;
            if (gap > 0f)
            {
                float step = moveSpeed * Time.deltaTime;   // stop at attack range, not past it
                return to.normalized * (step > gap + 0.05f ? (gap + 0.05f) / step : 1f);
            }
            combat.aimTarget = attackTarget;
            combat.aimPoint = attackTarget.transform.position;
            combat.UseSkill(0);
            return Vector3.zero;
        }

        if (destination.HasValue)
        {
            Vector3 to = destination.Value - transform.position;
            to.y = 0f;
            float dist = to.magnitude;
            if (dist < 0.2f) { destination = null; return Vector3.zero; }
            // Never step past the destination: at a low frame rate one full step is longer than the distance left,
            // and the hero used to overshoot and turn back, again and again.
            float step = moveSpeed * Time.deltaTime;
            return to / dist * (step > dist ? dist / step : 1f);
        }
        return Vector3.zero;
    }

    Vector3 Wasd(bool overUI, Vector2 input)
    {
        input = Vector2.ClampMagnitude(input, 1f);
        Vector3 forward = cam ? Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized : Vector3.forward;
        Vector3 right = cam ? Vector3.ProjectOnPlane(cam.right, Vector3.up).normalized : Vector3.right;

        if ((!overUI && Input.GetMouseButton(0)) || Input.GetKey(KeyCode.Space)) combat.UseSkill(0);
        return forward * input.y + right * input.x;
    }

    bool MouseOnGround(out Vector3 point)
    {
        point = Vector3.zero;
        Camera c = Camera.main;
        if (!c) return false;
        Ray ray = RenderScale.MouseRay(c);
        return GroundHeight.Raycast(ray, out point);     // the rolling ground, not a flat plane
    }

    EnemyAI EnemyUnderMouse(Vector3 mouseGround)
    {
        Camera c = Camera.main;
        if (c && Physics.Raycast(RenderScale.MouseRay(c), out RaycastHit hit, 300f))
        {
            EnemyAI e = hit.collider.GetComponentInParent<EnemyAI>();
            if (e && !e.IsDead) return e;
        }
        // Forgiving fallback: the enemy closest to the cursor on the ground.
        EnemyAI best = null;
        float bestDist = 1.1f * 1.1f;
        foreach (EnemyAI e in EnemyAI.All)
        {
            if (!e || e.IsDead) continue;
            Vector3 d = e.transform.position - mouseGround;
            d.y = 0f;
            if (d.sqrMagnitude < bestDist) { bestDist = d.sqrMagnitude; best = e; }
        }
        return best;
    }
}
