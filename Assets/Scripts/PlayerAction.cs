using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed class PlayerAction : MonoBehaviour
{
    private const float WallClearance = 0.01f;

    [SerializeField] private BallThro ballThrow;
    [SerializeField, Min(0f)] private float dashDistance = 0.65f;
    [SerializeField, Min(0.01f)] private float dashDuration = 0.12f;
    [SerializeField] private Vector2 ringCenter;
    [SerializeField, Min(0f)] private float centerDriftSpeed = 0.65f;
    [SerializeField, Min(0.01f)] private float timeToFullCharge = 0.8f;
    [SerializeField, Min(0f)] private float chargeCircleRadius = 0.12f;

    private InputAction attackAction;
    private Transform character;
    private CircleCollider2D characterCollider;
    private Vector2 dashDirection;
    private float dashSpeed;
    private float dashTimeRemaining;
    private bool charging;
    private float chargeStartTime;
    private Vector2 chargeCenter;
    private readonly List<RaycastHit2D> wallHits = new List<RaycastHit2D>(4);

    private float ChargeAmount => charging
        ? Mathf.Clamp01((Time.time - chargeStartTime) / Mathf.Max(0.01f, timeToFullCharge))
        : 0f;

    private void Start()
    {
        PlayerInput playerInput = GetComponentInParent<PlayerInput>();
        if (playerInput == null || ballThrow == null)
        {
            Debug.LogError(
                "PlayerAction に Ball Thro を割り当て、キャラ本体に Player Input を付けてください。",
                this);
            enabled = false;
            return;
        }

        attackAction = playerInput.actions?.FindAction("Attack");
        if (attackAction == null)
        {
            Debug.LogError("Player Input の Actions に Attack が必要です。", this);
            enabled = false;
            return;
        }

        character = playerInput.transform;
        characterCollider = character.GetComponent<CircleCollider2D>();
    }

    private void Update()
    {
        if (!ballThrow.CanThrow)
        {
            dashTimeRemaining = 0f;
            charging = false;
            return;
        }

        bool inputEnabled = attackAction.enabled;
        bool attackHeld = inputEnabled && attackAction.IsPressed();

        if (inputEnabled && attackAction.WasPressedThisFrame())
        {
            dashDirection = ballThrow.AimDirection;
            dashTimeRemaining = Mathf.Max(0.01f, dashDuration);
            dashSpeed = dashDistance / dashTimeRemaining;
            chargeStartTime = Time.time + dashTimeRemaining;
            chargeCenter = character.position;
            charging = true;
        }

        if (charging && inputEnabled && attackAction.WasReleasedThisFrame()
            && ballThrow.TryThrow(ChargeAmount))
        {
            dashTimeRemaining = 0f;
            charging = false;
            return;
        }

        if (!attackHeld)
        {
            charging = false;
        }

        ballThrow.SetChargeVisual(ChargeAmount);
        MoveCharacter(attackHeld && charging);
    }

    private void OnDisable()
    {
        dashTimeRemaining = 0f;
        charging = false;
        if (ballThrow != null)
        {
            ballThrow.SetChargeVisual(0f);
        }
    }

    private void MoveCharacter(bool attackHeld)
    {
        Vector2 position = character.position;
        if (dashTimeRemaining > 0f)
        {
            float stepTime = Mathf.Min(Time.deltaTime, dashTimeRemaining);
            dashTimeRemaining -= stepTime;
            MoveCharacterTo(position + dashDirection * (dashSpeed * stepTime));
            chargeCenter = character.position;
            return;
        }

        if (attackHeld)
        {
            if (charging && ballThrow.CanThrow)
            {
                Vector2 circleOffset =
                    ballThrow.AimDirection * (chargeCircleRadius * ChargeAmount);
                MoveCharacterTo(chargeCenter + circleOffset);
            }
            return;
        }

        Vector2 destination = Vector2.MoveTowards(
            position, ringCenter, centerDriftSpeed * Time.deltaTime);
        MoveCharacterTo(destination);
    }

    private void MoveCharacterTo(Vector2 destination)
    {
        Vector2 displacement = destination - (Vector2)character.position;
        float distance = displacement.magnitude;
        if (distance <= 0f)
        {
            return;
        }

        Vector2 direction = displacement / distance;
        LayerMask wallLayers = ballThrow.WallLayers;
        if (wallLayers.value != 0 && characterCollider != null && characterCollider.enabled)
        {
            Physics2D.SyncTransforms();
            Bounds bounds = characterCollider.bounds;
            float radius = Mathf.Max(bounds.extents.x, bounds.extents.y);

            ContactFilter2D filter = new ContactFilter2D { useTriggers = false };
            filter.SetLayerMask(wallLayers);

            int hitCount = Physics2D.CircleCast(
                bounds.center, radius, direction, filter, wallHits, distance);

            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit2D hit = wallHits[i];
                if (hit.collider == null || hit.collider.transform.IsChildOf(character))
                {
                    continue;
                }

                distance = Mathf.Max(0f, hit.distance - WallClearance);
                break;
            }
        }

        character.position += (Vector3)(direction * distance);
    }
}