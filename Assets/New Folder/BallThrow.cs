using UnityEngine;
using UnityEngine.UIElements;

public class BallThrow : MonoBehaviour
{
    private const float DefaultThrowSpeed = 10f;
    [SerializeField, Tooltip("Å‘å‚Ü‚Å—­‚ß‚½‚Æ‚«‚Ì‰‘¬")] private float throwSpeed = DefaultThrowSpeed;
    [SerializeField, Tooltip("‹…‚ª1Žü‚·‚é•b”")] private float period = 2f;
    [SerializeField, Tooltip("Å‘å‚Ü‚Å—­‚ß‚é•b”")] private float throwTime = 1.5f;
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

    public float ChargeRatio => Mathf.Clamp01(chargeTimer / maxChargeTime);
    public float KnockbackPower { get; private set; }

    private void Awake()
    {
        ballRb = ball.GetComponent<Rigidbody2D>();
        ballRb.bodyType = RigidbodyType2D.Kinematic;
        ballRenderer = ball.GetComponentInChildren<SpriteRenderer>();
        normalColor = ballRenderer.color;
        normalExcludeLayers = ballRb.excludeLayers;
    }

    private void FixedUpdate()
    {
        // ‰ñ“]’†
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



        // ”ò‚ñ‚Å‚¢‚éŽžŠÔ‚ðŒv‘ª
        throwTimer += Time.fixedDeltaTime;

        if (throwTimer < throwTime) return;

        // –ß‚éˆ—‚ðŠJŽn
        if (ballRb.bodyType != RigidbodyType2D.Kinematic)
        {
            ballRb.bodyType = RigidbodyType2D.Kinematic;
            ballRb.linearVelocity = Vector2.zero;
            ballRb.angularVelocity = 0f;
            ballRenderer.color = normalColor;
            ballRb.excludeLayers = normalExcludeLayers;
        }

        // ‰ñ“]‹O“¹ã‚ÌÅ‚à‹ß‚¢ˆÊ’u‚ð‹‚ß‚é
        Vector2 center = pivot.position;
        Vector2 direction = (ballRb.position - center).normalized;

        if (direction == Vector2.zero)
        {
            direction = Vector2.right;
        }

        Vector2 returnPosition = center + direction * orbitRadius;

        // ‰ñ“]‹O“¹‚É“ž’…‚µ‚½‚ç‰ñ“]‚ðÄŠJ
        if (Vector2.Distance(ballRb.position, returnPosition) <= 0.01f)
        {
            ballRb.position = returnPosition;
            ballRb.linearVelocity = Vector2.zero;
            canThrow = true;
            throwTimer = 0f;
            ball.transform.SetParent(pivot, true);
            return;
        }

        // ‰ñ“]‹O“¹‚ÉŒü‚©‚Á‚Ä™X‚É–ß‚é
        Vector2 nextPosition = Vector2.MoveTowards(ballRb.position, returnPosition, returnSpeed * Time.fixedDeltaTime);



        ballRb.MovePosition(nextPosition);
    }

    private void LateUpdate()
    {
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
        get => canThrow;
        set => canThrow = value;
    }
}
