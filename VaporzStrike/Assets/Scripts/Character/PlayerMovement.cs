using UnityEngine;

public class PlayerMovement : MonoBehaviour
{
    [Header("State Management")]
    public PlayerStateController psc;

    [Header("Data")]
    [SerializeField] private PlayerData playerData;

    [Header("Movement")]
    [SerializeField] private NeoInputReader inputReader;
    [SerializeField] private float gravity = 30f;

    [Header("Movement Feel")]
    [SerializeField, Min(0.1f)] private float gravityScale = 1.4f;
    [SerializeField, Min(0.1f)] private float groundResponse = 18f;
    [SerializeField, Min(0.1f)] private float groundBraking = 24f;
    [SerializeField, Min(0.1f)] private float airResponse = 7f;
    [SerializeField, Range(0.1f, 1f)] private float jumpReleaseMultiplier = 0.55f;
    [SerializeField, Min(1f)] private float fastFallMultiplier = 1.45f;

    [Header("Air Jumps")]
    [SerializeField, Min(0)] private int extraAirJumps = 1;
    [SerializeField, Min(0.1f)] private float airJumpPowerMultiplier = 0.9f;

    [Header("Knockback")]
    [SerializeField, Min(0f)] private float knockbackDecay = 24f;
    [SerializeField, Min(1f)] private float maxLaunchSpeed = 48f;

    [Header("Grab Position")]
    [SerializeField] private Transform thePlaceWhereYouStayGrabbed;

    private AiAgent aiController;
    private bool aiJumpRequested;
    private Vector2 aiMovementInput;
    private CharacterController controller;
    private float horizontalVelocity;
    private float verticalVelocity;
    private Vector2 displacement;
    private bool displacementQueued;
    private int jumpSquatRemaining = -1;
    private int landingFramesRemaining;
    private int hitStunTimer;
    private int consumedJumpFrame = -1;
    private int airJumpsRemaining;
    private bool variableJump;
    private bool fastFalling;
    private bool downHeld;

    public bool IsJumpSquatting => jumpSquatRemaining >= 0;

    public bool lastFrameDisplacement = false;
    public bool dropping = false;

    private void Start()
    {
        controller = GetComponent<CharacterController>();
        psc = GetComponent<PlayerStateController>();
        if (!inputReader) inputReader = GetComponent<NeoInputReader>();
        PlayerData data = GetComponent<Player>().getPlayerData();
        if (data) playerData = data;
        aiController = GetComponent<AiAgent>();
        resetCombatMotion();
        psc.setGettingGrabbed(false);
        psc.setActionability(true);
    }

    private void FixedUpdate()
    {
        if (!controller.enabled || psc.getGettingGrabbed())
        {
            dropping = false;
            displacement = Vector2.zero;
            displacementQueued = false;
            return;
        }

        float step = Time.fixedDeltaTime;
        bool grounded = psc.getGrounded();
        bool hitstun = psc.getHitstun();
        bool actionable = psc.getActionablility();
        Vector2 stick = GetMovementInput();
        bool down = stick.y < (downHeld ? -0.5f : -0.7f);
        dropping = grounded && actionable && down;

        if (actionable)
        {
            if (!displacementQueued)
            {
                UpdateJump(grounded);
            }
            else
            {
                jumpSquatRemaining = -1;
                aiJumpRequested = false;
                psc.justJumped = false;
            }
            if (!grounded && down && !downHeld && verticalVelocity <= 0f)
                fastFalling = true;
        }
        else
        {
            jumpSquatRemaining = -1;
            aiJumpRequested = false;
            psc.justJumped = false;
        }
        downHeld = down;

        float groundSpeed = playerData && playerData.moveSpeed > 0f ? playerData.moveSpeed : 8f;
        float airSpeed = playerData && playerData.airSpeed > 0f ? playerData.airSpeed : groundSpeed * 0.85f;
        float stickX = Mathf.Sign(stick.x) * Mathf.InverseLerp(0.15f, 1f, Mathf.Abs(stick.x));
        float maxSpeed = grounded ? groundSpeed : airSpeed;
        float targetSpeed = actionable ? stickX * maxSpeed : 0f;

        if (hitstun)
        {
            horizontalVelocity = Mathf.MoveTowards(horizontalVelocity, 0f, knockbackDecay * step);
        }
        else if (grounded || actionable)
        {
            // Retain air drift with a neutral stick and while committed to an aerial.
            if (grounded || stickX != 0f)
            {
                bool braking = targetSpeed == 0f || targetSpeed * horizontalVelocity < 0f;
                float response = grounded ? (braking ? groundBraking : groundResponse) : airResponse;
                horizontalVelocity = Mathf.MoveTowards(horizontalVelocity, targetSpeed, maxSpeed * response * step);
            }
        }

        if (actionable && grounded && !IsJumpSquatting)
            FaceGroundInput();
        psc.setMovin(grounded && Mathf.Abs(horizontalVelocity) > 0.15f && jumpSquatRemaining < 0);

        if (variableJump && inputReader && !inputReader.IsHeld(GameInput.Jump) && verticalVelocity > 0f)
        {
            verticalVelocity *= jumpReleaseMultiplier;
            variableJump = false;
        }

        float fallSpeed = playerData && playerData.maxFallSpeed > 0f ? playerData.maxFallSpeed : 20f;
        if (grounded && verticalVelocity <= 0f)
            verticalVelocity = -2f;
        else
            verticalVelocity -= gravity * gravityScale * step;

        verticalVelocity = fastFalling
            ? -fallSpeed * fastFallMultiplier
            : Mathf.Max(verticalVelocity, -fallSpeed);

        // Move once so floor and ceiling contacts reflect the full motion of this tick.
        Vector2 motion = new Vector2(horizontalVelocity, verticalVelocity) * step;
        if (displacementQueued)
        {
            motion = displacement;
            if (grounded && motion.y == 0f) motion.y = -2f * step;
            verticalVelocity = 0f;
        }
        displacement = Vector2.zero;
        displacementQueued = false;
        CollisionFlags contacts = controller.Move(new Vector3(motion.x, motion.y, 0f));
        if ((contacts & CollisionFlags.Above) != 0)
            verticalVelocity = Mathf.Min(0f, verticalVelocity);
        if (hitstun && (contacts & CollisionFlags.Sides) != 0)
            horizontalVelocity = 0f;

        bool onGround = (contacts & CollisionFlags.Below) != 0;
        psc.setGrounded(onGround);

        if (hitstun && --hitStunTimer <= 0)
            psc.setHitstun(false);

        if (onGround && !grounded)
        {
            airJumpsRemaining = Mathf.Max(0, extraAirJumps);
            fastFalling = false;
            variableJump = false;
            jumpSquatRemaining = -1;
            psc.justJumped = false;
            landingFramesRemaining = Mathf.Max(0, playerData ? playerData.landingLength : 0);
            psc.justLanded = true;
        }
        else
        {
            psc.justLanded = false;
            if (landingFramesRemaining > 0) landingFramesRemaining--;
        }

        psc.landingRecovery = onGround && landingFramesRemaining > 0;
    }

    internal void FaceGroundInput()
    {
        float x = GetMovementInput().x;
        if (Mathf.Abs(x) > 0.15f) psc.setFacingRight(x > 0f);
    }

    private void UpdateJump(bool grounded)
    {
        bool isAI = aiController && aiController.enabled;
        int jumpFrame = !isAI && inputReader ? inputReader.FindPressedFrame(GameInput.Jump, 5) : -1;
        bool buttonJump = jumpFrame > consumedJumpFrame;
        bool tapJump = !isAI && inputReader && inputReader.GetDirection() == InputDirection.Up &&
            inputReader.GetDirectionHeldFrames() == 1;
        bool jumpRequested = buttonJump || tapJump || aiJumpRequested;
        aiJumpRequested = false;
        psc.justJumped = false;

        if (!grounded)
        {
            jumpSquatRemaining = -1;
            if (!jumpRequested) return;

            // Consume presses even when out of jumps so they cannot repeat in the air.
            consumedJumpFrame = Mathf.Max(consumedJumpFrame, jumpFrame);
            if (airJumpsRemaining <= 0) return;

            airJumpsRemaining--;
            LaunchJump(airJumpPowerMultiplier, false);
            psc.justJumped = true;
            return;
        }

        if (jumpSquatRemaining >= 0)
        {
            jumpSquatRemaining--;
        }
        else if (jumpRequested)
        {
            consumedJumpFrame = Mathf.Max(consumedJumpFrame, jumpFrame);
            int squat = playerData ? playerData.jumpSquatLength : 3;
            jumpSquatRemaining = Mathf.Clamp(squat, 0, 3);
            variableJump = buttonJump;
            psc.justJumped = true;
        }

        if (jumpSquatRemaining != 0) return;
        jumpSquatRemaining = -1;
        LaunchJump(1f, variableJump);
    }

    private void LaunchJump(float powerMultiplier, bool canShortHop)
    {
        float jumpPower = playerData && playerData.jumpPower > 0f ? playerData.jumpPower : 12f;
        verticalVelocity = jumpPower * powerMultiplier;
        fastFalling = false;
        variableJump = canShortHop;
        if (variableJump && inputReader && !inputReader.IsHeld(GameInput.Jump))
        {
            verticalVelocity *= jumpReleaseMultiplier;
            variableJump = false;
        }
    }

    public void TakeKnockback(Vector2 movement, int framesOfInaction, float currentPercent)
    {
        float damageScale = 1f + Mathf.Max(0f, currentPercent) * 0.016f;
        Vector2 launch = Vector2.ClampMagnitude(movement * damageScale, maxLaunchSpeed);
        horizontalVelocity = launch.x;
        verticalVelocity = launch.y;
        displacement = Vector2.zero;
        displacementQueued = fastFalling = variableJump = false;
        jumpSquatRemaining = -1;
        landingFramesRemaining = 0;
        psc.landingRecovery = false;
        psc.justJumped = psc.justLanded = false;
        if (launch.y > 0f) psc.setGrounded(false);

        hitStunTimer = Mathf.Max(1, framesOfInaction);
        psc.setHitstun(true);
    }

    public void DoDisplacement(Vector2 direction, float distance)
    {
        displacement = direction * distance;
        displacementQueued = true;
    }

    public void SetAIMovementInput(Vector2 input)
    {
        aiMovementInput = Vector2.ClampMagnitude(input, 1f);
    }

    public void RequestAIJump()
    {
        aiJumpRequested = true;
    }

    private Vector2 GetMovementInput()
    {
        if (aiController && aiController.enabled) return aiMovementInput;
        return inputReader ? inputReader.GetLeftStick() : Vector2.zero;
    }

    public void resetCombatMotion()
    {
        horizontalVelocity = verticalVelocity = 0f;
        displacement = Vector2.zero;
        hitStunTimer = landingFramesRemaining = 0;
        jumpSquatRemaining = -1;
        consumedJumpFrame = inputReader ? inputReader.CurrentFrame : -1;
        airJumpsRemaining = Mathf.Max(0, extraAirJumps);
        displacementQueued = aiJumpRequested = dropping = variableJump = fastFalling = downHeld = false;
        psc.setGrounded(false);
        psc.setMovin(false);
        psc.setHitstun(false);
        psc.landingRecovery = false;
        psc.justLanded = psc.justJumped = false;
    }

    private void LateUpdate()
    {
        if (!psc.getGettingGrabbed() || !thePlaceWhereYouStayGrabbed || !controller.enabled) return;
        controller.enabled = false;
        transform.position = thePlaceWhereYouStayGrabbed.position;
        controller.enabled = true;
    }

    public void takeInGrabPosition(Transform t)
    {
        thePlaceWhereYouStayGrabbed = t;
    }
}