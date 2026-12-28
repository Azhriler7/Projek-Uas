using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class ArHudController : MonoBehaviour
{
    [SerializeField] private Button backButton;
    [SerializeField] private TMP_Text statusBadgeText;
    [SerializeField] private TMP_Text pointsText;
    [SerializeField] private string mainMenuSceneName = "02_MainMenu";

    private bool _bound;

    // Lifecycle
    private void OnEnable()
    {
        if (!_bound && backButton != null)
        {
            backButton.gameObject.SetActive(Application.CanStreamedLevelBeLoaded(mainMenuSceneName));
            backButton.onClick.AddListener(ReturnToMainMenu);
            _bound = true;
        }

        LocalPointsManager pm = LocalPointsManager.EnsureInstance();
        if (pm != null) pm.RefreshDate();
        RefreshPoints();
    }

    private void OnDisable()
    {
        if (_bound && backButton != null)
        {
            backButton.onClick.RemoveListener(ReturnToMainMenu);
        }
        _bound = false;
    }

    // HudUpdates
    public void RefreshPoints()
    {
        int todayPoints = 0;
        LocalPointsManager pm = LocalPointsManager.EnsureInstance();
        if (pm != null) todayPoints = pm.TodayPoints;
        if (pointsText != null) pointsText.text = todayPoints.ToString();
    }

    public void SetStatus(string status)
    {
        if (statusBadgeText != null) statusBadgeText.text = status;
    }

    // Navigation
    public void ReturnToMainMenu()
    {
        SceneManager.LoadScene(mainMenuSceneName);
    }
}