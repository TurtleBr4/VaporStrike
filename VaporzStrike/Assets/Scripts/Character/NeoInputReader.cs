using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

[DefaultExecutionOrder(-150)]
public class NeoInputReader : MonoBehaviour
{
    private const int HISTORY_SIZE = 16;

    [Header("Player Input")]
    [SerializeField] private PlayerInput playerInput;

    [Header("Stick Settings")]
    [SerializeField] private float deadzone = 0.2f;
    [SerializeField] private float directionThreshold = 0.65f;
    [SerializeField] private float directionReleaseThreshold = 0.50f;

    private InputAction moveAction;
    private InputAction attackAction;
    private InputAction specialAction;
    private InputAction jumpAction;
    private InputAction shieldAction;
    private InputAction grabAction;
    private InputAction parryAction;

    private int currentFrame;

    public int CurrentFrame => currentFrame;

    private InputSnapshot[] history =
        new InputSnapshot[HISTORY_SIZE];

    private int historyIndex;

    private Vector2 leftStick;

    private bool attack;
    private bool special;
    private bool jump;
    private bool shield;
    private bool grab;
    private bool parry;
    private InputSnapshot pendingPresses;

    private void Start()
    {
        if (!playerInput)
            playerInput = GetComponent<PlayerInput>();

        // PlayerInput initializes its per-player action asset in OnEnable.
        InputActionAsset actions = playerInput ? playerInput.actions : null;
        moveAction = actions?.FindAction("Move");
        attackAction = actions?.FindAction("Attack");
        specialAction = actions?.FindAction("Special");
        jumpAction = actions?.FindAction("Jump");
        shieldAction = actions?.FindAction("Block");
        grabAction = actions?.FindAction("Grab");
        parryAction = actions?.FindAction("Parry");

        if (moveAction == null || attackAction == null || specialAction == null || jumpAction == null)
            Debug.LogWarning("Player input is missing one or more gameplay actions (Move, Attack, Special, Jump).", this);
    }

    private void OnEnable()
    {
        InputSystem.onAfterUpdate += CapturePresses;
    }

    private void OnDisable()
    {
        InputSystem.onAfterUpdate -= CapturePresses;
        pendingPresses = default;
    }

    private void CapturePresses()
    {
        // Keep short taps that begin and end between physics ticks.
        var updateType = InputState.currentUpdateType;
        if (updateType != InputUpdateType.Dynamic && updateType != InputUpdateType.Fixed)
            return;

        pendingPresses.attackPressed |= attackAction?.WasPressedThisFrame() ?? false;
        pendingPresses.specialPressed |= specialAction?.WasPressedThisFrame() ?? false;
        pendingPresses.jumpPressed |= jumpAction?.WasPressedThisFrame() ?? false;
        pendingPresses.shieldPressed |= shieldAction?.WasPressedThisFrame() ?? false;
        pendingPresses.grabPressed |= grabAction?.WasPressedThisFrame() ?? false;
        pendingPresses.parryPressed |= parryAction?.WasPressedThisFrame() ?? false;
    }

    private void FixedUpdate()
    {
        ReadInput();
        UpdateFrame();
        pendingPresses = default;
    }

    // =========================================================
    // INPUT SYSTEM
    // =========================================================

    private void ReadInput()
    {
        leftStick = moveAction != null ? moveAction.ReadValue<Vector2>() : Vector2.zero;
        attack = attackAction?.IsPressed() ?? false;
        special = specialAction?.IsPressed() ?? false;
        jump = jumpAction?.IsPressed() ?? false;
        shield = shieldAction?.IsPressed() ?? false;
        grab = grabAction?.IsPressed() ?? false;
        parry = parryAction?.IsPressed() ?? false;
    }

    // =========================================================
    // FRAME UPDATE
    // =========================================================

    private void UpdateFrame()
    {
        currentFrame++;

        InputSnapshot previous =
            GetSnapshot(0);

        InputSnapshot current =
            new InputSnapshot();

        current.frame =
            currentFrame;

        current.leftStick =
            leftStick;

        /*
        current.rightStick =
            rightStick;
        */

        current.direction =
            GetDirection(
                leftStick,
                previous.direction
            );

        current.attack =
            attack;

        current.special =
            special;

        current.jump =
            jump;

        current.shield =
            shield;

        current.grab =
            grab;

        current.parry =
            parry;

        current.attackPressed =
            pendingPresses.attackPressed || (attack && !previous.attack);

        current.specialPressed =
            pendingPresses.specialPressed || (special && !previous.special);

        current.jumpPressed =
            pendingPresses.jumpPressed || (jump && !previous.jump);

        current.shieldPressed =
            pendingPresses.shieldPressed || (shield && !previous.shield);

        current.grabPressed =
            pendingPresses.grabPressed || (grab && !previous.grab);

        current.parryPressed =
            pendingPresses.parryPressed || (parry && !previous.parry);

        current.attackReleased =
            !attack && previous.attack;

        current.specialReleased =
            !special && previous.special;

        current.jumpReleased =
            !jump && previous.jump;

        current.shieldReleased =
            !shield && previous.shield;

        current.grabReleased =
            !grab && previous.grab;

        current.parryReleased =
            !parry && previous.parry;

        current.attackHeldFrames =
            attack
                ? previous.attackHeldFrames + 1
                : 0;

        current.specialHeldFrames =
            special
                ? previous.specialHeldFrames + 1
                : 0;

        current.jumpHeldFrames =
            jump
                ? previous.jumpHeldFrames + 1
                : 0;

        current.shieldHeldFrames =
            shield
                ? previous.shieldHeldFrames + 1
                : 0;

        current.grabHeldFrames =
            grab
                ? previous.grabHeldFrames + 1
                : 0;

        current.parryHeldFrames =
            parry
                ? previous.parryHeldFrames + 1
                : 0;

        current.directionHeldFrames =
            current.direction == previous.direction
                ? previous.directionHeldFrames + 1
                : 1;

        historyIndex =
            (historyIndex + 1) % HISTORY_SIZE;

        history[historyIndex] =
            current;
    }

    // =========================================================
    // DIRECTION
    // =========================================================

    private InputDirection GetDirection(
        Vector2 stick,
        InputDirection previous)
    {
        float magnitude =
            stick.magnitude;

        if (magnitude < deadzone)
        {
            return InputDirection.Neutral;
        }

        float threshold =
            previous == InputDirection.Neutral
                ? directionThreshold
                : directionReleaseThreshold;

        float x = stick.x;
        float y = stick.y;

        if (previous == InputDirection.Left &&
            x < -threshold)
        {
            return InputDirection.Left;
        }

        if (previous == InputDirection.Right &&
            x > threshold)
        {
            return InputDirection.Right;
        }

        if (previous == InputDirection.Up &&
            y > threshold)
        {
            return InputDirection.Up;
        }

        if (previous == InputDirection.Down &&
            y < -threshold)
        {
            return InputDirection.Down;
        }

        if (Mathf.Abs(x) > Mathf.Abs(y))
        {
            if (x > directionThreshold)
                return InputDirection.Right;

            if (x < -directionThreshold)
                return InputDirection.Left;
        }
        else
        {
            if (y > directionThreshold)
                return InputDirection.Up;

            if (y < -directionThreshold)
                return InputDirection.Down;
        }

        return InputDirection.Neutral;
    }

    // =========================================================
    // HISTORY
    // =========================================================

    public InputSnapshot GetSnapshot(
        int framesAgo)
    {
        if (framesAgo < 0 ||
            framesAgo >= HISTORY_SIZE)
        {
            return new InputSnapshot();
        }

        int index =
            historyIndex - framesAgo;

        if (index < 0)
        {
            index += HISTORY_SIZE;
        }

        return history[index];
    }

    // =========================================================
    // BUTTON QUERIES
    // =========================================================

    public bool IsHeld(GameInput input)
    {
        return GetButton(
            GetSnapshot(0),
            input
        );
    }

    public bool WasPressed(GameInput input)
    {
        return GetButtonPressed(
            GetSnapshot(0),
            input
        );
    }

    public bool WasReleased(GameInput input)
    {
        return GetButtonReleased(
            GetSnapshot(0),
            input
        );
    }

    public int HeldFrames(GameInput input)
    {
        return GetHeldFrames(
            GetSnapshot(0),
            input
        );
    }

    // =========================================================
    // GENEROUS INPUT QUERIES
    // =========================================================

    public bool WasPressed(
        GameInput input,
        int window)
    {
        window =
            Mathf.Min(
                window,
                HISTORY_SIZE
            );

        for (int i = 0; i < window; i++)
        {
            if (GetButtonPressed(
                    GetSnapshot(i),
                    input))
            {
                return true;
            }
        }

        return false;
    }

    public bool WasHeld(
        GameInput input,
        int window)
    {
        window =
            Mathf.Min(
                window,
                HISTORY_SIZE
            );

        for (int i = 0; i < window; i++)
        {
            if (GetButton(
                    GetSnapshot(i),
                    input))
            {
                return true;
            }
        }

        return false;
    }

    public bool WasDirection(
        InputDirection wantedDirection,
        int window)
    {
        window =
            Mathf.Min(
                window,
                HISTORY_SIZE
            );

        for (int i = 0; i < window; i++)
        {
            if (GetSnapshot(i).direction ==
                wantedDirection)
            {
                return true;
            }
        }

        return false;
    }

    public bool WasDirectionNearFrame(
        InputDirection direction,
        int targetFrame,
        int window)
    {
        for (int i = 0;
             i < HISTORY_SIZE;
             i++)
        {
            InputSnapshot snapshot =
                GetSnapshot(i);

            if (snapshot.frame == 0)
            {
                continue;
            }

            int difference =
                Mathf.Abs(
                    snapshot.frame -
                    targetFrame
                );

            if (difference > window)
            {
                continue;
            }

            if (snapshot.direction ==
                direction)
            {
                return true;
            }
        }

        return false;
    }

    public int FindPressedFrame(
        GameInput input,
        int window)
    {
        window =
            Mathf.Min(
                window,
                HISTORY_SIZE
            );

        for (int i = 0; i < window; i++)
        {
            InputSnapshot snapshot =
                GetSnapshot(i);

            if (GetButtonPressed(
                    snapshot,
                    input))
            {
                return snapshot.frame;
            }
        }

        return -1;
    }

    public int FindDirectionFrame(
        InputDirection direction,
        int window)
    {
        window =
            Mathf.Min(
                window,
                HISTORY_SIZE
            );

        for (int i = 0; i < window; i++)
        {
            InputSnapshot snapshot =
                GetSnapshot(i);

            if (snapshot.direction ==
                direction)
            {
                return snapshot.frame;
            }
        }

        return -1;
    }

    // =========================================================
    // BUTTON HELPERS
    // =========================================================

    private bool GetButton(
        InputSnapshot snapshot,
        GameInput input)
    {
        switch (input)
        {
            case GameInput.Attack:
                return snapshot.attack;

            case GameInput.Special:
                return snapshot.special;

            case GameInput.Jump:
                return snapshot.jump;

            case GameInput.Shield:
                return snapshot.shield;

            case GameInput.Grab:
                return snapshot.grab;

            case GameInput.Parry:
                return snapshot.parry;
        }

        return false;
    }

    private bool GetButtonPressed(
        InputSnapshot snapshot,
        GameInput input)
    {
        switch (input)
        {
            case GameInput.Attack:
                return snapshot.attackPressed;

            case GameInput.Special:
                return snapshot.specialPressed;

            case GameInput.Jump:
                return snapshot.jumpPressed;

            case GameInput.Shield:
                return snapshot.shieldPressed;

            case GameInput.Grab:
                return snapshot.grabPressed;

            case GameInput.Parry:
                return snapshot.parryPressed;
        }

        return false;
    }

    private bool GetButtonReleased(
        InputSnapshot snapshot,
        GameInput input)
    {
        switch (input)
        {
            case GameInput.Attack:
                return snapshot.attackReleased;

            case GameInput.Special:
                return snapshot.specialReleased;

            case GameInput.Jump:
                return snapshot.jumpReleased;

            case GameInput.Shield:
                return snapshot.shieldReleased;

            case GameInput.Grab:
                return snapshot.grabReleased;

            case GameInput.Parry:
                return snapshot.parryReleased;
        }

        return false;
    }

    private int GetHeldFrames(
        InputSnapshot snapshot,
        GameInput input)
    {
        switch (input)
        {
            case GameInput.Attack:
                return snapshot.attackHeldFrames;

            case GameInput.Special:
                return snapshot.specialHeldFrames;

            case GameInput.Jump:
                return snapshot.jumpHeldFrames;

            case GameInput.Shield:
                return snapshot.shieldHeldFrames;

            case GameInput.Grab:
                return snapshot.grabHeldFrames;

            case GameInput.Parry:
                return snapshot.parryHeldFrames;
        }

        return 0;
    }

    // =========================================================
    // STICK QUERIES
    // =========================================================

    public Vector2 GetLeftStick()
    {
        return leftStick;
    }

    /*public Vector2 GetRightStick()
    {
        return rightStick;
    }
    */

    public InputDirection GetDirection()
    {
        return GetSnapshot(0).direction;
    }

    public int GetDirectionHeldFrames()
    {
        return GetSnapshot(0)
            .directionHeldFrames;
    }
}