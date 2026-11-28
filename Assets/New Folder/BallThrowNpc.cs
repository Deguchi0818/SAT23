using UnityEngine;

// 球が次の角度に回る前に投球の判定を行う。
[DefaultExecutionOrder(-10)]
public class BallThrowNpc : MonoBehaviour
{
    [SerializeField] private BallThrow _ballThrow;
    [SerializeField] private Rigidbody2D _ballRb;
    [SerializeField] private Transform _pivot;
    [SerializeField] private Transform[] _targets = new Transform[0];

    // 以前のバージョンで設定した Target を引き継ぐ。
    [SerializeField, HideInInspector] private Transform _target;

    [SerializeField, Range(1f, 45f), Tooltip("投球を許可する角度のずれ")]
    private float _aimAngle = 12f;

    [SerializeField, Min(0f), Tooltip("球が戻ってから次に投げるまでの最低待ち時間")]
    private float _waitTime = 0.3f;

    [SerializeField, Range(0f, 1f)] private float _minChargeRatio = 0.25f;
    [SerializeField, Range(0f, 1f)] private float _maxChargeRatio = 0.75f;

    private float _readyTimer;
    private float _targetChargeRatio;

    private void Awake()
    {
        if (_ballThrow == null || _ballRb == null || _pivot == null)
        {
            Debug.LogError("BallThrowNpc の Ball Throw、Ball Rb、Pivot を設定してください。", this);
            enabled = false;
            return;
        }

        if ((_targets == null || _targets.Length == 0) && _target != null)
        {
            _targets = new[] { _target };
        }

        if (_targets == null || _targets.Length == 0)
        {
            Debug.LogWarning("BallThrowNpc の Targets に相手を設定してください。", this);
        }

        _targetChargeRatio = Random.Range(_minChargeRatio, _maxChargeRatio);
    }

    private void FixedUpdate()
    {
        // 投球中・回収中は、球が戻るまで待つ。
        if (!_ballThrow.CanThrow)
        {
            _readyTimer = 0f;
            return;
        }

        if (_targets == null || _targets.Length == 0) return;

        _readyTimer += Time.fixedDeltaTime;
        if (_readyTimer < _waitTime) return;

        // プレイヤーの長押しと同じチャージ処理を使用する。
        _ballThrow.Charge();
        if (_ballThrow.ChargeRatio < _targetChargeRatio) return;

        Vector2 ballPosition = _ballRb.position;

        // BallThrow.Throw() と同じ投球方向。
        Vector2 throwDirection = ballPosition - (Vector2)_pivot.position;

        if (throwDirection == Vector2.zero) return;

        // 回転中、いずれかの相手の方向を向いたら投げる。
        foreach (Transform target in _targets)
        {
            if (target == null || target == _pivot || target == transform ||
                !target.gameObject.activeInHierarchy)
            {
                continue;
            }

            Rigidbody2D targetBody = target.GetComponentInParent<Rigidbody2D>();
            if (targetBody != null)
            {
                if (!targetBody.simulated) continue;

                BallThrow targetFighter = targetBody.GetComponentInChildren<BallThrow>();
                if (targetFighter != null && targetFighter.IsSpawnProtected) continue;
            }

            Vector2 targetDirection = (Vector2)target.position - ballPosition;
            if (targetDirection == Vector2.zero) continue;

            float angle = Vector2.Angle(throwDirection, targetDirection);
            if (angle <= _aimAngle)
            {
                _ballThrow.Throw();
                _readyTimer = 0f;
                _targetChargeRatio = Random.Range(_minChargeRatio, _maxChargeRatio);
                return;
            }
        }
    }
}
