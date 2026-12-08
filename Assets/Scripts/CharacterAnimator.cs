using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

// Plays clips straight from code (no Animator Controller asset needed):
// blends idle <-> move by speed, and plays attack / hit / death as one-shots.
public class CharacterAnimator : MonoBehaviour
{
    const int Idle = 0, Move = 1, Attack = 2, Hit = 3, Death = 4, Run = 5, Action = 6, Count = 7;

    public Animator animator;
    public AnimationClip[] clips = new AnimationClip[Count];
    public float naturalMoveSpeed = 3.5f;   // m/s at which the move clip looks right
    public float attackSpeed = 1.5f;
    // A fighter who does not repeat himself: each attack plays the next clip of this list (with its own speed).
    public string[] attackCycle;
    public float[] attackCycleSpeed;
    int cycleAt;

    PlayableGraph graph;
    AnimationMixerPlayable mixer;
    readonly AnimationClipPlayable[] playables = new AnimationClipPlayable[Count];
    readonly float[] weights = new float[Count];
    public bool sculptRig;
    public bool unscaledTime;   // menu characters keep breathing while the game is paused
    readonly float[] oneShotSpeed = new float[Count];
    int oneShot = -1;
    float oneShotTime;
    bool dead;
    Vector3 lastPos;

    // Natural movement: a smoothed speed (no flicker between standing and walking), two gaits that share one step rhythm
    // (walk below about 2 m/s, jog above), and a small lean of the whole body into acceleration and into turns.
    bool twoGaits;
    Vector3 smoothVel, smoothVelRef;
    float speed, phase, lastYaw, lastSpeed, pitch, roll;
    Quaternion baseRel;
    bool canLean;
    const float WalkSpeed = 1.6f, JogSpeed = 3.5f;
    // Size and weight of this body. A giant covers more ground with every step, so its feet must turn over more slowly at the
    // same speed (otherwise they skate); a heavy body leans further and takes longer to settle into and out of a run.
    float size = 1f, mass = 1f;
    void ReadBody()
    {
        size = Mathf.Clamp(transform.lossyScale.y * CharacterBuilder.WorldScale, 0.5f, 5f);
        PlayerController pc = GetComponent<PlayerController>();
        EnemyAI ai = GetComponent<EnemyAI>();
        mass = Mathf.Clamp(pc ? pc.mass : ai ? ai.mass : 1f, 0.4f, 12f);
    }
    float stepFps, stepAcc;   // "on twos": the pose only changes stepFps times a second

    public static CharacterAnimator Attach(GameObject root, GameObject modelHolder,
        string idle, string move, string attack, string hit, string death, float naturalMoveSpeed)
    {
        Animator anim = modelHolder.GetComponentInChildren<Animator>();
        if (!anim) anim = modelHolder.transform.GetChild(0).gameObject.AddComponent<Animator>();
        anim.enabled = true;
        anim.applyRootMotion = false;
        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        CharacterAnimator ca = root.AddComponent<CharacterAnimator>();
        ca.animator = anim;
        bool own = AnimLibrary.IsSculptRig(modelHolder.transform);   // sculpted models get the clips made for their skeleton
        ca.sculptRig = own;
        ca.clips = new[] { AnimLibrary.Get(idle, own), AnimLibrary.Get(move, own), AnimLibrary.Get(attack, own), AnimLibrary.Get(hit, own), AnimLibrary.Get(death, own), null, null };
        AnimationClip walk = AnimLibrary.Get("Walk_Loop", own), jog = AnimLibrary.Get("Jog_Fwd_Loop", own);
        if (walk && jog && (move == "Walk_Loop" || move == "Jog_Fwd_Loop"))
        {
            ca.clips[Move] = walk;
            ca.clips[Run] = jog;
            ca.twoGaits = true;
        }
        ca.naturalMoveSpeed = naturalMoveSpeed;
        return ca;
    }

    void Start()
    {
        graph = PlayableGraph.Create(name + " Anim");
        stepFps = InkEffect.AnimationFps;
        if (stepFps > 0f) graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
        else if (unscaledTime) graph.SetTimeUpdateMode(DirectorUpdateMode.UnscaledGameTime);
        AnimationPlayableOutput output = AnimationPlayableOutput.Create(graph, "Animation", animator);
        mixer = AnimationMixerPlayable.Create(graph, Count);
        output.SetSourcePlayable(mixer);

        for (int i = 0; i < Count; i++)
        {
            if (!clips[i]) continue;
            playables[i] = AnimationClipPlayable.Create(graph, clips[i]);
            playables[i].SetApplyFootIK(false);
            graph.Connect(playables[i], 0, mixer, i);
        }
        weights[Idle] = 1f;
        graph.Play();
        lastPos = transform.position;
        lastYaw = transform.eulerAngles.y;
        twoGaits = twoGaits && playables[Move].IsValid() && playables[Run].IsValid();
        if (twoGaits)
        {
            playables[Move].SetSpeed(0);   // the step rhythm is driven by hand, so both gaits stay in step
            playables[Run].SetSpeed(0);
        }
        canLean = animator && animator.transform != transform && !unscaledTime;
        if (canLean) baseRel = Quaternion.Inverse(transform.rotation) * animator.transform.rotation;
    }

    void Update()
    {
        if (!graph.IsValid()) return;

        ReadBody();
        float heavy = Mathf.Sqrt(mass);
        float dt = Time.deltaTime;
        Vector3 v = dt > 0f ? (transform.position - lastPos) / dt : Vector3.zero;
        lastPos = transform.position;
        v.y = 0f;
        // The direction is smoothed before the speed is taken: a figure that only trembles on the spot (pushed back and forth
        // by the ground or by its neighbours) adds up to no movement at all, and stays in its standing pose.
        if (dt > 0f) smoothVel = Vector3.SmoothDamp(smoothVel, v, ref smoothVelRef, 0.12f);
        speed = smoothVel.magnitude;
        float moveWeight = twoGaits
            ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f * size, 1.1f * size, speed))
            : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f * size, Mathf.Max(naturalMoveSpeed * 0.6f, 0.9f) * size, speed));
        float gait = twoGaits ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2f * size, 2.9f * size, speed)) : 0f;

        var target = new float[Count];
        if (dead)
        {
            target[Death] = 1f;
        }
        else
        {
            if (oneShot >= 0)
            {
                oneShotTime += Time.deltaTime;
                float length = clips[oneShot].length / Mathf.Max(oneShotSpeed[oneShot], 0.01f);
                if (oneShotTime >= length * 0.9f) oneShot = -1;
            }
            if (oneShot >= 0) target[oneShot] = 1f;
            else
            {
                target[Idle] = 1f - moveWeight;
                target[Move] = moveWeight * (1f - gait);
                target[Run] = moveWeight * gait;
            }
        }

        float total = 0f;
        for (int i = 0; i < Count; i++)
        {
            if (!playables[i].IsValid()) { weights[i] = 0f; continue; }
            weights[i] = Mathf.MoveTowards(weights[i], target[i], Time.deltaTime * (i == Attack || i == Hit || i == Death || i == Action ? 11f : 7f / Mathf.Min(heavy, 2f)));
            total += weights[i];
        }
        for (int i = 0; i < Count; i++)
            mixer.SetInputWeight(i, total > 0f ? weights[i] / total : 0f);

        if (twoGaits)
        {
            // One shared step counter: feet land at the same moment in the walk and in the jog, so the change of gait is clean.
            float wl = clips[Move].length, jl = clips[Run].length;
            float stepsPerSecond = Mathf.Lerp(Mathf.Clamp(speed / (WalkSpeed * size), 0.6f, 1.35f) / wl, Mathf.Clamp(speed / (JogSpeed * size), 0.7f, 1.3f) / jl, gait);
            phase = Mathf.Repeat(phase + stepsPerSecond * dt, 1f);
            playables[Move].SetTime(phase * wl);
            playables[Run].SetTime(phase * jl);
        }
        else if (playables[Move].IsValid())
        {
            playables[Move].SetSpeed(Mathf.Clamp(speed / (naturalMoveSpeed * size), 0.6f, 1.4f));
            Loop(Move);
        }
        Loop(Idle);

        // Lean: forward when speeding up, back when braking, and into a turn.
        if (dt > 0f)
        {
            float yaw = transform.eulerAngles.y;
            float turnRate = Mathf.DeltaAngle(lastYaw, yaw) / dt;
            float accel = (speed - lastSpeed) / dt;
            lastYaw = yaw;
            lastSpeed = speed;
            float lean = Mathf.Clamp(heavy, 0.8f, 1.6f);
            float wantPitch = dead ? 0f : Mathf.Clamp(accel * 0.9f * lean, -6f * lean, 8f * lean) * moveWeight + gait * 3f * lean;
            float wantRoll = dead ? 0f : Mathf.Clamp(-turnRate * 0.025f * lean, -8f * lean, 8f * lean) * moveWeight;
            float settle = 7f / Mathf.Min(heavy, 2f);
            pitch = Mathf.Lerp(pitch, wantPitch, 1f - Mathf.Exp(-settle * dt));
            roll = Mathf.Lerp(roll, wantRoll, 1f - Mathf.Exp(-settle * dt));
        }

        if (stepFps > 0f)
        {
            stepAcc += unscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            if (stepAcc >= 1f / stepFps)
            {
                graph.Evaluate(stepAcc);
                stepAcc = 0f;
            }
        }
    }

    void LateUpdate()
    {
        if (canLean && animator) animator.transform.rotation = transform.rotation * Quaternion.Euler(pitch, 0f, roll) * baseRel;
    }

    // Swaps the standing pose while the game runs (combat stance in the streets, relaxed in town, a different hold per weapon).
    public void SetIdle(string clipName) => SetClip(Idle, clipName);

    public void SetAttack(string clipName) => SetClip(Attack, clipName);

    void SetClip(int slot, string clipName)
    {
        AnimationClip c = AnimLibrary.Get(clipName, sculptRig);
        if (!c || c == clips[slot]) return;
        clips[slot] = c;
        if (!graph.IsValid()) return;   // not started yet: Start() will pick up the new clip
        if (oneShot == slot) oneShot = -1;
        if (playables[slot].IsValid())
        {
            graph.Disconnect(mixer, slot);
            playables[slot].Destroy();
        }
        playables[slot] = AnimationClipPlayable.Create(graph, c);
        playables[slot].SetApplyFootIK(false);
        graph.Connect(playables[slot], 0, mixer, slot);
    }

    void Loop(int i)
    {
        if (!playables[i].IsValid()) return;
        double len = clips[i].length;
        double t = playables[i].GetTime();
        if (len > 0 && t > len) playables[i].SetTime(t % len);
    }

    void PlayOneShot(int i, float speed)
    {
        if (dead || !playables[i].IsValid()) return;
        oneShot = i;
        oneShotTime = 0f;
        oneShotSpeed[i] = speed;
        playables[i].SetTime(0);
        playables[i].SetSpeed(speed);
    }

    // Works with either animator type, so callers don't care which one a character has.
    public static void TriggerAttack(GameObject g)
    {
        CharacterAnimator ca = g.GetComponent<CharacterAnimator>();
        if (ca) { ca.PlayAttack(); return; }
        ProceduralAnimator pa = g.GetComponent<ProceduralAnimator>();
        if (pa) pa.PlayAttack();
    }

    // The next attack plays this clip of the cycle (combos keep the body in step with the chain of blows).
    public void SetCycle(int k) => cycleAt = Mathf.Max(0, k);

    public void PlayAttack()
    {
        if (attackCycle != null && attackCycle.Length > 0)
        {
            int k = cycleAt++ % attackCycle.Length;
            SetClip(Attack, attackCycle[k]);
            PlayOneShot(Attack, attackCycleSpeed != null && k < attackCycleSpeed.Length ? attackCycleSpeed[k] : attackSpeed);
            return;
        }
        PlayOneShot(Attack, attackSpeed);
    }

    // Something done once with the whole body: throwing a grenade, drinking a potion. False when the clip is not there.
    public bool PlayAction(string clipName, float speed)
    {
        if (dead || !graph.IsValid() || !AnimLibrary.Get(clipName, sculptRig)) return false;
        SetClip(Action, clipName);
        if (!playables[Action].IsValid()) return false;
        PlayOneShot(Action, speed);
        return true;
    }

    public void PlayHit()
    {
        if (oneShot != Attack) PlayOneShot(Hit, 1.3f);
    }

    public void PlayDeath()
    {
        if (dead) return;
        dead = true;
        oneShot = -1;
        if (playables[Death].IsValid())
        {
            playables[Death].SetTime(0);
            playables[Death].SetSpeed(1f);
        }
    }

    public void Revive()
    {
        dead = false;
        oneShot = -1;
        for (int i = 0; i < Count; i++) weights[i] = i == Idle ? 1f : 0f;
    }

    void OnDestroy()
    {
        if (graph.IsValid()) graph.Destroy();
    }
}
