using System;
using System.IO;
using UnityEngine;

public class LocalPointsManager : MonoBehaviour
{
    private const string FileName = "ecosort_points.json";

    private static readonly string[] ShortMonthNames =
    {
        "Jan", "Feb", "Mar", "Apr", "Mei", "Jun",
        "Jul", "Agu", "Sep", "Okt", "Nov", "Des"
    };

    [Serializable]
    private class PointsData
    {
        public int totalPoints;
        public int todayPoints;
        public string lastDateKey;
        public int dailyCap = 150;
    }

    public static LocalPointsManager Instance { get; private set; }

    [SerializeField] private int defaultDailyCap = 150;

    public event Action OnPointsChanged;

    public int TotalPoints => _data.totalPoints;
    public int TodayPoints => _data.todayPoints;
    public int DailyCap => _data.dailyCap;
    public string LastDateKey => _data.lastDateKey;

    private PointsData _data = new PointsData();
    private string _savePath;

    public static LocalPointsManager EnsureInstance()
    {
        if (Instance != null)
        {
            return Instance;
        }

        LocalPointsManager existing = FindObjectOfType<LocalPointsManager>();
        if (existing != null)
        {
            Instance = existing;
            return Instance;
        }

        GameObject go = new GameObject("LocalPointsManager");
        return go.AddComponent<LocalPointsManager>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        _savePath = Path.Combine(Application.persistentDataPath, FileName);
        LoadData();
        RefreshDate();
    }

    // Reset today's points automatically when local date changes
    public void RefreshDate()
    {
        string todayKey = GetTodayKey();
        if (!string.Equals(_data.lastDateKey, todayKey, StringComparison.Ordinal))
        {
            _data.todayPoints = 0;
            _data.lastDateKey = todayKey;
            SaveData();
            OnPointsChanged?.Invoke();
        }
    }

    public int AwardScanPoints(int amount = 10)
    {
        return AwardPoints(amount);
    }

    public int AwardRagChatPoints(int amount = 5)
    {
        return AwardPoints(amount);
    }

    public string GetFormattedTodayDate()
    {
        DateTime now = DateTime.Now;
        string month = ShortMonthNames[Mathf.Clamp(now.Month - 1, 0, ShortMonthNames.Length - 1)];
        return $"{now.Day} {month} {now.Year}";
    }

    private int AwardPoints(int amount)
    {
        if (amount <= 0)
        {
            return 0;
        }

        RefreshDate();

        int granted = amount;
        if (_data.dailyCap > 0)
        {
            int remaining = Mathf.Max(0, _data.dailyCap - _data.todayPoints);
            granted = Mathf.Min(amount, remaining);
        }

        if (granted <= 0)
        {
            return 0;
        }

        _data.todayPoints += granted;
        _data.totalPoints += granted;
        SaveData();
        OnPointsChanged?.Invoke();
        return granted;
    }

    private void LoadData()
    {
        _data = CreateDefaultData();
        if (string.IsNullOrEmpty(_savePath) || !File.Exists(_savePath))
        {
            SaveData();
            return;
        }

        try
        {
            string json = File.ReadAllText(_savePath);
            if (string.IsNullOrWhiteSpace(json))
            {
                SaveData();
                return;
            }

            PointsData loaded = JsonUtility.FromJson<PointsData>(json);
            if (loaded != null)
            {
                _data = loaded;
                if (_data.dailyCap <= 0)
                {
                    _data.dailyCap = Mathf.Max(1, defaultDailyCap);
                }
                if (_data.totalPoints < 0) _data.totalPoints = 0;
                if (_data.todayPoints < 0) _data.todayPoints = 0;
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[LocalPointsManager] Failed to load points JSON, using defaults: {ex.Message}");
            _data = CreateDefaultData();
            SaveData();
        }
    }

    private void SaveData()
    {
        if (string.IsNullOrEmpty(_savePath))
        {
            return;
        }

        try
        {
            string json = JsonUtility.ToJson(_data, true);
            File.WriteAllText(_savePath, json);
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[LocalPointsManager] Failed to save points JSON: {ex.Message}");
        }
    }

    private PointsData CreateDefaultData()
    {
        return new PointsData
        {
            totalPoints = 0,
            todayPoints = 0,
            lastDateKey = GetTodayKey(),
            dailyCap = Mathf.Max(1, defaultDailyCap)
        };
    }

    private static string GetTodayKey()
    {
        return DateTime.Now.ToString("yyyy-MM-dd");
    }
}
