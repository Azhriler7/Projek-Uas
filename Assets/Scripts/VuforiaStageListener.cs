using UnityEngine;
using Vuforia;

public class VuforiaStageListener : MonoBehaviour
{
    
    [SerializeField] private ContentPositioningBehaviour positioningBehaviour;
    [SerializeField] private VuforiaMascotAnchor mascotAnchor;

    void OnEnable()
    {
        if (positioningBehaviour != null)
            positioningBehaviour.OnContentPlaced.AddListener(HandleContentPlaced);
    }

    void OnDisable()
    {
        if (positioningBehaviour != null)
            positioningBehaviour.OnContentPlaced.RemoveListener(HandleContentPlaced);
    }

    private void HandleContentPlaced(GameObject obj)
    {
        if (mascotAnchor != null)
            mascotAnchor.PlaceMascotAtStage();
    }
}