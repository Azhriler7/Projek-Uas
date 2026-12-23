using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class ArHudController : MonoBehaviour
{
    [SerializeField] private Button backButton;
    [SerializeField] private TMP_Text pointsText;
    [SerializeField] private string mainMenuSceneName = "02_MainMenu";

    private LocalPointsManager _points;

    private void Awake()
    {
        if (backButton != null)
        {
            backButton.onClick.AddListener(OnBackClicked);
        }
    }

    private void Start()
    {
        _points = LocalPointsManager.Instance != null
            ? LocalPointsManager.Instance
            : FindObjectOfType<LocalPointsManager>();

        if (_points != null)
        {
            _points.OnPointsChanged += RefreshPoints;
        }

        RefreshPoints();
    }

    private void OnDestroy()
    {
        if (_points != null)
        {
            _points.OnPointsChanged -= RefreshPoints;
        }
    }

    public void RefreshPoints()
    {
        if (pointsText == null)
        {
            return;
        }

        pointsText.enableWordWrapping = false;
        int value = _points != null ? _points.TodayPoints : 0;
        pointsText.text = $"{value} Poin";
    }

    private void OnBackClicked()
    {
        if (string.IsNullOrWhiteSpace(mainMenuSceneName) || !Application.CanStreamedLevelBeLoaded(mainMenuSceneName))
        {
            Debug.LogError(
                $"[ArHudController] Scene '{mainMenuSceneName}' is not found in Build Settings. " +
                "Please add it via File > Build Settings.");
            return;
        }

        SceneManager.LoadSceneAsync(mainMenuSceneName);
    }
}
