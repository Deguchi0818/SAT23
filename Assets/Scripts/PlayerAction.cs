using UnityEngine;
using UnityEngine.InputSystem;

public sealed class PlayerAction : MonoBehaviour
{

    [SerializeField] private BallThro ballThrow;
    private InputAction attackAction;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        PlayerInput playerInput = GetComponentInParent<PlayerInput>();
        attackAction = playerInput?.actions?.FindAction("Attack");

    }

    // Update is called once per frame
    void Update()
    {
        if(attackAction.enabled && attackAction.WasReleasedThisFrame())
        {
            ballThrow.TryThrow();
        }
    }
}
