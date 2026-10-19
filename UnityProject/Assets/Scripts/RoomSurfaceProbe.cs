using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using UnityEngine.Events;

#if UNITY_ANDROID && !UNITY_EDITOR
    using UnityEngine.Android;
#endif //ANDROID

public class RoomSurfaceProbe : MonoBehaviour
{
    private ARPlane floorPlane;
    private const string k_DefaultPermissionId = "com.oculus.permission.USE_SCENE";
    private GameObject placedCube;

    [SerializeField]
    private ARPlaneManager SceneARPlaneManager;

    [SerializeField]
    private GameObject cubePrefab;

    [SerializeField]
    private float cubeSize = 0.5f;

    [SerializeField]
    [Tooltip("The Android system permission to request")]
    private string m_PermissionId = k_DefaultPermissionId;

    [SerializeField]
    [Tooltip("Invoked when permission is denied")]
    private UnityEvent<string> m_PermissionDenied;

    [SerializeField]
    [Tooltip("Invoked when permission is granted")]
    private UnityEvent<string> m_PermissionGranted;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        if (SceneARPlaneManager == null)
        {
            Debug.LogError("Reference to ARPlaneManager is null");
            return;
        }
        Debug.Log($"Reference to ARPlaneManager: {SceneARPlaneManager}");

        SceneARPlaneManager.trackablesChanged.AddListener(OnPlanesChanged);
        //Permission check for ARPlaneManager
#if UNITY_ANDROID && !UNITY_EDITOR
        if (Permission.HasUserAuthorizedPermission(m_PermissionId))
        {
            OnPermissionGranted(m_PermissionId);
        }
        else
        {
            var callbacks = new PermissionCallbacks();
            callbacks.PermissionDenied += OnPermissionDenied;
            callbacks.PermissionGranted += OnPermissionGranted;

            Debug.Log($"Requesting permission for: {m_PermissionId}");
            //Request permissoin from user (popup window) 
            Permission.RequestUserPermission(m_PermissionId, callbacks);
        }
#endif  //ANDROID 
    }

    private void OnDestroy()
    {
        if (SceneARPlaneManager != null)
            SceneARPlaneManager.trackablesChanged.RemoveListener(OnPlanesChanged);
    }

    void OnPermissionDenied(string permission)
    {
        Debug.LogWarning($"User denied permission for: {m_PermissionId}");

        m_PermissionDenied.Invoke(permission);
    }

    void OnPermissionGranted(string permission)
    {
        Debug.Log($"User granted permission for: {m_PermissionId}");
        SceneARPlaneManager.enabled = true;
        m_PermissionGranted.Invoke(permission);
    }

    void OnPlanesChanged(ARTrackablesChangedEventArgs<ARPlane> changes)
    {
        Debug.Log($"Planes added: {changes.added.Count}");
        Debug.Log($"Planes updated: {changes.updated.Count}");
        Debug.Log($"Planes removed: {changes.removed.Count}");

        foreach (ARPlane plane in changes.added)
        {
            InspectPlane(plane);
        }

        foreach (ARPlane plane in changes.updated)
        {
            InspectPlane(plane);
        }
    }

    bool IsFloor(ARPlane plane)
    {
        return plane.classifications.HasFlag(PlaneClassifications.Floor);
    }

    void InspectPlane(ARPlane plane)
    {
        Debug.Log($"id-{plane.trackableId}\nclassifications-{plane.classifications}\nsize-{plane.size}\ncenter-{plane.center}");
        if (IsFloor(plane))
        {
            Debug.Log($"Floor found, id - {plane.trackableId}, center - {plane.center}");
            floorPlane = plane;
            TryPlaceCube(plane);
        }
    }

    void TryPlaceCube(ARPlane plane)
    {
        if(placedCube != null) return;
        if(cubeSize <= 0 || cubePrefab == null) return;
        if (!plane.classifications.HasFlag(PlaneClassifications.Floor) || plane.alignment != PlaneAlignment.HorizontalUp) return;
        
        Vector3 cubePlacingPostion = plane.center + Vector3.up * (cubeSize/2f);

        placedCube = Instantiate(cubePrefab, cubePlacingPostion, Quaternion.identity);
        placedCube.transform.localScale = Vector3.one * cubeSize;

        placedCube.transform.SetParent(plane.transform, true);

        Debug.Log($"Cube has been placed in {cubePlacingPostion}");
    }
}