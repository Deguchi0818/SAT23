using System;
using UnityEngine;
using UnityEngine.UIElements;
using System.Collections.Generic;

public class BallThrow : MonoBehaviour
{
    private const float DefaultThrowSpeed = 10f;
    private const float ClashChargeDifference = 0.25f;
    private const float BlinkInterval = 0.2f;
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

    [SerializeField, Min(0f)] private float spawnProtectionSeconds = 1f;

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

    private LayerMask normalFighterExcludeLayers;
    private int ballLayerMask;
    private int returnExcludeMask;
    private SpriteRenderer fighterRenderer;
    private float fighterAlpha;
    private float spawnProtectionEndsAt;
    private float launchCharge;
    private Vector2 flightVelocity;

    public Rigidbody2D FighterBody => rb;
    public event Action<BallThrow, Rigidbody2D> HitFighter;

    public float ChargeRatio => Mathf.Clamp01(chargeTimer / maxChargeTime);
    public float KnockbackPower { get; private set; }
    public bool IsFlying => !roundSuspended && ballRb != null && ballRb.bodyType == RigidbodyType2D.Dynamic &&throwTimer < throwTime;
    internal bool IsSpawnProtected => spawnProtectionEndsAt > Time.time;


    private void Awake()
    {
        ballRb = ball.GetComponent<Rigidbody2D>();
        ballRb.bodyType = RigidbodyType2D.Kinematic;
        ballRenderer = ball.GetComponentInChildren<SpriteRenderer>();
        normalColor = ballRenderer.color;
        int ballLayer = LayerMask.NameToLayer("Ball");
        if (ballLayer >= 0)
        {
            ball.layer = ballLayer;
            foreach (Collider2D part in ball.GetComponentsInChildren<Collider2D>(true))
            {
                if (part.attachedRigidbody == ballRb) part.gameObject.layer = ballLayer;
            }
        }
        normalExcludeLayers = ballRb.excludeLayers;
        chain = GetComponent<LineRenderer>();
        chain.useWorldSpace = true;
        chain.positionCount = 2;

        ballStartLocalPosition = pivot.InverseTransformPoint(ball.transform.position);
        ballStartLocalRotation = Quaternion.Inverse(pivot.rotation) * ball.transform.rotation;

        ballLayerMask = LayerMask.GetMask("Ball");
        returnExcludeMask = ballLayerMask | LayerMask.GetMask("Fighter");
        normalExcludeLayers = ballRb.excludeLayers.value & ~ballLayerMask;
        ballRb.excludeLayers = normalExcludeLayers;
        ballRb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        if (rb != null)
        {
            fighterRenderer = rb.GetComponent<SpriteRenderer>();
            normalFighterExcludeLayers = rb.excludeLayers;
        }

        ballStartLocalPosition = pivot.InverseTransformPoint(ball.transform.position);
        ballStartLocalRotation = Quaternion.Inverse(pivot.rotation) * ball.transform.rotation;

        if (chain == null) chain = GetComponent<LineRenderer>();

        if (chain != null)
        {
            chain.useWorldSpace = true;
            chain.positionCount = 2;
        }
    }

    private void FixedUpdate()
    {
        if (roundSuspended) return;
        if (spawnProtectionEndsAt > 0f && !IsSpawnProtected) EndSpawnProtection();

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

        if (ballRb.bodyType == RigidbodyType2D.Dynamic)
        {
            throwTimer += Time.fixedDeltaTime;
            if (throwTimer < throwTime)
            {
                flightVelocity = ballRb.linearVelocity;
                return;
            }

            ballRb.bodyType = RigidbodyType2D.Kinematic;
            ballRb.linearVelocity = Vector2.zero;
            ballRb.angularVelocity = 0f;
            ballRenderer.color = normalColor;
            ballRb.excludeLayers = normalExcludeLayers.value | returnExcludeMask;
            ballRb.excludeLayers = normalExcludeLayers;
        }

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

        if (IsSpawnProtected && fighterRenderer != null)
        {
            int blinkStep = Mathf.FloorToInt(Time.time / BlinkInterval);
            SetFighterAlpha(fighterAlpha * (blinkStep % 2 == 0 ? 0.45f : 1f));
        }

        throwGuide.transform.SetPositionAndRotation(start, Quaternion.Euler(0f, 0f, angle));
    }
    public void Throw()
    {
        if (!CanThrow) return;

        EndSpawnProtection();
        Vector2 direction = ballRb.position - (Vector2)pivot.position;

        orbitRadius = direction.magnitude;
        throwTimer = 0f;
        canThrow = false;

        ball.transform.SetParent(null, true);

        ballRb.bodyType = RigidbodyType2D.Dynamic;
        ballRb.excludeLayers = normalExcludeLayers;
        launchCharge = ChargeRatio;
        flightVelocity = direction.normalized * (throwSpeed / ballRb.mass);
        ballRb.linearVelocity = flightVelocity;
        KnockbackPower = Mathf.Lerp(minKnockback, maxKnockback, launchCharge);

        chargeTimer = 0f;
    }

    public void Charge()
    {
        if (!CanThrow) return;

        if (chargeTimer == 0f)
        {
            moveDirection = ((Vector2)(ball.transform.position - pivot.position)).normalized;
        }

        chargeTimer = Mathf.Min(chargeTimer + Time.deltaTime, maxChargeTime);
        ballRenderer.color = Color.Lerp(normalColor, Color.red, ChargeRatio);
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
        RequestReturn();
        HitFighter?.Invoke(this, target);
    }

    internal void ResolveBallContact(BallThrow other)
    {
        if (!IsFlying || other == null || other == this) return;

        if (!other.IsFlying)
        {
            // åˆì]íÜÇÃãÖÇæÇØÇ™ÅAîÚÇÒÇ≈Ç´ÇΩãÖÇÉKÅ[ÉhÇ∑ÇÈÅB
            if (other.CanThrow) RequestReturn();
            return;
        }

        float difference = launchCharge - other.launchCharge;
        if (Mathf.Abs(difference) < ClashChargeDifference)
        {
            RequestReturn();
            other.RequestReturn();
            return;
        }

        BallThrow winner = difference > 0f ? this : other;
        BallThrow loser = difference > 0f ? other : this;
        loser.RequestReturn();
        winner.ballRb.linearVelocity = winner.flightVelocity;
    }

    private void RequestReturn()
    {
        // êÊÇ…çUåÇîªíËÇï¬Ç∂ÅAéüÇÃï®óùçXêVÇ≈âÒé˚Ç…êÿÇËë÷Ç¶ÇÈÅB
        throwTimer = throwTime;
        ballRb.linearVelocity = Vector2.zero;
    }

    internal void BeginSpawnProtection()
    {
        if (spawnProtectionSeconds <= 0f) return;

        if (fighterRenderer != null) fighterAlpha = fighterRenderer.color.a;
        spawnProtectionEndsAt = Time.time + spawnProtectionSeconds;
        rb.excludeLayers = normalFighterExcludeLayers.value | ballLayerMask;
        SetFighterAlpha(fighterAlpha * 0.45f);
    }

    private void EndSpawnProtection()
    {
        if (spawnProtectionEndsAt <= 0f) return;

        spawnProtectionEndsAt = 0f;
        if (rb != null) rb.excludeLayers = normalFighterExcludeLayers;
        SetFighterAlpha(fighterAlpha);
    }

    private void SetFighterAlpha(float alpha)
    {
        if (fighterRenderer == null) return;

        Color color = fighterRenderer.color;
        color.a = alpha;
        fighterRenderer.color = color;
    }

    private void OnDisable()
    {
        EndSpawnProtection();
    }

    public void SuspendForRound(bool hideFighter)
    {
        if (roundSuspended) return;

        EndSpawnProtection();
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

        BeginSpawnProtection();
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

