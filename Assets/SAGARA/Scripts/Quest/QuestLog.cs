using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>Tahap sebuah quest.</summary>
public enum QuestStatus
{
    BelumDiambil,
    Aktif,
    SiapDilaporkan, // target sudah tercapai, tinggal lapor ke NPC pemberi quest
    Selesai,
}

/// <summary>Data satu quest, misalnya "Bersihkan Alun-Alun: 2/5".</summary>
public sealed class QuestData
{
    public string Id { get; }
    public string Judul { get; }
    public string Tujuan { get; }
    public string PesanLapor { get; }
    public string Jenis { get; }
    public int Target { get; }
    public int Progres { get; internal set; }
    public QuestStatus Status { get; internal set; }

    public QuestData(string id, string judul, string tujuan, string pesanLapor, string jenis, int target)
    {
        Id = id;
        Judul = judul;
        Tujuan = tujuan;
        PesanLapor = pesanLapor;
        Jenis = jenis;
        Target = Math.Max(1, target);
        Status = QuestStatus.Aktif;
    }

    /// <summary>Teks singkat untuk UI, misalnya "Bersihkan Alun-Alun: 2/5".</summary>
    public string TeksSingkat => Status == QuestStatus.SiapDilaporkan
        ? Judul + " beres! " + PesanLapor
        : Judul + ": " + Progres + "/" + Target;
}

/// <summary>
/// Catatan semua quest pemain untuk RumahDanKebun & MainVillage.
/// Tersimpan di memori selama game berjalan dan otomatis dipersistensikan ke JSON di disk
/// (<c>Application.persistentDataPath/SAGARA/village-quests.json</c>) dengan backup atomik.
/// </summary>
public static class QuestLog
{
    public const string JenisSampah = "Sampah";
    public const string JenisPanen = "Panen";
    internal const string IdSambutan = "SelamatDatangKembali";
    internal const string JudulSambutan = "Selamat Datang Kembali";
    internal const string TujuanSambutan = "Temui Bu Ratna di Balai Desa";
    internal const string TujuanLaporPanen = "Serahkan hasil panen ke Bu Ratna";

    private const int CurrentSchemaVersion = 1;
    private const string SaveFolderName = "SAGARA";
    private const string SaveFileName = "village-quests.json";

    [Serializable]
    private sealed class QuestEntrySnapshot
    {
        public string id;
        public string judul;
        public string tujuan;
        public string pesanLapor;
        public string jenis;
        public int target;
        public int progres;
        public int status;
    }

    [Serializable]
    private sealed class QuestLogSnapshot
    {
        public int schemaVersion = CurrentSchemaVersion;
        public QuestEntrySnapshot[] quests = Array.Empty<QuestEntrySnapshot>();
    }

    private static readonly List<QuestData> daftar = new List<QuestData>();

    /// <summary>Dipanggil setiap ada quest baru, progres bertambah, atau quest selesai.</summary>
    public static event Action Berubah;

    public static IReadOnlyList<QuestData> Semua => daftar;

    public static string ActiveSaveFilePath =>
        Path.Combine(Application.persistentDataPath, SaveFolderName, SaveFileName);

    internal static bool KebunTerbuka => StatusDari("KebunUntukDesa") != QuestStatus.BelumDiambil;

    public static QuestData Cari(string id) => daftar.Find(q => q.Id == id);

    public static QuestStatus StatusDari(string id)
    {
        QuestData quest = Cari(id);
        return quest == null ? QuestStatus.BelumDiambil : quest.Status;
    }

    /// <summary>Quest yang sedang dikerjakan (paling baru diambil), atau null.</summary>
    public static QuestData QuestBerjalan =>
        daftar.FindLast(q => q.Status == QuestStatus.Aktif || q.Status == QuestStatus.SiapDilaporkan);

    public static QuestData Mulai(string id, string judul, string tujuan, string pesanLapor, string jenis, int target)
    {
        QuestData quest = Cari(id);
        if (quest != null)
        {
            return quest;
        }

        quest = new QuestData(id, judul, tujuan, pesanLapor, jenis, target);
        daftar.Add(quest);
        SaveToDisk();
        Berubah?.Invoke();
        return quest;
    }

    /// <summary>
    /// Dipanggil gameplay saat pemain melakukan sesuatu, misalnya memungut 1 sampah atau memanen 1 wortel.
    /// Kalau target quest tercapai, quest menjadi "siap dilaporkan".
    /// </summary>
    public static void Laporkan(string jenis, int jumlah)
    {
        if (jumlah <= 0)
        {
            return;
        }

        bool berubah = false;
        foreach (QuestData quest in daftar)
        {
            if (quest.Status != QuestStatus.Aktif || quest.Jenis != jenis)
            {
                continue;
            }

            quest.Progres = Math.Min(quest.Progres + jumlah, quest.Target);
            if (quest.Progres >= quest.Target)
            {
                quest.Status = QuestStatus.SiapDilaporkan;
            }

            berubah = true;
        }

        if (berubah)
        {
            SaveToDisk();
            Berubah?.Invoke();
        }
    }

    public static void Selesaikan(string id)
    {
        QuestData quest = Cari(id);
        if (quest == null || quest.Status == QuestStatus.Selesai)
        {
            return;
        }

        quest.Progres = quest.Target;
        quest.Status = QuestStatus.Selesai;
        SaveToDisk();
        Berubah?.Invoke();
    }

    internal static void ResetUntukPermainanBaru()
    {
        daftar.Clear();
        DeleteSaveFiles();
        Berubah?.Invoke();
    }

    internal static void DeleteSaveFiles()
    {
        try
        {
            string primary = ActiveSaveFilePath;
            string backup = primary + ".bak";
            if (File.Exists(primary)) File.Delete(primary);
            if (File.Exists(backup)) File.Delete(backup);
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
        {
            Debug.LogWarning($"[QuestLog] Could not delete save files: {ex.Message}");
        }
    }

    internal static string SerializeToJson()
    {
        var snap = new QuestLogSnapshot
        {
            schemaVersion = CurrentSchemaVersion,
            quests = new QuestEntrySnapshot[daftar.Count],
        };

        for (int i = 0; i < daftar.Count; i++)
        {
            QuestData q = daftar[i];
            snap.quests[i] = new QuestEntrySnapshot
            {
                id = q.Id,
                judul = q.Judul,
                tujuan = q.Tujuan,
                pesanLapor = q.PesanLapor,
                jenis = q.Jenis,
                target = q.Target,
                progres = q.Progres,
                status = (int)q.Status,
            };
        }

        return JsonUtility.ToJson(snap, prettyPrint: true);
    }

    internal static bool TryLoadFromJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        QuestLogSnapshot snap;
        try
        {
            snap = JsonUtility.FromJson<QuestLogSnapshot>(json);
        }
        catch (Exception)
        {
            return false;
        }

        if (snap == null || snap.schemaVersion != CurrentSchemaVersion || snap.quests == null)
        {
            return false;
        }

        var loaded = new List<QuestData>(snap.quests.Length);
        var seenIds = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < snap.quests.Length; i++)
        {
            QuestEntrySnapshot e = snap.quests[i];
            if (e == null || string.IsNullOrWhiteSpace(e.id) || !seenIds.Add(e.id))
            {
                return false;
            }
            if (e.status < (int)QuestStatus.BelumDiambil || e.status > (int)QuestStatus.Selesai)
            {
                return false;
            }

            var q = new QuestData(
                e.id,
                e.judul ?? string.Empty,
                e.tujuan ?? string.Empty,
                e.pesanLapor ?? string.Empty,
                e.jenis ?? string.Empty,
                Math.Max(1, e.target));
            q.Progres = Mathf.Clamp(e.progres, 0, q.Target);
            q.Status = (QuestStatus)e.status;
            loaded.Add(q);
        }

        daftar.Clear();
        daftar.AddRange(loaded);
        return true;
    }

    internal static void SaveToDisk()
    {
        if (!Application.isPlaying)
        {
            return;
        }

        string primary = ActiveSaveFilePath;
        string backup = primary + ".bak";
        string temp = primary + ".tmp";
        try
        {
            string dir = Path.GetDirectoryName(primary);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            byte[] payload = Encoding.UTF8.GetBytes(SerializeToJson());
            using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                stream.Write(payload, 0, payload.Length);
                stream.Flush(flushToDisk: true);
            }

            if (File.Exists(primary))
            {
                File.Replace(temp, primary, backup, ignoreMetadataErrors: true);
            }
            else
            {
                File.Move(temp, primary);
            }
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
        {
            Debug.LogWarning($"[QuestLog] Failed to persist village quests: {ex.Message}");
            try
            {
                if (File.Exists(temp)) File.Delete(temp);
            }
            catch (Exception)
            {
                // Best-effort cleanup of abandoned temp file.
            }
        }
    }

    internal static bool LoadFromDisk()
    {
        string primary = ActiveSaveFilePath;
        string backup = primary + ".bak";

        if (TryReadFile(primary))
        {
            return true;
        }

        if (TryReadFile(backup))
        {
            Debug.LogWarning("[QuestLog] Restored village quest progress from backup.");
            return true;
        }

        return false;
    }

    private static bool TryReadFile(string path)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
        {
            return false;
        }

        try
        {
            string json = File.ReadAllText(path, Encoding.UTF8);
            return TryLoadFromJson(json);
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
        {
            return false;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSaatPlay()
    {
        daftar.Clear();
        Berubah = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void LoadSavedQuestsOnBoot()
    {
        LoadFromDisk();
    }
}
