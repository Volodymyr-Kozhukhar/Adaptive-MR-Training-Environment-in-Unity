using UnityEngine;
using UnityEngine.XR.ARFoundation;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif
using UnityEngine.Events;

public class RoomSurfaceProbe : MonoBehaviour
{
    [SerializeField]
    private ARPlaneManager SceneARPlaneManager;

    const string k_DefaultPermissionId = "com.oculus.permission.USE_SCENE";

    [SerializeField]
    [Tooltip("The Android system permission to request")]
    string m_PermissionId = k_DefaultPermissionId;

    [SerializeField]
    [Tooltip("Invoked when permission is denied")]
    UnityEvent<string> m_PermissionDenied;

    [SerializeField]
    [Tooltip("Invoked when permission is granted")]
    UnityEvent<string> m_PermissionGranted;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        if(SceneARPlaneManager == null)
        {
            Debug.LogError("Reference to ARPlaneManager is null");
            return;
        }
        Debug.Log($"Reference to ARPlaneManager: {SceneARPlaneManager}");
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
            Permission.RequestUserPermission(m_PermissionId, callbacks);
        }
#endif
    }

    void OnPermissionDenied(string permission)
    {
        Debug.LogWarning($"User denied permission for: {m_PermissionId}");
        SceneARPlaneManager.enabled = true;
        m_PermissionDenied.Invoke(permission);
    }

    void OnPermissionGranted(string permission)
    {
        Debug.Log($"User granted permission for: {m_PermissionId}");
        m_PermissionGranted.Invoke(permission);
    }
}
