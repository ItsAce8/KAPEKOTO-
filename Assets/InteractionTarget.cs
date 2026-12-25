using UnityEngine;

// Shared raycast target for the door, preparation fixtures and service points.
public class InteractionTarget : MonoBehaviour
{
    public string label;
    public DoorController door;
    public string Prompt => door ? (door.Requested ? "Entrance · Customer passing" :
        door.Opening ? "E · Close entrance door" : "E · Open entrance door") : label;
}
