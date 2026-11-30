using UnityEngine;

namespace Sagara.Village.Festival
{
    public enum CrowdActivity
    {
        IdleChat,
        Stroll,
        ListenSpeech,
        Dine,
        TendStall,
    }

    /// <summary>
    /// Menggerakkan setiap warga di Festival Bahari secara alami sesuai fase acara:
    /// berjalan santai, berbincang, berkumpul menyimak sambutan Bu Ratna, bertepuk tangan,
    /// melayani lapak ikan bakar/minuman, atau menikmati makan malam bersama di meja komunal.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FestivalCrowdAgent : MonoBehaviour
    {
        [SerializeField] private string agentId;
        [SerializeField] private float moveSpeed = 2.05f;
        [SerializeField] private float turnSpeed = 320f;
        [SerializeField] private float groundY = 0.068f;

        private Animator animator;
        private Vector3 anchorPos;
        private float anchorYaw;
        private Vector3 patrolPos;
        private bool hasPatrol;
        private bool goingToPatrol;
        private float patrolPauseUntil;
        private CrowdActivity activity = CrowdActivity.IdleChat;
        private bool clapping;
        private bool movingToTarget;
        private string currentAnim = string.Empty;
        private float animPhaseOffset;
        private float nextTalkBurstAt;
        private float talkBurstUntil;
        private float baseY;

        public string AgentId => string.IsNullOrEmpty(agentId) ? gameObject.name : agentId;

        private void Awake()
        {
            animator = GetComponentInChildren<Animator>();
            anchorPos = transform.position;
            anchorYaw = transform.eulerAngles.y;
            baseY = transform.position.y;
            animPhaseOffset = Mathf.Abs(gameObject.name.GetHashCode() % 100) * 0.0628f;
            nextTalkBurstAt = Time.unscaledTime + 1.5f + (animPhaseOffset % 3.5f);
        }

        public void SetGroundY(float y)
        {
            groundY = y;
            baseY = y;
        }

        public void CommandStage(Vector3 targetPos, float faceYaw, CrowdActivity newActivity, bool instant = false, Vector3? secondaryPatrol = null)
        {
            anchorPos = new Vector3(targetPos.x, groundY, targetPos.z);
            anchorYaw = faceYaw;
            activity = newActivity;
            clapping = false;
            hasPatrol = secondaryPatrol.HasValue && newActivity == CrowdActivity.Stroll;
            if (hasPatrol)
            {
                patrolPos = new Vector3(secondaryPatrol.Value.x, groundY, secondaryPatrol.Value.z);
                goingToPatrol = true;
                patrolPauseUntil = Time.unscaledTime + 1.2f + (animPhaseOffset % 2.4f);
            }

            if (instant)
            {
                transform.SetPositionAndRotation(anchorPos, Quaternion.Euler(0f, anchorYaw, 0f));
                movingToTarget = false;
                baseY = anchorPos.y;
                PlayState(activity == CrowdActivity.TendStall ? "Idle" : "Idle");
            }
            else
            {
                movingToTarget = Vector3.SqrMagnitude(Flat(transform.position) - Flat(anchorPos)) > 0.09f;
            }
        }

        public void SetClapping(bool active)
        {
            clapping = active;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f || dt > 0.2f) dt = 0.016f;

            // 1. Berjalan halus menuju titik staging fase baru
            if (movingToTarget)
            {
                if (MoveToward(anchorPos, dt))
                {
                    movingToTarget = false;
                    baseY = anchorPos.y;
                }
                else
                {
                    PlayState("Walk");
                    return;
                }
            }

            // 2. Mode jalan santai (strolling) keliling tepi alun-alun
            if (activity == CrowdActivity.Stroll && hasPatrol)
            {
                if (Time.unscaledTime < patrolPauseUntil)
                {
                    PlayState("Idle");
                    ApplyGentleLifeMotion(dt, swayAmp: 2.0f, bounceAmp: 0f);
                    return;
                }

                Vector3 dest = goingToPatrol ? patrolPos : anchorPos;
                if (MoveToward(dest, dt * 0.78f))
                {
                    goingToPatrol = !goingToPatrol;
                    patrolPauseUntil = Time.unscaledTime + 2.6f + (animPhaseOffset % 2.5f);
                    PlayState("Idle");
                }
                else
                {
                    PlayState("Walk");
                }
                return;
            }

            // 3. Hadap ke arah target fase & mainkan animasi alami (menyimak, bertepuk, berbincang, makan, melayani)
            Quaternion restRot = Quaternion.Euler(0f, anchorYaw, 0f);

            if (activity == CrowdActivity.ListenSpeech)
            {
                if (clapping)
                {
                    PlayState("Talk");
                    float phase = Time.unscaledTime * 6.2f + animPhaseOffset;
                    float hop = Mathf.Abs(Mathf.Sin(phase)) * 0.09f;
                    float sway = Mathf.Sin(phase * 0.6f) * 5.0f;
                    transform.position = new Vector3(anchorPos.x, baseY + hop, anchorPos.z);
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, restRot * Quaternion.Euler(0f, sway, 0f), turnSpeed * dt);
                }
                else
                {
                    PlayState("Idle");
                    float sway = Mathf.Sin(Time.unscaledTime * 1.6f + animPhaseOffset) * 2.4f;
                    transform.position = new Vector3(anchorPos.x, baseY, anchorPos.z);
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, restRot * Quaternion.Euler(0f, sway, 0f), turnSpeed * dt);
                }
                return;
            }

            if (activity == CrowdActivity.Dine)
            {
                bool chatNow = UpdateTalkBurst(2.2f, 3.6f);
                PlayState(chatNow ? "Talk" : "Idle");
                float phase = Time.unscaledTime * 2.1f + animPhaseOffset;
                float nod = chatNow ? Mathf.Abs(Mathf.Sin(phase * 1.4f)) * 0.035f : 0f;
                float sway = Mathf.Sin(phase) * (chatNow ? 6.5f : 3.2f);
                transform.position = new Vector3(anchorPos.x, baseY + nod, anchorPos.z);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, restRot * Quaternion.Euler(0f, sway, 0f), turnSpeed * dt);
                return;
            }

            if (activity == CrowdActivity.TendStall)
            {
                bool waveNow = UpdateTalkBurst(2.8f, 4.2f);
                PlayState(waveNow ? "Talk" : "Idle");
                float sway = Mathf.Sin(Time.unscaledTime * 1.9f + animPhaseOffset) * 5.0f;
                transform.position = new Vector3(anchorPos.x, baseY, anchorPos.z);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, restRot * Quaternion.Euler(0f, sway, 0f), turnSpeed * dt);
                return;
            }

            // Default: IdleChat
            bool talking = UpdateTalkBurst(2.4f, 4.5f);
            PlayState(talking ? "Talk" : "Idle");
            ApplyGentleLifeMotion(dt, swayAmp: talking ? 5.5f : 2.5f, bounceAmp: talking ? 0.025f : 0f, baseRot: restRot);
        }

        private bool UpdateTalkBurst(float duration, float pauseBetween)
        {
            float now = Time.unscaledTime;
            if (now < talkBurstUntil) return true;
            if (now >= nextTalkBurstAt)
            {
                talkBurstUntil = now + duration + (animPhaseOffset % 1.4f);
                nextTalkBurstAt = talkBurstUntil + pauseBetween + (animPhaseOffset % 2.8f);
                return true;
            }
            return false;
        }

        private void ApplyGentleLifeMotion(float dt, float swayAmp, float bounceAmp, Quaternion? baseRot = null)
        {
            float phase = Time.unscaledTime * 2.0f + animPhaseOffset;
            float bob = bounceAmp > 0f ? Mathf.Abs(Mathf.Sin(phase * 1.5f)) * bounceAmp : 0f;
            float sway = Mathf.Sin(phase) * swayAmp;
            Vector3 p = transform.position;
            transform.position = new Vector3(p.x, baseY + bob, p.z);
            if (baseRot.HasValue)
            {
                transform.rotation = Quaternion.RotateTowards(transform.rotation, baseRot.Value * Quaternion.Euler(0f, sway, 0f), turnSpeed * dt);
            }
        }

        private bool MoveToward(Vector3 destination, float dt)
        {
            Vector3 current = transform.position;
            Vector3 diff = new Vector3(destination.x - current.x, 0f, destination.z - current.z);
            float dist = diff.magnitude;
            if (dist <= 0.14f)
            {
                transform.position = new Vector3(destination.x, groundY, destination.z);
                return true;
            }

            Vector3 dir = diff / dist;
            float step = Mathf.Min(dist, moveSpeed * dt);
            transform.position = new Vector3(current.x + dir.x * step, groundY, current.z + dir.z * step);
            Quaternion targetRot = Quaternion.LookRotation(dir, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, turnSpeed * dt);
            return false;
        }

        private void PlayState(string stateName)
        {
            if (!animator || currentAnim == stateName) return;
            int hash = Animator.StringToHash(stateName);
            if (animator.HasState(0, hash))
            {
                animator.CrossFadeInFixedTime(hash, 0.22f, 0);
                currentAnim = stateName;
                // Perlambat sedikit animasi Stand_Talking_Angry supaya jadi gestur berbincang/ramah!
                animator.speed = stateName == "Talk" ? 0.72f : 1.0f;
            }
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
