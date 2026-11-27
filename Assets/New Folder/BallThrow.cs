using System;
using UnityEngine;
using UnityEngine.UIElements;
using System.Collections.Generic;

public class BallThrow : MonoBehaviour
{
    private const float DefaultThrowSpeed = 10f;
    [SerializeField, Tooltip("ç≈ëÂÇ‹Ç≈ó≠ÇﬂÇΩÇ∆Ç´ÇÃèâë¨")] private float throwSpeed = DefaultThrowSpeed;
    [SerializeField, Tooltip("ãÖÇ™1é¸Ç∑ÇÈïbêî")] private float period = 2f;
    [SerializeField, Tooltip("ç≈ëÂÇ‹Ç≈ó≠ÇﬂÇÈïbêî")] private float throwTime = 1.5f;
    [SerializeField] private Transform pivot;
    [SerializeField] private GameObject ball;
    private LayerMask normalExcludeLayers;
    [SerializeField] float returnSpeed;

    [SerializeField] float maxChargeTime = 1.2f;
    [SerializeField] float maxSpinMultiplier = 1.4f;
    [SerializeField] private float minKnockback = 4f;
    [SerializeField] private float maxKnockback = 10f;

    [SerializeField] private float moveForce = 10f;
    [SerializeField] private float wobbleForce = 1.5f;

    [SerializeField] private SpriteRenderer throwGuide;
    [SerializeField] private float guideOffset = 0.35f;

    [SerializeField] private SpriteRenderer moveGuide;
    [SerializeField] private Sprite moveGuideOutline;
    [SerializeField] private Sprite moveGuideFilled;
    [SerializeField] private float moveGuideOffset = 0.65f;

    private bool canThrow = true;
    private Vector3 flightdist;
    private float throwTimer;
    private float orbitRadius;
    private Rigidbody2D ballRb;
    private float chargeTimer;
    private SpriteRenderer ballRenderer;
    private Color normalColor;
    [SerializeField] private Rigidbody2D rb;
    private Vector2 moveDirection;
    private LineRenderer chain;

    private bool roundSuspended;
    private Vector3 ballStartLocalPosition;
    private Quaternion ballStartLocalRotation;
    private readonly List<Renderer> hiddenRenderers = new List<Renderer>();

    public Rigidbody2D FighterBody => rb;
    public event Action<BallThrow, Rigidbody2D> HitFighter;

    public float ChargeRatio => Mathf.Clamp01(chargeTimer / maxChargeTime);
    public float KnockbackPower { get; private set; }
    public bool IsFlying =>
        !roundSuspended && ballRb != null && ballRb.bodyType == RigidbodyType2D.Dynamic;


    private void Awake()
    {
        ballRb = ball.GetComponent<Rigidbody2D>();
        ballRb.bodyType = RigidbodyType2D.Kinematic;
        ballRenderer = ball.GetComponentInChildren<SpriteRenderer>();
        normalColor = ballRenderer.color;
        normalExcludeLayers = ballRb.excludeLayers;
        chain = GetComponent<LineRenderer>();
        chain.useWorldSpace = true;
        chain.positionCount = 2;

        ballStartLocalPosition = pivot.InverseTransformPoint(ball.transform.position);
        ballStartLocalRotation = Quaternion.Inverse(pivot.rotation) * ball.transform.rotation;
    }

    private void FixedUpdate()
    {
        if (roundSuspended) return;

        // âÒì]íÜ
        if (canThrow)
        {
            float spin = Mathf.Lerp(1f, maxSpinMultiplier, ChargeRatio);

            ball.transform.RotateAround(pivot.position, Vector3.forward, 360f / period * spin * Time.fixedDeltaTime);

            if (chargeTimer > 0f && chargeTimer < maxChargeTime)
            {
                Vector2 ballDirection = ((Vector2)(ball.transform.position - pivot.position)).normalized;
                Vector2 wobble = ballDirection * wobbleForce * ChargeRatio;
                rb.AddForce(moveDirection * moveForce + wobble, ForceMode2D.Force);
            }

            return;
        }



        // îÚÇÒÇ≈Ç¢ÇÈéûä‘Çåvë™
        throwTimer += Time.fixedDeltaTime;

        if (throwTimer < throwTime) return;

        // ñﬂÇÈèàóùÇäJén
        if (ballRb.bodyType != RigidbodyType2D.Kinematic)
        {
            ballRb.bodyType = RigidbodyType2D.Kinematic;
            ballRb.linearVelocity = Vector2.zero;
            ballRb.angularVelocity = 0f;
            ballRenderer.color = normalColor;
            ballRb.excludeLayers = normalExcludeLayers;
        }

        // âÒì]ãOìπè„ÇÃç≈Ç‡ãﬂÇ¢à íuÇãÅÇﬂÇÈ
        Vector2 center = pivot.position;
        Vector2 direction = (ballRb.position - center).normalized;

        if (direction == Vector2.zero)
        {
            direction = Vector2.right;
        }

        Vector2 returnPosition = center + direction * orbitRadius;

        // âÒì]ãOìπÇ…ìûíÖÇµÇΩÇÁâÒì]ÇçƒäJ
        if (Vector2.Distance(ballRb.position, returnPosition) <= 0.01f)
        {
            ballRb.position = returnPosition;
            ballRb.linearVelocity = Vector2.zero;
            canThrow = true;
            throwTimer = 0f;
            ball.transform.SetParent(pivot, true);
            return;
        }

        // âÒì]ãOìπÇ…å¸Ç©Ç¡ÇƒèôÅXÇ…ñﬂÇÈ
        Vector2 nextPosition = Vector2.MoveTowards(ballRb.position, returnPosition, returnSpeed * Time.fixedDeltaTime);



        ballRb.MovePosition(nextPosition);
    }

    private void LateUpdate()
    {
        if (roundSuspended) return;

        bool hasEndpoints = pivot != null && ball != null;
        if (chain != null)
        {
            chain.enabled = hasEndpoints;
            if (hasEndpoints)
            {
                chain.SetPosition(0, pivot.position);
                chain.SetPosition(1, ball.transform.position);
            }
        }

        if (!hasEndpoints) return;
        UpdateMoveGuide();

        if (throwGuide == null) return;

        bool showGuide = canThrow && chargeTimer > 0f;
        throwGuide.enabled = showGuide;
        if (!showGuide) return;

        Vector2 direction = (ballRb.position - (Vector2)pivot.position).normalized;
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        Vector3 start = ball.transform.position + (Vector3)(direction * guideOffset);

        throwGuide.transform.SetPositionAndRotation(start, Quaternion.Euler(0f, 0f, angle));
    }
    public void Throw()
    {

        Vector2 direction = ballRb.position - (Vector2)pivot.position;

        orbitRadius = direction.magnitude;

        throwTimer = 0f;
        canThrow = false;

        ball.transform.SetParent(null, true);

        ballRb.bodyType = RigidbodyType2D.Dynamic;
        ballRb.linearVelocity = Vector2.zero;

        ballRb.excludeLayers = normalExcludeLayers.value | LayerMask.GetMask("Ball");
        ballRb.AddForce(direction.normalized * throwSpeed, ForceMode2D.Impulse);
        KnockbackPower = Mathf.Lerp(minKnockback, maxKnockback, ChargeRatio);

        chargeTimer = 0f;
    }

    public void Charge()
    {
        if (chargeTimer == 0f)
        {
            moveDirection = ((Vector2)(ball.transform.position - pivot.position)).normalized;
        }

        if (canThrow)
        {
            chargeTimer = Mathf.Min(chargeTimer + Time.deltaTime, maxChargeTime);

            ballRenderer.color = Color.Lerp(normalColor, Color.red, ChargeRatio);
        }


    }
    private void UpdateMoveGuide()
    {
        if (moveGuide == null) return;

        bool showGuide = canThrow && chargeTimer < maxChargeTime;
        moveGuide.enabled = showGuide;
        if (!showGuide) return;

        bool isCharging = chargeTimer > 0f;
        Vector2 direction = isCharging
            ? moveDirection
            : ((Vector2)(ball.transform.position - pivot.position)).normalized;

        moveGuide.sprite = isCharging ? moveGuideFilled : moveGuideOutline;

        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        Vector3 position = pivot.position + (Vector3)(direction * moveGuideOffset);
        moveGuide.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, 0f, angle));
    }

    public bool CanThrow
    {
        get => !roundSuspended && canThrow;
        set => canThrow = value;
    }

    public void ReportHit(Rigidbody2D target)
    {
        HitFighter?.Invoke(this, target);
        throwTimer = throwTime;
    }

    public void SuspendForRound(bool hideFighter)
    {
        if (roundSuspended) return;

        roundSuspended = true;
        StopSimulation(rb);
        StopSimulation(ballRb);

        if (throwGuide != null) throwGuide.enabled = false;
        if (moveGuide != null) moveGuide.enabled = false;

        if (!hideFighter) return;

        if (chain != null) chain.enabled = false;
        HideRenderers(rb.GetComponentsInChildren<Renderer>(true));
        HideRenderers(ball.GetComponentsInChildren<Renderer>(true));
    }

    public void RespawnForRound(Vector3 position, Quaternion rotation)
    {
        rb.transform.SetPositionAndRotation(position, rotation);
        rb.position = position;
        rb.rotation = rotation.eulerAngles.z;
        rb.linearVelocity = Vector2.zero;
        rb.angularVelocity = 0f;

        ballRb.bodyType = RigidbodyType2D.Kinematic;
        ball.transform.SetParent(pivot, true);
        ball.transform.localPosition = ballStartLocalPosition;
        ball.transform.localRotation = ballStartLocalRotation;
        ballRb.position = ball.transform.position;
        ballRb.rotation = ball.transform.eulerAngles.z;
        ballRb.linearVelocity = Vector2.zero;
        ballRb.angularVelocity = 0f;
        ballRb.excludeLayers = normalExcludeLayers;
        ballRenderer.color = normalColor;

        throwTimer = 0f;
        chargeTimer = 0f;
        KnockbackPower = 0f;
        canThrow = true;

        foreach (Renderer renderer in hiddenRenderers)
        {
            if (renderer != null) renderer.forceRenderingOff = false;
        }
        hiddenRenderers.Clear();

        rb.simulated = true;
        ballRb.simulated = true;
        roundSuspended = false;
    }

    private static void StopSimulation(Rigidbody2D body)
    {
        body.linearVelocity = Vector2.zero;
        body.angularVelocity = 0f;
        body.simulated = false;
    }

    private void HideRenderers(Renderer[] renderers)
    {
        foreach (Renderer renderer in renderers)
        {
            if (renderer.forceRenderingOff) continue;

            renderer.forceRenderingOff = true;
            hiddenRenderers.Add(renderer);
        }
    }
}

