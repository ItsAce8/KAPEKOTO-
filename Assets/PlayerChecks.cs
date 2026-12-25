#if UNITY_EDITOR || PLAYER_CHECK
using UnityEngine;

// Run only in the dedicated Play Mode or Windows verification session.
public static class PlayerChecks
{
    public static bool Verify()
    {
        var camera = Camera.main.transform;
        var player = camera.GetComponentInParent<PlayerController>();
        var interaction = player.GetComponent<PlayerInteraction>();
        var body = player.GetComponent<CharacterController>();
        var door = Object.FindAnyObjectByType<DoorController>();
        var start = player.transform.position;
        var rotation = player.transform.rotation;
        var pitch = camera.localRotation;
        int errors = 0;
        void Check(bool passed, string name)
        {
            if (passed) return;
            errors++;
            Debug.LogError("Check failed: " + name + " at " + player.transform.position);
        }
        void Place(float x, float z, float yaw = 0)
        {
            body.enabled = false;
            player.transform.SetPositionAndRotation(new Vector3(x,0,z), Quaternion.Euler(0,yaw,0));
            camera.localRotation = Quaternion.identity;
            body.enabled = true;
            Physics.SyncTransforms();
        }
        Check(Mathf.Abs(camera.localPosition.y-1.65f)<.001f && Camera.main.fieldOfView==68, "camera");
        player.Look(new Vector2(100,10000));
        Check(Mathf.Abs(Mathf.DeltaAngle(0,camera.localEulerAngles.x)+87.66f)<.02f, "upper limit");
        Check(Mathf.Abs(Mathf.DeltaAngle(rotation.eulerAngles.y,player.transform.eulerAngles.y)-12.605f)<.02f, "mouse yaw");
        player.Look(new Vector2(-100,-20000));
        Check(Mathf.Abs(camera.localEulerAngles.x-87.66f)<.02f && camera.localEulerAngles.z==0, "lower limit");
        player.Look(new Vector2(0,(1.53f-.06f)/.0022f));

        foreach (int fps in new[]{10,30,60})
        foreach (var dir in new[]{Vector2.left,Vector2.right,Vector2.up,Vector2.down,Vector2.one})
        {
            Place(-1.55f,1.7f);
            for(int i=0;i<fps/5;i++) player.Walk(dir,1f/fps);
            Vector3 p = player.transform.position;
            Check(Vector2.Distance(new Vector2(p.x+1.55f,p.z-1.7f),dir.normalized*.61f)<.003f
                && body.isGrounded && Mathf.Abs(p.y)<.03f, "walk " + dir + " at " + fps);
        }
        Place(-1.55f,1.7f);
        player.Walk(Vector2.left,2);
        Check(player.transform.position.x < -5.50f && player.transform.position.x>=-5.631f,"wall");
        Place(2,-2);
        player.Walk(Vector2.up,2);
        Check(player.transform.position.z is > -.5f and < -.28f,"front counter");
        Place(-3.76f,-1.8f);
        player.Walk(Vector2.up,1);
        Check(player.transform.position.z < -1.33f,"table");
        Place(0,-3.6f,180);
        Check(interaction.Aim()?.door == door,"door");
        player.Walk(Vector2.up,1);
        Check(player.transform.position.z > -4.75f,"closed door");
        door.Toggle();
        door.Swing(1);
        Check(Mathf.Abs(door.transform.localEulerAngles.y-97.2f)<.01f,"open");
        player.Walk(Vector2.up,.23f);
        door.Toggle();
        door.Swing(1);
        Check(door.transform.localEulerAngles.y > 1, "obstruction");
        player.Walk(Vector2.up,1);
        Check(Mathf.Abs(player.transform.position.z+6.38f)<.03f,"outside limit");
        door.Swing(1);
        Check(door.transform.localEulerAngles.y < .01f,"closed");
        Place(0,-2.22f,180);
        Check(!interaction.Aim(),"out of reach");
        Place(0,-2.32f,180);
        Check(interaction.Aim()?.door == door,"in reach");
        // Repeat the same shot with an opaque barrier between the eye and the door.
        var barrier = new GameObject("Test barrier").AddComponent<BoxCollider>();
        barrier.transform.position = new Vector3(0,1.65f,-3.5f);
        Physics.SyncTransforms();
        Check(!interaction.Aim(),"obstruction");
        barrier.enabled = false;
        Object.Destroy(barrier.gameObject);
        Place(1.17f,-.7f);
        camera.LookAt(new Vector3(1.17f,.1f,1.17f));
        Check(!interaction.Aim(),"counter blocks ray");
        int seen=0;
        foreach(var target in Object.FindObjectsByType<InteractionTarget>())
        {
            if(target.door || target.name=="Number card stand") continue;
            var center=target.GetComponent<BoxCollider>().bounds.center;
            var marker=target.transform.Find("Interaction");
            if(marker) center=marker.position;
            if(target.name=="Tabletop") Place(center.x,center.z+(center.z < -2 ? 1.25f : -1.25f));
            else if(target.name=="Trash bin") Place(-4,2.7f);
            else if(center.z<1.3f) Place(center.x,-.85f);
            else Place(center.x,2.45f);
            camera.LookAt(center);
            Check(interaction.Aim()==target,"aim "+target.label);
            seen++;
            if(marker)
            {
                player.Walk(Vector2.up,1);
                float front = 3.58f;
                foreach(var box in target.GetComponents<BoxCollider>())
                    front = Mathf.Min(front, box.bounds.min.z);
                Check(Mathf.Abs(player.transform.position.z + body.radius - front) < .045f, "bench "+target.label);
            }
        }
        Place(start.x,start.z);
        player.transform.rotation=rotation;
        camera.localRotation=pitch;
        Physics.SyncTransforms();
        Debug.Log($"Player checks: {seen} fixtures, {errors} failures");
        return errors==0 && seen>=15;
    }
}
#endif
