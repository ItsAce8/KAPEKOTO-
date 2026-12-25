using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[RequireComponent(typeof(PlayerController))]
public class PlayerInteraction : MonoBehaviour
{
    [SerializeField] Camera eyes;
    [SerializeField] DoorController entrance;
    [SerializeField] GameObject crosshair;
    [SerializeField] Text prompt;
    [SerializeField, Min(0)] float interactionDistance = 2.7f;
    PlayerController player;
    CupHandler cups;
    GameManager game;
    RaycastHit hit;
    void Awake()
    {
        player = GetComponent<PlayerController>();
        cups = GetComponent<CupHandler>();
        game = GetComponent<GameManager>();
    }

    public InteractionTarget Aim()
    {
        Ray ray = eyes.ViewportPointToRay(new Vector3(.5f, .5f, 0));
        // Measure from the eye, not from the near clipping plane.
        ray.origin = eyes.transform.position;
        if (Physics.Raycast(ray, out hit, interactionDistance, Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Collide))
            return hit.collider.GetComponentInParent<InteractionTarget>();
        return null;
    }

    void LateUpdate()
    {
        if (!game.Legacy && !game.Playing)
        {
            crosshair.SetActive(false);
            Display("");
            return;
        }
        crosshair.SetActive(player.Captured);
        if (!player.Captured)
        {
            Display("Click to resume");
            return;
        }
        if (game.Legacy)
        {
            cups.customers.Tick(Time.deltaTime);
            entrance.Swing(Time.deltaTime);
            cups.Advance(Time.deltaTime);
        }
        var keys = Keyboard.current;
        Interact(keys != null && keys.eKey.wasPressedThisFrame, keys != null && keys.gKey.wasPressedThisFrame);
        if (!game.Legacy) game.CheckDelivery();
        if (cups.customers) cups.customers.RefreshPanel();
    }

    public void Interact(bool use, bool back)
    {
        if (!game.Legacy && !game.Playing) return;
        var target = Aim();
        var card = (RectTransform)prompt.transform.parent;
        float offset = target && target.TryGetComponent<CoffeeStation>(out _) ? 156 : 39;
        card.anchoredPosition = Vector2.down * Mathf.Min(offset, Screen.height/2f - 22);
        if (target && target.door && use && !back)
            target.door.Toggle();
        Display(cups.Handle(hit,target,use && !back,back));
    }

    void Display(string message)
    {
        if (prompt.text == message) return;
        prompt.text = message;
        prompt.transform.parent.gameObject.SetActive(message.Length > 0);
    }
}
