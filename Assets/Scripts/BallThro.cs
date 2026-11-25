using System.Collections.Generic;
using UnityEngine;

public class BallThro : MonoBehaviour
{
    private enum BallState
    {
        Orbiting,
        Flying,
        Returning
    }

    private const float WallClearance = 0.01f;
    private const float DefaultWallBounciness = 0.85f;

    [SerializeField] private Transform ball;
    [SerializeField] private float rotationSpeed = 120.0f;
    [SerializeField, Min(0.01f)] private float throwSpeed = 7.0f;
    [SerializeField, Min(0.01f)] private float chainLength = 4.0f;
    [SerializeField, Min(0.01f)] private float returnSpeed = 9.0f;
    [SerializeField, Min(0f)] private float returnTurnSpeed = 90f;
    [SerializeField, Min(0.01f)] private float maxThrowTime = 0.75f;
    [SerializeField, Min(0f)] private float knockbackImpulse = 4f;
    [SerializeField, Min(1f)] private float maxChargeMultiplier = 1.6f;
    [SerializeField, ColorUsage(false)] private Color fullChargeColor = new Color(1f, 0.8f, 0.1f, 1f);
    [SerializeField] private LayerMask opponentLayers;
    [SerializeField] private LayerMask wallLayers;

    private BallState state;
    private float orbitRadius;
    private Vector3 orbitLocalPosition;
    private float throwTimeRemaining;
    private Vector3 flightPosition;
    private Vector2 flightVelocity;
    private float flightKnockbackImpulse;
    private LineRenderer chainLine;
    private CircleCollider2D ballCollider;
    private SpriteRenderer ballSprite;
    private Color baseBallColor;
    private readonly List<RaycastHit2D> hits = new List<RaycastHit2D>(4);
    private readonly List<Vector3> flightWaypoints = new List<Vector3>(4);

    public bool CanThrow => isActiveAndEnabled && state == BallState.Orbiting && ball != null;

    public Vector2 AimDirection => BallOffset.normalized;
    public LayerMask WallLayers => wallLayers;

    private Vector2 BallOffset => ball != null ? (Vector2)(ball.position - transform.position) : Vector2.zero;


    private void Awake()
    {
        if (ball == null || ball.parent != transform)
        {
            enabled = false;
            return;
        }

        if ((Vector2)ball.localPosition == Vector2.zero)
        {
            Vector3 localPosition = ball.localPosition;
            localPosition.x = 1f;
            ball.localPosition = localPosition;
        }

        orbitLocalPosition = ball.localPosition;
        flightPosition = ball.position;
        ballCollider = ball.GetComponent<CircleCollider2D>();
        chainLine = GetComponent<LineRenderer>();
        ballSprite = ball.GetComponent<SpriteRenderer>();
        if (ballSprite != null)
        {
            baseBallColor = ballSprite.color;
        }

        if (chainLine != null)
        {
            chainLine.useWorldSpace = true;
            chainLine.positionCount = 2;
        }
    }

    public void SetChargeVisual(float chargeAmount)
    {
        if (ballSprite == null)
        {
            return;
        }

        Color tint = Color.Lerp(baseBallColor, fullChargeColor, chargeAmount);
        tint.a = baseBallColor.a;
        ballSprite.color = tint;
    }

    private void OnDisable()
    {
        SetChargeVisual(0f);
    }

    public bool TryThrow() => TryThrow(0f);

    public bool TryThrow(float chargeAmount)
    {
        if (!CanThrow)
        {
            return false;
        }

        Vector2 offset = BallOffset;
        if (offset == Vector2.zero)
        {
            return false;
        }

        float distance = offset.magnitude;
        if (distance >= chainLength)
        {
            return false;
        }

        Vector3 center = transform.position;
        center.z = ball.position.z;
        if (TryGetHitPosition(center, ball.position, wallLayers.value, out _, out _))
        {
            return false;
        }

        orbitRadius = distance;
        float power = Mathf.Lerp(1f, maxChargeMultiplier, Mathf.Clamp01(chargeAmount));
        flightVelocity = offset.normalized * (throwSpeed * power);
        flightKnockbackImpulse = knockbackImpulse * power;
        throwTimeRemaining = maxThrowTime;
        flightPosition = ball.position;
        flightWaypoints.Clear();
        flightWaypoints.Add(flightPosition);
        state = BallState.Flying;
        SetChargeVisual(0f);
        return true;
    }

    private void LateUpdate()
    {
        switch (state)
        {
            case BallState.Orbiting:
                OrbitBall();
                break;

            case BallState.Flying:
                FlyBall();
                break;

            case BallState.Returning:
                ReturnBall();
                break;
        }

        if (chainLine != null)
        {
            chainLine.SetPosition(0, transform.position);
            chainLine.SetPosition(1, ball.position);
        }
    }

    private void OrbitBall()
    {
        transform.Rotate(0f, 0f, rotationSpeed * Time.deltaTime);

        Vector3 target = transform.TransformPoint(orbitLocalPosition);
        Vector3 center = transform.position;
        center.z = target.z;
        TryGetHitPosition(center, target, wallLayers.value, out Vector3 orbitTarget, out _);

        // 壁で軌道が狭まったあとも、玉を今の位置から少しずつ動かす。
        float orbitStep = Vector3.Distance(flightPosition, ball.position);
        float step = Mathf.Max(orbitStep, returnSpeed * Time.deltaTime);
        Vector3 destination = Vector3.MoveTowards(flightPosition, orbitTarget, step);
        TryGetHitPosition(flightPosition, destination, wallLayers.value, out Vector3 position, out _);
        SetFlightPosition(position);
    }

    private void FlyBall()
    {
        Vector2 offset = (Vector2)(flightPosition - transform.position);
        float chainSpace = chainLength * chainLength - offset.sqrMagnitude;
        if (chainSpace <= 0f)
        {
            SetFlightPosition(flightPosition);
            state = BallState.Returning;
            return;
        }

        float stepTime = Mathf.Min(Time.deltaTime, throwTimeRemaining);
        throwTimeRemaining -= stepTime;
        Vector2 direction = flightVelocity.normalized;

        // 飛行方向と鎖の限界円が交わる位置までに移動を収める。
        float along = Vector2.Dot(offset, direction);
        float distanceToLimit = Mathf.Sqrt(along * along + chainSpace) - along;
        float travelDistance = flightVelocity.magnitude * stepTime;
        Vector3 destination = flightPosition
            + (Vector3)(direction * Mathf.Min(travelDistance, distanceToLimit));

        bool hit = TryGetHitPosition(
            flightPosition, destination, opponentLayers.value | wallLayers.value,
            out Vector3 position, out RaycastHit2D contact);
        SetFlightPosition(position);

        bool hitWall = hit && IsWall(contact.collider);
        bool hitOpponent = hit && !hitWall;
        if (hitWall)
        {
            if (position != flightWaypoints[flightWaypoints.Count - 1])
            {
                flightWaypoints.Add(position);
            }

            BounceOffWall(contact);
        }
        else if (hitOpponent)
        {
            Rigidbody2D opponentBody = contact.rigidbody;
            if (opponentBody != null && opponentBody.bodyType == RigidbodyType2D.Dynamic)
            {
                opponentBody.AddForce(direction * flightKnockbackImpulse, ForceMode2D.Impulse);
            }
        }
        bool reachedChainLimit = !hit && travelDistance >= distanceToLimit;
        if (hitOpponent || reachedChainLimit || throwTimeRemaining <= 0f)
        {
            state = BallState.Returning;
        }
    }

    private void SetFlightPosition(Vector3 position)
    {
        flightPosition = position;
        ball.position = position;
    }

    private bool TryGetHitPosition(
        Vector3 start, Vector3 destination, int layers,
        out Vector3 hitPosition, out RaycastHit2D contact)
    {
        hitPosition = destination;
        contact = default;
        if (layers == 0 || ballCollider == null || !ballCollider.enabled)
        {
            return false;
        }

        Vector2 movement = (Vector2)(destination - start);
        float distance = movement.magnitude;
        if (distance <= 0f)
        {
            return false;
        }

        // Transform で動いた相手の位置をコライダーへ反映してから調べる。
        Physics2D.SyncTransforms();
        Bounds bounds = ballCollider.bounds;
        Vector2 castOrigin = (Vector2)(bounds.center - ball.position + start);
        float radius = Mathf.Max(bounds.extents.x, bounds.extents.y);
        Vector2 direction = movement / distance;

        ContactFilter2D filter = new ContactFilter2D { useTriggers = true };
        filter.SetLayerMask(layers);

        int hitCount = Physics2D.CircleCast(
            castOrigin, radius, direction, filter, hits, distance);

        Transform owner = transform.parent != null ? transform.parent : transform;
        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit2D hit = hits[i];
            if (hit.collider == null || hit.collider.transform.IsChildOf(owner))
            {
                continue;
            }

            float stopDistance = IsWall(hit.collider)
                ? Mathf.Max(0f, hit.distance - WallClearance)
                : hit.distance;
            hitPosition = start + (Vector3)(direction * stopDistance);
            contact = hit;
            return true;
        }

        return false;
    }

    private bool IsWall(Collider2D collider)
    {
        return collider != null && (wallLayers.value & (1 << collider.gameObject.layer)) != 0;
    }

    private void BounceOffWall(RaycastHit2D contact)
    {
        float normalSpeed = Vector2.Dot(flightVelocity, contact.normal);
        if (normalSpeed < 0f)
        {
            float bounciness = Mathf.Max(0f, GetWallBounciness(contact.collider));
            flightVelocity -= (1f + bounciness) * normalSpeed * contact.normal;
        }
    }

    private float GetWallBounciness(Collider2D wall)
    {
        PhysicsMaterial2D ballMaterial = ballCollider.sharedMaterial;
        PhysicsMaterial2D wallMaterial = wall.sharedMaterial;
        if (wallMaterial == null)
        {
            return ballMaterial != null ? ballMaterial.bounciness : DefaultWallBounciness;
        }

        if (ballMaterial == null)
        {
            return wallMaterial.bounciness;
        }

        return PhysicsMaterial2D.GetCombinedValues(
            ballMaterial.bounciness, wallMaterial.bounciness,
            ballMaterial.bounceCombine, wallMaterial.bounceCombine);
    }

    private void ReturnBall()
    {
        float speed = Mathf.Max(0.01f, returnSpeed);
        float step = speed * Time.deltaTime;
        if (step <= 0f)
        {
            return;
        }

        Vector3 center = transform.position;
        center.z = flightPosition.z;
        int walls = wallLayers.value;
        if (TryGetHitPosition(center, flightPosition, walls, out _, out _))
        {
            // 戻り道に壁がある間は、飛んだ経路を逆にたどる。
            int last = flightWaypoints.Count - 1;
            if (last >= 0)
            {
                Vector3 waypoint = flightWaypoints[last];
                Vector3 nextPosition = Vector3.MoveTowards(flightPosition, waypoint, step);
                TryGetHitPosition(flightPosition, nextPosition, walls, out Vector3 position, out _);
                SetFlightPosition(position);
                if (position == waypoint)
                {
                    flightWaypoints.RemoveAt(last);
                }
            }
            return;
        }

        Vector2 offset = (Vector2)(flightPosition - center);
        float distanceToOrbit = Mathf.Max(0f, offset.magnitude - orbitRadius);
        float moveDistance = Mathf.Min(step, distanceToOrbit);
        Vector3 inwardPosition = flightPosition - (Vector3)(offset.normalized * moveDistance);

        float turnBlend = 1f - Mathf.Clamp01(distanceToOrbit / (orbitRadius * 3f));
        float turnAngle = returnTurnSpeed * turnBlend * (moveDistance / speed)
            * Mathf.Sign(rotationSpeed);
        Quaternion turn = Quaternion.AngleAxis(turnAngle, Vector3.forward);
        Vector3 curvedPosition = center + turn * (inwardPosition - center);
        Vector3 destination = Vector3.MoveTowards(flightPosition, curvedPosition, step);

        if (TryGetHitPosition(flightPosition, destination, walls, out _, out _)
            || TryGetHitPosition(center, destination, walls, out _, out _))
        {
            destination = inwardPosition;
        }

        SetFlightPosition(destination);
        if (Vector2.Distance(center, destination) <= orbitRadius + 0.0001f)
        {
            // 玉が戻った方向から、そのまま周回を始める。
            Vector2 localDirection = ((Vector2)ball.localPosition).normalized;
            if (localDirection != Vector2.zero)
            {
                float localRadius = ((Vector2)orbitLocalPosition).magnitude;
                orbitLocalPosition.x = localDirection.x * localRadius;
                orbitLocalPosition.y = localDirection.y * localRadius;
            }
            state = BallState.Orbiting;
        }
    }
}