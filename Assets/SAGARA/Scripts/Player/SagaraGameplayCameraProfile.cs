using UnityEngine;

namespace Sagara.CameraSystem
{
    /// <summary>
    /// Shared standard gameplay camera profile for all playable outdoor SAGARA areas
    /// (DermagaV2, MainVillage, MainVillage_Festival, RumahDanKebun).
    /// Ensures cohesive elevated 3/4 cozy-RPG framing, consistent character screen-space scale,
    /// unified zoom limits, and smooth responsive damping while keeping scene boundaries separate.
    /// </summary>
    [CreateAssetMenu(menuName = "SAGARA/Standard Gameplay Camera Profile", fileName = "SAGARA_StandardGameplayCamera")]
    public sealed class SagaraGameplayCameraProfile : ScriptableObject
    {
        [Header("Projection & Standard Elevated 3/4 Angle (~44.6 deg pitch, ~6.3 deg yaw)")]
        public bool orthographic = true;
        public Vector3 cameraOffset = new Vector3(-1.70f, 15.20f, -15.30f);
        [Min(1f)] public float defaultOrthoSize = 5.25f;
        [Range(20f, 70f)] public float perspectiveFov = 42f;
        [Min(0.05f)] public float nearClipPlane = 0.1f;
        [Min(50f)] public float farClipPlane = 450f;

        [Header("Framing & Follow Feel")]
        public float focusHeight = 0.45f;
        [Min(0f)] public float forwardFraming = 0.42f;
        [Min(0f)] public float movementLookAhead = 0.16f;
        [Min(0.01f)] public float followSmoothTime = 0.15f;

        [Header("Zoom Limits")]
        [Min(1f)] public float minZoom = 4.20f;
        [Min(1f)] public float maxZoom = 8.00f;
        [Min(0.01f)] public float zoomPerWheelStep = 0.35f;
    }
}
