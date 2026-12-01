using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
[DefaultExecutionOrder(1000)]
public sealed class DermagaCameraPresentation : MonoBehaviour
{
    // Shared camera binding.
    [SerializeField]
    private PlayerCameraFollow follow;

    // Zoom configuration.
    [SerializeField]
    private float minimumZoom = 4.2f;
    [SerializeField]
    private float maximumZoom = 8f;
    [SerializeField]
    private float zoomPerWheelStep = 0.35f;

    // World framing limits.
    [SerializeField]
    private Vector2 worldMin = new Vector2(-58f, -36f);
    [SerializeField]
    private Vector2 worldMax = new Vector2(44f, 63f);
    [SerializeField]
    private float groundHeight = 0.4f;

    // Cached runtime bindings.
    private Camera view;

    public bool BindingValid { get; private set; }

    public Vector3 LastBoundaryCorrection { get; private set; }

    private void Awake()
    {
        view = GetComponent<Camera>();

        if (follow == null)
        {
            follow = GetComponent<PlayerCameraFollow>();
        }

        BindingValid = follow != null;

        if (!BindingValid)
        {
            Debug.LogError("Dermaga camera: shared PlayerCameraFollow component is unavailable.", this);
        }
    }

    private void Update()
    {
        if (!BindingValid || Mouse.current == null)
        {
            return;
        }

        float wheel = Mouse.current.scroll.ReadValue().y;

        if (Mathf.Abs(wheel) < 0.0001f)
        {
            return;
        }

        // Compensate only for the extra sensitivity; PlayerCameraFollow applies 0.007f once in LateUpdate.
        float minZ = follow.SharedProfile != null ? follow.EffectiveMinZoom : minimumZoom;
        float maxZ = follow.SharedProfile != null ? follow.EffectiveMaxZoom : maximumZoom;
        float wheelStep = follow.SharedProfile != null ? follow.SharedProfile.zoomPerWheelStep : zoomPerWheelStep;
        follow.AdjustZoom(-wheel * (wheelStep - 0.007f), minZ, maxZ);
    }

    private void LateUpdate()
    {
        if (view == null || !view.orthographic)
        {
            return;
        }

        var plane = new Plane(Vector3.up, new Vector3(0f, groundHeight, 0f));
        Vector3 low = Vector3.zero;
        Vector3 high = Vector3.zero;

        for (int i = 0; i < 4; i++)
        {
            Ray ray = view.ViewportPointToRay(new Vector3(i % 2, i / 2, 0f));

            if (!plane.Raycast(ray, out float distance))
            {
                return;
            }

            Vector3 point = ray.GetPoint(distance);

            if (i == 0)
            {
                low = high = point;
            }
            else
            {
                low = Vector3.Min(low, point);
                high = Vector3.Max(high, point);
            }
        }

        float x = low.x < worldMin.x
            ? worldMin.x - low.x
            : high.x > worldMax.x ? worldMax.x - high.x : 0f;
        float z = low.z < worldMin.y
            ? worldMin.y - low.z
            : high.z > worldMax.y ? worldMax.y - high.z : 0f;
        LastBoundaryCorrection = new Vector3(x, 0f, z);
        transform.position += LastBoundaryCorrection;
    }
}
