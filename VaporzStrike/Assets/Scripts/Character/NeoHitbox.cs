using System.Collections.Generic;
using UnityEngine;

public class NeoHitbox : MonoBehaviour
{
    [SerializeField] private float damage = 5;
    [SerializeField] private float knockback = 10f;
    [SerializeField] private Vector2 direction;
    [SerializeField] private Player player;
    private readonly HashSet<Player> hits = new HashSet<Player>();

    private void OnEnable()
    {
        if (!player) player = GetComponentInParent<Player>();
        GetComponent<Collider>().enabled = true;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!isActiveAndEnabled || !player || !other.TryGetComponent(out NeoHurtbox hurt)) return;
        Player target = hurt.getPlayer();
        MoveDefinition move = player.getCurrentMove();
        if (!move || !target || target == player || !hits.Add(target)) return;

        Vector2 launch = direction;
        if (!player.getFacingRight()) launch.x *= -1f;
        Vector3 origin = GetComponent<Collider>().bounds.center;
        if (((Vector2)(origin - target.Combat.BlockCenter)).sqrMagnitude < 0.0001f)
            origin = player.Combat.BlockCenter;
        target.ReceiveStrike(player, origin, damage, launch * knockback, move.hitStun);
    }

    private void OnDisable() => hits.Clear();
}
