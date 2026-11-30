using UnityEngine;

// Author the prefab facing world +X. A swept sphere supplies the hit volume.
public class FighterProjectile : MonoBehaviour
{
    [SerializeField, Min(0f)] private float speed = 12f;
    [SerializeField, Min(0.001f)] private float radius = 0.2f;
    [SerializeField, Min(0.01f)] private float lifetime = 3f;
    [SerializeField] private Vector2 travelDirection = Vector2.right;
    [SerializeField, Min(0f)] private float damage = 5f;
    [SerializeField] private Vector2 knockback = new Vector2(8f, 3f);
    [SerializeField] private LayerMask hurtboxLayers = ~0;
    [SerializeField] private LayerMask solidLayers;

    private Player owner;
    private Vector2 trajectory;
    private Vector2 launchForce;
    private int stun;
    private float remaining;
    private bool flying;

    public void Launch(Player shooter, float facing, int hitstun)
    {
        owner = shooter;
        trajectory = travelDirection == Vector2.zero ? Vector2.right : travelDirection.normalized;
        trajectory.x *= facing;
        launchForce = new Vector2(knockback.x * facing, knockback.y);
        if (facing < 0f) transform.rotation = Quaternion.Euler(0f, 180f, 0f) * transform.rotation;
        stun = hitstun;
        remaining = lifetime;
        flying = true;
    }

    private void FixedUpdate()
    {
        if (!flying) return;
        Vector3 start = transform.position;
        int mask = hurtboxLayers.value | solidLayers.value;
        foreach (Collider overlap in Physics.OverlapSphere(start, radius, mask, QueryTriggerInteraction.Collide))
        {
            if (FindContact(overlap, out Player target))
            {
                Impact(target, start);
                return;
            }
        }

        float step = speed * Mathf.Min(Time.fixedDeltaTime, remaining);
        RaycastHit[] hits = Physics.SphereCastAll(start, radius, trajectory, step, mask, QueryTriggerInteraction.Collide);
        float closest = float.PositiveInfinity;
        Player nearest = null;
        foreach (RaycastHit hit in hits)
        {
            if (hit.distance >= closest || !FindContact(hit.collider, out Player target)) continue;
            closest = hit.distance;
            nearest = target;
        }
        if (closest < float.PositiveInfinity)
        {
            Impact(nearest, start + (Vector3)trajectory * closest);
            return;
        }

        transform.position += (Vector3)trajectory * step;
        remaining -= Time.fixedDeltaTime;
        if (remaining <= 0f) Destroy(gameObject);
    }

    private bool FindContact(Collider collider, out Player target)
    {
        target = null;
        if (collider.transform.IsChildOf(transform) || (owner && collider.transform.IsChildOf(owner.transform))) return false;
        if (collider.TryGetComponent(out NeoHurtbox hurt))
        {
            target = hurt.getPlayer();
            return target && target != owner && (hurtboxLayers.value & (1 << collider.gameObject.layer)) != 0;
        }
        return !collider.isTrigger && !collider.GetComponentInParent<Player>() &&
            (solidLayers.value & (1 << collider.gameObject.layer)) != 0;
    }

    private void Impact(Player target, Vector3 position)
    {
        flying = false;
        if (target)
        {
            // Aim checks use the incoming trajectory even when the shooter has crossed sides.
            Vector3 origin = target.Combat.BlockCenter - (Vector3)trajectory;
            target.ReceiveStrike(owner, origin, damage, launchForce, stun);
        }
        transform.position = position;
        Destroy(gameObject);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, radius);
    }
}
