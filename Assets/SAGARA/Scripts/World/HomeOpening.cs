using System.Collections;
using System.Collections.Generic;
using Sagara.DermagaV2;
using Sagara.SceneTransitions;
using Sagara.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

[DisallowMultipleComponent]
public sealed class HomeOpening : MonoBehaviour
{
    private enum Stage { Reveal, Arrival, FindLetter, Letter, Reaction, Done }

    private const string ProtagonistSpeakerName = "Sagara";

    private static readonly string[] ArrivalLines =
    {
        "Akhirnya sampai juga. Sudah lama sekali aku tidak melihat rumah ini.",
        "Hm? Sepertinya ada surat yang ditinggalkan untukku."
    };

    private const string Invitation =
        "Selamat datang kembali di Desa Lembayung! Ibu senang sekali mendengar kabar kepulanganmu.\n\n" +
        "Sudah banyak yang berubah sejak terakhir kali kamu berada di sini. Terlebih setelah badai yang melanda desa beberapa waktu lalu.\n\n" +
        "Kalau kamu sudah selesai beristirahat, mampirlah ke Balai Desa. Ibu ingin bertemu denganmu dan menceritakan beberapa hal.\n\n" +
        "Sampai bertemu nanti!";

    public static bool IsAnyInSequence { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic()
    {
        IsAnyInSequence = false;
    }

    [SerializeField] private PlayerMovement player;
    [SerializeField] private PlayerCameraFollow cameraFollow;
    [SerializeField] private Transform letterbox;
    [SerializeField] private SceneTransitionTrigger villageExit;
    [SerializeField] private NpcDialogueUI dialogue;
    [SerializeField] private InfoBoardUI letter;
    [SerializeField] private Texture2D neutralPortrait;
    [SerializeField] private Texture2D surprisedPortrait;
    [SerializeField] private Texture2D thinkingPortrait;
    [SerializeField, Min(.5f)] private float readDistance = 1.7f;
    [SerializeField, Min(.1f)] private float revealSeconds = 3.6f;

    private readonly List<Behaviour> pausedControls = new();
    private SagaraCinematicDialogueOverlay cinematicDialogue;
    private Animator playerAnimator;
    private Stage stage = Stage.Done;
    private int line;
    private int lastInteractionFrame = -1;
    private bool exitLocked;
    private Coroutine reveal;
    private Coroutine cameraGlide;
    private float questNoticeUntil;

    public Transform LetterTarget => stage == Stage.FindLetter ? letterbox : null;
    public bool OpeningActive => stage != Stage.Done;
    public bool InSequence => stage != Stage.Done && stage != Stage.FindLetter;
    public bool CanReadLetter => stage == Stage.FindLetter && NearLetter;
    internal string QuestNotice => Time.unscaledTime < questNoticeUntil
        ? "Quest baru · " + QuestLog.JudulSambutan
        : string.Empty;

    private bool NearLetter => letterbox && player && new Vector2(player.transform.position.x - letterbox.position.x,
        player.transform.position.z - letterbox.position.z).sqrMagnitude <= readDistance * readDistance;

    private void Start()
    {
        if (QuestLog.Semua.Count > 0 || !player || !cameraFollow || !letterbox || !letter) return;

        // Fresh adventure initialization safeguard: guarantees Dermaga & quest cinematics start clean
        // even when launched directly from RumahDanKebun in Editor (never affects app settings).
        DermagaQuestSave.ResetProgressForNewAdventure();
        DermagaOpeningDroneCinematic.ResetForNewAdventure();
        SagaraQuestCinematicDirector.ResetForNewAdventure();

        playerAnimator = player.GetComponentInChildren<Animator>();
        EnsureCinematicDialogue();

        if (villageExit && villageExit.enabled)
        {
            villageExit.enabled = false;
            exitLocked = true;
        }

        PauseControls();
        SetStage(Stage.Reveal);
        reveal = StartCoroutine(RevealHome());
    }

    private void EnsureCinematicDialogue()
    {
        if (cinematicDialogue != null) return;
        var host = new GameObject("_HomeCinematicDialogue");
        host.transform.SetParent(transform, false);
        cinematicDialogue = host.AddComponent<SagaraCinematicDialogueOverlay>();
        PanelSettings sharedPs = dialogue ? dialogue.GetComponent<UIDocument>()?.panelSettings : null;
        cinematicDialogue.EnsureBuilt(sharedPs);
    }

    private void SetStage(Stage next)
    {
        stage = next;
        IsAnyInSequence = InSequence;
    }

    private IEnumerator RevealHome()
    {
        Camera cam = cameraFollow.GetComponent<Camera>();
        cameraFollow.RestoreGameplayCamera(snapPosition: true, resetZoomToDefault: true);
        Vector3 gameplayPos = cam.transform.position;
        Quaternion gameplayRot = cam.transform.rotation;
        float gameplayZoom = cam.orthographicSize;

        // Intentional 3D establishing drone sweep showcasing Sagara's home, garden, well, and warm yard
        // angled downward cleanly so outer terrain boundaries are never visible, gliding into personal monologue framing.
        Vector3 homeFocus = player.transform.position + new Vector3(0.3f, 0.85f, 0.2f);
        Vector3 droneStart = player.transform.position + new Vector3(-5.2f, 8.6f, -9.2f);
        Vector3 droneMid = player.transform.position + new Vector3(2.8f, 7.6f, -8.8f);
        Vector3 monologuePos = player.transform.position + new Vector3(-1.35f, 11.4f, -11.6f);
        Quaternion monologueRot = Quaternion.LookRotation((player.transform.position + Vector3.up * 0.95f) - monologuePos, Vector3.up);
        float monologueOrtho = Mathf.Max(3.95f, gameplayZoom * 0.80f);

        cameraFollow.enabled = false;
        cam.orthographic = false;
        cam.fieldOfView = 39f;
        cam.transform.SetPositionAndRotation(droneStart, Quaternion.LookRotation(homeFocus - droneStart, Vector3.up));

        // Gently face the house/yard and idle warmly during arrival
        PlayPlayerAnim("Idle", 1.0f);

        while (SagaraSceneTransition.IsTransitioning || SceneTransitionFade.IsTransitioning) yield return null;

        // Smooth 3D aerial sweep over the home compound
        float sweepDur = Mathf.Max(2.2f, revealSeconds * 0.72f);
        for (float elapsed = 0f; elapsed < sweepDur; elapsed += Time.unscaledDeltaTime)
        {
            float u = Mathf.Clamp01(elapsed / sweepDur);
            float e = u * u * (3f - 2f * u);
            Vector3 p = QuadraticBezier(droneStart, droneMid, monologuePos, e);
            Vector3 look = Vector3.Lerp(homeFocus, player.transform.position + new Vector3(0.2f, 1.0f, 0.25f), e);
            cam.transform.SetPositionAndRotation(p, Quaternion.LookRotation(look - p, Vector3.up));
            cam.fieldOfView = Mathf.Lerp(39f, 35f, e);
            yield return null;
        }

        // Smooth handoff into crisp orthographic intimate framing for Sagara's opening monologue
        cam.orthographic = true;
        cam.orthographicSize = monologueOrtho;
        cam.transform.SetPositionAndRotation(monologuePos, monologueRot);

        reveal = null;
        SetStage(Stage.Arrival);
        PlayPlayerAnim("Talk", 0.82f);
        cinematicDialogue.ShowLine(ProtagonistSpeakerName, ArrivalLines[0], neutralPortrait, Advance);
    }

    private static Vector3 QuadraticBezier(Vector3 a, Vector3 b, Vector3 c, float t)
    {
        float inv = 1f - t;
        return inv * inv * a + 2f * inv * t * b + t * t * c;
    }

    private void Update()
    {
        if (stage == Stage.Done) return;
        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        bool pressed = kb.eKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame
            || (stage == Stage.Arrival || stage == Stage.Reaction) && kb.spaceKey.wasPressedThisFrame;
        if (!pressed) return;

        if ((stage == Stage.Arrival || stage == Stage.Reaction) && cinematicDialogue != null && cinematicDialogue.IsVisible)
        {
            cinematicDialogue.RequestAdvanceOrComplete();
            return;
        }

        if (stage == Stage.FindLetter || stage == Stage.Letter)
        {
            Advance();
        }
    }

    internal void TryReadLetter()
    {
        if (CanReadLetter) Advance();
    }

    private void Advance()
    {
        if (lastInteractionFrame == Time.frameCount) return;
        lastInteractionFrame = Time.frameCount;

        switch (stage)
        {
            case Stage.Arrival:
                if (++line < ArrivalLines.Length)
                {
                    // Glance gently toward the letterbox near the porch
                    FaceToward(letterbox.position);
                    PlayPlayerAnim("Talk", 0.85f);
                    cinematicDialogue.ShowLine(ProtagonistSpeakerName, ArrivalLines[line], surprisedPortrait, Advance);
                    break;
                }
                SetStage(Stage.FindLetter);
                PlayPlayerAnim("Idle", 1.0f);
                cinematicDialogue.Hide();
                SmoothRestoreCamera(0.55f);
                ResumeControls();
                break;

            case Stage.FindLetter when NearLetter:
                SetStage(Stage.Letter);
                PauseControls();
                FaceToward(letterbox.position);
                PlayPlayerAnim("Idle", 1.0f);
                if (cameraGlide != null) { StopCoroutine(cameraGlide); cameraGlide = null; }
                cameraFollow.enabled = false;
                letter.ShowInvitation("Untukmu yang akhirnya kembali,", Invitation, Advance);
                break;

            case Stage.Letter:
                SetStage(Stage.Reaction);
                letter.HideInvitation();
                PlayPlayerAnim("Talk", 0.80f);
                EnsureCinematicDialogue();
                cinematicDialogue.ShowLine(
                    ProtagonistSpeakerName,
                    "Bu Ratna ternyata masih mengingatku. Sebaiknya aku mampir ke Balai Desa untuk menyapanya.",
                    thinkingPortrait,
                    Advance);
                break;

            case Stage.Reaction:
                SetStage(Stage.Done);
                PlayPlayerAnim("Idle", 1.0f);
                QuestLog.Mulai(QuestLog.IdSambutan, QuestLog.JudulSambutan, QuestLog.TujuanSambutan,
                    string.Empty, QuestLog.IdSambutan, 1);
                UnlockExit();
                cinematicDialogue.Hide();
                SmoothRestoreCamera(0.55f);
                ResumeControls();
                questNoticeUntil = Time.unscaledTime + 4.2f;
                break;
        }
    }

    private void FaceToward(Vector3 worldPos)
    {
        if (!player) return;
        Vector3 dir = worldPos - player.transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.01f)
        {
            player.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
        }
    }

    private void PlayPlayerAnim(string stateName, float speed)
    {
        if (!playerAnimator || !playerAnimator.isInitialized) return;
        playerAnimator.SetBool("isWalking", false);
        int hash = Animator.StringToHash(stateName);
        if (playerAnimator.HasState(0, hash))
        {
            playerAnimator.CrossFadeInFixedTime(hash, 0.2f, 0);
            playerAnimator.speed = speed;
        }
    }

    private void SmoothRestoreCamera(float duration)
    {
        if (!cameraFollow) return;
        if (cameraGlide != null) StopCoroutine(cameraGlide);
        cameraGlide = StartCoroutine(GlideToGameplayCamera(duration));
    }

    private IEnumerator GlideToGameplayCamera(float duration)
    {
        Camera cam = cameraFollow.GetComponent<Camera>();
        if (!cam)
        {
            RestoreCameraImmediate();
            yield break;
        }

        Vector3 startPos = cam.transform.position;
        Quaternion startRot = cam.transform.rotation;
        float startOrtho = cam.orthographicSize;

        // Compute exact target gameplay pose cleanly
        cameraFollow.RestoreGameplayCamera(snapPosition: true, resetZoomToDefault: true);
        Vector3 endPos = cam.transform.position;
        Quaternion endRot = cam.transform.rotation;
        float endOrtho = cam.orthographicSize;

        cam.orthographic = true;
        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            float e = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / duration));
            cam.transform.SetPositionAndRotation(
                Vector3.Lerp(startPos, endPos, e),
                Quaternion.Slerp(startRot, endRot, e));
            cam.orthographicSize = Mathf.Lerp(startOrtho, endOrtho, e);
            yield return null;
        }

        RestoreCameraImmediate();
        cameraGlide = null;
    }

    private void PauseControls()
    {
        Pause(player);
        Pause(player.GetComponent<PlayerFarmingInteraction>());
        Pause(player.GetComponent<PlayerWateringInteraction>());
        Pause(player.GetComponent<PlayerTrashInteraction>());
    }

    private void Pause(Behaviour control)
    {
        if (!control || !control.enabled) return;
        pausedControls.Add(control);
        control.enabled = false;
    }

    private void ResumeControls()
    {
        foreach (Behaviour control in pausedControls)
        {
            if (control) control.enabled = true;
        }
        pausedControls.Clear();
    }

    private void RestoreCameraImmediate()
    {
        if (!cameraFollow) return;
        cameraFollow.enabled = true;
        cameraFollow.RestoreGameplayCamera(snapPosition: true, resetZoomToDefault: true);
    }

    private void UnlockExit()
    {
        if (exitLocked && villageExit) villageExit.enabled = true;
        exitLocked = false;
    }

    private void OnDisable()
    {
        if (reveal != null) StopCoroutine(reveal);
        reveal = null;
        if (cameraGlide != null) StopCoroutine(cameraGlide);
        cameraGlide = null;
        if (InSequence) RestoreCameraImmediate();
        ResumeControls();
        UnlockExit();
        if (cinematicDialogue) cinematicDialogue.Hide(immediate: true);
        if (dialogue) dialogue.HideScriptedLine();
        if (letter) letter.HideInvitation();
        SetStage(Stage.Done);
    }
}
