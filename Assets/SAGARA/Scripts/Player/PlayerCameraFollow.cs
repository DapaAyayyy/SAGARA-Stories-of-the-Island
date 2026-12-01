using Sagara.CameraSystem;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Camera))]
[DisallowMultipleComponent]
public sealed class PlayerCameraFollow : MonoBehaviour
{
    [Header("Shared Gameplay Camera Profile (Single Source of Truth)")]
    [SerializeField] private SagaraGameplayCameraProfile sharedProfile;
    [Tooltip("Compensates for scenes whose player prefab uses a different world scale (e.g. 1.15 in DermagaV2 so screen-space character size matches 1:1).")]
    [SerializeField, Min(0.5f)] private float sceneZoomMultiplier = 1f;

    [Header("Target & Scene-Specific Framing")]
    [SerializeField] private CharacterController target;
    [SerializeField] private Terrain boundaryTerrain;
    [SerializeField] private Vector3 cameraOffset = new Vector3(-1.70f, 15.20f, -15.30f);
    [SerializeField] private float focusHeight = 0.45f;
    [SerializeField, Min(0f)] private float forwardFraming = 0.42f;
    [SerializeField, Min(0f)] private float movementLookAhead = 0.16f;
    [SerializeField, Min(0.01f)] private float followSmoothTime = 0.15f;
    [SerializeField, Min(0.01f)] private float minZoom = 4.2f;
    [SerializeField, Min(0.01f)] private float maxZoom = 8.0f;

    [Header("Manual Gate/Map Focus Bounds")]
    [SerializeField] private bool useFocusBounds;
    [SerializeField] private Vector2 focusMinXZ = new Vector2(-100f, -100f);
    [SerializeField] private Vector2 focusMaxXZ = new Vector2(100f, 100f);

    private Camera view;
    private Vector3 cameraVelocity;
    private Vector3 cameraLead;
    private Vector3 cameraLeadVelocity;
    private float zoom;
    private bool initialized;

    public SagaraGameplayCameraProfile SharedProfile => sharedProfile;
    public float EffectiveMinZoom => minZoom;
    public float EffectiveMaxZoom => maxZoom;
    public float CurrentTargetZoom => zoom;

    /// <summary>Adjusts the orthographic zoom target cleanly without reflection.</summary>
    public void AdjustZoom(float delta)
    {
        zoom = Mathf.Clamp(zoom + delta, minZoom, maxZoom);
    }

    /// <summary>Adjusts the orthographic zoom target within explicit caller bounds.</summary>
    public void AdjustZoom(float delta, float minLimit, float maxLimit)
    {
        zoom = Mathf.Clamp(zoom + delta, minLimit, maxLimit);
    }

    private void Awake()
    {
        view = GetComponent<Camera>();
        ApplySharedProfile(resetZoomToDefault: true);
        initialized = true;
    }

    private void OnEnable()
    {
        if (!view) view = GetComponent<Camera>();
        // Whenever re-enabled after a specialized camera (speech, dialogue, fishing, grill, cinematic),
        // guarantee the standard gameplay camera projection, orientation, and zoom bounds are restored cleanly.
        if (initialized)
        {
            ApplySharedProfile(resetZoomToDefault: false);
            cameraVelocity = Vector3.zero;
            cameraLead = Vector3.zero;
            cameraLeadVelocity = Vector3.zero;
        }
    }

    private void Start()
    {
        if (target == null)
        {
            return;
        }

        if (cameraOffset.sqrMagnitude > 0f)
        {
            transform.rotation = Quaternion.LookRotation(-cameraOffset);
        }

        transform.position = ClampToTerrain(GetFocusPosition() + cameraOffset);
    }

    /// <summary>
    /// Restores the shared standard gameplay camera state cleanly after a specialized camera
    /// (dialogue, minigame, cinematic, or boat sequence) finishes.
    /// </summary>
    public void RestoreGameplayCamera(bool snapPosition = false, bool resetZoomToDefault = false)
    {
        if (!view) view = GetComponent<Camera>();
        ApplySharedProfile(resetZoomToDefault);
        cameraVelocity = Vector3.zero;
        cameraLead = Vector3.zero;
        cameraLeadVelocity = Vector3.zero;

        if (view && view.orthographic)
        {
            view.orthographicSize = zoom;
        }

        if (cameraOffset.sqrMagnitude > 0f)
        {
            transform.rotation = Quaternion.LookRotation(-cameraOffset);
        }

        if (snapPosition && target != null)
        {
            transform.position = ClampToTerrain(GetFocusPosition() + cameraOffset);
        }
    }

    public void ApplySharedProfile(bool resetZoomToDefault)
    {
        if (!view) view = GetComponent<Camera>();
        float mult = Mathf.Max(0.5f, sceneZoomMultiplier);

        if (sharedProfile != null)
        {
            cameraOffset = sharedProfile.cameraOffset;
            focusHeight = sharedProfile.focusHeight;
            forwardFraming = sharedProfile.forwardFraming;
            movementLookAhead = sharedProfile.movementLookAhead;
            followSmoothTime = sharedProfile.followSmoothTime;
            minZoom = sharedProfile.minZoom * mult;
            maxZoom = sharedProfile.maxZoom * mult;

            if (view != null)
            {
                view.orthographic = sharedProfile.orthographic;
                view.fieldOfView = sharedProfile.perspectiveFov;
                view.nearClipPlane = sharedProfile.nearClipPlane;
                view.farClipPlane = sharedProfile.farClipPlane;
                if (resetZoomToDefault)
                {
                    zoom = Mathf.Clamp(sharedProfile.defaultOrthoSize * mult, minZoom, maxZoom);
                    view.orthographicSize = zoom;
                }
                else
                {
                    zoom = Mathf.Clamp(zoom > 0.1f ? zoom : sharedProfile.defaultOrthoSize * mult, minZoom, maxZoom);
                    if (view.orthographic)
                    {
                        view.orthographicSize = zoom;
                    }
                }
            }
        }
        else if (view != null)
        {
            zoom = Mathf.Clamp(resetZoomToDefault ? view.orthographicSize : (zoom > 0.1f ? zoom : view.orthographicSize), minZoom, maxZoom);
        }
    }

    private void LateUpdate()
    {
        if (target == null)
        {
            return;
        }

        Vector3 horizontalVelocity = Vector3.ProjectOnPlane(target.velocity, Vector3.up);
        Vector3 desiredLead = Vector3.ClampMagnitude(horizontalVelocity, 1f) * movementLookAhead;
        cameraLead = Vector3.SmoothDamp(cameraLead, desiredLead, ref cameraLeadVelocity, 0.2f);

        if (cameraOffset.sqrMagnitude > 0f)
        {
            transform.rotation = Quaternion.LookRotation(-cameraOffset);
        }

        if (view.orthographic)
        {
            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                zoom = Mathf.Clamp(zoom - mouse.scroll.ReadValue().y * 0.007f, minZoom, maxZoom);
            }

            view.orthographicSize = Mathf.Lerp(
                view.orthographicSize, zoom, 1f - Mathf.Exp(-5f * Time.deltaTime));
        }

        Vector3 desiredPosition = ClampToTerrain(GetFocusPosition() + cameraOffset + cameraLead);
        Vector3 nextPosition = Vector3.SmoothDamp(
            transform.position, desiredPosition, ref cameraVelocity, followSmoothTime);
        Vector3 boundedPosition = ClampToTerrain(nextPosition);

        if (boundedPosition.x != nextPosition.x) cameraVelocity.x = 0f;
        if (boundedPosition.z != nextPosition.z) cameraVelocity.z = 0f;
        transform.position = boundedPosition;
    }

    private Vector3 GetFocusPosition()
    {
        Vector3 forward = Vector3.ProjectOnPlane(-cameraOffset, Vector3.up).normalized;
        Vector3 focus = target.transform.position + Vector3.up * focusHeight + forward * forwardFraming;
        if (useFocusBounds)
        {
            focus.x = Mathf.Clamp(focus.x, focusMinXZ.x, focusMaxXZ.x);
            focus.z = Mathf.Clamp(focus.z, focusMinXZ.y, focusMaxXZ.y);
        }
        return focus;
    }

    private Vector3 ClampToTerrain(Vector3 position)
    {
        if (boundaryTerrain == null || boundaryTerrain.terrainData == null)
        {
            return position;
        }

        if (!TryGetGroundFootprint(position, out Bounds footprint))
        {
            return position;
        }

        Vector3 terrainMin = boundaryTerrain.transform.position;
        Vector3 terrainSize = boundaryTerrain.terrainData.size;
        Vector3 terrainMax = terrainMin + terrainSize;

        if (view.orthographic)
        {
            float fitScale = Mathf.Min(
                terrainSize.x / Mathf.Max(footprint.size.x, 0.001f),
                terrainSize.z / Mathf.Max(footprint.size.z, 0.001f));
            if (fitScale < 1f)
            {
                view.orthographicSize *= fitScale;
                zoom = Mathf.Min(zoom, view.orthographicSize);
                if (!TryGetGroundFootprint(position, out footprint)) return position;
            }
        }

        float minX = position.x + terrainMin.x - footprint.min.x;
        float maxX = position.x + terrainMax.x - footprint.max.x;
        float minZ = position.z + terrainMin.z - footprint.min.z;
        float maxZ = position.z + terrainMax.z - footprint.max.z;
        position.x = minX <= maxX ? Mathf.Clamp(position.x, minX, maxX) : (minX + maxX) * 0.5f;
        position.z = minZ <= maxZ ? Mathf.Clamp(position.z, minZ, maxZ) : (minZ + maxZ) * 0.5f;
        return position;
    }

    private bool TryGetGroundFootprint(Vector3 position, out Bounds footprint)
    {
        var ground = new Plane(Vector3.up, boundaryTerrain.transform.position);
        Vector3 translation = position - transform.position;
        footprint = new Bounds();

        for (int corner = 0; corner < 4; corner++)
        {
            Ray ray = view.ViewportPointToRay(new Vector3(corner % 2, corner / 2, 0f));
            ray.origin += translation;
            if (!ground.Raycast(ray, out float distance)) return false;

            Vector3 point = ray.GetPoint(distance);
            if (corner == 0) footprint = new Bounds(point, Vector3.zero);
            else footprint.Encapsulate(point);
        }

        return true;
    }

    private void OnValidate()
    {
        minZoom = Mathf.Max(0.01f, minZoom);
        maxZoom = Mathf.Max(minZoom, maxZoom);
        sceneZoomMultiplier = Mathf.Max(0.5f, sceneZoomMultiplier);
        if (sharedProfile != null)
        {
            cameraOffset = sharedProfile.cameraOffset;
            focusHeight = sharedProfile.focusHeight;
            forwardFraming = sharedProfile.forwardFraming;
            movementLookAhead = sharedProfile.movementLookAhead;
            followSmoothTime = sharedProfile.followSmoothTime;
            minZoom = sharedProfile.minZoom * sceneZoomMultiplier;
            maxZoom = sharedProfile.maxZoom * sceneZoomMultiplier;
        }
    }
}
