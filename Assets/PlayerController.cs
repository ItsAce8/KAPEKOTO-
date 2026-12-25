using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    [SerializeField] Camera eyes;
    [SerializeField, Min(0)] float movementSpeed = 3.05f;
    [Tooltip("Radians per mouse count")]
    [SerializeField, Min(0)] float mouseSensitivity = .0022f;
    [SerializeField] float pitchLimit = 1.53f; // radians

    CharacterController body;
    float pitch, yaw, verticalSpeed;
    bool skipMouse, waitForRelease;
    public bool Captured { get; private set; }

    void Awake()
    {
        body = GetComponent<CharacterController>();
        yaw = transform.eulerAngles.y;
        pitch = Mathf.DeltaAngle(0, eyes.transform.localEulerAngles.x);
        spawn=transform.position;
        startYaw=yaw;
        startPitch=pitch;
    }

    Vector3 spawn;
    float startYaw, startPitch;
    GameManager game;

    void Start()
    {
        game=GetComponent<GameManager>();
        if(game.Legacy) SetCapture(Application.isFocused);
    }

    public void ResetPose()
    {
        body.enabled=false;
        transform.position=spawn;
        yaw=startYaw;
        pitch=startPitch;
        verticalSpeed=0;
        Look(Vector2.zero);
        body.enabled=true;
        Physics.SyncTransforms();
    }
    void OnDisable() => SetCapture(false);

    void OnApplicationFocus(bool focused)
    {
        if (!focused) SetCapture(false);
    }

    public void SetCapture(bool capture)
    {
        Captured = capture;
        Cursor.lockState = capture ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !capture;
        skipMouse = true;
        waitForRelease = Keyboard.current != null && Moving(Keyboard.current);
    }

    static bool Moving(Keyboard keys) => keys.wKey.isPressed || keys.aKey.isPressed
        || keys.sKey.isPressed || keys.dKey.isPressed;

    void Update()
    {
        var keys = Keyboard.current;
        var mouse = Mouse.current;
        if (!Application.isFocused || keys == null || mouse == null) return;
        if (keys.f11Key.wasPressedThisFrame) DesktopSettings.ToggleFullscreen();
        if (keys.escapeKey.wasReleasedThisFrame && Screen.fullScreen) DesktopSettings.ToggleFullscreen();
        if (!game.Legacy)
        {
            if (!game.Playing || !Captured || keys.escapeKey.wasPressedThisFrame || keys.jKey.wasPressedThisFrame) return;
        }
        else if (keys.escapeKey.wasPressedThisFrame)
        {
            if (Screen.fullScreen) Screen.fullScreen = false;
            SetCapture(false);
            return;
        }
        if (!Captured)
        {
            if (mouse.leftButton.wasPressedThisFrame) SetCapture(true);
            return;
        }

        if (!skipMouse) Look(mouse.delta.ReadValue());
        skipMouse = false;
        var direction = new Vector2(
            (keys.dKey.isPressed ? 1 : 0) - (keys.aKey.isPressed ? 1 : 0),
            (keys.wKey.isPressed ? 1 : 0) - (keys.sKey.isPressed ? 1 : 0));
        if (!Moving(keys)) waitForRelease = false;
        Walk(waitForRelease ? Vector2.zero : direction, Time.deltaTime);
    }

    // Mouse delta is already the distance travelled since the last input update.
    public void Look(Vector2 delta)
    {
        float degrees = mouseSensitivity * Mathf.Rad2Deg;
        yaw += delta.x * degrees;
        float limit = pitchLimit * Mathf.Rad2Deg;
        pitch = Mathf.Clamp(pitch - delta.y * degrees, -limit, limit);
        transform.localRotation = Quaternion.Euler(0, yaw, 0);
        eyes.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
    }

    public void Walk(Vector2 input, float seconds)
    {
        var direction = transform.right * input.x + transform.forward * input.y;
        var velocity = direction.normalized * movementSpeed;
        while (seconds > 0)
        {
            float step = Mathf.Min(seconds, .05f);
            seconds -= step;
            verticalSpeed = body.isGrounded ? -1f : verticalSpeed + Physics.gravity.y * step;
            var position = transform.position;
            var next = position + (velocity + Vector3.up * verticalSpeed) * step;
            // Original floor limits, including the short path outside the door.
            next.x = Mathf.Clamp(next.x, -5.9f + body.radius, 5.9f - body.radius);
            next.z = Mathf.Clamp(next.z, -6.65f + body.radius, 4.9f - body.radius);
            body.Move(next - position);
        }
    }
}
