using UnityEngine;

[CreateAssetMenu(
    fileName = "New Move",
    menuName = "Moves"
)]
public class MoveDefinition : ScriptableObject
{
    [Header("Move")]
    public string moveName;

    [Header("Input")]
    public GameInput button;

    public InputDirection direction =
        InputDirection.Neutral;

    [Header("Input Forgiveness")]
    [Min(0)]
    public int directionWindow = 6;

    [Min(0)]
    public int buttonWindow = 6;

    [Min(0)]
    public int bufferDuration = 8;

    [Header("Animation Data")]
    public int animationID = 0;

    [Header("Data")]
    [Tooltip("Air-only move. Ground specials also work in the air as a fallback.")]
    public bool isAirMove = false;

    public bool CanUseWhileGrounded(bool grounded)
    {
        return grounded ? !isAirMove : isAirMove || button == GameInput.Special;
    }

    internal int GetInputPriority(InputDirection pressedDirection)
    {
        int directionPriority = direction == pressedDirection ? 2 :
            direction == InputDirection.Neutral ? 0 : 1;

        // Prefer a dedicated aerial version when direction matches equally well.
        return directionPriority * 2 + (isAirMove ? 1 : 0);
    }

    public int frameTime; // Includes end lag.
    public int hitStun;
    public int cancelTime; // Frame when the player can act again. 0 means no cancel.
    public bool hasDisplacement = false;

    [Header("Displacement")]
    public Vector2 displacementDirection;
    public float displacementMagnitude;
    public int displacementStartFrame;
    public int displacementEndFrame;

    [Header("Projectile")]
    public bool isProjectileMove;
    public FighterProjectile projectilePrefab;
    [Tooltip("Remaining move frames when the projectile appears")]
    [Min(0)] public int projectileFrame;
    [Tooltip("ID of a projectile spawn point on FighterMoves. Leave blank to use its default origin.")]
    public string projectileSpawnPoint;

    [Header("Prop")]
    public GameObject propPrefab;
    public Vector3 propLocalPosition;
    public Vector3 propLocalEulerAngles;

    [Header("Hitboxes")]
    public int[] hitboxIDs;
    public int[] hitboxStartFrames;
    public int[] hitboxEndFrames;

    [SerializeField, HideInInspector] private int hitboxStartFrame;
    [SerializeField, HideInInspector] private int hitboxEndFrame;

    internal bool IsLegacyHitboxActive(int remainingFrames)
    {
        return remainingFrames <= Mathf.Max(hitboxStartFrame, hitboxEndFrame) &&
            remainingFrames > Mathf.Min(hitboxStartFrame, hitboxEndFrame);
    }
}