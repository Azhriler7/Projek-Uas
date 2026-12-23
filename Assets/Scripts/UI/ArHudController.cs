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

    // Lifecycle
    private void Awake()
    {
        if (backButton != null)
        {
            backButton.onClick.AddListener(ReturnToMainMenu);
        }
    }

    private void OnEnable()
    {
        RefreshPoints();
    }

    // HudUpdates
    public void RefreshPoints()
    {
        int todayPoints = 0;
        LocalPointsManager pm = FindObjectOfType<LocalPointsManager>();
        if (pm != null)
        {
            todayPoints = pm.TodayPoints;
        }

        if (pointsText != null)
        {
            pointsText.text = $"{todayPoints} Poin";
        }
    }

    public void SetStatus(string status)
    {
        if (statusBadgeText != null)
        {
            statusBadgeText.text = status;
        }
    }

    // Navigation
    public void ReturnToMainMenu()
    {
        SceneManager.LoadScene(mainMenuSceneName);
    }
}