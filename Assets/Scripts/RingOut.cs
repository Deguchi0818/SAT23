using UnityEngine;

[RequireComponent(typeof(LineRenderer))]
public sealed class RingOut : MonoBehaviour
{
    private const int OutlineSegments = 64;

    [SerializeField] private Transform target;
    [SerializeField, Min(0.1f)] private float radius = 2.5f;
    [SerializeField] private GameObject successMessage;

    private LineRenderer outline;
    private float drawnRadius;
    private bool succeeded;

    private void Awake()
    {
        outline = GetComponent<LineRenderer>();
        outline.useWorldSpace = false;
        outline.loop = true;
        outline.positionCount = OutlineSegments;
        outline.startWidth = 0.04f;
        outline.endWidth = 0.04f;
        DrawOutline();

        if (successMessage != null)
        {
            successMessage.SetActive(false);
        }
    }

    private void LateUpdate()
    {
        if (drawnRadius != radius)
        {
            DrawOutline();
        }

        if (succeeded || target == null)
        {
            return;
        }

        Vector2 offset = (Vector2)transform.InverseTransformPoint(target.position);
        if (offset.sqrMagnitude <= radius * radius)
        {
            return;
        }

        succeeded = true;
        if (successMessage != null)
        {
            successMessage.SetActive(true);
        }

        Debug.Log("成功", this);
    }

    private void DrawOutline()
    {
        float angleStep = 2f * Mathf.PI / OutlineSegments;
        for (int i = 0; i < OutlineSegments; i++)
        {
            float angle = i * angleStep;
            Vector3 position = new Vector3(
                Mathf.Cos(angle) * radius,
                Mathf.Sin(angle) * radius,
                0f);
            outline.SetPosition(i, position);
        }

        drawnRadius = radius;
    }
}
