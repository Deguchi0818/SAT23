using System.Collections.Generic;
using UnityEngine;

public class BallThro : MonoBehaviour
{
    private enum BallState
    {
        Orbiting,
        Extending,
        Returning
    }

    [SerializeField] private Transform ball;
    [SerializeField] private float rotationSpeed = 120.0f;
    [SerializeField, Min(0.01f)] private float throwSpeed = 7.0f;
    [SerializeField, Min(0.01f)] private float chainLength = 4.0f;
    [SerializeField, Min(0.01f)] private float returnSpeed = 9.0f;
    [SerializeField, Min(0.01f)] private float maxThrowTime = 0.75f;
    [SerializeField] private LayerMask opponentLayers;

    private BallState state;
    private float orbitRadius;
    private Vector2 throwDirection;
    private float throwDistance;
    private float throwTimeRemaining;
    private LineRenderer chainLine;
    private CircleCollider2D ballCollider;
    private readonly List<RaycastHit2D> opponentHits = new List<RaycastHit2D>(4);

    public bool CanThrow => isActiveAndEnabled && state == BallState.Orbiting && ball != null;

    public Vector2 AimDirection => BallOffset.normalized;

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

        ballCollider = ball.GetComponent<CircleCollider2D>();
        chainLine = GetComponent<LineRenderer>();

        if (chainLine != null)
        {
            chainLine.useWorldSpace = true;
            chainLine.positionCount = 2;
        }
    }

    public bool TryThrow()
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

        orbitRadius = distance;
        throwDirection = offset.normalized;
        throwDistance = distance;
        throwTimeRemaining = maxThrowTime;
        state = BallState.Extending;
        return true;
    }

    private void LateUpdate()
    {
        switch (state)
        {
            case BallState.Orbiting:
                transform.Rotate(0f, 0f, rotationSpeed * Time.deltaTime);
                break;

            case BallState.Extending:
                ExtendChain();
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

    private void ExtendChain()
    {
        float stepTime = Mathf.Min(Time.deltaTime, throwTimeRemaining);
        throwTimeRemaining -= stepTime;
        throwDistance = Mathf.MoveTowards(
            throwDistance, chainLength, throwSpeed * stepTime);

        Vector3 position = transform.position + (Vector3)(throwDirection * throwDistance);
        position.z = ball.position.z;

        if (TryGetOpponentHit(position, out Vector3 hitPosition))
        {
            ball.position = hitPosition;
            state = BallState.Returning;
            return;
        }

        ball.position = position;

        if (throwDistance == chainLength || throwTimeRemaining <= 0f)
        {
            state = BallState.Returning;
        }
    }

    private bool TryGetOpponentHit(Vector3 destination, out Vector3 hitPosition)
    {
        hitPosition = destination;
        if (opponentLayers.value == 0 || ballCollider == null || !ballCollider.enabled)
        {
            return false;
        }

        Vector3 start = ball.position;
        Vector2 movement = (Vector2)(destination - start);
        float distance = movement.magnitude;
        if (distance <= 0f)
        {
            return false;
        }

        // Transform で動いた相手の位置をコライダーへ反映してから調べる。
        Physics2D.SyncTransforms();
        Bounds bounds = ballCollider.bounds;
        float radius = Mathf.Max(bounds.extents.x, bounds.extents.y);
        Vector2 direction = movement / distance;

        ContactFilter2D filter = new ContactFilter2D { useTriggers = true };
        filter.SetLayerMask(opponentLayers);

        int hitCount = Physics2D.CircleCast(
            bounds.center, radius, direction, filter, opponentHits, distance);

        Transform owner = transform.parent != null ? transform.parent : transform;
        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit2D hit = opponentHits[i];
            if (hit.collider == null || hit.collider.transform.IsChildOf(owner))
            {
                continue;
            }

            hitPosition = start + (Vector3)(direction * hit.distance);
            return true;
        }

        return false;
    }

    private void ReturnBall()
    {
        Vector2 offset = BallOffset;
        float distanceToOrbit = Mathf.Max(0f, offset.magnitude - orbitRadius);
        float moveDistance = Mathf.Min(returnSpeed * Time.deltaTime, distanceToOrbit);
        ball.position -= (Vector3)(offset.normalized * moveDistance);

        if (moveDistance >= distanceToOrbit)
        {
            state = BallState.Orbiting;
        }
    }
}