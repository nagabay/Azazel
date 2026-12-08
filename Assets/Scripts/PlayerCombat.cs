using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class SkillDef
{
    public string name;
    public string key;
    public float cooldown;
    public string description;
}

// Seven skills per hero, Diablo-style: primary on left mouse, the rest on right mouse and the keys 1 to 5 (3, 4 and 5 are combos).
public static class SkillBook
{
    static readonly SkillDef[] Brute =
    {
        new SkillDef { name = "Smash", key = "LMB", cooldown = 0.45f, description = "Swing the sledgehammer in a wide arc." },
        new SkillDef { name = "Ground Slam", key = "RMB", cooldown = 5f, description = "Hit the ground: damages and throws back everything around you." },
        new SkillDef { name = "Shoulder Charge", key = "1", cooldown = 8f, description = "Charge forward, hitting everything in your path." },
        new SkillDef { name = "War Cry", key = "2", cooldown = 20f, description = "For 6 seconds: +50% damage and 30% less damage taken." },
        new SkillDef { name = "Hammer Combo", key = "3", cooldown = 7f, description = "Hook, uppercut that stuns, then a crushing overhead blow." },
        new SkillDef { name = "Whirlwind", key = "4", cooldown = 12f, description = "Spin with the weapon out for 1.6 seconds, hitting everything around you. You can keep walking." },
        new SkillDef { name = "Earthsplitter", key = "5", cooldown = 16f, description = "Split the ground in a line ahead: everything on it is hit and stunned." },
    };
    static readonly SkillDef[] Veteran =
    {
        new SkillDef { name = "Shoot", key = "LMB", cooldown = 0.28f, description = "Fire at the enemy under the cursor." },
        new SkillDef { name = "Grenade", key = "RMB", cooldown = 2.5f, description = "Hold to aim, let go to throw. C picks the type: frag (blast), smoke (blinds), flash (stuns). Limited: find more in crates." },
        new SkillDef { name = "Combat Roll", key = "1", cooldown = 5f, description = "Roll toward the cursor. You can't be hurt while rolling." },
        new SkillDef { name = "Suppressive Fire", key = "2", cooldown = 15f, description = "Unload 12 fast shots at nearby enemies. Uses the rounds in the gun." },
        new SkillDef { name = "Burst Fire", key = "3", cooldown = 6f, description = "Three quick three-round bursts at the enemy under the cursor." },
        new SkillDef { name = "Close Quarters", key = "4", cooldown = 9f, description = "Rifle butt that stuns, a knife cut, then a kick that sends them flying." },
        new SkillDef { name = "Artillery Call", key = "5", cooldown = 30f, description = "Throw a flare: a second later six shells come down around it." },
    };
    static readonly SkillDef[] Doctor =
    {
        new SkillDef { name = "Arc Zap", key = "LMB", cooldown = 0.5f, description = "Gauntlet zap that jumps to 2 more enemies." },
        new SkillDef { name = "Command", key = "RMB", cooldown = 0.35f, description = "On an enemy: your drones swarm it. On the ground: plant a turret there." },
        new SkillDef { name = "EMP Pulse", key = "1", cooldown = 10f, description = "Pulse that damages and stuns everything nearby for 2 seconds." },
        new SkillDef { name = "Overclock", key = "2", cooldown = 25f, description = "Drones, turret and robot fire twice as fast for 8 seconds. Heals you for 20%." },
        new SkillDef { name = "Chain Storm", key = "3", cooldown = 8f, description = "Four zaps in a row, each jumping through three enemies. The last one stuns." },
        new SkillDef { name = "Summon Mech", key = "4", cooldown = 22f, description = "Call in a four-legged war robot for 10 seconds, up to a minute as you level. It shoots; from level 10 it blows itself up in the crowd when its time ends; from level 20 it lets out small robots that run at enemies and burst." },
        new SkillDef { name = "Nano Field", key = "5", cooldown = 22f, description = "A field around you for 6 seconds: heals you while you stand in it and burns the enemies inside." },
    };

    static readonly SkillDef[] Siren =
    {
        new SkillDef { name = "Twin Shot", key = "LMB", cooldown = 0.22f, description = "Fire both pistols at the enemy under the cursor." },
        new SkillDef { name = "Charm", key = "RMB", cooldown = 8f, description = "Bend one enemy's mind: for 6 seconds it fights for you." },
        new SkillDef { name = "Mind Break", key = "1", cooldown = 14f, description = "Every enemy around you turns on the others for 4 seconds." },
        new SkillDef { name = "Sanctuary", key = "2", cooldown = 20f, description = "Rescue nearby civilians, heal 25% and throw back close enemies." },
        new SkillDef { name = "Gun Kata", key = "3", cooldown = 8f, description = "Three sidesteps, both pistols firing after each one. You can't be hurt mid-step." },
        new SkillDef { name = "Kiss of Death", key = "4", cooldown = 10f, description = "Dart to an enemy and cut it four times with the knife. A charmed enemy takes double." },
        new SkillDef { name = "Siren Song", key = "5", cooldown = 18f, description = "Pull every enemy around you to one spot, hold them there, then the spot bursts." },
    };

    public static SkillDef[] For(CombatStyle style)
    {
        switch (style)
        {
            case CombatStyle.Ranged: return Veteran;
            case CombatStyle.Summoner: return Doctor;
            case CombatStyle.Manipulator: return Siren;
            default: return Brute;
        }
    }

    public static string Names(CombatStyle style)
    {
        var names = new List<string>();
        foreach (SkillDef s in For(style)) names.Add(s.name);
        return string.Join(", ", names);
    }
}

public partial class PlayerCombat : MonoBehaviour
{
    static readonly Color Cyan = new Color(0.3f, 0.95f, 1f);
    static readonly Color Muzzle = new Color(1f, 0.85f, 0.4f);
    static readonly Color Violet = new Color(0.75f, 0.35f, 1f);

    public CombatStyle style = CombatStyle.Melee;
    public Vector3 aimPoint;        // set every frame by PlayerController
    public EnemyAI aimTarget;

    public readonly float[] readyAt = new float[SkillCount];
    float damageBuffUntil;

    PlayerStats stats;
    PlayerStats Stats => stats ? stats : (stats = GetComponent<PlayerStats>());
    float Speed => Stats ? Stats.AttackSpeedMultiplier : 1f;
    float Buff => Time.time < damageBuffUntil ? 1.5f : 1f;

    public SkillDef[] Skills => SkillBook.For(style);

    // The equipped weapon changes how the basic attack plays (see WeaponTraits).
    public WeaponTraits Traits => WeaponTraits.For(Stats ? Stats.equipped[(int)ItemSlot.Weapon] : null, (int)style);
    public float PrimaryRange => Traits.range;
    SkillTree Tree => Stats ? Stats.Tree : null;
    float TreeCooldown(int i) => Tree ? Tree.SkillCooldown(i) : 1f;
    float BaseCooldown(int i) => style == CombatStyle.Summoner && i == 5 ? DoctorMech.Cooldown(Stats) : Skills[i].cooldown;
    float CooldownOf(int i) => (i == 0 ? Skills[0].cooldown * Traits.rate / Speed : BaseCooldown(i) / (1f + (Stats ? Stats.Total(Stat.Cooldown) : 0f) / 100f)) * TreeCooldown(i)
        * (style == CombatStyle.Melee && i == 2 && Tree ? 1f - 0.1f * Tree.Rank("b.wrecking") : 1f);

    // ---- Combos: the basic attack is a chain of blows. Keep attacking within the window and each blow follows the last;
    // the last one is a finisher that hits harder, wider or more often. Stop, and the chain starts over. ----
    public const int ComboLength = 3;
    public int comboStep;                 // the blow that comes next (0 = the first)
    float comboUntil;
    public static event System.Action<int, int> OnCombo;   // blow just thrown (1-based), and the chain's length
    float ComboWindow => 0.75f + (Tree ? Tree.ComboWindow : 0f);
    int NextBlow()
    {
        if (Time.time > comboUntil) comboStep = 0;
        int s = comboStep;
        comboStep = (comboStep + 1) % ComboLength;
        comboUntil = Time.time + CooldownOf(0) + ComboWindow;
        OnCombo?.Invoke(s + 1, ComboLength);
        if (s > 0) DamageText.SpawnText(transform.position + Vector3.up * 2.4f, s == ComboLength - 1 ? "FINISHER!" : "x" + (s + 1),
            s == ComboLength - 1 ? new Color(1f, 0.75f, 0.2f) : new Color(1f, 0.95f, 0.8f), s == ComboLength - 1 ? 0.05f : 0.035f);
        return s;
    }
    // How hard this blow of the chain lands.
    float BlowScale(int s) => s == ComboLength - 1 ? 1.6f * (Tree ? Tree.FinisherDamage : 1f) : s > 0 ? 1.1f * (Tree ? Tree.ComboDamage : 1f) : 1f;
    public bool ComboLive => Time.time <= comboUntil && comboStep > 0;

    float skillScale = 1f;   // the tree's bonus for the skill being used right now

    // Called by the game on every kill.
    public void OnKill()
    {
        if (Tree && Tree.Has("b.rampage") && Time.time < damageBuffUntil)
            for (int k = 1; k < SkillCount; k++) readyAt[k] = Mathf.Max(Time.time, readyAt[k] - 1f);
    }

    Vector3 MuzzlePoint(float side = 0f) => transform.position + Vector3.up * 0.45f + transform.forward * 0.75f + transform.right * side;

    public float CooldownRemaining(int i) => Mathf.Max(0f, readyAt[i] - Time.time);

    public float CooldownFraction(int i)
    {
        float cd = CooldownOf(i);
        return cd > 0f ? Mathf.Clamp01(CooldownRemaining(i) / cd) : 0f;
    }

    float Roll(float scale, out bool crit)
    {
        crit = false;
        float d = Stats ? Stats.RollDamage(scale, out crit) : 20f * scale;
        return d * Buff * skillScale;
    }

    void Hit(EnemyAI e, float scale, Vector3 knock = default)
    {
        if (!e || e.IsDead) return;
        float dmg = Roll(scale, out bool crit);
        // Mark and cash in (design doc: status combos): a stunned possessed takes half again as much from every blow,
        // so a stun from the Brute's finisher, a flashbang or a shock is the setup and the next hits are the payoff.
        bool cashIn = e.IsStunned;
        if (cashIn) dmg *= 1.5f;
        // Sneak attack: a possessed that has not noticed the hero takes three times the blow. Creep up behind it (Ctrl) and open with your hardest hit.
        if (e.CanBeSurprised)
        {
            dmg *= SneakAttack;
            SneakAttacks++;
            DamageText.SpawnText(e.transform.position + Vector3.up * 2.5f, "SNEAK ATTACK!", new Color(0.65f, 1f, 0.75f), 0.05f);
        }
        if (knock != Vector3.zero) e.Knockback(knock);
        e.GetComponent<Health>().TakeDamage(dmg, crit);
        SoundFX.Play(SoundFX.Hit, e.transform.position, crit ? 0.8f : 0.45f);
        if (crit) { CombatFx.Impact(e.transform.position + Vector3.up * 0.4f, new Color(1f, 0.9f, 0.4f), 8, 6f); CombatFx.Kick(0.12f); }
        else if (cashIn) CombatFx.Impact(e.transform.position + Vector3.up * 0.4f, new Color(0.55f, 0.85f, 1f), 6, 5f);
    }

    void Face(Vector3 point)
    {
        Vector3 dir = point - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(dir);
    }

    // The enemy to hit: the one under the cursor if in range, else the one closest to the cursor, else closest to us.
    EnemyAI PickTarget(float range)
    {
        if (aimTarget && !aimTarget.IsDead && !aimTarget.IsCharmed && Flat(aimTarget.transform.position - transform.position) <= range) return aimTarget;
        EnemyAI best = null;
        float bestScore = float.MaxValue;
        foreach (EnemyAI e in EnemyAI.All)
        {
            if (!e || e.IsDead || e.IsCharmed) continue;
            float dSelf = Flat(e.transform.position - transform.position);
            if (dSelf > range) continue;
            float score = Flat(e.transform.position - aimPoint);
            if (score < bestScore) { bestScore = score; best = e; }
        }
        return best;
    }

    static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

    List<EnemyAI> EnemiesWithin(Vector3 center, float radius)
    {
        var list = new List<EnemyAI>();
        foreach (EnemyAI e in EnemyAI.All)
            if (e && !e.IsDead && !e.IsCharmed && Flat(e.transform.position - center) <= radius) list.Add(e);
        return list;
    }

    public bool peaceful;   // in town: no attacks, weapons put away
    public const float SneakAttack = 3f;
    public static int SneakAttacks;      // for the development check

    // How far off the hero's attacks are heard (EnemyAI.Noise): guns carry across a block, a silenced pair hardly at all.
    float NoiseRadius
    {
        get
        {
            Item w = Stats ? Stats.equipped[(int)ItemSlot.Weapon] : null;
            bool silenced = w != null && w.name.ToLower().Contains("silenced");
            switch (style)
            {
                case CombatStyle.Ranged: return 20f;
                case CombatStyle.Manipulator: return silenced ? 4f : 16f;
                case CombatStyle.Summoner: return 9f;
                default: return 7f;
            }
        }
    }

    // ---- The grenade: aimed while right mouse is held, thrown when it is let go (see PlayerController) ----
    public const float GrenadeRange = 12f, GrenadeRadius = 3.5f, GrenadeFuse = 0.6f;
    public static Vector3 LastGrenadeTarget, LastGrenadeBlast;   // where the last throw was sent, and where it really went off
    public static int GrenadeBlasts;

    public bool AimsBeforeUse(int i) => style == CombatStyle.Ranged && i == 1;
    public bool CanUse(int i) => !peaceful && enabled && Time.timeScale != 0f && i >= 0 && i < SkillCount && Time.time >= readyAt[i];
    public Vector3 GrenadeFrom => transform.position + Vector3.up * 1.2f;

    // Where a grenade thrown now comes down: at the cursor, or as far toward it as the arm reaches.
    public Vector3 GrenadeTarget()
    {
        Vector3 to = aimPoint - transform.position;
        to.y = 0f;
        return GroundHeight.At(transform.position + Vector3.ClampMagnitude(to, GrenadeRange));
    }

    public void ShowGrenadePreview()
    {
        Vector3 target = GrenadeTarget();
        float r = SelectedGrenadeRadius;
        GrenadePreview.Show(GrenadeFrom, target, r, EnemiesWithin(target, r).Count);
    }

    public bool UseSkill(int i)
    {
        if (peaceful) return false;
        if (!enabled || Time.timeScale == 0f || i < 0 || i >= SkillCount || Time.time < readyAt[i]) return false;
        // The basic attack turns into the knife when a possessed is right on top of a ranged hero, or the gun is empty.
        if (i == 0 && KnifeInstead) return KnifeAttack();

        bool used;
        skillScale = Tree ? Tree.SkillDamage(i) : 1f;
        if (style == CombatStyle.Melee && i == 2 && Tree) skillScale *= 1f + 0.2f * Tree.Rank("b.wrecking");
        blowRecovery = 0f;
        if (i >= 4) used = ComboSkill(i);
        else switch (style)
        {
            case CombatStyle.Ranged: used = VeteranSkill(i); break;
            case CombatStyle.Summoner: used = DoctorSkill(i); break;
            case CombatStyle.Manipulator: used = SirenSkill(i); break;
            default: used = BruteSkill(i); break;
        }
        skillScale = 1f;
        if (!used) return false;
        EnemyAI.Noise(transform.position, NoiseRadius);

        readyAt[i] = Time.time + CooldownOf(i) + blowRecovery;
        if (i >= 4) return true;      // the combos move the body and play their own sounds, blow by blow
        if (i == 0)
        {
            // The body follows the chain: the Brute's swings go left, right, overhead.
            CharacterAnimator ca = GetComponent<CharacterAnimator>();
            if (ca && lastBlow >= 0) ca.SetCycle(lastBlow);
        }
        // The Veteran's grenade is thrown, not shot.
        CharacterAnimator body = GetComponent<CharacterAnimator>();
        if (!(style == CombatStyle.Ranged && i == 1 && body && body.PlayAction("OverhandThrow", 1.7f)))
            CharacterAnimator.TriggerAttack(gameObject);
        SoundFX.PlaySkill(style, i, transform.position);
        return true;
    }

    float potionReadyAt;
    float blowRecovery;      // a finisher leaves the hero open a moment longer
    int lastBlow = -1;

    // Healing potion on Q: heals 35% of life. Charges refill from red orbs dropped by enemies.
    public bool DrinkPotion()
    {
        Health h = GetComponent<Health>();
        if (!enabled || Time.timeScale == 0f || !Stats || !h || h.IsDead) return false;
        if (Stats.potions <= 0 || Time.time < potionReadyAt || h.Current >= h.maxHealth) return false;
        Stats.potions--;
        potionReadyAt = Time.time + 1f;
        h.Heal(h.maxHealth * 0.35f);
        Effects.Ring(transform.position, 1.5f, new Color(0.9f, 0.1f, 0.1f), 0.3f);
        SoundFX.Play(SoundFX.Potion, transform.position);
        CharacterAnimator drinker = GetComponent<CharacterAnimator>();
        if (drinker) drinker.PlayAction("Consume", 1.6f);
        Stats.Changed();
        return true;
    }

    // Kept for the old touch button.
    public void Attack() => UseSkill(0);

    // ---------------- The Brute ----------------

    static readonly Color Steel = new Color(1f, 0.85f, 0.6f);

    bool BruteSkill(int i)
    {
        switch (i)
        {
            case 0:
            {
                WeaponTraits w = Traits;
                Face(aimPoint);
                int blow = lastBlow = NextBlow();
                bool finisher = blow == ComboLength - 1;
                // Left to right, right to left, then the hammer comes down overhead: shorter reach to the sides, a shockwave in front.
                float arc = blow == 1 ? w.arc * 1.15f : finisher ? Mathf.Max(w.arc, 75f) : w.arc;
                float reach = finisher ? w.range * 1.15f : w.range;
                float knock = w.knock * (finisher ? 2.2f : blow == 1 ? 1.2f : 1f);
                Vector3 slashDir = Quaternion.Euler(0f, blow == 1 ? 18f : blow == 0 ? -18f : 0f, 0f) * transform.forward;
                CombatFx.Slash(transform.position, slashDir, reach, arc, finisher ? new Color(1f, 0.6f, 0.3f) : Steel);
                bool any = false;
                foreach (EnemyAI e in EnemiesWithin(transform.position, reach))
                {
                    Vector3 to = e.transform.position - transform.position;
                    to.y = 0f;
                    if (Vector3.Angle(transform.forward, to) > arc) continue;
                    Hit(e, w.damage * BlowScale(blow), to.normalized * knock);
                    if (finisher) e.Stun(0.35f);
                    CombatFx.Impact(e.transform.position + Vector3.up * 0.3f, finisher ? new Color(1f, 0.6f, 0.3f) : Steel, finisher ? 7 : 4, finisher ? 6f : 4f);
                    any = true;
                }
                if (finisher)
                {
                    Vector3 at = transform.position + transform.forward * reach * 0.7f;
                    Effects.Ring(at, 2.2f, new Color(1f, 0.6f, 0.25f), 0.25f);
                    CombatFx.Debris(at, 9, 5f, new Color(0.22f, 0.22f, 0.22f));
                    CombatFx.Dust(at, 6);
                    foreach (EnemyAI e in EnemiesWithin(at, 2.2f))
                    {
                        Vector3 to = e.transform.position - transform.position;
                        to.y = 0f;
                        if (Vector3.Angle(transform.forward, to) <= arc) continue;      // already hit by the swing itself
                        Hit(e, w.damage * 0.7f, to.normalized * knock);
                    }
                    CombatFx.Kick(0.35f);
                    StartCoroutine(HitStop(0.06f));
                    blowRecovery = 0.25f;
                }
                else if (any) CombatFx.Kick(w.damage > 1.4f ? 0.3f : 0.12f);
                // A swing at air with possessed close by: say so, so the player learns the reach (design doc: miss indicator).
                if (!any && !finisher && EnemiesWithin(transform.position, reach + 1.5f).Count > 0)
                    DamageText.SpawnText(transform.position + transform.forward * reach * 0.6f + Vector3.up * 1.8f, "MISS", new Color(0.75f, 0.75f, 0.75f), 0.035f);
                if (w.damage > 1.4f && !finisher) CombatFx.Debris(transform.position + transform.forward * 1.5f, 5, 4f, new Color(0.22f, 0.22f, 0.22f));
                return true;
            }
            case 1:
            {
                Effects.Ring(transform.position, 4f, new Color(1f, 0.6f, 0.25f));
                Effects.Ring(transform.position, 2.4f, new Color(1f, 0.85f, 0.5f), 0.2f);
                CombatFx.Debris(transform.position, 16, 7f, new Color(0.22f, 0.22f, 0.22f));
                CombatFx.Dust(transform.position, 10);
                CombatFx.Kick(0.5f);
                foreach (EnemyAI e in EnemiesWithin(transform.position, 4f))
                {
                    Vector3 to = e.transform.position - transform.position;
                    to.y = 0f;
                    Hit(e, 1.6f, to.normalized * 10f);
                    CombatFx.Impact(e.transform.position + Vector3.up * 0.3f, new Color(1f, 0.6f, 0.25f), 4, 5f);
                }
                if (Tree && Tree.Has("b.aftershock")) StartCoroutine(Aftershock(transform.position, skillScale));
                return true;
            }
            case 2:
                Face(aimPoint);
                CombatFx.Dust(transform.position, 8);
                StartCoroutine(CombatFx.Trail(transform, 0.25f, new Color(1f, 0.5f, 0.2f)));
                StartCoroutine(Dash(7f, 0.25f, 1.2f, false));
                return true;
            default:
            {
                float lasts = 6f + (Tree ? Tree.Special("b.roar") : 0f);
                bool unbreakable = Tree && Tree.Has("b.unbreak");
                damageBuffUntil = Time.time + lasts;
                StartCoroutine(DamageTakenFor(unbreakable ? 0.5f : 0.7f, lasts));
                if (unbreakable) { Health hh = GetComponent<Health>(); if (hh) hh.Heal(hh.maxHealth * 0.2f); }
                Effects.Ring(transform.position, 3f, new Color(1f, 0.3f, 0.15f), 0.4f);
                Effects.Ring(transform.position, 5f, new Color(1f, 0.15f, 0.05f), 0.6f);
                CombatFx.Rise(transform.position, new Color(1f, 0.3f, 0.1f), 16, 0.9f);
                CombatFx.Kick(0.25f);
                return true;
            }
        }
    }

    IEnumerator Aftershock(Vector3 at, float scale)
    {
        yield return new WaitForSeconds(0.5f);
        Effects.Ring(at, 5.5f, new Color(1f, 0.45f, 0.15f), 0.3f);
        CombatFx.Debris(at, 10, 6f, new Color(0.22f, 0.22f, 0.22f));
        CombatFx.Kick(0.3f);
        float keep = skillScale;
        skillScale = scale;
        foreach (EnemyAI e in EnemiesWithin(at, 5.5f))
        {
            Vector3 to = e.transform.position - at;
            to.y = 0f;
            Hit(e, 0.8f, to.normalized * 6f);
        }
        skillScale = keep;
    }

    // A heavy blow lands: the world holds still for a few hundredths of a second, so the hit is felt.
    IEnumerator HitStop(float seconds)
    {
        if (Time.timeScale != 1f) yield break;
        Time.timeScale = 0.05f;
        yield return new WaitForSecondsRealtime(seconds);
        if (Time.timeScale == 0.05f) Time.timeScale = 1f;
    }

    // ---------------- The Veteran ----------------

    // One trigger pull with the equipped gun. Returns true if something was hit.
    bool FireGun(WeaponTraits w, float damageScale, Color color, float side = 0f)
    {
        EnemyAI t = PickTarget(w.range);
        Face(t ? t.transform.position : aimPoint);
        Vector3 muzzle = MuzzlePoint(side);
        CombatFx.Muzzle(muzzle, transform.forward, color, w.pellets > 1 ? 1.6f : w.pierce ? 1.4f : 1f);
        CombatFx.Shell(muzzle - transform.forward * 0.4f, transform.right);
        CombatFx.Kick(w.pellets > 1 || w.pierce ? 0.22f : 0.05f);

        if (w.pierce)
        {
            // Marksman rifle: one line through everything.
            Vector3 dir = transform.forward;
            Vector3 end = muzzle + dir * w.range;
            CombatFx.Shot(this, muzzle, end, color, 0.09f);
            bool any = false;
            foreach (EnemyAI e in EnemiesWithin(transform.position, w.range))
            {
                Vector3 to = e.transform.position - transform.position;
                to.y = 0f;
                float along = Vector3.Dot(to, dir);
                if (along < 0f || (to - dir * along).magnitude > 0.9f) continue;
                Hit(e, damageScale * w.damage, dir * 4f);
                CombatFx.Impact(e.transform.position + Vector3.up * 0.3f, color, 6, 6f);
                any = true;
            }
            return any;
        }

        if (w.pellets > 1)
        {
            // Shotgun: a cone. Each pellet finds its own enemy; spare pellets fly wide.
            var inCone = new List<EnemyAI>();
            foreach (EnemyAI e in EnemiesWithin(transform.position, w.range))
            {
                Vector3 to = e.transform.position - transform.position;
                to.y = 0f;
                if (Vector3.Angle(transform.forward, to) <= 28f) inCone.Add(e);
            }
            for (int p = 0; p < w.pellets; p++)
            {
                if (p < inCone.Count)
                {
                    EnemyAI e = inCone[p];
                    Vector3 to = e.transform.position + Vector3.up * 0.3f;
                    CombatFx.Shot(this, muzzle, to, color, 0.035f);
                    Hit(e, damageScale * w.damage, (e.transform.position - transform.position).normalized * w.knock);
                    CombatFx.Impact(to, color, 3, 4f);
                }
                else
                {
                    Vector3 dir = Quaternion.Euler(0f, Random.Range(-24f, 24f), 0f) * transform.forward;
                    CombatFx.Shot(this, muzzle, muzzle + dir * w.range, color, 0.03f);
                }
            }
            return inCone.Count > 0;
        }

        if (t)
        {
            Vector3 to = t.transform.position + Vector3.up * 0.3f;
            Hit(t, damageScale * w.damage, (t.transform.position - transform.position).normalized * w.knock);
            CombatFx.Shot(this, muzzle, to, color);
            CombatFx.Impact(to, color, 4, 4f);
            return true;
        }
        Vector3 miss = Quaternion.Euler(0f, Random.Range(-2f, 2f), 0f) * transform.forward;
        CombatFx.Shot(this, muzzle, muzzle + miss * w.range, color, 0.04f);
        return false;
    }

    bool VeteranSkill(int i)
    {
        switch (i)
        {
            case 0:
            {
                if (TakeRounds(1) == 0) return false;
                int blow = lastBlow = NextBlow();
                FireGun(Traits, 0.6f * BlowScale(blow), Muzzle);
                // The third pull is a double tap: a second round right behind the first.
                if (blow == ComboLength - 1) { StartCoroutine(FollowUpShot(0.09f, 0.6f * BlowScale(blow) * 0.7f)); blowRecovery = 0.12f; }
                return true;
            }
            case 1:
                return ThrowGrenade();
            case 2:
                Face(aimPoint);
                CombatFx.Dust(transform.position, 8);
                StartCoroutine(CombatFx.Trail(transform, 0.3f, new Color(0.8f, 0.85f, 0.7f)));
                StartCoroutine(Dash(5f, 0.3f, 0f, true));
                if (Tree && Tree.Has("v.medkit")) { Health hh = GetComponent<Health>(); if (hh) hh.Heal(hh.maxHealth * Tree.Special("v.medkit") / 100f); }
                return true;
            default:
                if (clip == 0 || Reloading) { Reload(); return false; }
                StartCoroutine(SuppressiveFire());
                return true;
        }
    }

    IEnumerator SuppressiveFire()
    {
        WeaponTraits w = WeaponTraits.For(null, 1);   // always a spray of single shots, whatever the gun
        w.range = Mathf.Max(Traits.range, 12f);
        int shots = 12 + Mathf.RoundToInt(Tree ? Tree.Special("v.suppress") : 0f);
        float scale = Tree ? Tree.SkillDamage(3) : 1f;
        for (int n = 0; n < shots; n++)
        {
            if (TakeRounds(1) == 0) yield break;
            skillScale = scale;
            if (FireGun(w, 0.5f, Muzzle, Random.Range(-0.06f, 0.06f))) CharacterAnimator.TriggerAttack(gameObject);
            skillScale = 1f;
            SoundFX.Play(SoundFX.Rifle, transform.position, 0.5f);
            yield return new WaitForSeconds(0.11f);
        }
    }

    IEnumerator FollowUpShot(float delay, float scale)
    {
        float tree = Tree ? Tree.SkillDamage(0) : 1f;
        yield return new WaitForSeconds(delay);
        if (peaceful || !enabled || TakeRounds(1) == 0) yield break;
        skillScale = tree;
        FireGun(Traits, scale, Muzzle, 0.05f);
        skillScale = 1f;
        SoundFX.Play(SoundFX.Rifle, transform.position, 0.45f);
        CharacterAnimator.TriggerAttack(gameObject);
    }

    IEnumerator Cluster(Vector3 at, float scale)
    {
        for (int k = 0; k < 3; k++)
        {
            yield return new WaitForSeconds(0.18f);
            Vector3 p = at + Quaternion.Euler(0f, k * 120f + Random.Range(-20f, 20f), 0f) * Vector3.forward * Random.Range(1.8f, 2.6f);
            CombatFx.Explosion(p, 1.6f, new Color(1f, 0.6f, 0.2f));
            SoundFX.Play(SoundFX.Explosion, p, 0.45f);
            float keep = skillScale;
            skillScale = scale;
            foreach (EnemyAI e in EnemiesWithin(p, 1.6f)) Hit(e, 0.8f, (e.transform.position - p).normalized * 5f);
            skillScale = keep;
        }
    }

    // ---------------- The Doctor ----------------

    float turretReadyAt, nextDroneAt;

    void Update() { MaintainDrones(); ArsenalTick(); }

    // The drones assemble by themselves, one every few seconds, whenever the Doctor is out in the field with fewer than three.
    void MaintainDrones()
    {
        if (style != CombatStyle.Summoner || peaceful || !enabled || Time.timeScale == 0f || Time.time < nextDroneAt) return;
        int max = RobotDrone.Max + (Tree && Tree.Has("d.swarm") ? 1 : 0);
        if (RobotDrone.CountFor(transform) >= max) return;
        nextDroneAt = Time.time + RobotDrone.BuildEvery * (1f - (Tree ? Tree.Special("d.assembly") : 0f) / 100f);
        RobotDrone drone = RobotDrone.Create(transform);
        drone.stats = Stats;
        Effects.Ring(drone.transform.position, 1.2f, Cyan, 0.3f);
    }

    bool DoctorSkill(int i)
    {
        switch (i)
        {
            case 0:
            {
                WeaponTraits w = Traits;
                EnemyAI t = PickTarget(w.range);
                if (!t) return false;
                Face(t.transform.position);
                int blow = lastBlow = NextBlow();
                bool finisher = blow == ComboLength - 1;
                Vector3 from = MuzzlePoint();
                CombatFx.Muzzle(from, transform.forward, finisher ? Color.white : Cyan, finisher ? 1.3f : 0.7f);
                var hit = new HashSet<EnemyAI>();
                float scale = 0.6f * w.damage * BlowScale(blow);
                // The third zap is an overcharge: it jumps further along the crowd and locks up everything it touches.
                int chains = w.chains + Mathf.RoundToInt(Tree ? Tree.Special("d.chain") : 0f) + (finisher ? 2 : 0);
                if (finisher) { CombatFx.Kick(0.15f); blowRecovery = 0.1f; }
                for (int jump = 0; jump <= chains && t; jump++)
                {
                    hit.Add(t);
                    Vector3 to = t.transform.position + Vector3.up * 0.3f;
                    CombatFx.Lightning(this, from, to, finisher ? Color.white : Cyan, jump == 0 ? (finisher ? 0.12f : 0.08f) : 0.055f);
                    Hit(t, scale);
                    if (w.stun > 0f) t.Stun(w.stun);
                    if (finisher) { t.Stun(0.6f); CombatFx.Impact(to, Cyan, 5, 4f); }
                    from = to;
                    scale *= 0.75f;
                    EnemyAI next = null;
                    float best = 4.5f;
                    foreach (EnemyAI e in EnemiesWithin(t.transform.position, 4.5f))
                    {
                        if (hit.Contains(e)) continue;
                        float d = Flat(e.transform.position - t.transform.position);
                        if (d < best) { best = d; next = e; }
                    }
                    t = next;
                }
                return true;
            }
            case 1:
            {
                // An order. Pointing at an enemy sends the drones after it; pointing at open ground plants the turret there.
                if (aimTarget && !aimTarget.IsDead)
                {
                    if (RobotDrone.Focus == aimTarget) return false;      // already ordered: holding the button does nothing more
                    RobotDrone.Command(aimTarget);
                    Face(aimTarget.transform.position);
                    Effects.Ring(aimTarget.transform.position, 1.6f, new Color(1f, 0.55f, 0.15f), 0.4f);
                    foreach (RobotDrone d in RobotDrone.All)
                        if (d && d.owner == transform) CombatFx.Lightning(this, MuzzlePoint(), d.transform.position, Cyan, 0.04f);
                    return true;
                }
                if (Time.time < turretReadyAt) return false;
                Vector3 to = aimPoint - transform.position;
                to.y = 0f;
                Vector3 spot = GroundHeight.At(transform.position + Vector3.ClampMagnitude(to, DoctorTurret.PlaceRange));
                if (StageGrid.Active != null && !StageGrid.Active.Walkable(spot)) return false;      // not inside a wall or off the map
                turretReadyAt = Time.time + DoctorTurret.Relocate;
                Face(spot);
                DoctorTurret.Place(transform, Stats, spot);
                CombatFx.Lightning(this, MuzzlePoint(), spot + Vector3.up * 1.2f, Cyan, 0.06f);
                return true;
            }
            case 2:
            {
                bool wide = Tree && Tree.Has("d.emp");
                float r = wide ? 12f : 6f;
                Effects.Ring(transform.position, r, Cyan, 0.35f);
                Effects.Ring(transform.position, r * 0.6f, Color.white, 0.2f);
                CombatFx.Kick(0.3f);
                foreach (EnemyAI e in EnemiesWithin(transform.position, r))
                {
                    CombatFx.Lightning(this, transform.position + Vector3.up * 0.8f, e.transform.position + Vector3.up * 0.4f, Cyan, 0.05f);
                    Hit(e, 0.8f);
                    e.Stun(wide ? 3f : 2f);
                }
                return true;
            }
            default:
            {
                foreach (RobotDrone d in RobotDrone.All)
                    if (d && d.owner == transform)
                    {
                        d.overclockUntil = Time.time + 8f;
                        CombatFx.Lightning(this, transform.position + Vector3.up * 0.8f, d.transform.position, Cyan, 0.05f);
                    }
                if (DoctorTurret.Current && DoctorTurret.Current.owner == transform)
                {
                    DoctorTurret.Current.overclockUntil = Time.time + 8f;
                    CombatFx.Lightning(this, transform.position + Vector3.up * 0.8f, DoctorTurret.Current.transform.position + Vector3.up, Cyan, 0.05f);
                }
                foreach (DoctorMech mech in DoctorMech.All)
                    if (mech && mech.owner == transform)
                    {
                        mech.overclockUntil = Time.time + 8f;
                        CombatFx.Lightning(this, transform.position + Vector3.up * 0.8f, mech.transform.position + Vector3.up, Cyan, 0.05f);
                    }
                Health h = GetComponent<Health>();
                if (h) h.Heal(h.maxHealth * 0.2f);
                Effects.Ring(transform.position, 2.5f, Cyan, 0.4f);
                CombatFx.Rise(transform.position, new Color(0.4f, 1f, 0.7f), 14, 0.7f);
                return true;
            }
        }
    }

    // ---------------- The Siren ----------------

    bool SirenSkill(int i)
    {
        switch (i)
        {
            case 0:
            {
                // Both pistols: right hand, then left a heartbeat later.
                WeaponTraits w = Traits;
                int rounds = TakeRounds(2);
                if (rounds == 0) return false;
                int blow = lastBlow = NextBlow();
                if (blow == ComboLength - 1)
                {
                    // The finish: she spins and puts a round into everything close around her.
                    StartCoroutine(BulletBallet(w, 0.3f * BlowScale(blow)));
                    blowRecovery = 0.2f;
                    return true;
                }
                FireGun(w, 0.225f * BlowScale(blow), Violet, 0.2f);
                if (rounds > 1) StartCoroutine(SecondPistol(w, BlowScale(blow)));
                return true;
            }
            case 1:
            {
                EnemyAI t = PickTarget(12f);
                if (!t) return false;
                Face(t.transform.position);
                Tracer.Draw(this, transform.position + Vector3.up * 0.8f, t.transform.position + Vector3.up * 1f, Violet, 0.08f, 0.2f);
                Tracer.Draw(this, transform.position + Vector3.up * 0.8f, t.transform.position + Vector3.up * 1f, new Color(1f, 0.7f, 1f, 0.4f), 0.2f, 0.3f);
                t.Charm(6f + (Tree ? Tree.Special("s.charm") : 0f));
                if (Tree && Tree.Has("s.heart")) StartCoroutine(Heartbreak(t, 6f + Tree.Special("s.charm")));
                Effects.Ring(t.transform.position, 1.2f, Violet, 0.4f);
                CombatFx.Rise(t.transform.position, Violet, 12, 0.6f);
                return true;
            }
            case 2:
            {
                float roots = Tree ? Tree.Special("s.mind") : 0f;
                float reach = 7f + 2f * roots;
                List<EnemyAI> around = EnemiesWithin(transform.position, reach);
                if (around.Count == 0) return false;
                Effects.Ring(transform.position, reach, Violet, 0.45f);
                Effects.Ring(transform.position, 4f, new Color(1f, 0.7f, 1f), 0.3f);
                CombatFx.Kick(0.2f);
                foreach (EnemyAI e in around)
                {
                    e.Charm(4f + 1.5f * roots);
                    Tracer.Draw(this, transform.position + Vector3.up * 0.9f, e.transform.position + Vector3.up * 1f, new Color(0.75f, 0.35f, 1f, 0.6f), 0.05f, 0.25f);
                    CombatFx.Rise(e.transform.position, Violet, 6, 0.5f);
                }
                return true;
            }
            default:
            {
                int saved = 0;
                foreach (Civilian c in Civilian.All.ToArray())
                    if (c && !c.Rescued && Flat(c.transform.position - transform.position) <= 12f) { c.Rescue(); saved++; }
                Health h = GetComponent<Health>();
                float heal = 0.25f + (Tree ? Tree.Special("s.haven") : 0f) / 100f + (Tree && Tree.Has("s.saint") ? 0.1f * saved : 0f);
                if (h) h.Heal(h.maxHealth * heal);
                foreach (EnemyAI e in EnemiesWithin(transform.position, 5f))
                {
                    Vector3 away = e.transform.position - transform.position;
                    away.y = 0f;
                    e.Knockback(away.normalized * 10f);
                    e.Stun(1.5f);
                }
                Effects.Ring(transform.position, 5f, new Color(1f, 0.8f, 0.95f), 0.5f);
                CombatFx.Rise(transform.position, new Color(1f, 0.8f, 0.95f), 18, 1.2f);
                if (saved > 0) Effects.Ring(transform.position, 12f, new Color(0.5f, 0.85f, 1f), 0.6f);
                return true;
            }
        }
    }

    IEnumerator SecondPistol(WeaponTraits w, float blowScale = 1f)
    {
        float tree = Tree ? Tree.SkillDamage(0) : 1f;
        yield return new WaitForSeconds(0.07f);
        if (!peaceful && enabled)
        {
            skillScale = tree;
            FireGun(w, 0.225f * blowScale, Muzzle, -0.2f);
            skillScale = 1f;
            SoundFX.Play(SoundFX.Pistol, transform.position, 0.5f);
        }
    }

    IEnumerator BulletBallet(WeaponTraits w, float scale)
    {
        float tree = Tree ? Tree.SkillDamage(0) : 1f;
        float range = Mathf.Max(6f, w.range * 0.7f);
        var targets = EnemiesWithin(transform.position, range);
        targets.Sort((a, b) => Flat(a.transform.position - transform.position).CompareTo(Flat(b.transform.position - transform.position)));
        if (targets.Count > 6) targets.RemoveRange(6, targets.Count - 6);
        Quaternion start = transform.rotation;
        Effects.Ring(transform.position, range, Violet, 0.25f);
        int shots = Mathf.Max(4, targets.Count);
        for (int k = 0; k < shots; k++)
        {
            if (k >= 2 && TakeRounds(1) == 0) break;      // the first two rounds were taken with the trigger pull
            // Turn through a full circle while firing, left and right hand by turns.
            transform.rotation = start * Quaternion.Euler(0f, 360f * (k + 1) / shots, 0f);
            float side = k % 2 == 0 ? 0.2f : -0.2f;
            Vector3 muzzle = MuzzlePoint(side);
            if (k < targets.Count && targets[k] && !targets[k].IsDead)
            {
                EnemyAI e = targets[k];
                Vector3 to = e.transform.position + Vector3.up * 0.3f;
                CombatFx.Muzzle(muzzle, (to - muzzle).normalized, Violet, 1.1f);
                CombatFx.Shot(this, muzzle, to, k % 2 == 0 ? Violet : Muzzle);
                skillScale = tree;
                Hit(e, scale, (e.transform.position - transform.position).normalized * 4f);
                skillScale = 1f;
                CombatFx.Impact(to, Violet, 4, 4f);
            }
            else CombatFx.Muzzle(muzzle, transform.forward, Violet, 0.8f);
            SoundFX.Play(SoundFX.Pistol, transform.position, 0.4f);
            CharacterAnimator.TriggerAttack(gameObject);
            yield return new WaitForSeconds(0.05f);
        }
        transform.rotation = start;
        CombatFx.Kick(0.15f);
    }

    // Heartbreaker: when the charm wears off, the enemy blows apart.
    IEnumerator Heartbreak(EnemyAI e, float seconds)
    {
        yield return new WaitForSeconds(seconds);
        if (!e || e.IsDead) yield break;
        Vector3 p = e.transform.position;
        CombatFx.Explosion(p, 3f, Violet);
        SoundFX.Play(SoundFX.Explosion, p, 0.6f);
        foreach (EnemyAI o in EnemiesWithin(p, 3f)) Hit(o, o == e ? 3f : 1.5f, (o.transform.position - p).normalized * 6f);
    }

    // ---------------- Shared ----------------

    IEnumerator Dash(float distance, float duration, float damageScale, bool invulnerable)
    {
        CharacterController cc = GetComponent<CharacterController>();
        PlayerController pc = GetComponent<PlayerController>();
        Health h = GetComponent<Health>();
        if (pc) { pc.lockedUntil = Time.time + duration; pc.Stop(); }
        if (invulnerable && h) h.damageTakenMultiplier = 0f;

        Vector3 dir = transform.forward;
        var hit = new HashSet<EnemyAI>();
        float t = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            if (cc && cc.enabled) cc.Move(dir * (distance / duration) * Time.deltaTime);
            if (damageScale > 0f)
                foreach (EnemyAI e in EnemiesWithin(transform.position, 1.6f))
                    if (hit.Add(e)) Hit(e, damageScale, (Vector3.Cross(Vector3.up, dir) * (Random.value < 0.5f ? 1f : -1f) + dir) * 6f);
            yield return null;
        }
        if (invulnerable && h) h.damageTakenMultiplier = 1f;
    }

    IEnumerator DamageTakenFor(float multiplier, float seconds)
    {
        Health h = GetComponent<Health>();
        if (!h) yield break;
        h.damageTakenMultiplier = multiplier;
        yield return new WaitForSeconds(seconds);
        if (h) h.damageTakenMultiplier = 1f;
    }
}
