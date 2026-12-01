using UnityEngine;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

[DisallowMultipleComponent]
[RequireComponent(typeof(UIDocument))]
public sealed class FarmingQuestHud : MonoBehaviour
{
    private const string QuestId = "KebunUntukDesa";
    private const float FarmArrivalDistance = 1f;

    [SerializeField] private FontAsset displayFont;

    [Header("Minimap")]
    [SerializeField] private Texture2D minimapArtwork;
    [SerializeField] private Vector2 minimapCenter;
    [SerializeField, Min(1f)] private float minimapSpan = 96f;
    [SerializeField, Min(1f)] private float minimapVisibleSpan = 36f;
    [SerializeField] private Vector2[] minimapLandmarks;
    [SerializeField] private PlayerWateringInteraction player;
    [SerializeField] private Transform wateringCan;
    [SerializeField] private Transform farmTarget;
    [SerializeField] private Transform villageExit;

    private VisualElement minimapSlot;
    private VillageMinimap minimap;
    private QuestWaypoint waypoint;
    private Bounds? farmBounds;
    private bool farmReached;
    private VisualElement tracker;
    private Label title;
    private Label objective;
    private QuestData quest;
    private HomeOpening opening;
    private Transform letterTarget;
    private QuestData welcomeQuest;

    private void OnEnable()
    {
        VisualElement root = GetComponent<UIDocument>().rootVisualElement;
        opening = GetComponent<HomeOpening>();
        root.pickingMode = PickingMode.Ignore;
        root.StretchToParentSize();
        tracker = root.Q("FarmingQuestTracker");
        title = root.Q<Label>("FarmingQuestTitle");
        objective = root.Q<Label>("FarmingQuestObjective");
        minimapSlot = root.Q("FarmingMinimapSlot");
        if (minimapSlot != null && minimapArtwork != null && player != null)
        {
            minimap = new VillageMinimap(
                minimapSlot, minimapArtwork, minimapCenter, minimapSpan, minimapVisibleSpan, minimapLandmarks);
        }

        if (displayFont != null)
        {
            FontDefinition font = FontDefinition.FromSDFFont(displayFont);
            title.style.unityFontDefinition = font;
            objective.style.unityFontDefinition = font;
            if (minimapSlot != null) minimapSlot.style.unityFontDefinition = font;
        }

        root.Q("FarmingQuestScrim").generateVisualContent += DrawScrim;
        root.Q("FarmingQuestRule").generateVisualContent += DrawRule;
        waypoint = new QuestWaypoint(root, displayFont);
        QuestLog.Berubah += RefreshQuest;
        RefreshQuest();
    }

    private void Start()
    {
        foreach (FarmTile tile in FindObjectsByType<FarmTile>(FindObjectsSortMode.None))
        {
            if (tile.gameObject.scene != gameObject.scene) continue;

            Bounds tileBounds = tile.SoilRenderer.bounds;
            Bounds combinedBounds = farmBounds ?? tileBounds;
            combinedBounds.Encapsulate(tileBounds);
            farmBounds = combinedBounds;
        }
    }

    private void OnDisable()
    {
        QuestLog.Berubah -= RefreshQuest;
        minimapSlot?.Clear();
        minimap = null;
        waypoint?.Remove();
        waypoint = null;
    }

    private void LateUpdate()
    {
        if (player == null) return;

        Vector3 playerPosition = player.transform.position;
        Transform currentLetterTarget = opening ? opening.LetterTarget : null;
        if (currentLetterTarget != letterTarget)
        {
            letterTarget = currentLetterTarget;
            RefreshTracker();
        }

        bool openingSequence = (opening && opening.InSequence) || Sagara.UI.SagaraQuestCinematicDirector.IsAnyPlaying;
        if (tracker != null)
        {
            if (openingSequence) tracker.style.display = DisplayStyle.None;
            else RefreshTracker();
        }
        bool activeQuest = quest?.Status == QuestStatus.Aktif;
        if (activeQuest && player.HasWateringCan && farmTarget != null && !farmReached)
        {
            Vector3 nearest = farmBounds?.ClosestPoint(playerPosition) ?? farmTarget.position;
            farmReached = FlatDistance(playerPosition, nearest) <= FarmArrivalDistance;
        }

        Transform target = letterTarget ? letterTarget : welcomeQuest?.Status == QuestStatus.Aktif
            ? villageExit : quest?.Status switch
        {
            QuestStatus.Aktif when !player.HasWateringCan => wateringCan,
            QuestStatus.Aktif when !farmReached => farmTarget,
            QuestStatus.SiapDilaporkan => villageExit,
            _ => null
        };
        minimap?.Update(!openingSequence, player.transform, target);
        bool showWaypoint = !openingSequence && target != null && (target != wateringCan || !player.CanPickUp)
            && (target != letterTarget || !opening.CanReadLetter)
            && !SceneTransitionFade.IsTransitioning;
        float distance = showWaypoint ? FlatDistance(playerPosition, target.position) : 0f;
        waypoint?.Update(showWaypoint, target, distance);
    }

    private static float FlatDistance(Vector3 a, Vector3 b)
        => new Vector2(a.x - b.x, a.z - b.z).magnitude;

    private void RefreshQuest()
    {
        QuestData currentQuest = QuestLog.Cari(QuestId);
        if (quest != currentQuest) farmReached = false;
        quest = currentQuest;
        welcomeQuest = QuestLog.Cari(QuestLog.IdSambutan);
        RefreshTracker();
    }

    private void RefreshTracker()
    {
        if (letterTarget)
        {
            tracker.style.display = DisplayStyle.Flex;
            title.text = "Kembali ke Lembayung";
            objective.text = "Baca surat di depan rumah";
            return;
        }
        if (welcomeQuest?.Status == QuestStatus.Aktif)
        {
            tracker.style.display = DisplayStyle.Flex;
            title.text = welcomeQuest.Judul;
            objective.text = welcomeQuest.Tujuan;
            return;
        }

        bool readyToReport = quest?.Status == QuestStatus.SiapDilaporkan;
        bool visible = readyToReport || quest?.Status == QuestStatus.Aktif;
        tracker.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        if (!visible) return;

        title.text = quest.Judul;
        objective.text = readyToReport ? QuestLog.TujuanLaporPanen : $"Panen wortel {quest.Progres}/{quest.Target}";
    }

    private static void DrawScrim(MeshGenerationContext context)
    {
        DrawFade(context, new Color32(10, 28, 34, 142));
    }

    private static void DrawRule(MeshGenerationContext context)
    {
        DrawFade(context, new Color32(252, 218, 128, 245));
    }

    private static void DrawFade(MeshGenerationContext context, Color32 color)
    {
        Rect rect = context.visualElement.contentRect;
        if (rect.width <= 0f || rect.height <= 0f) return;

        var transparent = new Color32(color.r, color.g, color.b, 0);
        MeshWriteData mesh = context.Allocate(4, 6);
        mesh.SetNextVertex(new Vertex { position = new Vector3(rect.xMin, rect.yMin, Vertex.nearZ), tint = color });
        mesh.SetNextVertex(new Vertex { position = new Vector3(rect.xMax, rect.yMin, Vertex.nearZ), tint = transparent });
        mesh.SetNextVertex(new Vertex { position = new Vector3(rect.xMax, rect.yMax, Vertex.nearZ), tint = transparent });
        mesh.SetNextVertex(new Vertex { position = new Vector3(rect.xMin, rect.yMax, Vertex.nearZ), tint = color });
        mesh.SetNextIndex(0);
        mesh.SetNextIndex(1);
        mesh.SetNextIndex(2);
        mesh.SetNextIndex(0);
        mesh.SetNextIndex(2);
        mesh.SetNextIndex(3);
    }
}
