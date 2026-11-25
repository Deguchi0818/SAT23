using UnityEngine;

namespace SAT23.Duel
{
    [RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D))]
    public sealed class DuelFighter : MonoBehaviour
    {
        [SerializeField] private BallThro hammer;
        [SerializeField] private SpriteRenderer ballSprite;

        [SerializeField] private float driftSpeed = 0.65f;
        [SerializeField] private float dashDistance = 0.65f;
        [SerializeField, Min(0.01f)] private float dashDuration = 0.12f;
        [SerializeField, Min(0.01f)] private float chargeDuration = 0.8f;
        [SerializeField] private float chargeOrbit = 0.12f;

        private readonly RaycastHit2D[] obstacles = new RaycastHit2D[8];

        private Rigidbody2D body;
        private CircleCollider2D shape;
        private Color idleColor;
        private Vector2 center;
        private Vector2 dashDirection;
        private Vector2 anchor;
        private float pressedAt;
        private float dashLeft;
        private bool held;

        public Vector2 Position => body.position;
        public Vector2 Aim => hammer.AimDirection;
        public Vector2 BallPosition => ballSprite.transform.position;
        public float DashDistance => dashDistance;
        public bool Armed => held;
        public bool Ready => hammer.CanThrow && !Staggered;

        public float Charge => held
            ? Mathf.Clamp01((Time.time - pressedAt - dashDuration) / chargeDuration)
            : 0f;

        private bool Staggered => body.linearVelocity.sqrMagnitude > 0.0225f;

        public void Prepare(Vector2 ringCenter, Color color, bool faceLeft)
        {
            center = ringCenter;
            body = GetComponent<Rigidbody2D>();
            shape = GetComponent<CircleCollider2D>();

            idleColor = Color.Lerp(color, Color.white, 0.4f);
            GetComponent<SpriteRenderer>().color = color;
            ballSprite.color = idleColor;

            if (faceLeft)
                hammer.transform.Rotate(0f, 0f, 180f);
        }

        public void Press()
        {
            if (held || !Ready) return;

            held = true;
            pressedAt = Time.time;
            dashDirection = Aim;
            dashLeft = dashDuration;
            anchor = Position;
        }

        public void Release()
        {
            if (held && Ready)
                hammer.TryThrow(Charge);

            CancelCharge();
        }

        public void CancelCharge()
        {
            held = false;
            dashLeft = 0f;
            ballSprite.color = idleColor;
        }

        private void Update()
        {
            if (held && !Ready)
                CancelCharge();

            if (held)
                ballSprite.color = Color.Lerp(idleColor, Color.yellow, Charge);
        }

        private void FixedUpdate()
        {
            if (!Ready)
            {
                if (held) CancelCharge();
                return;
            }

            float dt = Time.fixedDeltaTime;

            if (dashLeft > 0f)
            {
                float step = Mathf.Min(dt, dashLeft);
                Walk(dashDirection * (dashDistance * step / dashDuration));
                dashLeft -= step;
                anchor = Position;
            }
            else if (held)
            {
                // 溜め中は、踏み込みを終えた位置の周囲で小さく揺れる。
                Vector2 goal = anchor + Aim * (chargeOrbit * Charge);
                Walk(Vector2.ClampMagnitude(goal - Position, 2f * dt));
            }
            else
            {
                Walk(Vector2.ClampMagnitude(center - Position, driftSpeed * dt));
            }
        }

        private void Walk(Vector2 delta)
        {
            float distance = delta.magnitude;
            if (distance < 0.00001f) return;

            Vector2 direction = delta / distance;

            var filter = new ContactFilter2D { useTriggers = false };
            filter.SetLayerMask(hammer.WallLayers.value | (1 << gameObject.layer));

            int count = shape.Cast(direction, filter, obstacles, distance + 0.01f);

            for (int i = 0; i < count; i++)
            {
                RaycastHit2D hit = obstacles[i];
                if (hit.rigidbody == body) continue;

                // 密着した相手から離れる方向には移動できる。
                Vector2 toObstacle = (Vector2)hit.collider.bounds.center - Position;
                if (hit.distance == 0f && Vector2.Dot(direction, toObstacle) <= 0f)
                    continue;

                distance = Mathf.Min(distance, Mathf.Max(0f, hit.distance - 0.01f));
            }

            body.position += direction * distance;
        }

        public void Finish()
        {
            CancelCharge();
            hammer.enabled = false;
            body.linearVelocity = Vector2.zero;
            body.angularVelocity = 0f;
            body.simulated = false;
            enabled = false;
        }
    }
}