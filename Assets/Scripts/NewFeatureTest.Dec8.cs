#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

// Development check for the December 8 changes: readable lettering, waypoints, the possessed that do not know where the
// hero is (noticing, sneak attacks), loot by click, the jump, weapons for every hero, the safe zone's people and their
// side jobs, the rewritten tutorial and controls sheet, slower subtitles. Part name: dec8.
public partial class NewFeatureTest
{
    IEnumerator Dec8Part()
    {
        PlayerPrefs.DeleteKey("guide_gunsmith");

        boot.TestStart(1, 1);       // the Veteran, stage 2: a stage with numbered objectives
        yield return Frames(5);
        if (ui) ui.SendMessage("Resume", SendMessageOptions.DontRequireReceiver);
        Time.timeScale = 1f;
        yield return new WaitForSeconds(2f);
        PlayerStats st = boot.Stats;
        Transform h = boot.PlayerTransform;
        PlayerCombat pc = boot.Combat;
        Health life = boot.PlayerHealth;

        // ---- Who knows where the hero is ----
        int unaware = 0, aware = 0;
        foreach (EnemyAI e in EnemyAI.All) if (e && !e.IsDead && !e.boss) { if (e.dormant) unaware++; else aware++; }
        Check("at the start the possessed do not know where the hero is", unaware >= 20 && aware <= 2, $"unaware {unaware} aware {aware}");
        yield return Shot("d8_hud");
        IReadOnlyList<Waypoint> ways = boot.Waypoints;
        Check("the mission's places are numbered waypoints", ways.Count >= 3 && ways[0].label == "1" && boot.NextWaypoint != null, $"{ways.Count} waypoints, next {(boot.NextWaypoint != null ? boot.NextWaypoint.label : "none")}");
        Call(ui, "SetMap", true);
        yield return Frames(4);
        yield return Shot("d8_map");
        Call(ui, "SetMap", false);
        float hp0 = life.Current;
        yield return new WaitForSeconds(7f);
        aware = 0;
        foreach (EnemyAI e in EnemyAI.All) if (e && !e.IsDead && !e.boss && !e.dormant) aware++;
        Check("standing still at the start, nobody comes for the hero", aware <= 2 && life.Current >= hp0 - 0.5f, $"aware {aware} life {life.Current:0}/{hp0:0}");

        // ---- Noticing and the sneak attack ----
        boot.TestQuiet();
        yield return new WaitForSeconds(0.3f);
        EnemySpawner sp = FindFirstObjectByType<EnemySpawner>();
        StageGrid grid = StageGrid.Active;
        Vector3 dir = h.forward;
        for (int k = 0; k < 16; k++)
        {
            Vector3 d = Quaternion.Euler(0f, k * 22.5f, 0f) * Vector3.forward;
            if (grid == null || (grid.Nav(h.position + d * 9f) && grid.LineClear(h.position, h.position + d * 9f))) { dir = d; break; }
        }
        EnemyAI back = sp.SpawnDormant(GroundHeight.At(h.position + dir * 6f, 1f), false);
        back.wakeRadius = 12f;
        back.ownThing = EnemyAI.OwnThing.Stand;
        back.transform.rotation = Quaternion.LookRotation(dir);          // its back to the hero
        back.GetComponent<Health>().SetMax(100000f);
        yield return new WaitForSeconds(2.5f);
        Check("one with its back to the hero does not notice him at 6 m", back && back.dormant, $"notice {back.Notice:0.00}");
        yield return Shot("d8_unaware");
        int sneaks = PlayerCombat.SneakAttacks;
        pc.aimTarget = back;
        pc.aimPoint = back.transform.position;
        pc.readyAt[0] = 0f;
        bool used = pc.UseSkill(0);
        yield return new WaitForSeconds(0.8f);
        Check("a hit on one that has not seen him is a sneak attack, and wakes it", used && PlayerCombat.SneakAttacks > sneaks && back && !back.dormant, $"used {used} sneaks {PlayerCombat.SneakAttacks - sneaks} dormant {(back ? back.dormant : false)}");
        if (back) Destroy(back.gameObject);
        yield return null;

        EnemyAI front = sp.SpawnDormant(GroundHeight.At(h.position + dir * 8f, 1f), false);
        front.wakeRadius = 12f;
        front.ownThing = EnemyAI.OwnThing.Stand;
        front.speed = 0f;
        front.transform.rotation = Quaternion.LookRotation(-dir);        // looking at the hero
        front.GetComponent<Health>().SetMax(100000f);
        EnemyAI mate = sp.SpawnDormant(GroundHeight.At(h.position + dir * 11f + Vector3.Cross(Vector3.up, dir) * 2f, 1f), false);
        mate.wakeRadius = 12f;
        mate.speed = 0f;
        mate.transform.rotation = Quaternion.LookRotation(dir);          // looking away: it only hears the other one
        yield return new WaitForSeconds(3.5f);
        Check("one facing the hero notices him at 8 m, and the one beside it hears", front && !front.dormant && mate && !mate.dormant, $"front dormant {(front ? front.dormant : false)} mate dormant {(mate ? mate.dormant : false)}");
        if (front) Destroy(front.gameObject);
        if (mate) Destroy(mate.gameObject);
        yield return null;

        // A wanderer: it ambles about on its own.
        EnemyAI walker = sp.SpawnDormant(GroundHeight.At(h.position + dir * 7f, 1f), false);      // on the open stretch found above
        walker.wakeRadius = 0.01f;
        walker.ownThing = EnemyAI.OwnThing.Patrol;
        walker.roamRadius = 10f;
        Vector3 w0 = walker.transform.position;
        yield return new WaitForSeconds(8f);
        float walked = walker ? Vector3.Distance(walker.transform.position, w0) : -1f;
        Check("one on patrol walks its beat without knowing about the hero", walker && walker.dormant && walked > 1f, $"moved {walked:0.0} m");
        if (walker) Destroy(walker.gameObject);

        // ---- Loot is clicked, not walked over ----
        int bag = st.inventory.Count;
        LootDrop.Spawn(ItemGenerator.Generate(1, 3, 0f, ItemSlot.Ring, Rarity.Rare), h.position + Vector3.right * 0.6f);
        yield return new WaitForSeconds(1.5f);
        Check("loot is not taken by standing next to it", st.inventory.Count == bag, $"{bag} -> {st.inventory.Count}");
        LootDrop drop = LootDrop.All.Count > 0 ? LootDrop.All[LootDrop.All.Count - 1] : null;
        LootDrop.SetHovered(drop);
        yield return Frames(3);
        yield return Shot("d8_loot");
        bool took = drop && drop.Take();
        yield return null;
        Check("a click takes it", took && st.inventory.Count == bag + 1, $"took {took} bag {st.inventory.Count}");

        // ---- The jump ----
        float y0 = h.position.y;
        PlayerController.TestJump = true;
        yield return new WaitForSeconds(0.28f);
        float y1 = h.position.y;
        yield return new WaitForSeconds(1.1f);
        Check("space jumps, and the hero lands again", y1 > y0 + 0.4f && Mathf.Abs(h.position.y - y0) < 0.25f, $"{y0:0.00} -> {y1:0.00} -> {h.position.y:0.00}");

        // ---- Weapons belong to everyone ----
        int others = 0;
        Item foreign = null;
        for (int i = 0; i < 200; i++)
        {
            Item w = ItemGenerator.Generate(1, 5, 0f, ItemSlot.Weapon);
            if (w.heroStyle != 1) { others++; foreign = w; }
        }
        Check("about half the weapons found are another hero's kind", others > 60 && others < 140, $"{others} of 200");
        Item own = st.equipped[(int)ItemSlot.Weapon];
        Check("a test hero starts with a weapon of his own kind", own != null && own.FitsHero(st.hero), own != null ? own.name : "none");
        float dmgOwn = st.WeaponDamage;
        if (foreign != null)
        {
            foreign.baseValue = own != null ? own.baseValue : 24f;
            st.inventory.Add(foreign);
            bool worn = st.Equip(foreign);
            Check("the hero can use another hero's weapon, badly", worn && !st.WeaponFits && st.WeaponDamage < dmgOwn * 0.7f && st.equipNote != null, $"fits {st.WeaponFits} dmg {dmgOwn:0} -> {st.WeaponDamage:0}");
            ui.OpenInventory();
            yield return Frames(3);
            typeof(GameUI).GetField("selected", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(ui, foreign);
            Call(ui, "BuildInventory");
            yield return Frames(3);
            yield return Shot("d8_inventory");
            ui.CloseInventory();
            if (own != null) st.Equip(own);
        }
        Check("the starting weapon is always the hero's own kind", ItemGenerator.Starter(2).heroStyle == 2 && ItemGenerator.OwnWeapon(3, 4, 0f, Rarity.Rare).heroStyle == 3, "");

        // ---- The safe zone: people, free healing, potions for money, side jobs ----
        typeof(GameBootstrap).GetMethod("ArriveInTown", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(boot, null);
        yield return new WaitForSeconds(1.2f);
        Vendor healer = null, gunsmith = null, outfitter = null;
        foreach (Vendor v in Vendor.All) { if (v.kind == VendorKind.Healer) healer = v; else if (v.kind == VendorKind.Gunsmith) gunsmith = v; else outfitter = v; }
        Check("the three shopkeepers are there, each with a job to offer", healer && gunsmith && outfitter && boot.JobOf(VendorKind.Healer) != null && boot.JobOf(VendorKind.Gunsmith).state == NpcJob.Offered, "");
        yield return Shot("d8_town");
        // Up close: the marks over their heads, and one of them lit as when the mouse is on it.
        boot.Controller.Teleport(gunsmith.transform.position + gunsmith.transform.forward * 5f + Vector3.up);
        yield return new WaitForSeconds(1.5f);
        MethodInfo lit = typeof(Interactable).GetMethod("SetLit", BindingFlags.Instance | BindingFlags.NonPublic);
        lit.Invoke(gunsmith.Interact, new object[] { true });
        yield return Frames(3);
        yield return Shot("d8_vendors");
        lit.Invoke(gunsmith.Interact, new object[] { false });
        life.TakeDamage(life.maxHealth * 0.5f);
        st.potions = 1;
        st.gold = 1000;
        Call(boot, "OnVendorTalk", healer);
        yield return Frames(4);
        Check("the healer heals for free and does not hand out potions", life.Current > life.maxHealth - 1f && st.potions == 1, $"life {life.Current:0}/{life.maxHealth:0} potions {st.potions}");
        yield return Shot("d8_healer");
        int gold = st.gold;
        bool bought = boot.BuyPotion();
        Check("a potion costs money", bought && st.potions == 2 && st.gold == gold - boot.PotionPrice, $"potions {st.potions} gold {gold} -> {st.gold}");
        NpcJob med = boot.JobOf(VendorKind.Healer);
        boot.AcceptJob(med);
        Check("the healer's job puts a case on the stage", med.state == NpcJob.Active && med.prop && med.hasPlace, "");
        ui.CloseShop();

        GameUI.NoGuides = false;
        Call(boot, "OnVendorTalk", gunsmith);
        GameUI.NoGuides = true;
        yield return Frames(4);
        Check("a first talk brings up that person's guide", ui.TutorialOpen, "");
        yield return Shot("d8_guide");
        Call(ui, "CloseGuide");
        yield return Frames(3);
        yield return Shot("d8_gunsmith");
        NpcJob test = boot.JobOf(VendorKind.Gunsmith);
        boot.AcceptJob(test);
        for (int i = 0; i < test.need; i++) Call(boot, "JobCount", VendorKind.Gunsmith, 1);
        Check("kills finish the gunsmith's job", test.state == NpcJob.Ready, test.Progress);
        bag = st.inventory.Count;
        gold = st.gold;
        Call(ui, "BuildNpc");
        yield return Frames(3);
        yield return Shot("d8_job_ready");
        boot.ClaimJob(test);
        Check("collecting pays money and a weapon made for the hero", test.state == NpcJob.Done && st.gold > gold && st.inventory.Count == bag + 1 && st.inventory[st.inventory.Count - 1].FitsHero(st.hero), $"gold {gold} -> {st.gold}");
        ui.CloseShop();
        Call(boot, "OnVendorTalk", outfitter);
        yield return Frames(4);
        Call(ui, "OpenShop", outfitter);
        yield return Frames(3);
        yield return Shot("d8_shop");
        ui.CloseShop();

        // Back on the street: the case is a waypoint.
        typeof(GameBootstrap).GetMethod("LeaveTown", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(boot, null);
        yield return new WaitForSeconds(0.6f);
        bool jMark = false;
        foreach (Waypoint w in boot.Waypoints) if (w.label.StartsWith("J")) jMark = true;
        Check("a job that sends the hero somewhere is a waypoint", jMark, "");

        // ---- The tutorial, the controls sheet, a subtitle ----
        Call(ui, "StartTutorial");
        yield return Frames(4);
        yield return Shot("d8_tutorial_1");
        for (int i = 0; i < 4; i++) Call(ui, "TutorialGo", 1);
        yield return Frames(4);
        yield return Shot("d8_tutorial_5");
        Call(ui, "EndTutorial");
        ui.ShowControls();
        yield return Frames(4);
        yield return Shot("d8_controls");
        Call(ui, "CloseControls");
        yield return Frames(2);
        ui.Say(null, "Ada", "That seal was the Herald's. You killed him, didn't you? Then you've already done more than anyone. I know where they meet, and I know who built their gates.", Color.white);
        yield return new WaitForSecondsRealtime(2.5f);
        yield return Shot("d8_subtitle");
        Voice.Stop();

        // The editor's own settings are left as a new player would find them.
        PlayerPrefs.DeleteKey("tutorialSeen2");
        typeof(GameUI).GetMethod("ResetGuides", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
    }
}
#endif
