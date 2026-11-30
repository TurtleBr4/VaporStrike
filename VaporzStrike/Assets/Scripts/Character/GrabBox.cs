using UnityEngine;

public class GrabBox : MonoBehaviour
{
    [SerializeField] private Player player;
    public Vector2 launchDirection = new Vector2(1f, 0.35f);
    public float launchForce = 12f;

    private void OnEnable()
    {
        if (!player) player = GetComponentInParent<Player>();
        GetComponent<BoxCollider>().enabled = true;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!isActiveAndEnabled || !player || !other.TryGetComponent(out NeoHurtbox hurt)) return;
        Player victim = hurt.getPlayer();
        if (victim && victim != player) player.Combat.TryCapture(victim, this);
    }
}
