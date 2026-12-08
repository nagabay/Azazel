using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// What every hero carries besides the main weapon (design change, Nov 2026):
//   · Ammunition. The Veteran's and the Siren's guns feed from a magazine of limited rounds; when it runs dry the hero reloads
//     from the spare rounds carried (R, or by itself). Spare rounds are found on the possessed, in crates and in the cult's
//     stashes. A magazine worn in the Magazine slot holds more rounds, carries more, or reloads faster.
//   · A knife. Every hero has one. F stabs with it any time; a gun hero or the Doctor pulls it by himself when a possessed
//     is right on top of him, or when the gun is empty or reloading. Three cuts make a chain: slash, slash, stab.
//   · The Veteran's grenades, limited: frag (blast), smoke (the possessed inside cannot see to fight) and flash (stuns
//     everything around, which sets up the stun cash-in). C picks the type, right mouse throws it.
//   · The Veteran's bazooka, a second weapon with a few rockets (E).
//   · Three more combos for every hero, on keys 3, 4 and 5 (skills 4 to 6).
public partial class PlayerCombat
{
    public const int SkillCount = 7;

    static readonly Color Brass = new Color(1f, 0.78f, 0.3f);
    static readonly Color Blade = new Color(0.85f, 0.9f, 0.95f);

    void ArsenalTick()
    {
        EnsureAmmo();
        if (reloadUntil > 0f && Time.time >= reloadUntil) FinishReload();
        if (knifeShown && Time.time >= knifeHideAt) HideKnife();
        if (tubeShown && Time.time >= tubeHideAt) { if (tube) Destroy(tube); tubeShown = false; }
    }

    // ---------------- Ammunition ----------------

    public bool UsesAmmo => style == CombatStyle.Ranged || style == CombatStyle.Manipulator;
    public int clip = -1;                 // rounds in the gun now
    float reloadUntil = -1f, reloadStarted, dryNoticeAt;
    public bool Reloading => reloadUntil > 0f;
    public float ReloadProgress => Reloading ? Mathf.Clamp01((Time.time - reloadStarted) / Mathf.Max(0.01f, reloadUntil - reloadStarted)) : 0f;

    Item Magazine => Stats ? Stats.equipped[(int)ItemSlot.Magazine] : null;
    string MagName => Magazine != null ? Magazine.name.ToLower() : "";
    string GunName { get { Item w = Stats ? Stats.equipped[(int)ItemSlot.Weapon] : null; return w != null ? w.name.ToLower() : ""; } }

    int BaseClip()
    {
        string n = GunName;
        if (style == CombatStyle.Ranged)
        {
            if (n.Contains("shotgun")) return 8;
            if (n.Contains("marksman") || n.Contains("sniper")) return 6;
            if (n.Contains("smg")) return 40;
            if (n.Contains("pistol")) return 15;
            return 30;
        }
        // The Siren: both pistols together.
        if (n.Contains("revolver")) return 12;
        if (n.Contains("derringer")) return 10;
        if (n.Contains("silenced")) return 24;
        return 20;
    }

    public int ClipSize => UsesAmmo ? Mathf.Max(1, Mathf.RoundToInt(BaseClip() * (1f + (Magazine != null ? Magazine.baseValue / 100f : 0f))
        * (MagName.Contains("extended") ? 1.15f : 1f))) : 0;
    // How many spare rounds the hero can carry: six magazines' worth, nine with a drum, a bandolier or a bullet belt.
    public int MaxReserve
    {
        get
        {
            string m = MagName;
            bool big = m.Contains("drum") || m.Contains("bandolier") || m.Contains("belt") || m.Contains("garter");
            return ClipSize * (big ? 9 : 6);
        }
    }
    float ReloadTime
    {
        get
        {
            string n = GunName;
            float t = n.Contains("shotgun") ? 2f : n.Contains("marksman") || n.Contains("sniper") ? 2.2f : n.Contains("revolver") ? 1.8f : 1.4f;
            if (MagName.Contains("speed")) t *= 0.6f;
            return t / Mathf.Sqrt(Speed);
        }
    }
    public int Reserve => Stats ? Mathf.Max(0, Stats.ammo) : 0;

    void EnsureAmmo()
    {
        if (!Stats) return;
        if (Stats.grenades == null || Stats.grenades.Length != 3) Stats.grenades = new[] { -1, -1, -1 };
        if (style == CombatStyle.Ranged)
        {
            if (Stats.grenades[0] < 0) Stats.grenades = new[] { 4, 3, 3 };
            if (Stats.rockets < 0) Stats.rockets = 2;
        }
        if (!UsesAmmo) return;
        int size = ClipSize;
        if (Stats.ammo < 0) Stats.ammo = size * 3;
        if (clip < 0) clip = size;
        if (clip > size) { Stats.ammo += clip - size; clip = size; }   // a smaller magazine went in: the extra rounds go back in the pouch
        if (Stats.ammo > MaxReserve) Stats.ammo = MaxReserve;
    }

    // Takes up to n rounds out of the gun. Returns how many it got: 0 when it is empty or reloading (and a reload starts if it can).
    int TakeRounds(int n)
    {
        if (!UsesAmmo) return n;
        EnsureAmmo();
        if (Reloading) return 0;
        if (clip <= 0) { Reload(); return 0; }
        int got = Mathf.Min(n, clip);
        clip -= got;
        if (clip == 0) Reload();
        return got;
    }

    public bool Reload()
    {
        if (!UsesAmmo || !Stats || Reloading || peaceful) return false;
        EnsureAmmo();
        if (clip >= ClipSize) return false;
        if (Stats.ammo <= 0)
        {
            if (Time.time >= dryNoticeAt)
            {
                dryNoticeAt = Time.time + 2f;
                DamageText.SpawnText(transform.position + Vector3.up * 2.4f, "OUT OF AMMO", new Color(1f, 0.4f, 0.3f), 0.045f);
                SoundFX.Play(SoundFX.Click, transform.position, 0.6f);
            }
            return false;
        }
        reloadStarted = Time.time;
        reloadUntil = Time.time + ReloadTime;
        DamageText.SpawnText(transform.position + Vector3.up * 2.4f, "RELOADING", new Color(0.9f, 0.85f, 0.7f), 0.035f);
        SoundFX.Play(SoundFX.Click, transform.position, 0.5f);
        return true;
    }

    void FinishReload()
    {
        reloadUntil = -1f;
        if (!Stats) return;
        int take = Mathf.Min(ClipSize - clip, Stats.ammo);
        clip += take;
        Stats.ammo -= take;
        SoundFX.Play(SoundFX.Click, transform.position, 0.7f);
    }

    // Picked up: spare rounds, grenades, rockets.
    public int AddAmmo(int rounds)
    {
        if (!UsesAmmo || !Stats) return 0;
        EnsureAmmo();
        int before = Stats.ammo;
        Stats.ammo = Mathf.Min(MaxReserve, Stats.ammo + rounds);
        if (clip == 0 && !Reloading) Reload();
        return Stats.ammo - before;
    }
    public int RoundsPerPickup => Mathf.Max(6, Mathf.RoundToInt(ClipSize * 0.6f));

    public const int MaxGrenades = 6, MaxRockets = 5;
    public bool AddGrenade(int type)
    {
        if (style != CombatStyle.Ranged || !Stats) return false;
        EnsureAmmo();
        type = Mathf.Clamp(type, 0, 2);
        if (Stats.grenades[type] >= MaxGrenades) return false;
        Stats.grenades[type]++;
        return true;
    }
    public bool AddRocket()
    {
        if (style != CombatStyle.Ranged || !Stats) return false;
        EnsureAmmo();
        if (Stats.rockets >= MaxRockets) return false;
        Stats.rockets++;
        return true;
    }

    // The start of every stage: never sent out with an empty pouch.
    public void ResupplyForStage()
    {
        if (!Stats) return;
        EnsureAmmo();
        if (UsesAmmo) { Stats.ammo = Mathf.Max(Stats.ammo, ClipSize * 2); clip = ClipSize; reloadUntil = -1f; }
        if (style == CombatStyle.Ranged)
        {
            for (int t = 0; t < 3; t++) Stats.grenades[t] = Mathf.Max(Stats.grenades[t], 2);
            Stats.rockets = Mathf.Max(Stats.rockets, 1);
        }
    }

    // One line for the HUD.
    public string ArsenalLine
    {
        get
        {
            if (!Stats) return "";
            EnsureAmmo();
            var parts = new List<string>();
            if (UsesAmmo)
                parts.Add(Reloading ? $"RELOADING {Mathf.RoundToInt(ReloadProgress * 100f)}%   ·   {Reserve} spare"
                    : clip == 0 && Reserve == 0 ? "OUT OF AMMO  ·  knife [F]" : $"AMMO  {clip} / {ClipSize}   ·   {Reserve} spare  [R]");
            if (style == CombatStyle.Ranged)
            {
                int t = Stats.grenadeType;
                parts.Add($"{GrenadeNames[t]} ×{Stats.grenades[t]}  [C]");
                parts.Add($"BAZOOKA ×{Stats.rockets}  [E]");
            }
            parts.Add("KNIFE [F]");
            return string.Join("      ", parts);
        }
    }

    // The HUD's small cells, one per piece of kit.
    public string AmmoCell => !UsesAmmo ? "" : Reloading ? $"RELOAD {Mathf.RoundToInt(ReloadProgress * 100f)}%" : clip == 0 && Reserve == 0 ? "EMPTY" : $"{Mathf.Max(0, clip)}/{ClipSize}  ·  {Reserve}";
    // All three kinds with their counts, the one picked lit up.
    public string GrenadeCell
    {
        get
        {
            if (!Stats || style != CombatStyle.Ranged || Stats.grenades == null || Stats.grenades.Length != 3) return "";
            var parts = new List<string>();
            for (int t = 0; t < 3; t++)
            {
                string label = $"{GrenadeNames[t][0]}{Mathf.Max(0, Stats.grenades[t])}";
                parts.Add(t == GrenadeKind ? $"<color=#FFD27A><b>{GrenadeNames[t]} {Mathf.Max(0, Stats.grenades[t])}</b></color>" : $"<color=#8A8F99>{label}</color>");
            }
            return string.Join("  ", parts);
        }
    }
    public string AimHint => Stats && style == CombatStyle.Ranged
        ? $"{GrenadeNames[GrenadeKind]} GRENADE ×{Mathf.Max(0, Stats.grenades[GrenadeKind])}     ·     wheel or C: switch type     ·     let go: throw     ·     X: cancel" : "";
    public string RocketCell => Stats && style == CombatStyle.Ranged ? $"×{Mathf.Max(0, Stats.rockets)}" : "";
    public static readonly string[] GrenadeIcons = { "FragGrenade", "SmokeGrenade", "FlashGrenade" };

    // ---------------- The knife ----------------

    public const float KnifeReach = 1.9f, KnifeClose = 1.7f;
    float knifeReadyAt, knifeChainUntil;
    int knifeStep;

    bool EnemyVeryClose => EnemiesWithin(transform.position, KnifeClose).Count > 0;
    // The basic attack becomes the knife: a possessed right on top of a ranged hero, or a gun that is empty or reloading.
    bool KnifeInstead => style != CombatStyle.Melee && (EnemyVeryClose || (UsesAmmo && (Reloading || clip == 0)));

    public bool KnifeAttack()
    {
        if (peaceful || !enabled || Time.timeScale == 0f || Time.time < knifeReadyAt) return false;
        if (Time.time > knifeChainUntil) knifeStep = 0;
        int s = knifeStep;
        knifeStep = (knifeStep + 1) % 3;
        float cd = 0.36f / Speed;
        knifeReadyAt = Time.time + cd;
        knifeChainUntil = Time.time + cd + 0.6f;
        readyAt[0] = Mathf.Max(readyAt[0], knifeReadyAt);

        EnemyAI t = PickTarget(KnifeReach + 0.8f);
        Face(t ? t.transform.position : aimPoint);
        bool stab = s == 2;
        float arc = stab ? 35f : 75f;
        Vector3 dir = Quaternion.Euler(0f, s == 0 ? -20f : s == 1 ? 20f : 0f, 0f) * transform.forward;
        CombatFx.Slash(transform.position, dir, KnifeReach, arc, Blade);
        bool any = false;
        foreach (EnemyAI e in EnemiesWithin(transform.position, KnifeReach))
        {
            Vector3 to = e.transform.position - transform.position;
            to.y = 0f;
            if (Vector3.Angle(transform.forward, to) > arc) continue;
            Hit(e, stab ? 1f : 0.55f, to.normalized * (stab ? 4f : 1.5f));
            CombatFx.Impact(e.transform.position + Vector3.up * 0.5f, stab ? new Color(0.8f, 0.1f, 0.1f) : Blade, stab ? 6 : 3, 4f);
            any = true;
        }
        if (stab && any) { CombatFx.Kick(0.12f); DamageText.SpawnText(transform.position + Vector3.up * 2.4f, "STAB!", new Color(1f, 0.85f, 0.8f), 0.04f); }
        ShowKnife(0.32f);
        CharacterAnimator body = GetComponent<CharacterAnimator>();
        if (!(body && body.PlayAction(stab ? "Punch_Jab" : "Sword_Regular_A", 1.9f))) CharacterAnimator.TriggerAttack(gameObject);
        SoundFX.Play(SoundFX.Swing, transform.position, 0.55f);
        return true;
    }

    GameObject knife, tube;
    bool knifeShown, tubeShown;
    float knifeHideAt, tubeHideAt;

    static Transform FindBone(Transform t, string name)
    {
        if (t.name == name) return t;
        foreach (Transform c in t)
        {
            Transform f = FindBone(c, name);
            if (f) return f;
        }
        return null;
    }

    static GameObject Box(Transform parent, Vector3 pos, Vector3 scale, Color c, PrimitiveType type = PrimitiveType.Cube)
    {
        GameObject p = GameObject.CreatePrimitive(type);
        Object.Destroy(p.GetComponent<Collider>());
        p.transform.SetParent(parent, false);
        p.transform.localPosition = pos;
        p.transform.localScale = scale;
        Renderer r = p.GetComponent<Renderer>();
        r.material.color = c;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return p;
    }

    // The knife comes out in the left hand for the length of the cut.
    void ShowKnife(float seconds)
    {
        HideKnife();
        Transform hand = FindBone(transform, "hand_l");
        if (!hand) return;
        Transform lower = hand.parent;
        Vector3 along = lower ? (hand.position - lower.position).normalized : transform.forward;
        float scale = transform.lossyScale.y > 0.01f ? transform.lossyScale.y / 1.5f : 1f;
        GameObject sculpted = KitModels.Make("Knife", 0.34f * 1.5f * scale);
        if (sculpted)
        {
            // Grip at the origin, blade up: the fist closes round the grip and the blade carries on along the forearm.
            knife = sculpted;
            knife.transform.rotation = Quaternion.LookRotation(transform.forward, along);
            knife.transform.position = hand.position - along * 0.05f * scale;
            knife.transform.SetParent(hand, true);
            knifeShown = true;
            knifeHideAt = Time.time + seconds;
            return;
        }
        knife = new GameObject("Knife");
        Box(knife.transform, new Vector3(0f, 0.02f, 0f), new Vector3(0.035f, 0.11f, 0.035f), new Color(0.12f, 0.1f, 0.09f));      // handle
        Box(knife.transform, new Vector3(0f, 0.08f, 0f), new Vector3(0.07f, 0.012f, 0.03f), new Color(0.3f, 0.3f, 0.32f));        // guard
        GameObject blade = Box(knife.transform, new Vector3(0f, 0.2f, 0f), new Vector3(0.012f, 0.22f, 0.04f), Blade);
        blade.GetComponent<Renderer>().material.EnableKeyword("_EMISSION");
        blade.GetComponent<Renderer>().material.SetColor("_EmissionColor", Blade * 0.35f);
        knife.transform.localScale = Vector3.one * 1.5f * scale;
        knife.transform.position = hand.position + along * 0.06f * scale;
        knife.transform.rotation = Quaternion.LookRotation(transform.forward, along) * Quaternion.Euler(-80f, 0f, 0f);
        knife.transform.SetParent(hand, true);
        knifeShown = true;
        knifeHideAt = Time.time + seconds;
    }

    void HideKnife()
    {
        if (knife) Destroy(knife);
        knife = null;
        knifeShown = false;
    }

    // ---------------- The Veteran's grenades ----------------

    public static readonly string[] GrenadeNames = { "FRAG", "SMOKE", "FLASH" };
    static readonly Color[] GrenadeColors = { new Color(1f, 0.55f, 0.15f), new Color(0.75f, 0.78f, 0.8f), new Color(0.85f, 0.95f, 1f) };
    public int GrenadeKind => Stats ? Mathf.Clamp(Stats.grenadeType, 0, 2) : 0;

    float GrenadeRadiusOf(int type) => type == 1 ? 4.5f : type == 2 ? 5.5f : GrenadeRadius + (Tree ? Tree.Special("v.radius") : 0f);
    public float SelectedGrenadeRadius => GrenadeRadiusOf(GrenadeKind);

    // C, or the mouse wheel while aiming: the next grenade type (dir -1: the one before).
    public void CycleGrenade(int dir = 1)
    {
        if (style != CombatStyle.Ranged || !Stats) return;
        EnsureAmmo();
        int t = (GrenadeKind + (dir < 0 ? 2 : 1)) % 3;
        Stats.grenadeType = t;
        DamageText.SpawnText(transform.position + Vector3.up * 2.4f, $"{GrenadeNames[t]} GRENADE ×{Stats.grenades[t]}", GrenadeColors[t], 0.04f);
        SoundFX.Play(SoundFX.Click, transform.position, 0.5f);
    }

    bool ThrowGrenade()
    {
        EnsureAmmo();
        int type = GrenadeKind;
        if (Stats && Stats.grenades[type] <= 0)
        {
            // None of this kind left: throw another kind rather than nothing.
            int other = -1;
            for (int k = 1; k < 3 && other < 0; k++) if (Stats.grenades[(type + k) % 3] > 0) other = (type + k) % 3;
            if (other < 0)
            {
                DamageText.SpawnText(transform.position + Vector3.up * 2.4f, "OUT OF GRENADES · crates have more", new Color(1f, 0.4f, 0.3f), 0.04f);
                return false;
            }
            type = Stats.grenadeType = other;
            DamageText.SpawnText(transform.position + Vector3.up * 2.4f, $"{GrenadeNames[type]}!", GrenadeColors[type], 0.04f);
        }
        if (Stats) Stats.grenades[type]--;
        Face(aimPoint);
        Vector3 target = GrenadeTarget();
        LastGrenadeTarget = target;
        float radius = GrenadeRadiusOf(type);
        float scale = skillScale;
        bool cluster = type == 0 && Tree && Tree.Has("v.cluster");
        Effects.Grenade(GrenadeFrom, target, GrenadeFuse, GrenadeColors[type], p =>
        {
            LastGrenadeBlast = p;
            GrenadeBlasts++;
            if (type == 1) { SmokeCloud.Create(p, radius, 7f, transform); return; }
            float keep = skillScale;
            skillScale = scale;
            if (type == 2)
            {
                // Flash: a white bang that blinds and stuns everything around for a few seconds, hardly any damage.
                SoundFX.Play(SoundFX.Explosion, p, 0.6f);
                CombatFx.Explosion(p, radius * 0.45f, Color.white);
                Effects.Ring(p, radius, Color.white, 0.35f);
                Effects.Ring(p, radius * 0.6f, new Color(0.7f, 0.9f, 1f), 0.25f);
                CombatFx.Kick(0.2f);
                foreach (EnemyAI e in EnemiesWithin(p, radius))
                {
                    Hit(e, 0.3f);
                    e.Stun(e.boss ? 1.2f : 3f);
                    DamageText.SpawnText(e.transform.position + Vector3.up * 2f, "STUNNED", new Color(0.7f, 0.9f, 1f), 0.03f);
                }
            }
            else
            {
                SoundFX.Play(SoundFX.Explosion, p, 0.9f);
                CombatFx.Explosion(p, radius, new Color(1f, 0.55f, 0.15f));
                foreach (EnemyAI e in EnemiesWithin(p, radius))
                    Hit(e, 2f, (e.transform.position - p).normalized * 8f);
                if (cluster) StartCoroutine(Cluster(p, scale));
                BreakableCrate.BlastAt(p, radius);
            }
            skillScale = keep;
        });
        return true;
    }

    // ---------------- The Veteran's bazooka ----------------

    public const float RocketRange = 22f, RocketRadius = 4.2f, RocketSpeed = 26f;
    float rocketReadyAt;

    public bool FireBazooka()
    {
        if (style != CombatStyle.Ranged || peaceful || !enabled || Time.timeScale == 0f || !Stats || Time.time < rocketReadyAt) return false;
        EnsureAmmo();
        if (Stats.rockets <= 0)
        {
            DamageText.SpawnText(transform.position + Vector3.up * 2.4f, "NO ROCKETS", new Color(1f, 0.4f, 0.3f), 0.04f);
            SoundFX.Play(SoundFX.Click, transform.position, 0.6f);
            rocketReadyAt = Time.time + 0.5f;
            return false;
        }
        Stats.rockets--;
        rocketReadyAt = Time.time + 1.4f;
        EnemyAI t = PickTarget(RocketRange);
        Vector3 aim = t ? t.transform.position : aimPoint;
        Face(aim);
        Vector3 to = aim - transform.position;
        to.y = 0f;
        Vector3 end = GroundHeight.At(transform.position + Vector3.ClampMagnitude(to, RocketRange));
        ShowTube(0.7f);
        Vector3 from = transform.position + Vector3.up * 1.55f + transform.right * 0.25f + transform.forward * 0.6f;
        CombatFx.Muzzle(from, transform.forward, new Color(1f, 0.7f, 0.3f), 1.8f);
        CombatFx.Muzzle(from - transform.forward * 1.2f, -transform.forward, new Color(0.8f, 0.8f, 0.8f), 1.4f);   // the back-blast
        CombatFx.Dust(transform.position - transform.forward * 1.2f, 6);
        CombatFx.Kick(0.25f);
        SoundFX.Play(SoundFX.Rifle, transform.position, 0.9f);
        CharacterAnimator.TriggerAttack(gameObject);
        StartCoroutine(Rocket(from, end + Vector3.up * 0.6f, Tree ? Tree.SkillDamage(1) : 1f));
        PlayerController pc = GetComponent<PlayerController>();
        if (pc) pc.lockedUntil = Time.time + 0.3f;
        return true;
    }

    IEnumerator Rocket(Vector3 from, Vector3 to, float scale)
    {
        GameObject r = new GameObject("Rocket");
        r.transform.position = from;
        r.transform.rotation = Quaternion.LookRotation(to - from);
        Box(r.transform, Vector3.zero, new Vector3(0.14f, 0.14f, 0.6f), new Color(0.32f, 0.36f, 0.22f));
        GameObject flame = Box(r.transform, new Vector3(0f, 0f, -0.38f), new Vector3(0.12f, 0.12f, 0.2f), new Color(1f, 0.6f, 0.2f), PrimitiveType.Sphere);
        flame.GetComponent<Renderer>().material.EnableKeyword("_EMISSION");
        flame.GetComponent<Renderer>().material.SetColor("_EmissionColor", new Color(1f, 0.5f, 0.1f) * 3f);
        float length = Vector3.Distance(from, to), gone = 0f;
        Vector3 dir = (to - from).normalized;
        Vector3 p = from;
        while (gone < length)
        {
            float step = RocketSpeed * Time.deltaTime;
            gone += step;
            p = from + dir * Mathf.Min(gone, length);
            r.transform.position = p;
            if (Random.value < 0.5f) CombatFx.Dust(p - dir * 0.4f, 1);
            bool struck = false;
            foreach (EnemyAI e in EnemyAI.All)
                if (e && !e.IsDead && !e.IsCharmed && Flat(e.transform.position - p) < 0.9f) { struck = true; break; }
            if (struck || (StageGrid.Active != null && !StageGrid.Active.Walkable(p))) break;
            yield return null;
        }
        Destroy(r);
        p = GroundHeight.At(p);
        SoundFX.Play(SoundFX.Explosion, p, 1f);
        CombatFx.Explosion(p, RocketRadius, new Color(1f, 0.5f, 0.1f));
        Effects.Ring(p, RocketRadius * 1.2f, new Color(1f, 0.75f, 0.4f), 0.35f);
        CombatFx.Debris(p, 14, 8f, new Color(0.22f, 0.22f, 0.22f));
        CombatFx.Kick(0.6f);
        float keep = skillScale;
        skillScale = scale;
        foreach (EnemyAI e in EnemiesWithin(p, RocketRadius))
        {
            Hit(e, 4.5f, (e.transform.position - p).normalized * 12f);
            e.Stun(0.4f);
        }
        skillScale = keep;
        BreakableCrate.BlastAt(p, RocketRadius);
        StartCoroutine(HitStop(0.06f));
    }

    // The tube rides on the right shoulder for a moment.
    void ShowTube(float seconds)
    {
        if (tube) Destroy(tube);
        Transform chest = FindBone(transform, "spine_03");
        float scale = transform.lossyScale.y > 0.01f ? transform.lossyScale.y / 1.5f : 1f;
        Vector3 shoulder = (chest ? chest.position : transform.position + Vector3.up * 1.4f * scale) + transform.right * 0.22f * scale + Vector3.up * 0.18f * scale;
        GameObject sculpted = KitModels.Make("Bazooka", 1.15f * 1.5f * scale);
        if (sculpted)
        {
            // Rear end at the origin, muzzle up in the file: laid level along the hero's aim, resting on the shoulder.
            tube = sculpted;
            tube.transform.rotation = Quaternion.LookRotation(transform.forward, Vector3.up) * Quaternion.Euler(90f, 0f, 0f) * Quaternion.Euler(0f, KitModels.BazookaRoll, 0f);
            tube.transform.position = shoulder - transform.forward * 0.55f * 1.5f * scale;
            tube.transform.SetParent(chest ? chest : transform, true);
            tubeShown = true;
            tubeHideAt = Time.time + seconds;
            return;
        }
        tube = new GameObject("Bazooka");
        Box(tube.transform, Vector3.zero, new Vector3(0.16f, 0.16f, 1.1f), new Color(0.3f, 0.34f, 0.2f), PrimitiveType.Cube);
        Box(tube.transform, new Vector3(0f, -0.12f, 0.1f), new Vector3(0.05f, 0.14f, 0.06f), new Color(0.15f, 0.15f, 0.15f));
        Box(tube.transform, new Vector3(0f, 0f, 0.56f), new Vector3(0.2f, 0.2f, 0.06f), new Color(0.2f, 0.22f, 0.14f));
        tube.transform.localScale = Vector3.one * 1.5f * scale;
        Vector3 at = chest ? chest.position : transform.position + Vector3.up * 1.4f * scale;
        tube.transform.position = at + transform.right * 0.22f * scale + Vector3.up * 0.18f * scale;
        tube.transform.rotation = transform.rotation;
        if (chest) tube.transform.SetParent(chest, true); else tube.transform.SetParent(transform, true);
        tubeShown = true;
        tubeHideAt = Time.time + seconds;
    }

    // ---------------- Combos on 3, 4 and 5 ----------------

    bool ComboSkill(int i)
    {
        switch (style)
        {
            case CombatStyle.Ranged: return VeteranCombo(i);
            case CombatStyle.Summoner: return DoctorCombo(i);
            case CombatStyle.Manipulator: return SirenCombo(i);
            default: return BruteCombo(i);
        }
    }

    // Hits everything in front within reach and arc. Returns how many were hit.
    int Swing(float reach, float arc, float scale, float knock, float stun, Color color, float yaw = 0f)
    {
        Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * transform.forward;
        CombatFx.Slash(transform.position, dir, reach, arc, color);
        int n = 0;
        foreach (EnemyAI e in EnemiesWithin(transform.position, reach))
        {
            Vector3 to = e.transform.position - transform.position;
            to.y = 0f;
            if (Vector3.Angle(dir, to) > arc) continue;
            Hit(e, scale, to.normalized * knock);
            if (stun > 0f) e.Stun(stun);
            CombatFx.Impact(e.transform.position + Vector3.up * 0.4f, color, 4, 5f);
            n++;
        }
        return n;
    }

    void Act(string clip, float speed)
    {
        CharacterAnimator body = GetComponent<CharacterAnimator>();
        if (!(body && body.PlayAction(clip, speed))) CharacterAnimator.TriggerAttack(gameObject);
    }

    void Lock(float seconds)
    {
        PlayerController pc = GetComponent<PlayerController>();
        if (pc) { pc.lockedUntil = Time.time + seconds; pc.Stop(); }
    }

    // ---- The Brute ----
    bool BruteCombo(int i)
    {
        float scale = skillScale;
        Face(aimPoint);
        switch (i)
        {
            case 4: StartCoroutine(HammerCombo(scale)); return true;
            case 5: StartCoroutine(Whirlwind(scale)); return true;
            default: StartCoroutine(Earthsplitter(scale)); return true;
        }
    }

    IEnumerator HammerCombo(float scale)
    {
        WeaponTraits w = Traits;
        Lock(0.75f);
        // Hook from the left, uppercut, then the hammer comes down with everything behind it.
        skillScale = scale; Swing(w.range * 1.05f, 80f, w.damage * 1.1f, 5f, 0f, Steel, -25f); skillScale = 1f;
        Act("Sword_Regular_A", 1.8f); SoundFX.Play(SoundFX.Swing, transform.position, 0.7f);
        yield return new WaitForSeconds(0.22f);
        skillScale = scale; Swing(w.range * 1.05f, 60f, w.damage * 1.2f, 3f, 0.8f, Steel, 20f); skillScale = 1f;
        Act("Sword_Regular_B", 1.8f); SoundFX.Play(SoundFX.Swing, transform.position, 0.7f);
        yield return new WaitForSeconds(0.24f);
        Vector3 at = transform.position + transform.forward * w.range * 0.8f;
        skillScale = scale; Swing(w.range * 1.2f, 75f, w.damage * 2.2f, 11f, 0.4f, new Color(1f, 0.6f, 0.3f)); skillScale = 1f;
        Act("Sword_Attack", 1.6f); SoundFX.Play(SoundFX.Hit, at, 0.9f);
        Effects.Ring(at, 3f, new Color(1f, 0.6f, 0.25f), 0.3f);
        CombatFx.Debris(at, 12, 6f, new Color(0.22f, 0.22f, 0.22f));
        CombatFx.Dust(at, 8);
        CombatFx.Kick(0.45f);
        StartCoroutine(HitStop(0.07f));
        DamageText.SpawnText(transform.position + Vector3.up * 2.4f, "COMBO!", new Color(1f, 0.75f, 0.2f), 0.05f);
    }

    IEnumerator Whirlwind(float scale)
    {
        WeaponTraits w = Traits;
        float reach = Mathf.Max(3f, w.range * 1.2f);
        for (int k = 0; k < 8; k++)
        {
            skillScale = scale;
            foreach (EnemyAI e in EnemiesWithin(transform.position, reach))
            {
                Vector3 to = e.transform.position - transform.position;
                to.y = 0f;
                Hit(e, 0.55f * w.damage, to.normalized * 3f);
            }
            skillScale = 1f;
            CombatFx.Slash(transform.position, Quaternion.Euler(0f, k * 135f, 0f) * transform.forward, reach, 180f, k % 2 == 0 ? Steel : new Color(1f, 0.6f, 0.3f));
            if (k % 2 == 0) { CharacterAnimator.TriggerAttack(gameObject); SoundFX.Play(SoundFX.Swing, transform.position, 0.6f); }
            CombatFx.Dust(transform.position, 2);
            yield return new WaitForSeconds(0.2f);
        }
    }

    IEnumerator Earthsplitter(float scale)
    {
        Lock(0.4f);
        Act("Sword_Attack", 1.4f);
        CombatFx.Kick(0.4f);
        Vector3 dir = transform.forward;
        var hit = new HashSet<EnemyAI>();
        for (int k = 1; k <= 8; k++)
        {
            Vector3 at = GroundHeight.At(transform.position + dir * (1.2f * k));
            if (StageGrid.Active != null && !StageGrid.Active.Walkable(at)) break;
            CombatFx.Debris(at, 6, 5f, new Color(0.22f, 0.22f, 0.22f));
            CombatFx.Dust(at, 3);
            Effects.Ring(at, 1.4f, new Color(1f, 0.5f, 0.2f), 0.2f);
            skillScale = scale;
            foreach (EnemyAI e in EnemiesWithin(at, 1.6f))
                if (hit.Add(e)) { Hit(e, 1.8f, Vector3.up * 2f + dir * 3f); e.Stun(1.2f); }
            skillScale = 1f;
            BreakableCrate.BlastAt(at, 1.4f);
            if (k % 2 == 0) SoundFX.Play(SoundFX.Hit, at, 0.6f);
            yield return new WaitForSeconds(0.06f);
        }
    }

    // ---- The Veteran ----
    bool VeteranCombo(int i)
    {
        float scale = skillScale;
        switch (i)
        {
            case 4:
                if (UsesAmmo && (Reloading || clip == 0)) { Reload(); return false; }
                StartCoroutine(BurstFire(scale));
                return true;
            case 5:
                Face(aimPoint);
                StartCoroutine(CloseQuarters(scale));
                return true;
            default:
            {
                Vector3 to = aimPoint - transform.position;
                to.y = 0f;
                Vector3 spot = GroundHeight.At(transform.position + Vector3.ClampMagnitude(to, 16f));
                Face(spot);
                StartCoroutine(Artillery(spot, scale));
                return true;
            }
        }
    }

    IEnumerator BurstFire(float scale)
    {
        WeaponTraits w = Traits;
        w.pellets = Mathf.Min(w.pellets, 1);
        w.pierce = false;
        for (int b = 0; b < 3; b++)
        {
            for (int k = 0; k < 3; k++)
            {
                if (TakeRounds(1) == 0) yield break;
                skillScale = scale;
                FireGun(w, 0.55f, Muzzle, Random.Range(-0.04f, 0.04f));
                skillScale = 1f;
                SoundFX.Play(SoundFX.Rifle, transform.position, 0.55f);
                CharacterAnimator.TriggerAttack(gameObject);
                yield return new WaitForSeconds(0.06f);
            }
            yield return new WaitForSeconds(0.18f);
        }
    }

    IEnumerator CloseQuarters(float scale)
    {
        Lock(0.7f);
        Color c = new Color(0.85f, 0.85f, 0.7f);
        // The rifle butt to the face, the knife, then a boot that sends them flying.
        skillScale = scale; Swing(2.2f, 60f, 0.8f, 2f, 1f, c); skillScale = 1f;
        Act("Punch_Jab", 1.8f); SoundFX.Play(SoundFX.Hit, transform.position, 0.6f);
        yield return new WaitForSeconds(0.2f);
        skillScale = scale; Swing(KnifeReach, 75f, 1f, 1f, 0f, Blade, 15f); skillScale = 1f;
        ShowKnife(0.25f); Act("Sword_Regular_A", 2f); SoundFX.Play(SoundFX.Swing, transform.position, 0.6f);
        yield return new WaitForSeconds(0.2f);
        skillScale = scale; int n = Swing(2.4f, 55f, 1.2f, 12f, 0.3f, c); skillScale = 1f;
        Act("Kick", 1.6f); SoundFX.Play(SoundFX.Hit, transform.position, 0.8f);
        if (n > 0) { CombatFx.Kick(0.3f); DamageText.SpawnText(transform.position + Vector3.up * 2.4f, "COMBO!", new Color(1f, 0.85f, 0.4f), 0.05f); }
    }

    IEnumerator Artillery(Vector3 spot, float scale)
    {
        Act("Spell_Simple_Shoot", 1.4f);
        Effects.Ring(spot, 4.5f, new Color(1f, 0.2f, 0.15f), 1.2f);
        CombatFx.Rise(spot, new Color(1f, 0.25f, 0.2f), 10, 0.3f);   // the flare's red smoke
        DamageText.SpawnText(spot + Vector3.up * 2f, "INCOMING!", new Color(1f, 0.35f, 0.25f), 0.05f);
        yield return new WaitForSeconds(1.2f);
        for (int k = 0; k < 6; k++)
        {
            Vector3 p = GroundHeight.At(spot + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(0f, 4f));
            CombatFx.Explosion(p, 2.6f, new Color(1f, 0.55f, 0.15f));
            SoundFX.Play(SoundFX.Explosion, p, 0.7f);
            CombatFx.Kick(0.3f);
            skillScale = scale;
            foreach (EnemyAI e in EnemiesWithin(p, 2.6f)) Hit(e, 1.6f, (e.transform.position - p).normalized * 7f);
            skillScale = 1f;
            BreakableCrate.BlastAt(p, 2.6f);
            yield return new WaitForSeconds(0.22f);
        }
    }

    // ---- The Doctor ----
    bool DoctorCombo(int i)
    {
        float scale = skillScale;
        switch (i)
        {
            case 4:
                if (EnemiesWithin(transform.position, Traits.range + 2f).Count == 0) return false;
                StartCoroutine(ChainStorm(scale));
                return true;
            case 5:
            {
                // The war robot lands beside the Doctor, a little toward the cursor.
                Vector3 to = aimPoint - transform.position;
                to.y = 0f;
                Vector3 spot = transform.position + Vector3.ClampMagnitude(to, 3f);
                if (StageGrid.Active != null && !StageGrid.Active.Walkable(spot)) spot = transform.position + transform.right * 1.5f;
                Face(aimPoint);
                Act("Spell_Simple_Shoot", 1.3f);
                DoctorMech.Summon(transform, Stats, spot);
                return true;
            }
            default:
                StartCoroutine(NanoField(transform.position, scale));
                return true;
        }
    }

    IEnumerator ChainStorm(float scale)
    {
        Act("Spell_Simple_Shoot", 1.8f);
        for (int k = 0; k < 4; k++)
        {
            EnemyAI t = PickTarget(Traits.range + 2f);
            if (!t) yield break;
            Face(t.transform.position);
            Vector3 from = MuzzlePoint();
            var hit = new HashSet<EnemyAI>();
            float s = 0.5f;
            for (int jump = 0; jump <= 3 && t; jump++)
            {
                hit.Add(t);
                Vector3 to = t.transform.position + Vector3.up * 0.3f;
                CombatFx.Lightning(this, from, to, k == 3 ? Color.white : Cyan, 0.07f);
                skillScale = scale; Hit(t, s); skillScale = 1f;
                if (k == 3) t.Stun(0.8f);
                from = to;
                s *= 0.8f;
                EnemyAI next = null;
                float best = 5f;
                foreach (EnemyAI e in EnemiesWithin(t.transform.position, 5f))
                {
                    if (hit.Contains(e)) continue;
                    float d = Flat(e.transform.position - t.transform.position);
                    if (d < best) { best = d; next = e; }
                }
                t = next;
            }
            SoundFX.Play(SoundFX.Zap, transform.position, 0.6f);
            CharacterAnimator.TriggerAttack(gameObject);
            yield return new WaitForSeconds(0.15f);
        }
    }

    IEnumerator DroneDive(EnemyAI target, float scale)
    {
        var mine = new List<Transform>();
        foreach (RobotDrone d in RobotDrone.All) if (d && d.owner == transform) mine.Add(d.transform);
        int strikes = Mathf.Max(2, mine.Count);
        for (int k = 0; k < strikes; k++)
        {
            if (!target || target.IsDead) target = PickTarget(14f);
            if (!target) yield break;
            Vector3 p = target.transform.position;
            Vector3 from = k < mine.Count && mine[k] ? mine[k].position : transform.position + Vector3.up * 2.5f;
            CombatFx.Lightning(this, from, p + Vector3.up * 0.4f, Cyan, 0.09f);
            CombatFx.Explosion(p, 2.5f, Cyan);
            SoundFX.Play(SoundFX.Explosion, p, 0.6f);
            skillScale = scale;
            foreach (EnemyAI e in EnemiesWithin(p, 2.5f)) Hit(e, 2.2f, (e.transform.position - p).normalized * 6f);
            skillScale = 1f;
            CombatFx.Kick(0.25f);
            yield return new WaitForSeconds(0.25f);
        }
    }

    IEnumerator NanoField(Vector3 at, float scale)
    {
        Color green = new Color(0.4f, 1f, 0.7f);
        Health h = GetComponent<Health>();
        for (int k = 0; k < 12; k++)
        {
            Effects.Ring(at, 5f, green, 0.45f);
            CombatFx.Rise(at, green, 6, 4f);
            if (h && !h.IsDead && Flat(transform.position - at) <= 5f) h.Heal(h.maxHealth * 0.015f);
            skillScale = scale;
            foreach (EnemyAI e in EnemiesWithin(at, 5f))
            {
                Hit(e, 0.3f);
                if (k % 4 == 0) CombatFx.Lightning(this, at + Vector3.up * 0.5f, e.transform.position + Vector3.up * 0.4f, green, 0.04f);
            }
            skillScale = 1f;
            yield return new WaitForSeconds(0.5f);
        }
    }

    // ---- The Siren ----
    bool SirenCombo(int i)
    {
        float scale = skillScale;
        switch (i)
        {
            case 4:
                StartCoroutine(GunKata(scale));
                return true;
            case 5:
            {
                EnemyAI t = PickTarget(8f);
                if (!t) return false;
                Face(t.transform.position);
                StartCoroutine(KissOfDeath(t, scale));
                return true;
            }
            default:
            {
                List<EnemyAI> around = EnemiesWithin(transform.position, 9f);
                if (around.Count == 0) return false;
                Vector3 to = aimPoint - transform.position;
                to.y = 0f;
                Vector3 spot = GroundHeight.At(transform.position + Vector3.ClampMagnitude(to, 8f));
                StartCoroutine(SirenSong(spot, around, scale));
                return true;
            }
        }
    }

    IEnumerator GunKata(float scale)
    {
        WeaponTraits w = Traits;
        for (int k = 0; k < 3; k++)
        {
            // A sidestep, left and right by turns, then both pistols at the nearest.
            Vector3 side = transform.right * (k % 2 == 0 ? 1f : -1f);
            transform.rotation = Quaternion.LookRotation(side);
            StartCoroutine(Dash(2.6f, 0.12f, 0f, true));
            yield return new WaitForSeconds(0.13f);
            EnemyAI t = PickTarget(w.range);
            if (t) Face(t.transform.position);
            int got = TakeRounds(2);
            skillScale = scale;
            if (got > 0) FireGun(w, 0.35f, Violet, 0.2f);
            if (got > 1) FireGun(w, 0.35f, Muzzle, -0.2f);
            if (got == 0) Swing(KnifeReach, 75f, 0.6f, 1.5f, 0f, Blade);
            skillScale = 1f;
            SoundFX.Play(got > 0 ? SoundFX.Pistol : SoundFX.Swing, transform.position, 0.6f);
            CharacterAnimator.TriggerAttack(gameObject);
            yield return new WaitForSeconds(0.12f);
        }
    }

    IEnumerator KissOfDeath(EnemyAI t, float scale)
    {
        float d = Flat(t.transform.position - transform.position);
        if (d > 1.4f)
        {
            StartCoroutine(CombatFx.Trail(transform, 0.18f, Violet));
            yield return Dash(d - 1.2f, 0.18f, 0f, true);
        }
        Lock(0.7f);
        for (int k = 0; k < 4; k++)
        {
            if (!t || t.IsDead) yield break;
            Face(t.transform.position);
            bool last = k == 3;
            float s = (last ? 2.5f : 0.7f) * (t.IsCharmed ? 2f : 1f);
            skillScale = scale;
            Hit(t, s, (t.transform.position - transform.position).normalized * (last ? 7f : 1f));
            skillScale = 1f;
            ShowKnife(0.2f);
            CombatFx.Slash(transform.position, transform.forward, KnifeReach, 50f, k % 2 == 0 ? Violet : Blade);
            CombatFx.Impact(t.transform.position + Vector3.up * 0.6f, last ? new Color(0.8f, 0.1f, 0.2f) : Violet, last ? 8 : 3, 5f);
            Act(last ? "Punch_Jab" : "Sword_Regular_A", 2f);
            SoundFX.Play(SoundFX.Swing, transform.position, 0.6f);
            if (last) { CombatFx.Kick(0.3f); DamageText.SpawnText(transform.position + Vector3.up * 2.4f, "KISS OF DEATH", Violet, 0.05f); }
            yield return new WaitForSeconds(0.14f);
        }
    }

    IEnumerator SirenSong(Vector3 spot, List<EnemyAI> around, float scale)
    {
        Act("Spell_Simple_Shoot", 1.3f);
        SoundFX.Play(SoundFX.Charm, transform.position, 0.8f);
        Effects.Ring(transform.position, 9f, Violet, 0.5f);
        Effects.Ring(spot, 2.5f, new Color(1f, 0.7f, 1f), 0.8f);
        foreach (EnemyAI e in around)
        {
            if (!e || e.IsDead) continue;
            Vector3 pull = spot - e.transform.position;
            pull.y = 0f;
            e.Knockback(pull * 3.2f);
            e.Stun(e.boss ? 0.8f : 2f);
            Tracer.Draw(this, transform.position + Vector3.up * 0.9f, e.transform.position + Vector3.up * 1f, new Color(1f, 0.6f, 1f, 0.6f), 0.04f, 0.3f);
        }
        yield return new WaitForSeconds(1.2f);
        CombatFx.Explosion(spot, 3f, Violet);
        SoundFX.Play(SoundFX.Explosion, spot, 0.6f);
        CombatFx.Kick(0.3f);
        skillScale = scale;
        foreach (EnemyAI e in EnemiesWithin(spot, 3f)) Hit(e, 1.6f, (e.transform.position - spot).normalized * 6f);
        skillScale = 1f;
    }
}

// The Veteran's smoke: a grey cloud for a few seconds. The possessed inside cannot see to fight; and while the hero himself
// stands in it, the ones that shoot from afar lose sight of him too.
public class SmokeCloud : MonoBehaviour
{
    public static readonly List<SmokeCloud> All = new List<SmokeCloud>();
    float radius, until, nextTick, nextPuff;
    Transform hero;
    readonly List<Transform> puffs = new List<Transform>();

    public static SmokeCloud Create(Vector3 at, float radius, float seconds, Transform hero)
    {
        GameObject g = new GameObject("Smoke Cloud");
        g.transform.position = at;
        SmokeCloud c = g.AddComponent<SmokeCloud>();
        c.radius = radius;
        c.until = Time.time + seconds;
        c.hero = hero;
        SoundFX.Play(SoundFX.Explosion, at, 0.3f);
        for (int k = 0; k < 14; k++)
        {
            GameObject p = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(p.GetComponent<Collider>());
            p.transform.SetParent(g.transform, false);
            Vector2 r = Random.insideUnitCircle * radius * 0.8f;
            p.transform.localPosition = new Vector3(r.x, Random.Range(0.4f, 1.6f), r.y);
            p.transform.localScale = Vector3.one * Random.Range(1.6f, 2.6f);
            Renderer rend = p.GetComponent<Renderer>();
            rend.material.color = new Color(0.62f, 0.64f, 0.66f);
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            c.puffs.Add(p.transform);
        }
        g.transform.localScale = Vector3.one * 0.2f;
        return c;
    }

    public static bool Hides(Vector3 p)
    {
        foreach (SmokeCloud c in All)
            if (c)
            {
                Vector3 d = p - c.transform.position;
                d.y = 0f;
                if (d.magnitude <= c.radius) return true;
            }
        return false;
    }

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    void Update()
    {
        float left = until - Time.time;
        // Billows out fast, then thins away over the last second.
        float s = left < 1f ? Mathf.Max(0.01f, left) : Mathf.Min(1f, transform.localScale.x + Time.deltaTime * 3f);
        transform.localScale = Vector3.one * s;
        for (int k = 0; k < puffs.Count; k++)
            if (puffs[k]) puffs[k].localPosition += new Vector3(Mathf.Sin(Time.time * 0.7f + k), 0.15f, Mathf.Cos(Time.time * 0.6f + k)) * Time.deltaTime * 0.3f;
        if (left <= 0f) { Destroy(gameObject); return; }
        if (Time.time >= nextPuff) { nextPuff = Time.time + 0.5f; { Vector2 r = Random.insideUnitCircle * radius * 0.6f; CombatFx.Dust(transform.position + new Vector3(r.x, 0f, r.y), 2); } }
        if (Time.time < nextTick) return;
        nextTick = Time.time + 0.25f;
        bool heroInside = hero && Hides(hero.position);
        foreach (EnemyAI e in EnemyAI.All)
        {
            if (!e || e.IsDead || e.dormant) continue;
            Vector3 d = e.transform.position - transform.position;
            d.y = 0f;
            bool inside = d.magnitude <= radius;
            if (inside && (!e.boss || until - Time.time > 4.5f)) e.Blind(0.6f);
            else if (heroInside && e.keepDistance > 0f && !e.boss) e.Blind(0.6f);
        }
    }
}

// Rounds, grenades and rockets lying on the ground. Walk over them to pick them up.
public class AmmoPickup : MonoBehaviour
{
    public enum Kind { Rounds, Grenade, Rocket }
    public static readonly List<AmmoPickup> All = new List<AmmoPickup>();
    public static Transform player;

    Kind kind;
    int grenadeType;
    float life = 30f;

    public static void Spawn(Kind kind, Vector3 position, int grenadeType = 0)
    {
        GameObject g = new GameObject(kind == Kind.Rounds ? "Ammo Box" : kind == Kind.Rocket ? "Rocket" : "Grenade");
        g.transform.position = new Vector3(position.x + Random.Range(-0.7f, 0.7f), 0f, position.z + Random.Range(-0.7f, 0.7f));
        g.transform.position += Vector3.up * (GroundHeight.Y(g.transform.position) + 0.35f);
        Color glow;
        GameObject sculpted = kind == Kind.Rounds ? KitModels.Make("AmmoBox", 0.4f) : kind == Kind.Grenade ? KitModels.Make("FragGrenade", 0.32f) : null;
        if (sculpted)
        {
            sculpted.transform.SetParent(g.transform, false);
            sculpted.transform.localPosition = Vector3.down * 0.3f;
            if (kind == Kind.Grenade && grenadeType > 0) KitModels.Tint(sculpted, grenadeType == 1 ? new Color(0.85f, 0.87f, 0.9f) : new Color(0.35f, 0.38f, 0.45f));
            // A small light above it so it is spotted on the street.
            glow = kind == Kind.Rounds ? new Color(1f, 0.78f, 0.3f) : grenadeType == 2 ? new Color(0.75f, 0.9f, 1f) : new Color(0.45f, 0.8f, 0.3f);
            Part(g.transform, PrimitiveType.Sphere, Vector3.up * 0.3f, Vector3.one * 0.07f, glow, 2.5f);
        }
        else if (kind == Kind.Rounds)
        {
            glow = new Color(1f, 0.78f, 0.3f);
            Part(g.transform, PrimitiveType.Cube, Vector3.zero, new Vector3(0.42f, 0.26f, 0.26f), new Color(0.3f, 0.33f, 0.2f), 0f);
            for (int k = 0; k < 3; k++) Part(g.transform, PrimitiveType.Cylinder, new Vector3(-0.1f + k * 0.1f, 0.2f, 0f), new Vector3(0.05f, 0.07f, 0.05f), glow, 1.6f);
        }
        else if (kind == Kind.Rocket)
        {
            glow = new Color(1f, 0.5f, 0.2f);
            Part(g.transform, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.14f, 0.32f, 0.14f), new Color(0.32f, 0.36f, 0.22f), 0f, new Vector3(0f, 0f, 90f));
            Part(g.transform, PrimitiveType.Sphere, new Vector3(0.34f, 0f, 0f), Vector3.one * 0.15f, glow, 1.4f);
        }
        else
        {
            glow = grenadeType == 1 ? new Color(0.8f, 0.82f, 0.85f) : grenadeType == 2 ? new Color(0.75f, 0.9f, 1f) : new Color(0.45f, 0.8f, 0.3f);
            Part(g.transform, PrimitiveType.Sphere, Vector3.zero, new Vector3(0.22f, 0.28f, 0.22f), new Color(0.28f, 0.33f, 0.2f), 0f);
            Part(g.transform, PrimitiveType.Cube, new Vector3(0f, 0.17f, 0f), new Vector3(0.08f, 0.07f, 0.08f), glow, 1.8f);
        }
        AmmoPickup a = g.AddComponent<AmmoPickup>();
        a.kind = kind;
        a.grenadeType = grenadeType;
    }

    static void Part(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Color c, float glow, Vector3 euler = default)
    {
        GameObject p = GameObject.CreatePrimitive(type);
        Destroy(p.GetComponent<Collider>());
        p.transform.SetParent(parent, false);
        p.transform.localPosition = pos;
        p.transform.localScale = scale;
        p.transform.localRotation = Quaternion.Euler(euler);
        Renderer r = p.GetComponent<Renderer>();
        r.material.color = c;
        if (glow > 0f) { r.material.EnableKeyword("_EMISSION"); r.material.SetColor("_EmissionColor", c * glow); }
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    void Update()
    {
        life -= Time.deltaTime;
        if (life <= 0f) { Destroy(gameObject); return; }
        transform.Rotate(0f, 90f * Time.deltaTime, 0f);
        if (!player) return;
        Vector3 d = player.position - transform.position;
        d.y = 0f;
        if (d.sqrMagnitude > 1.6f * 1.6f) return;
        PlayerCombat c = player.GetComponent<PlayerCombat>();
        if (!c) return;
        string text = null;
        switch (kind)
        {
            case Kind.Rounds:
                int got = c.AddAmmo(c.RoundsPerPickup);
                if (got <= 0) return;      // pouch full: leave it lying there
                text = $"+{got} ROUNDS";
                break;
            case Kind.Grenade:
                if (!c.AddGrenade(grenadeType)) return;
                text = $"+1 {PlayerCombat.GrenadeNames[grenadeType]} GRENADE";
                break;
            default:
                if (!c.AddRocket()) return;
                text = "+1 ROCKET";
                break;
        }
        DamageText.SpawnText(player.position + Vector3.up * 2.2f, text, new Color(1f, 0.85f, 0.45f), 0.04f);
        SoundFX.Play(SoundFX.Loot, transform.position, 0.5f);
        Destroy(gameObject);
    }
}


// The sculpted kit (Assets/ART/Weapons): Knife, Bazooka, FragGrenade, AmmoBox. Each file stands upright with its origin at the
// bottom: the knife's grip, the bazooka's rear end. A missing file falls back to simple shapes.
public static class KitModels
{
    public static readonly string[] Files = { "Knife", "Bazooka", "FragGrenade", "AmmoBox", "DoctorMech", "Drone" };
    public static float BazookaRoll = 180f;   // turns the tube about its own length so the grip hangs down
    public static float MechYaw = 0f;         // turns the robot's file so its head leads
    public static float DroneYaw = 0f;        // turns the drone's file so its camera leads
    static readonly Dictionary<string, GameObject> models = new Dictionary<string, GameObject>();

    public static void Register(string file, GameObject model) { if (model) models[file] = model; }
    public static bool Has(string file) => models.ContainsKey(file);

    // A copy of the model, its height (the long side) set to `height` metres, origin at the bottom.
    // wide = true: `height` is the size across instead (for flat things like the drone).
    public static GameObject Make(string file, float height, bool wide = false)
    {
        if (!models.TryGetValue(file, out GameObject prefab)) return null;
        GameObject root = new GameObject(file);
        GameObject m = Object.Instantiate(prefab, root.transform, false);
        foreach (Collider c in m.GetComponentsInChildren<Collider>()) Object.Destroy(c);
        ModelUtil.DisableAnimators(m);
        foreach (Renderer r in m.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        if (wide) ModelUtil.FitLength(m, height); else ModelUtil.FitHeight(m, height);
        Bounds b = ModelUtil.GetBounds(m);
        m.transform.position += root.transform.position - new Vector3(b.center.x, b.min.y, b.center.z);
        return root;
    }

    public static void Tint(GameObject g, Color c)
    {
        foreach (Renderer r in g.GetComponentsInChildren<Renderer>())
            foreach (Material mat in r.materials) mat.color = c;
    }
}
