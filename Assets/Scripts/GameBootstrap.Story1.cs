using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Stage 1 as a story mission (design change, Nov 28), in place of "thin out the possessed, then the guardian":
//   1. THE RIFT ENGINE. The Order keeps the first rift open with a machine standing in the streets. While it runs, it calls
//      possessed out of the rift around it. It is marked on the map. Destroy it and the city breathes: the possessed come
//      slower and fewer, and the Order's lodge at the far end of the stage unseals.
//   2. THE ORDER'S LODGE. A building at the end of the street. Inside, at the altar, waits The First Herald, the Order's man
//      for this city, half swallowed by what he serves: stronger than anything else on the stage. He drops legendary gear and
//      one weapon made only for this fight (a unique weapon for the hero's own style).
//   3. THE SAFE ZONE. His death opens a portal at the altar to the safe zone. There Ada Thorne, who ran from the Order, lies
//      under a binding seal the Order put on her. The hero breaks it; she joins, follows the hero from then on and guides the
//      missions. She gives the next one, and the portal to stage 2 opens.
// Story progress is kept in PlayerStats.story (saved), so a loaded game picks up at the right step.
public partial class GameBootstrap
{
    public const int StoryEngineDown = 1, StoryHeraldDown = 2, StoryAdaFreed = 4;
    public const string CompanionName = "Ada";

    GameObject heraldModel, adaModel, engineModel, altarModel;

    bool StoryStage => stage != null && !stage.side && stage.index == 0;
    bool StoryDone(int bit) => Stats && (Stats.story & bit) != 0;
    void StoryMark(int bit) { if (Stats) Stats.story |= bit; }

    EnemyAI riftEngine, herald;
    Building lodge;
    int lodgeLot = -1, engineMark = -1, lodgeMark = -1;
    GameObject lodgeSeal;
    Portal storyPortal;
    Companion companion;

    void LoadStoryModels()
    {
        heraldModel = LoadModel("Assets/ART/Story/Boss_Herald.fbx");
        adaModel = LoadModel("Assets/ART/Story/NPC_Ada.fbx");
        engineModel = LoadModel("Assets/ART/Story/RiftEngine.fbx");
        altarModel = LoadModel("Assets/ART/Story/OrderAltar.fbx");
        Debug.Log($"[Azazel] Story models: herald {(heraldModel ? "ok" : "-")}, Ada {(adaModel ? "ok" : "-")}, engine {(engineModel ? "ok" : "-")}, altar {(altarModel ? "ok" : "-")}.");
    }

    // ---------------- Planning: the lodge near the end of the stage ----------------

    // Runs inside PlanBuildings, before the ordinary buildings, so the lodge gets the spot by the exit.
    void PlanLodge()
    {
        lodgeLot = -1;
        if (!StoryStage || ExitPoint == Vector3.zero) return;
        Vector2 exit = new Vector2(ExitPoint.x, ExitPoint.z), start = new Vector2(StageStart.x, StageStart.z);
        Vector2 toStart = (start - exit).normalized;
        // Three rounds, each looser than the last, so a lodge always finds a place: by the exit on open ground first, then
        // farther out and onto the street, then anywhere in the far half of the stage.
        for (int t = 0; t < 4200 && lodgeLot < 0; t++)
        {
            int round = t < 1800 ? 0 : t < 3000 ? 1 : 2;
            bool small = (t % 1800) > 1000 || round == 2;
            int lw = small ? LotW : 10, ld = small ? LotD : 8;
            bool turn = Random.value < 0.5f;
            int w = turn ? ld : lw, d = turn ? lw : ld;
            // Somewhere between 16 and 46 m from the exit, on the side the hero comes from.
            Vector2 off = round == 0 ? toStart * Random.Range(16f, 46f) + Random.insideUnitCircle * 18f
                        : round == 1 ? toStart * Random.Range(16f, 75f) + Random.insideUnitCircle * 28f
                        : toStart * Random.Range(10f, 120f) + Random.insideUnitCircle * 45f;
            Vector3 c = new Vector3(exit.x + off.x, 0f, exit.y + off.y);
            int cx0 = StageGrid.C(c.x) - w / 2, cz0 = StageGrid.C(c.z) - d / 2;
            if (cx0 < 6 || cz0 < 6 || cx0 + w > StageGrid.N - 6 || cz0 + d > StageGrid.N - 6) continue;
            Vector3 lo = StageGrid.Center(cx0, cz0) - new Vector3(1f, 0f, 1f), hi = StageGrid.Center(cx0 + w - 1, cz0 + d - 1) + new Vector3(1f, 0f, 1f);
            Rect r = Rect.MinMaxRect(lo.x, lo.z, hi.x, hi.z);
            if (r.Contains(exit) || (r.center - exit).magnitude < 12f || (r.center - start).magnitude < 40f) continue;
            bool ok = true;
            for (int z = cz0 - 1; z <= cz0 + d && ok; z++)
                for (int x = cx0 - 1; x <= cx0 + w && ok; x++)
                {
                    Cell k = grid.At(StageGrid.Center(x, z));
                    ok = k == Cell.Ground || k == Cell.Ground2 || k == Cell.Dirt || k == Cell.Walk || ((round > 0 || t > 1200) && k == Cell.Road);
                }
            if (!ok) continue;
            Physics.SyncTransforms();
            Collider[] hits = Physics.OverlapBox(new Vector3(r.center.x, 2f, r.center.y), new Vector3(r.width * 0.5f + 1f, 1.8f, r.height * 0.5f + 1f), Quaternion.identity, ~(1 << StageGrid.BoundaryLayer));
            var clear = new HashSet<GameObject>();
            bool big = false;
            foreach (Collider hc in hits)
            {
                Transform top = hc.transform;
                while (top.parent && top.parent != world) top = top.parent;
                if (top.parent != world || hc.bounds.size.x > (round == 2 ? 8f : 6f) || hc.bounds.size.z > (round == 2 ? 8f : 6f)) { big = true; break; }
                clear.Add(top.gameObject);
            }
            if (big) continue;
            foreach (GameObject g in clear) { g.SetActive(false); Destroy(g); }
            Vector2 mid = r.center, ts = start - mid;
            // The door goes on the side that faces the start if the ground in front of it is open for 8 m; otherwise on
            // whichever other side is open. A lodge whose every side is up against something is no good.
            Vector2Int want = Mathf.Abs(ts.x) > Mathf.Abs(ts.y) ? new Vector2Int(ts.x > 0 ? 1 : -1, 0) : new Vector2Int(0, ts.y > 0 ? 1 : -1);
            Vector2Int[] sides = { want, new Vector2Int(want.y, want.x), new Vector2Int(-want.y, -want.x), -want };
            Vector2Int door = Vector2Int.zero;
            foreach (Vector2Int sd in sides)
                if (OpenInFront(r, sd)) { door = sd; break; }
            if (door == Vector2Int.zero) continue;
            grid.Rect(lo.x, lo.z, hi.x, hi.z, Cell.Wall);
            grid.Rect(lo.x + 2f, lo.z + 2f, hi.x - 2f, hi.z - 2f, Cell.Wood);
            Vector2 dm = mid + new Vector2(door.x * r.width * 0.5f, door.y * r.height * 0.5f);
            if (door.x != 0) grid.Rect(dm.x - 1.1f, dm.y - 2f, dm.x + 1.1f, dm.y + 2f, Cell.Wood);
            else grid.Rect(dm.x - 2f, dm.y - 1.1f, dm.x + 2f, dm.y + 1.1f, Cell.Wood);
            lodgeLot = buildingLots.Count;
            buildingLots.Add(r);
            buildingDoors.Add(door);
        }
        if (lodgeLot < 0) Debug.LogWarning("[Azazel] No room for the Order's lodge on this stage.");
    }

    bool OpenInFront(Rect r, Vector2Int d)
    {
        Vector2 edge = r.center + new Vector2(d.x * r.width * 0.5f, d.y * r.height * 0.5f);
        Vector2 across = new Vector2(-d.y, d.x);
        for (float out_ = 1f; out_ <= 8f; out_ += 1.5f)
            for (float a = -2f; a <= 2f; a += 2f)
            {
                Vector2 q = edge + new Vector2(d.x, d.y) * out_ + across * a;
                if (!StageGrid.CanWalk(grid.At(new Vector3(q.x, 0f, q.y)))) return false;
            }
        Physics.SyncTransforms();
        Vector2 box = edge + new Vector2(d.x, d.y) * 4.5f;
        Vector3 half = d.x != 0 ? new Vector3(3.5f, 1.2f, 2.2f) : new Vector3(2.2f, 1.2f, 3.5f);
        foreach (Collider hc in Physics.OverlapBox(new Vector3(box.x, 1.6f, box.y), half, Quaternion.identity, ~(1 << StageGrid.BoundaryLayer), QueryTriggerInteraction.Ignore))
            if (hc.bounds.size.x > 3f || hc.bounds.size.z > 3f) return false;
        return true;
    }

    // ---------------- Setting the stage up ----------------

    void SetUpStory()
    {
        riftEngine = null; herald = null; lodge = null; lodgeSeal = null; storyPortal = null; lodgeBeacon = null;
        engineMark = lodgeMark = -1;
        if (!StoryStage) return;
        lodge = lodgeLot >= 0 && lodgeLot < Buildings.Count ? Buildings[lodgeLot] : null;
        if (lodge) DressLodge(lodge);

        // The ordinary exit portal moves into the lodge: it opens at the altar when the Herald falls.
        if (exitPortal && lodge)
        {
            exitPortal.gameObject.SetActive(false);
            Destroy(exitPortal.gameObject);
            exitPortal = Portal.Create(world, GroundHeight.At(LodgeBack(lodge, 1.6f), 0f), new Color(0.75f, 0.45f, 1f), "TO THE SAFE ZONE", false, OnExitStage, 1.1f);
        }

        if (!StoryDone(StoryEngineDown)) SpawnEngine();
        else { UnsealLodge(false); if (!StoryDone(StoryHeraldDown) && lodge) SpawnLodgeBeacon(new Vector3(lodge.lot.center.x, 0f, lodge.lot.center.y)); }
        if (StoryDone(StoryHeraldDown)) { if (exitPortal) OpenStoryPortal(); }
        else if (lodge) SpawnHerald();
        else SpawnHeraldOutside();
        // The old exit portal is gone and the lodge is dressed: the walking plan is drawn again so the ground where the
        // portal stood, and the lodge, are on it.
        StartCoroutine(RebakeNavNextFrame());
    }

    // One frame later, once the colliders Unity was told to remove (on decorative pieces and bodies) are really gone.
    IEnumerator RebakeNavNextFrame()
    {
        StageGrid g = grid;
        yield return null;
        if (g != null && g == grid) g.BakeNav(StageStart);
    }

    // No lodge could be built on this stage: the Herald waits in the open by the exit instead, with his two acolytes,
    // and the exit stays shut until he falls. Rare, but the stage can always be finished.
    // The red bar at the top of the screen: the Rift Engine while the hero is near it, then the Herald once he is awake.
    EnemyAI StoryTarget
    {
        get
        {
            if (!StoryStage || !player || InTown) return null;
            if (riftEngine && !riftEngine.IsDead && (riftEngine.transform.position - player.transform.position).sqrMagnitude < 50f * 50f) return riftEngine;
            if (herald && !herald.IsDead && !herald.dormant) return herald;
            return null;
        }
    }

    void SpawnHeraldOutside()
    {
        Vector3 toStart = StageStart - ExitPoint; toStart.y = 0f;
        Vector3 at = SafePoint(ExitPoint + toStart.normalized * 9f);
        herald = spawner.SpawnGuardian(GroundHeight.At(at, 1f), "The First Herald", stage.guardianHealth * 1.6f, 1.35f, heraldModel);
        herald.damage *= 1.25f;
        herald.dormant = true;
        herald.wakeRadius = 18f;
        herald.transform.rotation = Quaternion.LookRotation(toStart.normalized);
        herald.GetComponent<Health>().OnDeath += _ => OnHeraldDown(herald ? herald.transform.position : at);
        BossAI boss = herald.gameObject.AddComponent<BossAI>();
        boss.target = player.transform;
        boss.actBoss = true;
        EnemySpawner sp = spawner;
        boss.spawnMinion = pos => sp ? sp.SpawnKind(pos, EnemyKind.Possessed, false, true) : null;
        for (int k = -1; k <= 1; k += 2)
        {
            EnemyAI a = spawner.SpawnKind(GroundHeight.At(at + Vector3.Cross(Vector3.up, toStart.normalized) * k * 2.6f, 1f), EnemyKind.Possessed, false, true);
            if (a) { a.dormant = true; a.wakeRadius = 18f; }
        }
        lodgeMark = map.Mark(at, new Color(0.95f, 0.3f, 0.45f));
        StartCoroutine(HeraldIntroWhenAwake(herald));
    }

    IEnumerator HeraldIntroWhenAwake(EnemyAI h)
    {
        while (h && h.dormant) yield return new WaitForSeconds(0.25f);
        if (!h || h.IsDead) yield break;
        ui.ShowBanner("THE FIRST HERALD", "THE ORDER'S VOICE IN THIS CITY");
        ui.Say("herald_intro", "The First Herald", "You walk into the house of the blameless. Kneel, and you will never be blamed again.", new Color(0.8f, 0.6f, 1f));
    }

    // After a death clears the streets: whatever of the mission still stands comes back, at full strength.
    // Runs a frame later: the clearing that comes with a death only really removes the old engine and Herald at the end of
    // the frame, and until then they still look alive (that is how the engine went missing after a death).
    void RestoreStory() => StartCoroutine(RestoreStoryNextFrame());

    IEnumerator RestoreStoryNextFrame()
    {
        yield return null;
        RestoreStoryNow();
    }

    void RestoreStoryNow()
    {
        if (!StoryStage || !player) return;
        if (!StoryDone(StoryEngineDown) && !riftEngine)
        {
            if (engineMark >= 0) map.Unmark(engineMark);
            engineMark = -1;
            SpawnEngine();
        }
        if (!StoryDone(StoryHeraldDown) && !herald) { if (lodge) SpawnHerald(); else SpawnHeraldOutside(); }
    }

    Vector3 LodgeBack(Building b, float inset)
    {
        Rect r = b.lot;
        Vector2 back = r.center - new Vector2(b.door.x, b.door.y) * (Mathf.Min(r.width, r.height) * 0.5f - inset);
        return new Vector3(back.x, 0f, back.y);
    }

    // The machine, somewhere about halfway along the road from the start to the end, on open ground.
    void SpawnEngine()
    {
        Vector2 s = new Vector2(StageStart.x, StageStart.z), x = new Vector2(ExitPoint.x, ExitPoint.z);
        float span = Mathf.Max(30f, (x - s).magnitude);
        Vector3 best = Vector3.zero;
        float bestScore = float.MaxValue;
        for (int t = 0; t < 400; t++)
        {
            Vector3 p = grid.RandomOpen();
            Vector2 q = new Vector2(p.x, p.z);
            if ((q - s).magnitude < 30f || (lodge && lodge.lot.Contains(q))) continue;
            bool room = true;
            for (int k = 0; k < 8 && room; k++)
                room = grid.Walkable(p + Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward * 3.5f);
            if (!room) continue;
            float along = (q - s).magnitude / span;
            float score = Mathf.Abs(along - 0.5f) + Mathf.Abs((q - x).magnitude / span - 0.5f) + Random.value * 0.08f;
            if (score < bestScore) { bestScore = score; best = p; }
        }
        if (best == Vector3.zero) best = grid.RandomOpen();
        riftEngine = RiftEngine.Create(GroundHeight.At(best, 0f), engineModel, player.transform, Stats, spawner, stage.guardianHealth);
        riftEngine.GetComponent<Health>().OnDeath += _ => OnEngineDown(riftEngine ? riftEngine.transform.position : best);
        engineMark = map.Mark(best, new Color(0.75f, 0.3f, 1f));
        // A guard of the Order's people round it, still until the hero comes close.
        for (int i = 0; i < 4; i++)
        {
            Vector3 p = best + Quaternion.Euler(0f, i * 90f + 45f, 0f) * Vector3.forward * 5f;
            if (!grid.Walkable(p)) continue;
            EnemyAI g = spawner.SpawnKind(GroundHeight.At(p, 1f), i == 0 ? EnemyKind.Possessed : i == 2 ? EnemyKind.Spitter : EnemyKind.Howler, i == 0, true);
            if (!g) continue;
            g.dormant = true;
            g.wakeRadius = 14f;
        }
    }

    void OnEngineDown(Vector3 at)
    {
        if (!Stats || StoryDone(StoryEngineDown)) return;
        StoryMark(StoryEngineDown);
        RiftEngine.Blast(at);
        if (engineMark >= 0) map.Unmark(engineMark);
        engineMark = -1;
        // The city breathes: every possessed close by reels, and from now on they come slower and fewer.
        foreach (EnemyAI e in EnemyAI.All.ToArray())
            if (e && !e.IsDead && !e.boss && (e.transform.position - at).sqrMagnitude < 30f * 30f) e.Stun(3f);
        EnemySpawner.TuneInterval *= 1.8f;
        EnemySpawner.TuneMaxAlive = Mathf.Max(3, Mathf.RoundToInt(EnemySpawner.TuneMaxAlive * 0.6f));
        if (spawner) spawner.cultShare *= 0.5f;
        DifficultyTier tier = Difficulty.Tier;
        int style = (int)Stats.hero.style;
        LootDrop.Spawn(ItemGenerator.Generate(style, Stats.level + 1, 0.9f, null, Rarity.Rare), at + Vector3.right * 1.5f);
        for (int i = 0; i < 4; i++) GoldDrop.Spawn(Mathf.RoundToInt((25 + 6 * Stats.level) * (1f + tier.rewardBonus)), at);
        HealthOrb.Spawn(at);
        DropAmmo(at, 1f, 0.6f, 0.4f);
        float xp = 220f * (1f + tier.rewardBonus) * (1f + 0.1f * Stats.level);
        Stats.AddXp(xp);
        DamageText.SpawnText(at + Vector3.up * 2f, $"+{Mathf.RoundToInt(xp)} XP", new Color(0.75f, 0.55f, 1f), 0.06f);
        StartCoroutine(EngineDownMoment(at));
    }

    // The moment the machine falls: time slows, the view flies to the lodge, the seal on its door bursts, a pillar of violet
    // light goes up over it (seen from anywhere on the stage until the Herald dies), and the Herald answers from inside.
    // The streets hold still meanwhile (every possessed near the hero is stunned and the hero can't be hurt).
    IEnumerator EngineDownMoment(Vector3 at)
    {
        Health hh = PlayerHealth;
        float keepMult = hh ? hh.damageTakenMultiplier : 1f;
        if (hh) hh.damageTakenMultiplier = 0f;
        foreach (EnemyAI e in EnemyAI.All.ToArray())
            if (e && !e.IsDead && e != herald && (e.transform.position - player.transform.position).sqrMagnitude < 70f * 70f) e.Stun(7f);
        if (Controller) { Controller.Stop(); Controller.lockedUntil = Time.time + 5.5f; }

        Time.timeScale = 0.3f;
        CombatFx.Kick(0.7f);
        yield return new WaitForSecondsRealtime(1.1f);
        if (Mathf.Approximately(Time.timeScale, 0.3f)) Time.timeScale = 1f;
        ui.ShowBanner("THE RIFT ENGINE IS DESTROYED", lodge ? "THE SEAL ON THE ORDER'S LODGE IS BROKEN" : "THE FIRST HERALD COMES FOR YOU");

        Vector3 focusAt = lodge ? new Vector3(lodge.lot.center.x, 0f, lodge.lot.center.y) + new Vector3(lodge.door.x, 0f, lodge.door.y) * (Mathf.Abs(lodge.door.x) > 0 ? lodge.lot.width : lodge.lot.height) * 0.5f
                                : herald ? herald.transform.position : at;
        focusAt.y = GroundHeight.Y(focusAt);
        Transform keep = iso ? iso.target : null;
        float keepZoom = iso ? iso.zoom : 1f;
        if (iso) iso.zoom = 1.4f;        // pulled back, so the whole lodge and the light over it are in the picture
        GameObject focus = new GameObject("Story Focus");
        focus.transform.position = player.transform.position;
        if (iso) iso.target = focus.transform;
        // The view glides over the rooftops to the lodge door.
        Vector3 from = focus.transform.position;
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 1.3f)
        {
            focus.transform.position = Vector3.Lerp(from, focusAt, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
        focus.transform.position = focusAt;
        UnsealLodge(true);
        CombatFx.Explosion(focusAt + Vector3.up * 1.5f, 3.5f, new Color(0.75f, 0.35f, 1f));
        CombatFx.Kick(0.5f);
        SpawnLodgeBeacon(lodge ? new Vector3(lodge.lot.center.x, 0f, lodge.lot.center.y) : focusAt);
        ui.Say("herald_door", "The First Herald", "You broke my engine, little sinner? Then the door is open. Come in, and be forgiven.", new Color(0.8f, 0.6f, 1f));
        yield return new WaitForSecondsRealtime(3f);
        // And back to the hero.
        from = focus.transform.position;
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.9f)
        {
            if (keep) focus.transform.position = Vector3.Lerp(from, keep.position, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
        if (iso) { iso.target = keep ? keep : player.transform; iso.zoom = keepZoom; }
        Destroy(focus);
        if (hh) hh.damageTakenMultiplier = keepMult;
        if (Controller) Controller.lockedUntil = 0f;
        ui.Say("hero_door", Stats.hero.name, lodge ? "The way into their lodge is open. Follow the light." : "The machine is dead. Now the one who built it.", Color.white);
        ui.Toast(lodge ? "NEW OBJECTIVE: ENTER THE ORDER'S LODGE (FOLLOW THE VIOLET LIGHT)" : "NEW OBJECTIVE: DEFEAT THE FIRST HERALD", new Color(0.8f, 0.55f, 1f));
        UpdateObjective();
    }

    GameObject lodgeBeacon;

    // A tall shaft of violet light over the lodge: the way to go, seen from the far end of the stage.
    void SpawnLodgeBeacon(Vector3 at)
    {
        if (lodgeBeacon) Destroy(lodgeBeacon);
        lodgeBeacon = new GameObject("Lodge Beacon");
        lodgeBeacon.transform.SetParent(world, true);
        at.y = GroundHeight.Y(at);
        Color v = new Color(0.65f, 0.3f, 1f);
        // Up to about the height the view looks down from, so it reads on screen as a bright column standing out of the roof.
        Props.Part(lodgeBeacon.transform, PrimitiveType.Cylinder, at + Vector3.up * 8f, new Vector3(1.8f, 8f, 1.8f), new Color(0.85f, 0.6f, 1f), false, 4f);
        Props.PointLight(lodgeBeacon.transform, at + Vector3.up * 8f, v, 3f, 22f);
        lodgeBeacon.AddComponent<SealPulse>();
    }

    // ---------------- The lodge ----------------

    void DressLodge(Building b)
    {
        Transform t = b.transform;
        Rect r = b.lot;
        Vector3 c = new Vector3(r.center.x, GroundHeight.Y(new Vector3(r.center.x, 0f, r.center.y)), r.center.y);
        Vector3 outward = new Vector3(b.door.x, 0f, b.door.y), across = Vector3.Cross(Vector3.up, outward);
        Vector3 back = LodgeBack(b, 2.4f);
        back.y = c.y;
        // The altar at the back, facing the door.
        if (altarModel)
        {
            GameObject a = ModelUtil.Spawn(altarModel, "Altar", t);
            a.transform.position = back;
            a.transform.rotation = Quaternion.LookRotation(-outward) * Quaternion.Euler(0f, 180f, 0f);
            ModelUtil.FitHeight(a, 2.9f);
            ModelUtil.PlaceOnGround(a, back, back.y);
            GlowMaterials(a);
        }
        else Props.Part(t, PrimitiveType.Cube, back + Vector3.up * 0.6f, new Vector3(2.6f, 1.2f, 1.2f), new Color(0.3f, 0.29f, 0.31f), true);
        // Long red banners of the Order down the side walls, a violet glow, a ritual circle on the floor.
        float half = (b.door.x != 0 ? r.height : r.width) * 0.5f - 2.15f;
        for (int k = -1; k <= 1; k++)
            foreach (int side in new[] { -1, 1 })
            {
                Vector3 p = c + across * side * half + outward * (k * 3.2f) + Vector3.up * 2f;
                GameObject ban = Props.Part(t, PrimitiveType.Cube, p, Abs(across * 0.06f + outward * 1.1f + Vector3.up * 2.6f), new Color(0.42f, 0.06f, 0.07f));
                Props.Part(t, PrimitiveType.Sphere, p + Vector3.up * 0.4f - across * side * 0.05f, Vector3.one * 0.32f, new Color(0.62f, 0.45f, 0.18f), false, 0.6f);
                ban.name = "Banner";
            }
        Props.Part(t, PrimitiveType.Cylinder, c + Vector3.up * 0.03f, new Vector3(5.5f, 0.01f, 5.5f), new Color(0.3f, 0.08f, 0.45f), false, 1.2f).name = "Ritual Circle";
        Props.Part(t, PrimitiveType.Cylinder, c + Vector3.up * 0.04f, new Vector3(4.6f, 0.012f, 4.6f), new Color(0.09f, 0.08f, 0.1f)).name = "Ritual Circle Inner";
        Props.PointLight(t, back + Vector3.up * 2.4f, new Color(0.7f, 0.35f, 1f), 2.2f, 14f);
        // The sign over the door.
        foreach (TextMesh tm in t.GetComponentsInChildren<TextMesh>(true))
            if (tm.name == "Sign") { tm.text = "THE ORDER\nOF THE GATE"; tm.characterSize = 0.045f; tm.color = new Color(0.95f, 0.85f, 0.55f); }
        b.name = "Building: The Order's Lodge";
        // Sealed until the machine falls: a wall of violet light across the doorway.
        Vector3 doorMid = new Vector3(r.center.x, 0f, r.center.y) + new Vector3(b.door.x * (r.width * 0.5f - 1f), 0f, b.door.y * (r.height * 0.5f - 1f));
        doorMid.y = c.y;
        lodgeSeal = new GameObject("Lodge Seal");
        lodgeSeal.transform.SetParent(t, true);
        lodgeSeal.transform.position = doorMid + Vector3.up * 1.6f;
        lodgeSeal.transform.rotation = Quaternion.LookRotation(outward);
        lodgeSeal.layer = StageGrid.BoundaryLayer;      // stops the hero but not the walking plan: the lodge's floor stays on the plan, so the Herald can chase once it opens
        BoxCollider bc = lodgeSeal.AddComponent<BoxCollider>();
        bc.size = new Vector3(4.4f, 3.2f, 0.6f);
        GameObject sheet = Props.Part(lodgeSeal.transform, PrimitiveType.Cube, lodgeSeal.transform.position, new Vector3(4.2f, 3.1f, 0.06f), new Color(0.6f, 0.25f, 1f), false, 2.2f);
        sheet.transform.rotation = lodgeSeal.transform.rotation;
        lodgeSeal.AddComponent<SealPulse>();
    }

    static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

    static void GlowMaterials(GameObject g)
    {
        foreach (Renderer r in g.GetComponentsInChildren<Renderer>())
            foreach (Material m in r.materials)
                if (m.name.Contains("Glow"))
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", m.color * 2.5f);
                }
    }

    void UnsealLodge(bool announce)
    {
        if (lodgeSeal)
        {
            if (announce)
            {
                CombatFx.Rise(lodgeSeal.transform.position, new Color(0.7f, 0.35f, 1f), 24, 1.2f);
                SoundFX.Play(SoundFX.Zap, lodgeSeal.transform.position, 0.8f);
            }
            Destroy(lodgeSeal);
        }
        lodgeSeal = null;
        if (lodge && lodgeMark < 0 && !StoryDone(StoryHeraldDown))
            lodgeMark = map.Mark(new Vector3(lodge.lot.center.x, 0f, lodge.lot.center.y), new Color(0.95f, 0.3f, 0.45f));
    }

    void SpawnHerald()
    {
        Vector3 at = LodgeBack(lodge, 4.6f);
        float hp = stage.guardianHealth * 1.6f;
        herald = spawner.SpawnGuardian(GroundHeight.At(at, 1f), "The First Herald", hp, 1.35f, heraldModel);
        herald.damage *= 1.25f;
        herald.dormant = true;
        herald.wakeRadius = 0f;
        herald.transform.rotation = Quaternion.LookRotation(new Vector3(lodge.door.x, 0f, lodge.door.y));
        lodge.lurkers.Add(herald);
        herald.GetComponent<Health>().OnDeath += _ => OnHeraldDown(herald ? herald.transform.position : at);
        BossAI boss = herald.gameObject.AddComponent<BossAI>();
        boss.target = player.transform;
        boss.actBoss = true;
        EnemySpawner sp = spawner;
        boss.spawnMinion = pos => sp ? sp.SpawnKind(pos, EnemyKind.Possessed, false, true) : null;
        // Two acolytes kneel at the altar with him.
        for (int k = -1; k <= 1; k += 2)
        {
            Vector3 p = at + Vector3.Cross(Vector3.up, new Vector3(lodge.door.x, 0f, lodge.door.y)) * k * 2.6f;
            EnemyAI a = spawner.SpawnKind(GroundHeight.At(p, 1f), EnemyKind.Possessed, false, true);
            if (!a) continue;
            a.dormant = true;
            a.wakeRadius = 0f;
            lodge.lurkers.Add(a);
        }
        lodge.onHeroEnters = () =>
        {
            if (lodgeBeacon) Destroy(lodgeBeacon);     // the light has done its job: it would only stand in the middle of the fight
            if (herald && !herald.IsDead)
            {
                ui.ShowBanner("THE FIRST HERALD", "THE ORDER'S VOICE IN THIS CITY");
                SoundFX.Play(SoundFX.Roar, herald.transform.position);
                ui.Say("herald_intro", "The First Herald", "You walk into the house of the blameless. Kneel, and you will never be blamed again.", new Color(0.8f, 0.6f, 1f));
            }
        };
    }

    void OnHeraldDown(Vector3 pos)
    {
        if (!Stats || StoryDone(StoryHeraldDown)) return;
        StoryMark(StoryHeraldDown);
        if (lodgeBeacon) Destroy(lodgeBeacon);
        if (lodgeMark >= 0) map.Unmark(lodgeMark);
        lodgeMark = -1;
        HeroSays(2);
        DifficultyTier tier = Difficulty.Tier;
        int style = (int)Stats.hero.style;
        LootDrop.Spawn(UniqueWeapons.Herald(style, Stats.level + 2), pos + Vector3.forward);
        LootDrop.Spawn(ItemGenerator.Generate(style, Stats.level + 1, 1f, null, Rarity.Legendary), pos + Vector3.right);
        LootDrop.Spawn(ItemGenerator.Generate(style, Stats.level + 1, 1f, null, Rarity.Rare), pos + Vector3.left);
        LootDrop.Spawn(RandomWornItem(0.8f + tier.lootLuck), pos + Vector3.back);
        for (int i = 0; i < 7; i++) GoldDrop.Spawn(Mathf.RoundToInt((30 + 7 * Stats.level) * (1f + tier.rewardBonus)), pos);
        HealthOrb.Spawn(pos);
        float xp = 500f * (1f + tier.rewardBonus) * (1f + 0.1f * Stats.level);
        Stats.AddXp(xp);
        DamageText.SpawnText(pos, $"+{Mathf.RoundToInt(xp)} XP", new Color(0.75f, 0.55f, 1f), 0.06f);
        string news = Wallet.MarketEvent(true);
        if (news != null) ui.Toast(news, UIKit.Cyber);
        OpenStoryPortal();
        ui.ShowBanner("THE FIRST GATE FALTERS", "A PORTAL TO THE SAFE ZONE HAS OPENED AT THE ALTAR");
        UpdateObjective();
    }

    void OpenStoryPortal()
    {
        exitOpen = true;
        if (exitPortal) exitPortal.SetOpen(true);
        UpdateObjective();
    }

    // The portal at the altar: off to the safe zone, where Ada waits under the seal.
    bool StoryExit()
    {
        if (!StoryStage || !StoryDone(StoryHeraldDown)) return false;
        ArriveInTown();       // the altar's portal stays open: the hero can go back to the streets and come again
        ui.ShowBanner("THE SAFE ZONE", "SOMEONE IS LYING BY THE WINDOWS. SHE IS ALIVE.");
        SpawnAdaInTown();
        return true;
    }

    // ---------------- Ada ----------------
    // Freed in stage 1's safe zone, she keeps a post in the safe zone of every stage after, like the shopkeepers. Talking to
    // her briefs the stage (what guards its gate) and hands out its two side jobs; until then they don't appear. Each new
    // stage begins in its safe zone, so the hero meets her before going out.

    static readonly Vector3 AdaPost = new Vector3(9f, 0f, -5f);       // from the safe zone's centre, right of where the hero arrives
    bool AdaHandsOutJobs => StoryDone(StoryAdaFreed);
    bool AdaBriefed(int index) => Stats && index >= 0 && index < 31 && (Stats.adaBrief & (1 << index)) != 0;
    bool AdaHasNews => stage != null && !AdaBriefed(stage.index);
    bool adaTalking;

    void SpawnAdaInTown()
    {
        if (!town || !player) return;
        if (companion && companion.transform.parent == town) { if (companion.Freed) companion.HasNews = AdaHasNews; return; }
        if (companion) Destroy(companion.gameObject);
        companion = null;
        if (StoryDone(StoryAdaFreed))
        {
            companion = Companion.Create(adaModel, TownOrigin + AdaPost, player.transform, town);
            companion.transform.rotation = Quaternion.LookRotation(new Vector3(-1f, 0f, -0.35f));
            companion.Free(false);
            companion.HasNews = AdaHasNews;
            return;
        }
        if (!StoryStage || !StoryDone(StoryHeraldDown)) return;
        companion = Companion.Create(adaModel, TownOrigin + AdaPost, player.transform, town);
        companion.transform.rotation = Quaternion.LookRotation(new Vector3(-1f, 0f, -0.35f));
        companion.Bind(() =>
        {
            StoryMark(StoryAdaFreed);
            Stats.adaBrief |= 1;          // stage 1's jobs were handed out on the street already
            StartCoroutine(AdaJoins());
        });
        UpdateObjective();
    }

    IEnumerator AdaJoins()
    {
        Color c = Companion.LineColor;
        adaTalking = true;
        ui.ShowBanner("ADA THORNE JOINS THE FIGHT", "SHE RAN FROM THE ORDER. NOW SHE WILL SHOW YOU HOW TO HURT IT.");
        yield return new WaitForSeconds(1.5f);
        ui.Say("ada_free_1", CompanionName, "That seal was the Herald's. You killed him, didn't you? Then you've already done more than anyone.", c);
        yield return new WaitForSeconds(5.5f);
        ui.Say("ada_free_2", CompanionName, "I'm Ada. Eight years in the Order of the Gate. I know where they meet, and I know who built their gates.", c);
        yield return new WaitForSeconds(6f);
        ui.Say("ada_free_3", CompanionName, "I'll be waiting in every safe zone with what I know. Come to me before each gate, and I'll tell you how to break it.", c);
        yield return new WaitForSeconds(6f);
        adaTalking = false;
        OpenNextStagePortal();
    }

    void OpenNextStagePortal()
    {
        if (!town || storyPortal) return;
        storyPortal = Portal.Create(town, TownOrigin + new Vector3(-13f, 0f, -6f), new Color(1f, 0.55f, 0.25f), "STAGE 2:\nDOWNTOWN UNDERPASS", true, () =>
        {
            Stats.unlockedStage = Mathf.Max(Stats.unlockedStage, 1);
            LoadStage(1, true);
        });
        CombatFx.Rise(storyPortal.transform.position, new Color(1f, 0.6f, 0.3f), 20, 1f);
        ui.Toast("Ada: \"The way to the next gate is open. I'll meet you on the other side.\"", Companion.LineColor);
        UpdateObjective();
    }

    // At the end of every stage load: in a safe zone, Ada at her post; on the streets she is not there.
    void PlaceCompanion()
    {
        if (InTown) SpawnAdaInTown();
        if (InTown && StoryStage && StoryDone(StoryAdaFreed) && !storyPortal) OpenNextStagePortal();
        if (InTown && companion && companion.Freed && AdaHasNews) StartCoroutine(AdaCallsOver());
    }

    IEnumerator AdaCallsOver()
    {
        yield return new WaitForSeconds(3f);
        if (!InTown || !companion || !AdaHasNews || adaTalking) yield break;
        ui.Say("ada_call", CompanionName, "Over here. Before you go out, you need to hear this.", Companion.LineColor);
    }

    // What she knows about each stage's gate (stage index -> briefing).
    static readonly string[][] AdaStageLines =
    {
        new[] { "The Herald's people will be watching. Keep moving." },
        new[] { "Commuters go down those stairs and don't come back up. The Order feeds them to the crack under the old platform.",
                "Break the three offering altars. Then the Tunnel Mother has to come out and eat." },
        new[] { "That tower was never meant to be finished. It's a frame for the first gate, and three cranes hold it open like a jaw.",
                "Cut their anchors. And if a man in a grey coat talks to the Doctor, don't let him finish." },
        new[] { "Every second house here has a candle in the window. That's a sleeper home: a family waiting to be woken.",
                "Put out the candles. The Neighbor hosts the HOA meeting at the last house. He'll come to complain." },
        new[] { "Someone in this mall sells to both sides. I don't know who yet.",
                "The Order keeps a chapel in the stockroom. Three managers carry the keys. Take them and open the back room." },
        new[] { "This is where the gates get fed. They pump crude straight into the rift.",
                "Blow the three pump stations, and whatever lives in the tanks will come up for air." },
        new[] { "Elm Falls doesn't hide anymore. Checkpoints at every crossing, and the Sheriff wears the ring.",
                "Break the roadblocks. He'll come out to make an example of you." },
        new[] { "The fields are plowed into letters: a line of the oath, written big enough for something underground to read.",
                "Burn the four circles. The Harvester will come to fix his handwriting." },
        new[] { "They're using the storm. The mill grinds rift ash and the wind carries it a hundred miles.",
                "Jam the three mill heads. And find their map. They've drawn the line west, and I need to see it." },
        new[] { "Hear that? A sermon on every speaker in the swamp. Listen too long and you walk into the water.",
                "Cut the speakers. She'll be waiting by the river." },
        new[] { "The Order ships recruits upriver at night, locked in the holds, singing so they won't scream.",
                "Open the holds before she sails. The Captain never leaves his deck." },
        new[] { "This is where I was baptized. The oath water comes up through the chapel floor.",
                "Break the fonts. When the Preacher says Shemihazah, don't flinch. It's only a name. It used to scare me too." },
        new[] { "They emptied an army depot. Three trucks, rifles for every possessed in Nevada.",
                "Stop the trucks. And if someone is standing by the road with his thumb out, don't stop for him." },
        new[] { "The Order wants the dam open, and you under it.",
                "Lock down the three control rooms on the crest. What's in the spillway has waited a long time for the water." },
        new[] { "Area Zero sits on Dudael, the hole where Raphael bound him. The Order is breaking in for the oldest evidence in the case.",
                "Raise the sealing pylons before they get in. And remember: whatever Subject One is now, he was a man once." },
        new[] { "The Vintner bottles the oath. One sip and you'll never be blamed again.",
                "Smash the blessing vats before the shipment rolls down to the valley." },
        new[] { "The Producer is airing the case: Azazel's appeal, on every screen in the country, between the commercials.",
                "Three relay dishes. Take them down and the broadcast dies." },
        new[] { "This is the first gate the Doctor ever built. The Advocate is waiting at the door.",
                "He'll offer you everything. He offered me the same. Say no, and close the last page." },
        new[] { "The casino is the Order's wallet. Every chip on that floor pays for a gate.",
                "Break the counting rooms. Their RiftCoin is yours now. Spend it on something they'd hate." },
    };

    void OnAdaTalk(Companion c)
    {
        if (c != companion || !c.Freed || adaTalking || !InTown) return;
        ui.Guide("ada", "ADA THORNE", "Ada ran from the Order of the Gate and knows how it works. She waits in the safe zone of every stage.",
            "A \"!\" over her head means she has news. Talk to her before you go out: she tells you what the stage's gate is and how to break it. That is your mission (1, 2, 3 on the map).",
            "She also hands out the stage's two side jobs (S1 and S2 on the map). They only appear once she has told you about them.");
        StartCoroutine(AdaTalk());
    }

    IEnumerator AdaTalk()
    {
        adaTalking = true;
        Color c = Companion.LineColor;
        int index = stage.index;
        if (!AdaBriefed(index))
        {
            Stats.adaBrief |= 1 << index;
            if (companion) companion.HasNews = false;
            string[] brief = index < AdaStageLines.Length ? AdaStageLines[index] : new[] { "Another gate. Another page of his appeal. Let's tear it out." };
            for (int k = 0; k < brief.Length; k++)
            {
                ui.Say($"ada_stage_{index}_{k + 1}", CompanionName, brief[k], c);
                yield return new WaitForSeconds(Mathf.Clamp(brief[k].Length * 0.06f, 3.5f, 7.5f));
            }
            SetUpQuests();
            if (quests.Count > 0)
            {
                string jobs = quests.Count > 1 ? $"First, {quests[0].title.ToLower()}. Then {quests[1].title.ToLower()}." : $"{quests[0].title.ToLower()}.";
                ui.Say("ada_jobs", CompanionName, "Two more things while you're out there. " + jobs + " They're on your map.", c);
                yield return new WaitForSeconds(6.5f);
            }
            ui.Say("ada_go", CompanionName, "Close this gate and come back to me. Every gate we shut puts Azazel a step further from the throne.", c);
            yield return new WaitForSeconds(5f);
            Stats.Changed();
        }
        else
        {
            int done = 0;
            foreach (Quest q in quests) if (q.done) done++;
            string line = quests.Count == 0 ? "Nothing new. The gate is waiting."
                        : done == quests.Count ? "Both jobs done. The Order felt that. Now the gate."
                        : quests.Count - done == 1 ? "One job is still out there. It's on your map."
                        : "The jobs are still out there. They're on your map.";
            ui.Say("ada_status", CompanionName, line, c);
            yield return new WaitForSeconds(3.5f);
        }
        adaTalking = false;
        UpdateObjective();
    }

    string AdaObjective()
    {
        if (!StoryDone(StoryAdaFreed) || !companion || !companion.Freed || !AdaHasNews) return null;
        return "Ada has orders for this stage: click her to talk (she hands out the side jobs). Then take the blue portal to the streets.";
    }

    // ---------------- Objective text ----------------

    string StoryObjective()
    {
        if (!StoryStage) return null;
        if (InTown)
        {
            if (StoryDone(StoryHeraldDown) && !StoryDone(StoryAdaFreed)) return "Someone is lying by the windows under a seal of the Order. Go to her and break it (stand close).";
            if (StoryDone(StoryAdaFreed)) return "Ada has the way to the next gate: take the orange portal to stage 2.";
            return null;
        }
        if (!StoryDone(StoryEngineDown)) return "Find the Order's Rift Engine (marked on your map, M) and destroy it.";
        if (!StoryDone(StoryHeraldDown)) return lodge ? "The lodge is open: go in and defeat The First Herald." : "Find The First Herald by the rift and defeat him.";
        return lodge ? "The portal at the altar leads to the safe zone." : "The rift is open: step through it to the safe zone.";
    }
}

// The violet wall across a sealed doorway: breathes.
public class SealPulse : MonoBehaviour
{
    Renderer[] rs;
    void Start() => rs = GetComponentsInChildren<Renderer>();
    void Update()
    {
        float k = 1.6f + 0.9f * Mathf.Sin(Time.time * 3f);
        foreach (Renderer r in rs) if (r) r.material.SetColor("_EmissionColor", new Color(0.6f, 0.25f, 1f) * k);
    }
}

// The weapons the First Herald drops: one for each hero's style, better than anything on the street.
public static class UniqueWeapons
{
    static readonly string[] HeraldNames = { "Gatebreaker Maul", "Herald's Requiem Assault Rifle", "Choir Coil Tesla Glove", "Widow's Vow Twin Pistols" };

    public static Item Herald(int style, int level)
    {
        style = Mathf.Clamp(style, 0, 3);
        Item it = ItemGenerator.OwnWeapon(style, level, 1.2f, Rarity.Unique);     // made for this hero
        it.name = HeraldNames[style];
        it.baseValue *= 1.3f;
        it.itemPower = Mathf.RoundToInt(it.itemPower * 1.15f);
        if (string.IsNullOrEmpty(it.power)) it.power = LegendaryPowers.Roll(style);
        return it;
    }
}
