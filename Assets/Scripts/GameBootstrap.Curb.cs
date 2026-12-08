using UnityEngine;

// Street furniture where it belongs: on the pavement, lined up with the kerb; food trucks parked against the kerb;
// and here and there a fire someone lit to keep warm.
public partial class GameBootstrap
{
    static readonly Vector3[] Sides = { Vector3.right, Vector3.left, Vector3.forward, Vector3.back };

    // A pavement cell that touches the road. p: on the pavement, 'inset' metres in from the kerb line.
    // toRoad: the direction of the road. along: how far the pavement runs on both sides along the kerb (metres).
    bool KerbSpot(float inset, float along, out Vector3 p, out Vector3 toRoad)
    {
        p = Vector3.zero; toRoad = Vector3.zero;
        for (int t = 0; t < 40; t++)
        {
            if (!grid.RandomOf(Cell.Walk, out Vector3 c)) return false;
            c = StageGrid.Center(StageGrid.C(c.x), StageGrid.C(c.z));
            foreach (Vector3 d in Sides)
            {
                if (grid.At(c + d * StageGrid.S) != Cell.Road) continue;
                Vector3 side = new Vector3(d.z, 0f, -d.x);
                bool fits = true;
                for (float a = StageGrid.S; a <= along + 0.01f; a += StageGrid.S)
                    if (grid.At(c + side * a) != Cell.Walk || grid.At(c - side * a) != Cell.Walk
                        || grid.At(c + side * a + d * StageGrid.S) != Cell.Road || grid.At(c - side * a + d * StageGrid.S) != Cell.Road) { fits = false; break; }
                if (!fits) continue;
                p = c + d * (StageGrid.S * 0.5f - inset);
                toRoad = d;
                return true;
            }
        }
        return false;
    }

    static float YawAlong(Vector3 toRoad) => Mathf.Abs(toRoad.x) > 0.5f ? 0f : 90f;       // the long side runs along the kerb

    bool Clear(Vector3 p, float r)
    {
        if (Flat(p - StageStart).sqrMagnitude < 81f || Flat(p - ExitPoint).sqrMagnitude < 81f) return false;
        return !Physics.CheckSphere(p + Vector3.up * (r + 0.35f), r);
    }

    // Benches along the kerb, facing the road.
    int KerbBenches(int count)
    {
        Physics.SyncTransforms();
        int made = 0;
        for (int t = 0; t < count * 6 && made < count; t++)
        {
            if (!KerbSpot(0.9f, 2f, out Vector3 p, out Vector3 d) || !Clear(p, 1.1f)) continue;
            if (Props.Long(world, "Bench", p, 2.3f, YawAlong(d))) { made++; Physics.SyncTransforms(); }
        }
        return made;
    }

    // Hydrants, mailboxes, news boxes and bins at the kerb edge of the pavement.
    int KerbClutter(int count)
    {
        Physics.SyncTransforms();
        int made = 0;
        for (int t = 0; t < count * 6 && made < count; t++)
        {
            if (!KerbSpot(0.55f, 0f, out Vector3 p, out Vector3 d) || !Clear(p, 0.6f)) continue;
            float yaw = Quaternion.LookRotation(d).eulerAngles.y;
            float r = Random.value;
            bool ok = r < 0.3f ? Props.Has("Hydrant") && Props.Sculpted(world, "Hydrant", p, 0.95f, yaw)
                    : r < 0.5f ? Props.Has("NewsBox") && Props.Sculpted(world, "NewsBox", p, 1.25f, yaw)
                    : r < 0.65f ? Props.Has("Mailbox") && Props.Sculpted(world, "Mailbox", p, 1.3f, yaw)
                    : Props.TrashBin(world, p);
            if (ok) { made++; Physics.SyncTransforms(); }
        }
        return made;
    }

    // Food trucks parked in the road, tight against the kerb and lined up with it.
    int KerbFoodTrucks(int count)
    {
        Physics.SyncTransforms();
        int made = 0;
        for (int t = 0; t < count * 8 && made < count; t++)
        {
            if (!KerbSpot(0f, 4f, out Vector3 kerb, out Vector3 d)) continue;
            Vector3 p = kerb + d * 1.35f;                       // half the truck's width out into the road
            if (!Clear(p, 1.3f)) continue;
            if (Props.FoodTruck(world, p, YawAlong(d))) { made++; Physics.SyncTransforms(); }
        }
        return made;
    }

    // Something long that stands on the pavement along the kerb (a bus stop).
    int KerbLong(string name, float length, float inset, int count)
    {
        Physics.SyncTransforms();
        int made = 0;
        for (int t = 0; t < count * 6 && made < count; t++)
        {
            if (!KerbSpot(inset, Mathf.Ceil(length * 0.5f / StageGrid.S) * StageGrid.S, out Vector3 p, out Vector3 d) || !Clear(p, length * 0.4f)) continue;
            if (Props.Long(world, name, p, length, YawAlong(d))) { made++; Physics.SyncTransforms(); }
        }
        return made;
    }

    // A fire someone lit: a ring of stones, or an oil drum in the city. Any open corner will do.
    int StreetFires(int count, bool drums)
    {
        Physics.SyncTransforms();
        int made = 0;
        for (int t = 0; t < count * 8 && made < count; t++)
        {
            Vector3 p = grid.RandomOpen();
            if (!grid.Walkable(p) || !Clear(p, 1.4f)) continue;
            bool drum = drums && Random.value < 0.6f && Props.Has("BurnBarrel");
            GameObject g;
            if (drum) g = Props.Sculpted(world, "BurnBarrel", p, 1.1f, Random.Range(0f, 360f));
            else if (Props.Has("Campfire")) { Props.Long(world, "Campfire", p, 2.2f, Random.Range(0f, 360f), false); g = world.GetChild(world.childCount - 1).gameObject; }
            else continue;
            float h = drum ? 1.05f : 0.3f;
            Light l = Props.PointLight(g.transform, p + Vector3.up * (h + 0.9f), new Color(1f, 0.6f, 0.25f), 2f, 10f);
            var fire = new GameObject("Fire");
            fire.transform.SetParent(g.transform, false);
            fire.transform.position = p + Vector3.up * h;
            FireFx burn = fire.AddComponent<FireFx>();
            burn.size = drum ? 0.8f : 1.2f;
            burn.aboveGround = h;
            burn.lamp = l;
            made++;
            Physics.SyncTransforms();
        }
        return made;
    }
}
