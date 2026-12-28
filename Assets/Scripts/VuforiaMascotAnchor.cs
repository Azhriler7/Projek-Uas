using UnityEngine;

public class VuforiaMascotAnchor : MonoBehaviour
{
    [SerializeField] private Transform groundPlaneStage;
    [SerializeField] private GameObject mascotPrefab;

    public MascotBubble ActiveMascot { get; private set; }
    public MascotAnimationController ActiveAnimator { get; private set; }

    public void PlaceMascotAtStage()
    {
        var controller = FindObjectOfType<WasteScanController>();
        if (controller != null)
        {
            if (groundPlaneStage != null) controller.OnContentPlaced(groundPlaneStage.gameObject);
            return;
        }

        if (groundPlaneStage == null || mascotPrefab == null) return;

        // Satu Raku bersama untuk semua jalur spawn. Tap Ground Plane
        // berulang memindahkan Raku yang sama ke titik baru.
        GameObject instance = MascotModelAttacher.GetOrCreateMascot(mascotPrefab);
        if (instance == null) return;

        instance.transform.SetParent(groundPlaneStage, false);
        instance.transform.localPosition = Vector3.zero;
        instance.transform.localScale = Vector3.one;

        Camera cam = Camera.main;
        if (cam != null)
        {
            instance.transform.rotation = MascotModelAttacher.FaceCameraRotation(
                cam, groundPlaneStage.position);
        }
        else
        {
            instance.transform.localRotation = Quaternion.identity;
        }

        ActiveMascot = instance.GetComponentInChildren<MascotBubble>();
        ActiveAnimator = MascotModelAttacher.Attach(instance);

        ActiveAnimator?.FollowCamera(cam);
        const string greeting = "Halo! Aku Raku. Mau buang sampah apa?";
        if (ActiveAnimator != null)
            ActiveAnimator.Greet(ActiveMascot, greeting, 2.2f);
        else if (ActiveMascot != null)
            ActiveMascot.ShowMessage(greeting);
    }
}
