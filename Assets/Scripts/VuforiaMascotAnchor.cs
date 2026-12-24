using UnityEngine;

public class VuforiaMascotAnchor : MonoBehaviour
{
    [SerializeField] private Transform groundPlaneStage;
    [SerializeField] private GameObject mascotPrefab;

    public MascotBubble ActiveMascot { get; private set; }
    public MascotAnimationController ActiveAnimator { get; private set; }

    public void PlaceMascotAtStage()
    {
        if (groundPlaneStage == null || mascotPrefab == null) return;

        if (ActiveMascot == null)
        {
            GameObject instance = Instantiate(mascotPrefab, groundPlaneStage);
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            ActiveMascot = instance.GetComponentInChildren<MascotBubble>();
            ActiveAnimator = MascotModelAttacher.Attach(instance);
            ActiveMascot.ShowMessage("Halo! Aku Raku. Mau buang sampah apa?");
            if (ActiveAnimator != null) ActiveAnimator.TalkFor(2.2f);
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