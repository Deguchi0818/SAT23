using UnityEngine;
using UnityEngine.InputSystem;

public class player : MonoBehaviour
{
    [SerializeField] private BallThrow ballThrow;

    private InputAction attackAction;
    private void Awake()
    {
        PlayerInput playerInput = GetComponentInParent<PlayerInput>();

        attackAction = playerInput.actions?.FindAction("Attack");
    }

    private void Update()
    {
        bool attackHeld = attackAction.IsPressed();
        if (attackAction.IsPressed())
        {
            ballThrow.Charge();
        }

        if (attackAction.WasReleasedThisFrame() && ballThrow.CanThrow)
        {
            ballThrow.Throw();
        }
    }
}
