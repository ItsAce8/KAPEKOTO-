using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class DoorController : MonoBehaviour
{
    [SerializeField] CharacterController player;
    [Tooltip("Radians per second")]
    [SerializeField, Min(.01f)] float openingSpeed = 2.7f;
    const float OpenAngle = 97.2f;
    BoxCollider panel;
    float angle;
    bool manual;
    public bool Requested { get; set; }
    public bool Opening => manual || Requested;
    public bool Clear => angle >= 1.4f * Mathf.Rad2Deg;
    public CustomerManager customers;

    void Awake() => panel = GetComponent<BoxCollider>();
    public void Toggle() { if (!Requested) manual = !manual; }
    public void ResetDoor()
    {
        manual=Requested=false;
        angle=0;
        transform.localRotation=Quaternion.identity;
    }

    public void Swing(float seconds)
    {
        float goal = Opening ? OpenAngle : 0;
        float travel = openingSpeed * Mathf.Rad2Deg * seconds;
        // Check the whole arc, even if a frame stalls.
        while (angle != goal && travel > 0)
        {
            float step = Mathf.Min(1, travel);
            travel -= step;
            float next = Mathf.MoveTowards(angle, goal, step);
            var rotation = Quaternion.Euler(0, next, 0);
            var local = Quaternion.Inverse(rotation) * (player.transform.position - transform.position);
            var panelBounds = new Bounds(panel.center, panel.size);
            local.y = panel.center.y;
            if (panelBounds.SqrDistance(local) < player.radius * player.radius) break;
            if (customers && customers.BlocksDoor(transform.position, rotation, panelBounds)) break;
            angle = next;
        }
        if (transform.localRotation != Quaternion.Euler(0, angle, 0))
        {
            transform.localRotation = Quaternion.Euler(0, angle, 0);
            Physics.SyncTransforms();
        }
    }
}
