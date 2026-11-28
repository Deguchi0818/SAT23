using UnityEngine;

public class BallHit : MonoBehaviour
{
    [SerializeField] private BallThrow ballThrow;
    [SerializeField] private Rigidbody2D owner;

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (ballThrow == null || !ballThrow.IsFlying) return;

        Rigidbody2D target = collision.rigidbody;
        if (target == null || target == owner) return;

        if (target.TryGetComponent(out BallHit otherBall))
        {
            ballThrow.ResolveBallContact(otherBall.ballThrow);
            return;
        }

        if (!target.CompareTag("Fighter")) return;

        BallThrow defender = target.GetComponentInChildren<BallThrow>();
        if (defender != null && defender.IsSpawnProtected) return;

        Vector2 direction =
            (target.position - (Vector2)transform.position).normalized;

        target.AddForce(direction * ballThrow.KnockbackPower, ForceMode2D.Impulse);
        ballThrow.ReportHit(target);
    }


}