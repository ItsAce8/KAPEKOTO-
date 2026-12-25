using UnityEngine;

// Play Mode clearance tests. Points are Unity X/Z coordinates in metres.
public static class ShopRoutes
{
    static bool Clear(float radius, params Vector2[] path)
    {
        for (int i = 1; i < path.Length; i++)
        {
            Vector2 delta = path[i] - path[i - 1];
            int steps = Mathf.CeilToInt(delta.magnitude / .05f);
            for (int j = 0; j <= steps; j++)
            {
                Vector2 p = path[i - 1] + delta * (j / (float)steps);
                Vector3 foot = new Vector3(p.x, radius + .03f, p.y);
                Vector3 head = new Vector3(p.x, 1.8f - radius, p.y);
                if (!Physics.CheckCapsule(foot, head, radius)) continue;
                Debug.LogError($"Blocked at {p} by {Physics.OverlapCapsule(foot, head, radius)[0].name}");
                return false;
            }
        }
        return true;
    }

    public static bool Verify()
    {
        var shop = GameObject.Find("Environment").transform;
        var door = shop.Find("Architecture/Entrance/Entrance door");
        Quaternion closed = door.localRotation;
        door.localRotation = Quaternion.Euler(0, 97.2f, 0);
        Physics.SyncTransforms();
        bool ok = Clear(.27f, new(0,-6.1f), new(0,-3.45f), new(-1.62f,-3.45f),
            new(-1.62f,2.5f), new(-4.45f,2.5f), new(4.4f,2.5f), new(4.4f,1.6f));
        ok &= Clear(.27f, new(-1.62f,-1.65f), new(4.1f,-1.65f), new(4.1f,-.44f));
        ok &= Clear(.2f, new(.22f,-6.35f), new(.22f,-2.65f), new(.52f,-2.24f),
            new(1.17f,-2.24f), new(1.17f,-.88f), new(3.97f,-.88f), new(3.97f,-2.24f));
        ok &= Clear(.2f, new(3.97f,-.88f), new(3.25f,-.88f), new(2.22f,-2.4f),
            new(1.85f,-2.93f), new(-.22f,-2.93f), new(-.22f,-5.8f));
        door.localRotation = closed;
        Physics.SyncTransforms();
        int stations = 0;
        foreach (Transform machine in shop.Find("CoffeeEquipment"))
        {
            var dock = machine.Find("Cup Dock");
            if (!dock) continue;
            stations++;
            var eye = new Vector3(machine.position.x, 1.65f, 2.5f);
            Vector3 aim = machine.Find("Interaction").position - eye;
            if (!Physics.Raycast(eye, aim, out RaycastHit hit, 2.7f) || hit.transform != machine
                || Physics.CheckBox(dock.position + Vector3.up * .076f, new Vector3(.065f,.074f,.065f))
                || machine.Find("Nozzle").position.y - dock.position.y < .15f)
            {
                Debug.LogError("Station access failed: " + machine.name);
                ok = false;
            }
        }
        foreach (Transform table in shop.Find("Furniture"))
        {
            var seat = table.Find("Customer seat");
            if (!seat) continue;
            var end = new Vector2(seat.position.x, seat.position.z);
            Vector2 center = new Vector2(table.position.x, table.position.z);
            Vector2 service = center + Vector2.up * (center.y < -2 ? 1.15f : -1.15f);
            ok &= Clear(.27f, new(-1.62f, service.y), service);
            // Approach the chair up to its front edge. Sitting itself is a future NPC action.
            if (end.x < 0)
                ok &= Clear(.2f, new(1.17f,-.88f), new(.5f,-.88f), new(.5f,-1.68f),
                    new(-1.6f,-1.8f), new(-1.6f,end.y), end + Vector2.right*.46f);
            else
                ok &= Clear(.2f, new(2.1f,-.88f), new(2.34f,-2.43f), new(end.x,-2.43f),
                    end + Vector2.up*.46f);
        }
        Debug.Log($"Routes clear={ok}, stations={stations}, colliders={shop.GetComponentsInChildren<Collider>().Length}");
        return ok && stations == 6;
    }
}
