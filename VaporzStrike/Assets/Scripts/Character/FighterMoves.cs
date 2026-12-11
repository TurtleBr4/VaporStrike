using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

[DefaultExecutionOrder(-50)]
public class FighterMoves : MonoBehaviour
{
    [Header("State Management")]
    public PlayerStateController psc;
    public PlayerMovement playerMove;
    [SerializeField] private AiAgent aiController;

    [Header("Input")]
    [SerializeField] private NeoInputReader inputReader;
    [SerializeField] private InputBuffer inputBuffer;
    [SerializeField] private InputInterpreter inputInterpreter;
    [SerializeField] private MoveDefinition[] moves;

    [Header("Animation Controls")]
    [SerializeField] private AnimationClip[] animations;
    [SerializeField] private AnimationClip[] nonAttackingAnimations; //fixed indicies: 0 idle, 1 walk, 2 jump, 3 landing, 4 air idle, 5 for grab, 6 for throw, 7 for parry
    [SerializeField] private bool isAnimatingAndAttacking = false;
    [SerializeField] private int frameCount = 0;
    [SerializeField] private Animation animControl;
    [SerializeField] private Dictionary<int, AnimationClip> idToAnimation;
    [SerializeField] private AnimationClip currentAnimation;
    [SerializeField] private MoveDefinition currentMove;
    [SerializeField] private float modelYawOffset;

    [Header("Hitbox Data")]
    [SerializeField] private MoveHitboxGroup[] hitboxes;
    private Dictionary<int, MoveHitboxGroup> idToHitboxes;
    private readonly HashSet<GameObject> activeHitboxesThisFrame = new HashSet<GameObject>();
    public int currentMoveIndex = -1;
    // Each entry corresponds to the same index in moves.
    // Each group contains all hitboxes belonging to that move.

    [Header("Grab Data")]
    [SerializeField] private GameObject grab;
    public int grabboxStart = 10;
    public int grabboxEnd = 6;
    [FormerlySerializedAs("grabboxDuration")] public int grabDuration = 18;


    private void Start()
    {
        if (!playerMove) playerMove = GetComponent<PlayerMovement>();
        if (!inputReader) inputReader = GetComponent<NeoInputReader>();
        if (grab) grab.SetActive(false);
        idToAnimation = new Dictionary<int, AnimationClip>();
        psc = GetComponent<PlayerStateController>();
        foreach (MoveDefinition m in moves)
        {
            if (m && animations != null && m.animationID >= 0 && m.animationID < animations.Length)
                idToAnimation[m.animationID] = animations[m.animationID];
        }

        idToHitboxes = new Dictionary<int, MoveHitboxGroup>();

        foreach (MoveHitboxGroup group in hitboxes)
        {
            idToHitboxes[group.animationID] = group;
        }

        aiController = GetComponent<AiAgent>();
    }
    private void FixedUpdate()
    {
        UpdateDefenseTimers();

        if (isAnimatingAndAttacking)
        {
            if (currentMove && currentMove.isAirMove && psc.justLanded)
            {
                EndAttack();
                psc.setActionability(true);
            }
            else
            {
                UpdateFacing();
                AttackingChecks();
            }
        }

        if (!UpdateSecondary() && psc.getActionablility() && !playerMove.IsJumpSquatting)
        {
            if (!StartSecondary())
                CheckMoves();
        }

        if (!isAnimatingAndAttacking && secondary == Secondary.None &&
            !psc.getGettingGrabbed() && !psc.getHitstun())
        {
            CheckOtherAnimations();
        }

        UpdateFacing();
        combatTick++;
    }

    private void UpdateFacing()
    {
        if (!animControl) return;
        Vector3 angles = animControl.transform.eulerAngles;
        angles.y = (psc.getFacingRight() ? 90f : -90f) + modelYawOffset;
        animControl.transform.eulerAngles = angles;
    }



    private void CheckMoves()
    {
        bool grounded = psc.getGrounded();
        if (aiController != null && aiController.enabled)
        {
            if (inputInterpreter.TryGetMove(moves, grounded, out MoveDefinition move))
            {
                UpdateFacing();
                BeginMove(move);
            }
            return;
        }

        MoveDefinition selected = null;
        int selectedPressFrame = -1;
        int selectedDirectionPriority = -1;

        foreach (MoveDefinition move in moves)
        {
            if (!move || !move.CanUseWhileGrounded(grounded)) continue;

            int pressFrame = inputInterpreter.GetMovePressFrame(move);
            if (pressFrame < 0 ||
                (consumedMovePresses.TryGetValue(move.button, out int consumed) && pressFrame <= consumed))
                continue;

            InputDirection pressedDirection = inputReader.GetSnapshot(inputReader.CurrentFrame - pressFrame).direction;
            int directionPriority = move.GetInputPriority(pressedDirection);
            if (pressFrame < selectedPressFrame ||
                (pressFrame == selectedPressFrame && directionPriority <= selectedDirectionPriority))
                continue;

            selected = move;
            selectedPressFrame = pressFrame;
            selectedDirectionPriority = directionPriority;
        }

        if (!selected) return;
        consumedMovePresses[selected.button] = selectedPressFrame;
        if (grounded) playerMove.FaceGroundInput();
        UpdateFacing();
        BeginMove(selected);
    }

    public MoveDefinition[] GetMoves()
    {
        return moves;
    }


    private void CheckOtherAnimations()
    {
        if (!animControl || nonAttackingAnimations == null) return;

        int index;
        string key;
        if (psc.justJumped)
        {
            index = 2;
            key = "Jump";
        }
        else if (psc.justLanded || (psc.landingRecovery && animControl.IsPlaying("Landing")))
        {
            index = 3;
            key = "Landing";
        }
        else if (!psc.getGrounded())
        {
            if (animControl.IsPlaying("Jump")) return;
            index = 4;
            key = "AirIdle";
        }
        else if (psc.getMoving())
        {
            index = 1;
            key = "Walk";
        }
        else
        {
            if (animControl.IsPlaying("Jump")) return;
            index = 0;
            key = "Idle";
        }

        bool restartJump = psc.justJumped && animControl.IsPlaying("Jump");
        if (!restartJump && key == locomotionAnimation && animControl.IsPlaying(key)) return;
        if (index >= nonAttackingAnimations.Length || !nonAttackingAnimations[index]) return;

        animControl.AddClip(nonAttackingAnimations[index], key);
        if (restartJump)
        {
            animControl.Stop(key);
            animControl.Play(key);
        }
        else
        {
            animControl.CrossFade(key, 0.04f);
        }
        locomotionAnimation = key;
    }

    private void BeginMove(MoveDefinition move)
    {
        EndAttack();
        locomotionAnimation = null;
        if (animControl) animControl.Stop();

        isAnimatingAndAttacking = true;
        frameCount = Mathf.Max(0, move.frameTime);
        currentMove = move;
        projectileFired = false;

        if (animControl && idToAnimation.TryGetValue(move.animationID, out currentAnimation) && currentAnimation)
        {
            animControl.AddClip(currentAnimation, move.name);
            AnimationState state = animControl[move.name];
            state.speed = 0f;
            state.wrapMode = WrapMode.ClampForever;
            animControl.Play(move.name);
            SampleAttackPose();
        }
        SpawnProp(move);
        psc.setActionability(false);
    }

    private void SampleAttackPose()
    {
        if (!animControl || !currentAnimation) return;
        AnimationState state = animControl[currentMove.name];
        if (state == null) return;

        // Authored move frames drive the legacy clip and its attached hitboxes.
        state.normalizedTime = 1f - frameCount / (float)Mathf.Max(1, currentMove.frameTime);
        animControl.Sample();
    }

    private void AttackingChecks()
    {
        if (currentMove == null)
        {
            return;
        }

        SampleAttackPose();

        bool displacing = false;
        if (currentMove.hasDisplacement)
        {
            int firstFrame = Mathf.Max(currentMove.displacementStartFrame, currentMove.displacementEndFrame);
            int lastFrame = Mathf.Min(currentMove.displacementStartFrame, currentMove.displacementEndFrame);
            displacing = frameCount <= firstFrame && frameCount >= lastFrame;
            if (displacing)
            {
                int duration = firstFrame - lastFrame + 1;
                Vector2 direction = currentMove.displacementDirection;
                if (!psc.getFacingRight()) direction.x *= -1f;

                playerMove.DoDisplacement(direction.normalized, currentMove.displacementMagnitude / duration);
            }
        }
        psc.setDisplacement(displacing);

        if (currentMove.isProjectileMove && !projectileFired &&
            frameCount == Mathf.Clamp(currentMove.projectileFrame, 0, currentMove.frameTime))
        {
            projectileFired = true;
            FireProjectile(currentMove);
        }

        if (frameCount == 0)
        {
            EndAttack();
            psc.setActionability(true);
            return;
        }

        if (frameCount <= currentMove.cancelTime)
        {
            psc.setActionability(true);
        }

        UpdateMoveHitboxes();
        frameCount--;
    }

    private void UpdateMoveHitboxes()
    {
        if (!idToHitboxes.TryGetValue(currentMove.animationID, out MoveHitboxGroup group) ||
            group.hitboxes == null)
        {
            return;
        }

        activeHitboxesThisFrame.Clear();

        int count = Mathf.Min(
            currentMove.hitboxIDs?.Length ?? 0,
            Mathf.Min(
                currentMove.hitboxStartFrames?.Length ?? 0,
                currentMove.hitboxEndFrames?.Length ?? 0
            )
        );

        for (int i = 0; i < count; i++)
        {
            int hitboxId = currentMove.hitboxIDs[i];
            if (hitboxId < 0 || hitboxId >= group.hitboxes.Length)
            {
                continue;
            }

            int start = currentMove.hitboxStartFrames[i];
            int end = currentMove.hitboxEndFrames[i];

            // the countdown includes the higher frame and excludes the lower one
            if (frameCount <= Mathf.Max(start, end) && frameCount > Mathf.Min(start, end))
            {
                activeHitboxesThisFrame.Add(group.hitboxes[hitboxId]);
            }
        }

        if (count == 0 && group.hitboxes.Length > 0 && currentMove.IsLegacyHitboxActive(frameCount))
            activeHitboxesThisFrame.Add(group.hitboxes[0]);

        // combine windows before toggling in case they share a hitbox
        foreach (GameObject hitbox in group.hitboxes)
        {
            if (!hitbox)
            {
                continue;
            }

            bool shouldBeActive = activeHitboxesThisFrame.Contains(hitbox);
            if (hitbox.activeSelf != shouldBeActive)
            {
                hitbox.SetActive(shouldBeActive);
            }
        }
    }

    private void DisableCurrentHitboxes()
    {
        if (currentMove == null)
            return;

        if (idToHitboxes == null || !idToHitboxes.TryGetValue(currentMove.animationID, out MoveHitboxGroup group) || group.hitboxes == null)
            return;

        foreach (GameObject hitbox in group.hitboxes)
        {
            if (hitbox) hitbox.SetActive(false);
        }
    }

    public MoveDefinition getCurrentMove()
    {
        return currentMove;
    }

    private enum Secondary { None, Parry, Stunned, Block, Grab, Hold, Throw }
    private Secondary secondary;

    [Header("Parry (physics frames)")]
    [SerializeField, Range(1, 2)] private int parryFrames = 2;
    [SerializeField, Min(1)] private int parryAdvantageFrames = 12;
    [SerializeField, Min(0)] private int missedParryRecovery = 8;
    private int parryTicks, stunTicks, advantageTicks;
    public bool HasParryAdvantage => advantageTicks > 0;
    public bool IsParryStunned => secondary == Secondary.Stunned;

    [Header("Directional block")]
    [SerializeField, Range(1f, 359f)] private float shieldArc = 110f;
    [SerializeField, Min(0.05f)] private float shieldRadius = 0.9f;
    [SerializeField] private Transform shieldCenter;
    [Tooltip("Shield model with its outward face pointing along local +Z")]
    [SerializeField] private GameObject shieldPrefab;
    [SerializeField] private Material defaultShieldMaterial;
    [SerializeField, Range(0f, 1f)] private float shieldDeadzone = 0.2f;
    private GameObject shield;
    private Vector2 shieldAim;

    [Header("Throw")]
    [SerializeField] private Transform grabHoldPoint;
    [SerializeField, Min(1)] private int maxHoldFrames = 90;
    [SerializeField, Min(1)] private int throwRecoveryFrames = 15;
    [SerializeField, Min(0)] private float throwDamage = 6;
    [SerializeField, Min(1)] private int throwHitstun = 16;
    [SerializeField] private AnimationClip backThrowClip;
    private FighterMoves holder;
    private Player captive;
    private GrabBox captureBox;
    private int secondaryFrames;
    private int combatTick;
    private int captureTick = -1;
    private string locomotionAnimation;
    private readonly Dictionary<GameInput, int> consumedMovePresses = new Dictionary<GameInput, int>();
    private int consumedGrabFrame = -1;

    [Header("Move attachments")]
    [SerializeField] private Transform projectileOrigin;
    [SerializeField] private ProjectileSpawnPoint[] projectileSpawnPoints;
    [SerializeField] private Transform propSocket;
    private GameObject equippedProp;
    private bool projectileFired;

    private bool HumanInput => inputReader && !(aiController && aiController.enabled);
    private float Facing => psc.getFacingRight() ? 1f : -1f;
    internal Vector3 BlockCenter => shieldCenter ? shieldCenter.position : GetComponent<CharacterController>().bounds.center;

    private void SetSecondary(Secondary value)
    {
        secondary = value;
        psc.combatLocked = value != Secondary.None;
        psc.setGrabbing(value == Secondary.Grab);
        psc.setSuccessfulGrab(value == Secondary.Hold);
        if (grab && value != Secondary.Grab) grab.SetActive(false);
        if (shield && value != Secondary.Block) shield.SetActive(false);
        if (value != Secondary.None) locomotionAnimation = null;
    }

    private bool StartSecondary()
    {
        if (!HumanInput) return false;
        if (inputReader.WasPressed(GameInput.Parry))
        {
            EndAttack();
            psc.setActionability(true);
            SetSecondary(Secondary.Parry);
            parryTicks = Mathf.Clamp(parryFrames, 1, 2);
            psc.setParrying(true);
            secondaryFrames = missedParryRecovery;
            PlaySecondary(7, "Parry");
            return true;
        }
        int grabFrame = inputReader.FindPressedFrame(GameInput.Grab, 6);
        if (grabFrame > consumedGrabFrame)
        {
            consumedGrabFrame = grabFrame;
            EndAttack();
            psc.setActionability(true);
            SetSecondary(Secondary.Grab);
            PlaySecondary(5, "Grab");
            secondaryFrames = Mathf.Max(1, grabDuration);
            UpdateGrabWindow();
            secondaryFrames--;
            return true;
        }
        if (!inputReader.IsHeld(GameInput.Shield)) return false;
        EndAttack();
        psc.setActionability(true);
        SetSecondary(Secondary.Block);
        psc.setMovin(false);
        AimShield();
        return true;
    }

    private bool UpdateSecondary()
    {
        switch (secondary)
        {
            case Secondary.None: return false;
            case Secondary.Block:
                if (HumanInput && inputReader.WasPressed(GameInput.Parry))
                {
                    SetSecondary(Secondary.None);
                    return StartSecondary();
                }
                if (HumanInput && inputReader.IsHeld(GameInput.Shield))
                {
                    AimShield();
                    return true;
                }
                SetSecondary(Secondary.None);
                return false;
            case Secondary.Grab:
                break;
            case Secondary.Hold:
                if (combatTick == captureTick) break;
                bool pressed = HumanInput && (inputReader.WasPressed(GameInput.Attack) ||
                    inputReader.WasPressed(GameInput.Grab));
                if (--secondaryFrames <= 0 || pressed)
                {
                    consumedGrabFrame = inputReader ? inputReader.FindPressedFrame(GameInput.Grab, 6) : -1;
                    ThrowCaptive(HumanInput && inputReader.GetLeftStick().x * Facing < -0.4f);
                }
                break;
            case Secondary.Throw:
                if (--secondaryFrames <= 0) SetSecondary(Secondary.None);
                break;
        }
        return true;
    }

    // Trigger callbacks run after FixedUpdate. Even a one-tick parry spans one physics simulation.
    private void UpdateDefenseTimers()
    {
        if (secondary == Secondary.Grab)
        {
            if (secondaryFrames <= 0) SetSecondary(Secondary.None);
            else
            {
                UpdateGrabWindow();
                secondaryFrames--;
            }
        }
        if (advantageTicks > 0) advantageTicks--;
        if (psc.getParrying() && --parryTicks <= 0)
            psc.setParrying(false);
        if (secondary == Secondary.Parry && !psc.getParrying() && secondaryFrames-- <= 0)
            SetSecondary(Secondary.None);
        if (IsParryStunned && --stunTicks <= 0)
            SetSecondary(Secondary.None);
    }

    public bool Defends(Player attacker, Vector3 origin)
    {
        if (psc.getParrying())
        {
            if (secondary == Secondary.Parry)
            {
                SetSecondary(Secondary.None);
                psc.landingRecovery = false;
                advantageTicks = Mathf.Max(1, parryAdvantageFrames);
                if (attacker && attacker.Combat.isActiveAndEnabled)
                    attacker.Combat.Stagger(advantageTicks);
            }
            return true;
        }
        if (psc.getInvincible()) return true;
        Vector2 incoming = origin - BlockCenter;
        return secondary == Secondary.Block && incoming.sqrMagnitude > 0.000001f &&
            Vector2.Angle(shieldAim, incoming) <= shieldArc * 0.5f;
    }

    private void Stagger(int ticks)
    {
        InterruptCombat();
        stunTicks = ticks;
        SetSecondary(Secondary.Stunned);
    }

    private void AimShield()
    {
        Vector2 stick = inputReader.GetLeftStick();
        if (stick.sqrMagnitude <= shieldDeadzone * shieldDeadzone)
        {
            shieldAim = Vector2.right * Facing;
        }
        else
        {
            const float gateAngle = 45f;
            float angle = Mathf.Atan2(stick.y, stick.x) * Mathf.Rad2Deg;
            float snappedAngle = Mathf.Round(angle / gateAngle) * gateAngle * Mathf.Deg2Rad;
            shieldAim = new Vector2(Mathf.Cos(snappedAngle), Mathf.Sin(snappedAngle));
        }

        if (!shield)
        {
            if (shieldPrefab)
            {
                shield = Instantiate(shieldPrefab, transform, false);
            }
            else
            {
                shield = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                shield.transform.SetParent(transform, false);
                shield.transform.localScale = new Vector3(0.9f, 1.05f, 0.2f);
                MeshRenderer renderer = shield.GetComponent<MeshRenderer>();
                if (defaultShieldMaterial)
                {
                    renderer.sharedMaterial = defaultShieldMaterial;
                }
                else
                {
                    var properties = new MaterialPropertyBlock();
                    var color = new Color(0.12f, 0.65f, 1f);
                    properties.SetColor("_BaseColor", color);
                    properties.SetColor("_Color", color);
                    renderer.SetPropertyBlock(properties);
                }
            }

            shield.name = "Directional Shield";
            foreach (Collider collider in shield.GetComponentsInChildren<Collider>(true))
                collider.enabled = false;
        }

        UpdateShieldPose();
        shield.SetActive(true);
    }

    private void UpdateShieldPose()
    {
        Vector3 outward = shieldAim;
        Vector3 tangent = new Vector3(-shieldAim.y, shieldAim.x, 0f);
        shield.transform.SetPositionAndRotation(
            BlockCenter + outward * shieldRadius,
            Quaternion.LookRotation(outward, tangent));
    }

    private void LateUpdate()
    {
        if (secondary == Secondary.Block && shield) UpdateShieldPose();
    }

    private void UpdateGrabWindow()
    {
        int high = Mathf.Max(grabboxStart, grabboxEnd);
        int low = Mathf.Min(grabboxStart, grabboxEnd);
        if (grab) grab.SetActive(secondaryFrames <= high && secondaryFrames > low);
    }

    public void TryCapture(Player victim, GrabBox box)
    {
        if (secondary != Secondary.Grab || !victim.Combat.isActiveAndEnabled) return;
        FighterMoves target = victim.Combat;
        if (target.psc.getGettingGrabbed() || target.psc.getInvincible() || target.psc.getParrying()) return;

        target.InterruptCombat();
        target.playerMove.resetCombatMotion();
        captive = victim;
        target.holder = this;
        captureBox = box;
        target.playerMove.takeInGrabPosition(grabHoldPoint ? grabHoldPoint : box.transform);
        target.psc.setGettingGrabbed(true);
        captureTick = combatTick;
        secondaryFrames = Mathf.Max(1, maxHoldFrames);
        SetSecondary(Secondary.Hold);
    }

    private void ThrowCaptive(bool back)
    {
        Player victim = captive;
        if (!victim || !captureBox) { ReleaseCaptive(); return; }
        Vector2 launch = captureBox.launchDirection;
        if (launch == Vector2.zero) launch = new Vector2(1f, 0.35f);
        launch.x = Mathf.Max(0.01f, Mathf.Abs(launch.x)) * Facing * (back ? -1f : 1f);
        launch = launch.normalized * (captureBox.launchForce > 0 ? captureBox.launchForce : 12f);
        ReleaseCaptive();
        SetSecondary(Secondary.Throw);
        secondaryFrames = Mathf.Max(1, throwRecoveryFrames);
        if (back && !backThrowClip) psc.setFacingRight(!psc.getFacingRight());
        PlaySecondary(6, "Throw", back ? backThrowClip : null);
        victim.ApplyHit(throwDamage, launch, throwHitstun);
    }

    private void ReleaseCaptive()
    {
        if (captive)
        {
            captive.Combat.holder = null;
            captive.Combat.psc.setGettingGrabbed(false);
            captive.Combat.playerMove.takeInGrabPosition(null);
        }
        captive = null;
        captureBox = null;
        if (secondary == Secondary.Hold) SetSecondary(Secondary.None);
    }

    private void PlaySecondary(int index, string key, AnimationClip clip = null)
    {
        if (!clip && nonAttackingAnimations != null && index < nonAttackingAnimations.Length)
            clip = nonAttackingAnimations[index];
        if (!clip || !animControl) return;
        animControl.AddClip(clip, key);
        animControl[key].wrapMode = index == 5 ? WrapMode.ClampForever : WrapMode.Once;
        animControl.Play(key);
    }

    private void SpawnProp(MoveDefinition move)
    {
        if (!move.propPrefab) return;
        Transform socket = propSocket ? propSocket : animControl.transform;
        equippedProp = Instantiate(move.propPrefab, socket, false);
        equippedProp.transform.localPosition = move.propLocalPosition;
        equippedProp.transform.localRotation = Quaternion.Euler(move.propLocalEulerAngles);
    }

    private void FireProjectile(MoveDefinition move)
    {
        if (!move.projectilePrefab) return;
        Transform origin = GetProjectileOrigin(move.projectileSpawnPoint);
        Vector3 position = origin ? origin.position : BlockCenter + Vector3.right * Facing;
        FighterProjectile shot = Instantiate(move.projectilePrefab, position, move.projectilePrefab.transform.rotation);
        shot.Launch(GetComponent<Player>(), Facing, move.hitStun);
    }

    private Transform GetProjectileOrigin(string spawnPoint)
    {
        if (!string.IsNullOrWhiteSpace(spawnPoint) && projectileSpawnPoints != null)
        {
            foreach (ProjectileSpawnPoint point in projectileSpawnPoints)
            {
                if (point != null && point.origin && point.id == spawnPoint)
                    return point.origin;
            }
        }

        return projectileOrigin;
    }

    [System.Serializable]
    private class ProjectileSpawnPoint
    {
        public string id;
        public Transform origin;
    }

    private void EndAttack()
    {
        if (isAnimatingAndAttacking)
        {
            DisableCurrentHitboxes();
            if (animControl && currentMove) animControl.Stop(currentMove.name);
        }
        if (equippedProp)
        {
            equippedProp.SetActive(false);
            Destroy(equippedProp);
            equippedProp = null;
        }
        isAnimatingAndAttacking = false;
        currentMove = null;
        frameCount = 0;
        psc.setDisplacement(false);
    }

    public void InterruptCombat()
    {
        if (holder) holder.ReleaseCaptive();
        ReleaseCaptive();
        EndAttack();
        if (animControl) animControl.Stop();
        SetSecondary(Secondary.None);
        psc.setParrying(false);
        advantageTicks = 0;
        psc.setActionability(true);
    }



    private void OnDisable()
    {
        if (psc) InterruptCombat();
    }

}


[System.Serializable]
public class MoveHitboxGroup
{
    public int animationID;
    public GameObject[] hitboxes;
}