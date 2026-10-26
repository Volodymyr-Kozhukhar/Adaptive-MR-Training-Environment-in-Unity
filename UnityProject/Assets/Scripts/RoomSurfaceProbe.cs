using Unity.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using static UnityEditor.ShaderGraph.Internal.KeywordDependentCollection;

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

    float DistanceToSegment(Vector2 point, Vector2 a, Vector2 b)
    {
        Vector2 AB = b - a;
        if(AB.sqrMagnitude == 0)
        {
            return Vector2.Distance(point, a);
        }
        //t is projection coefficient of AP on AB
        float t = Vector2.Dot(point - a, AB) / AB.sqrMagnitude;
        //if < 0 then 0 and if > 1 then 1 
        t = Mathf.Clamp01(t);
        // multiplying clamped t with AB and we got AQ to the closest point Q, adding A for final coordinate
        Vector2 closest = a + AB * t;

        return Vector2.Distance(point, closest);
    }

    bool HasEdgeClearance(ARPlane plane, Vector2 point, float requiredDistance)
    {
        NativeArray<Vector2> boundaries = plane.boundary;
        
        if(!boundaries.IsCreated || boundaries.Length < 3)
            return false;

        for(int i = 0; i < boundaries.Length; i++)
        {
            float distance;
            
            if(i == boundaries.Length - 1)
            {
                distance = DistanceToSegment(point, boundaries[i], boundaries[0]);
            }
            else
            {
                distance = DistanceToSegment(point, boundaries[i], boundaries[i + 1]);
            }
            
            if (distance < requiredDistance)
                return false;
        }

        return true;
    }

    bool IsPointInsideBoundary(ARPlane plane, Vector2 point)
    {
        NativeArray<Vector2> boundaries = plane.boundary;

        if (!boundaries.IsCreated || boundaries.Length < 3)
            return false;

        bool inside = false;

        for (int i = 0; i < boundaries.Length; i++)
        {
            Vector2 a = boundaries[i];
            Vector2 b;

            if (i == boundaries.Length - 1)
                b = boundaries[0];
            else 
                b = boundaries[i + 1];

            if ((a.y > point.y) != (b.y > point.y))
            {
                // t is a ratio between AP.y and AB.y
                // which at the same time gives AH.x when multiplied by AB.x
                // H is Vector2 to find, possible intersection point with boundary
                float t = (point.y - a.y) / (b.y - a.y);
                // intersectionX is an x coordinate from multiplying t and AB.x, adding a.x for final coordinate
                float intersectionX = t * (b.x - a.x) + a.x;

                if (intersectionX > point.x)
                    inside = !inside;
            }
        }
        return inside;
    }
}
