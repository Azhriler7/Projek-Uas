using UnityEngine;

public class VuforiaMascotAnchor : MonoBehaviour
{
    [SerializeField] private Transform groundPlaneStage;
    [SerializeField] private GameObject mascotPrefab;

    public MascotBubble ActiveMascot { get; private set; }

    public void PlaceMascotAtStage()
    {
        if (groundPlaneStage == null || mascotPrefab == null) return;

        if (ActiveMascot == null)
        {
            GameObject instance = Instantiate(mascotPrefab, groundPlaneStage);
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            ActiveMascot = instance.GetComponentInChildren<MascotBubble>();
            ActiveMascot.ShowMessage("Halo! Mau buang sampah apa?");
        }
        else
        {
            Transform root = ActiveMascot.transform.root;
            root.SetParent(groundPlaneStage, false);
            root.localPosition = Vector3.zero;
            root.localRotation = Quaternion.identity;
        }
    }
}