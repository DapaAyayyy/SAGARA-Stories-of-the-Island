using System.Collections;
using System.Collections.Generic;
using Sagara.SceneTransitions;
using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
public sealed class HomeOpening : MonoBehaviour
{
    private enum Stage { Reveal, Arrival, FindLetter, Letter, Reaction, Done }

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
    [SerializeField, Min(.1f)] private float revealSeconds = 2.5f;

    private readonly List<Behaviour> pausedControls = new();
    private Stage stage = Stage.Done;
    private int line;
    private int lastInteractionFrame = -1;
    private bool exitLocked;
    private Coroutine reveal;
    private float questNoticeUntil;

    public Transform LetterTarget => stage == Stage.FindLetter ? letterbox : null;
    public bool OpeningActive => stage != Stage.Done;
    public bool InSequence => stage != Stage.Done && stage != Stage.FindLetter;
    public bool CanReadLetter => stage == Stage.FindLetter && NearLetter;
    internal string QuestNotice => Time.unscaledTime < questNoticeUntil
        ? "Quest baru · " + QuestLog.JudulSambutan
        : string.Empty;

    private bool NearLetter => new Vector2(player.transform.position.x - letterbox.position.x,
        player.transform.position.z - letterbox.position.z).sqrMagnitude <= readDistance * readDistance;

    private void Start()
    {
        if (QuestLog.Semua.Count > 0 || !player || !cameraFollow || !letterbox || !dialogue || !letter) return;

        if (villageExit && villageExit.enabled)
        {
            villageExit.enabled = false;
            exitLocked = true;
        }

        PauseControls();
        stage = Stage.Reveal;
        reveal = StartCoroutine(RevealHome());
    }

    private IEnumerator RevealHome()
    {
        Camera camera = cameraFollow.GetComponent<Camera>();
        cameraFollow.RestoreGameplayCamera(snapPosition: true, resetZoomToDefault: true);
        Vector3 gameplayPosition = camera.transform.position;
        float gameplayZoom = camera.orthographicSize;
        Vector3 overviewOffset = camera.transform.right * -1.7f
            + Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized * 1.8f;
        cameraFollow.enabled = false;
        camera.transform.position = gameplayPosition + overviewOffset;
        if (camera.orthographic) camera.orthographicSize = gameplayZoom * 1.6f;

        while (SagaraSceneTransition.IsTransitioning || SceneTransitionFade.IsTransitioning) yield return null;

        for (float elapsed = 0f; elapsed < revealSeconds; elapsed += Time.unscaledDeltaTime)
        {
            float t = Mathf.SmoothStep(0f, 1f, elapsed / revealSeconds);
            camera.transform.position = Vector3.Lerp(gameplayPosition + overviewOffset, gameplayPosition, t);
            if (camera.orthographic) camera.orthographicSize = Mathf.Lerp(gameplayZoom * 1.6f, gameplayZoom, t);
            yield return null;
        }

        RestoreCamera();
        reveal = null;
        stage = Stage.Arrival;
        dialogue.ShowScriptedLine("MC", ArrivalLines[0], neutralPortrait, Advance);
    }

    private void Update()
    {
        if (stage != Stage.Done && Keyboard.current?.eKey.wasPressedThisFrame == true)
            Advance();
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
                    dialogue.ShowScriptedLine("MC", ArrivalLines[line], surprisedPortrait, Advance);
                    break;
                }
                stage = Stage.FindLetter;
                dialogue.HideScriptedLine();
                ResumeControls();
                break;
            case Stage.FindLetter when NearLetter:
                stage = Stage.Letter;
                PauseControls();
                cameraFollow.enabled = false;
                letter.ShowInvitation("Untukmu yang akhirnya kembali,", Invitation, Advance);
                break;
            case Stage.Letter:
                stage = Stage.Reaction;
                letter.HideInvitation();
                dialogue.ShowScriptedLine("MC",
                    "Bu Ratna ternyata masih mengingatku. Sebaiknya aku mampir ke Balai Desa untuk menyapanya.",
                    thinkingPortrait, Advance);
                break;
            case Stage.Reaction:
                stage = Stage.Done;
                QuestLog.Mulai(QuestLog.IdSambutan, QuestLog.JudulSambutan, QuestLog.TujuanSambutan,
                    string.Empty, QuestLog.IdSambutan, 1);
                UnlockExit();
                RestoreCamera();
                ResumeControls();
                dialogue.HideScriptedLine();
                questNoticeUntil = Time.unscaledTime + 4f;
                break;
        }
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

    private void RestoreCamera()
    {
        if (!cameraFollow) return;
        cameraFollow.enabled = true;
        cameraFollow.RestoreGameplayCamera(snapPosition: true);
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
        if (InSequence) RestoreCamera();
        ResumeControls();
        UnlockExit();
        if (dialogue) dialogue.HideScriptedLine();
        if (letter) letter.HideInvitation();
        stage = Stage.Done;
    }
}
