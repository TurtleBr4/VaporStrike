using System;
using UnityEngine;

public class Player : MonoBehaviour
{
    [Header("Information")]
    [SerializeField] private string Name;
    [SerializeField] private float Percent;
    [SerializeField] private int stocks = 3;
    [SerializeField] private int playerID;
    [Header("References")]
    [SerializeField] PlayerStateController playerState;
    [SerializeField] PlayerMovement playerMove;
    [SerializeField] FighterMoves moves;
    [SerializeField] private PlayerData playerData;

    private void Start()
    {
        if (playerData && playerData.grabboxDuration > 0 && playerData.grabboxStartFrame != playerData.grabboxEndFrame)
        {
            moves.grabboxStart = playerData.grabboxStartFrame;
            moves.grabboxEnd = playerData.grabboxEndFrame;
            moves.grabDuration = playerData.grabboxDuration;
        }
        stocks = 3;

    }

    private void Update()
    {
        if (HUD.instance != null)
        {
            if (playerID == 0)
            {
                HUD.instance.p1Percent.value = Percent;
            }
            if (playerID == 1)
            {
                HUD.instance.p2Percent.value = Percent;
                GetComponent<AiAgent>().enabled = GameManager.instance.isTraining && HUD.instance.control == HUD.PracticeControl.AI;
            }
        }
        else
        {
            Debug.Log("HUD is null");
        }
    }

    public int GetStocks()
    {
        return stocks;
    }
    public void takeDamage(float dmg, Vector2 direction, int hitstun)
    {
        ReceiveStrike(null, transform.position - (Vector3)direction, dmg, direction, hitstun);
    }

    public FighterMoves Combat => moves;

    public void ReceiveStrike(Player attacker, Vector3 origin, float damage, Vector2 launch, int hitstun)
    {
        if (moves.Defends(attacker, origin)) return;
        ApplyHit(damage, launch, hitstun);
    }

    public void ApplyHit(float damage, Vector2 launch, int hitstun)
    {
        moves.InterruptCombat();
        Percent += damage;
        VFXManager.instance.SpawnVFX(this.transform.position);
        if (hitstun > 0 || launch.sqrMagnitude > 0f)
            playerMove.TakeKnockback(launch, hitstun, Percent);
    }

    // Retain the original entry points for prefab events and older callers.
    public void getGrabbed(Transform position)
    {
        if (!position) return;
        GrabBox box = position.GetComponentInParent<GrabBox>();
        Player source = position.GetComponentInParent<Player>();
        if (box && source && source != this) source.Combat.TryCapture(this, box);
    }

    public void doAGrab()
    {
        // Capture and both fighters' state now change together inside TryCapture.
    }

    public MoveDefinition getCurrentMove()
    {
        return moves.getCurrentMove();
    }

    public void takeInPlayerData(PlayerData data)
    {

    }

    public void doBlastZoneDeath()
    {
        moves.InterruptCombat();
        playerMove.resetCombatMotion();
        stocks--;
        Percent = 0;
    }

    public bool getFacingRight()
    {
        return playerState.getFacingRight();
    }

    public int getPlayerID()
    {
        return playerID;
    }
    public void setPlayerID(int num)
    {
        playerID = num;
    }

    public PlayerData getPlayerData()
    {
        return playerData;
    }
}
