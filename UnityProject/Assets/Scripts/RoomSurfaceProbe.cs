using Assets.Scripts;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Events;
using TMPro;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

#if UNITY_ANDROID && !UNITY_EDITOR
    using UnityEngine.Android;
#endif //ANDROID

public class RoomSurfaceProbe : MonoBehaviour
{
    private const string k_DefaultPermissionId = "com.oculus.permission.USE_SCENE";
    private static readonly HazardDescriptionAndRisk FloorScenario = new(
        "Water has spilled on a level walkway.", RiskLevel.Medium);
    private static readonly HazardDescriptionAndRisk WallScenario = new(
        "A live wire is exposed at a damaged socket.", RiskLevel.High);
    private GameObject placedCube;
    private GameObject placedWallCube;
    private GameObject startMenu;
    private TMP_Text statusText;
    private Button startButton;
    private bool started;
    private bool finished;
    private RiskLevel floorAnswer;
    private RiskLevel wallAnswer;

    [SerializeField] private GameObject trainingStartPrefab;
    [SerializeField] private GameObject trainingResultPrefab;

    [SerializeField]
    private ARPlaneManager SceneARPlaneManager;

    [SerializeField]
    private GameObject cubePrefab;

    [SerializeField]
    private float cubeSize = 0.2f;

    [SerializeField]
    private DemoInteractionRig interactionRig;

    [SerializeField]
    private float edgeMargin = 0.1f;

    [SerializeField]
    private float placementSearchStep = 0.5f;

    [SerializeField]
    private int maxPlacementAttempts = 500;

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
        if (cubePrefab == null || interactionRig == null || cubePrefab.GetComponent<HazardTarget>() == null)
        {
            Debug.LogError("Room demo needs cube prefab and interaction rig");
            return;
        }
        if (trainingStartPrefab == null || trainingResultPrefab == null || Camera.main == null)
        {
            Debug.LogError("Training needs both menu prefabs and the XR camera.", this);
            return;
        }

        SceneARPlaneManager.trackablesChanged.AddListener(OnPlanesChanged);
        startMenu = ShowTrainingMenu(trainingStartPrefab);
        statusText = startMenu.transform.Find("Status").GetComponent<TMP_Text>();
        startButton = startMenu.transform.Find("StartButton").GetComponent<Button>();
        startButton.onClick.AddListener(BeginTraining);
    }

    private void BeginTraining()
    {
        if (started || finished) return;
        started = true;
        startButton.interactable = false;
        UpdatePlacementStatus();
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
#endif
    }

    private void OnDestroy()
    {
        if (SceneARPlaneManager != null)
            SceneARPlaneManager.trackablesChanged.RemoveListener(OnPlanesChanged);
        if (startButton != null)
            startButton.onClick.RemoveListener(BeginTraining);
    }

    void OnPermissionDenied(string permission)
    {
        Debug.LogWarning($"User denied permission for: {m_PermissionId}");
        started = false;
        statusText.text = "Room access denied. Allow it to start.";
        startButton.interactable = true;
        m_PermissionDenied.Invoke(permission);
    }

    void OnPermissionGranted(string permission)
    {
        Debug.Log($"User granted permission for: {m_PermissionId}");
        SceneARPlaneManager.enabled = true;
        m_PermissionGranted.Invoke(permission);
        RefreshPlacement();
    }

    void OnPlanesChanged(ARTrackablesChangedEventArgs<ARPlane> changes)
    {
        if (!started || finished) return;
        foreach (var removed in changes.removed)
        {
            ForgetPlacementOnPlane(ref placedCube, removed.Value);
            ForgetPlacementOnPlane(ref placedWallCube, removed.Value);
        }
        RefreshPlacement();
    }

    private static void ForgetPlacementOnPlane(ref GameObject cube, ARPlane plane)
    {
        if (plane == null || cube == null || cube.transform.parent != plane.transform) return;
        cube.SetActive(false);
        Destroy(cube);
        cube = null;
    }

    private void RefreshPlacement()
    {
        if (!started || finished) return;

        // window data can arrive later than the wall, check the placed cube again
        if (placedWallCube != null)
        {
            ARPlane wall = placedWallCube.transform.parent.GetComponent<ARPlane>();
            Vector3 local = wall.transform.InverseTransformPoint(placedWallCube.transform.position);
            float clearance = cubeSize * Mathf.Sqrt(2f) / 2f + edgeMargin;
            if (OverlapsOpening(wall, new Vector2(local.x, local.z), clearance))
            {
                placedWallCube.SetActive(false);
                Destroy(placedWallCube);
                placedWallCube = null;
            }
        }

        foreach (ARPlane plane in SceneARPlaneManager.trackables)
        {
            InspectPlane(plane);
        }
        UpdatePlacementStatus();
    }

    private bool ObjectsReady => placedCube != null && placedWallCube != null;

    private void UpdatePlacementStatus()
    {
        bool ready = ObjectsReady;
        if (!ready)
        {
            statusText.text = placedCube == null
                ? (placedWallCube == null ? "Waiting for a suitable floor and wall." : "Waiting for a suitable floor.")
                : "Waiting for a suitable wall.";
        }

        // The waiting panel stays visible until both cubes are ready.
        startMenu.SetActive(!ready);
        if (placedCube)
        {
            HazardTarget hazard = placedCube.GetComponent<HazardTarget>();
            hazard.SetAssessmentState(ready, floorAnswer);
        }
        if (placedWallCube)
        {
            HazardTarget hazard = placedWallCube.GetComponent<HazardTarget>();
            hazard.SetAssessmentState(ready, wallAnswer);
        }
    }

    private bool SubmitAnswer(bool onWall, RiskLevel risk)
    {
        if (!started || finished || !ObjectsReady || risk < RiskLevel.Low || risk > RiskLevel.High)
            return false;
        if ((onWall ? wallAnswer : floorAnswer) != RiskLevel.None)
            return false;

        if (onWall)
            wallAnswer = risk;
        else
            floorAnswer = risk;

        interactionRig.SelectTarget(null);
        UpdatePlacementStatus();
        if (wallAnswer != RiskLevel.None && floorAnswer != RiskLevel.None)
        {
            finished = true;
            ShowResults();
        }

        return true;
    }

    private void ShowResults()
    {
        var result = ShowTrainingMenu(trainingResultPrefab).transform;
        int correct = (floorAnswer == FloorScenario.expectedRisk ? 1 : 0)
            + (wallAnswer == WallScenario.expectedRisk ? 1 : 0);
        result.Find("Score").GetComponent<TMP_Text>().text = $"Correct: {correct}/2";
        result.Find("FloorResult").GetComponent<TMP_Text>().text =
            $"Puddle\nYour answer: {floorAnswer} · Expected: {FloorScenario.expectedRisk}";
        result.Find("WallResult").GetComponent<TMP_Text>().text =
            $"Exposed live wire\nYour answer: {wallAnswer} · Expected: {WallScenario.expectedRisk}";
    }

    private GameObject ShowTrainingMenu(GameObject prefab)
    {
        Camera camera = Camera.main;
        GameObject menu = Instantiate(prefab, camera.transform, false);
        menu.transform.localPosition = new Vector3(0f, -0.02f, 1.45f);
        menu.transform.localRotation = Quaternion.identity;
        menu.GetComponent<Canvas>().worldCamera = camera;
        return menu;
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
            TryPlaceCube(plane);
        }
        else if (plane.classifications.HasFlag(PlaneClassifications.WallFace) && plane.alignment == PlaneAlignment.Vertical)
        {
            TryPlaceCube(plane, true);
        }
    }

    void TryPlaceCube(ARPlane plane, bool onWall = false)
    {
        if (onWall ? placedWallCube != null : placedCube != null) return;
        if(cubeSize <= 0 || cubePrefab == null) return;
        if (!onWall && (!IsFloor(plane) || plane.alignment != PlaneAlignment.HorizontalUp)) return;
        if (onWall && (!plane.classifications.HasFlag(PlaneClassifications.WallFace) || plane.alignment != PlaneAlignment.Vertical)) return;
        if (edgeMargin < 0) return;

        float requiredDistance = cubeSize * Mathf.Sqrt(2f) / 2f + edgeMargin;

        if (!TryFindPlacementPoint(plane, requiredDistance, out Vector2 candidateCoordinates))
        {
            Debug.LogWarning("Cube placement skipped: search did not find a suitable point");
            return;
        }

        // local plane uses XZ, so our 2D y goes to z, then convert this point to world coordinates
        Vector3 surfacePoint = plane.transform.TransformPoint(new Vector3(candidateCoordinates.x, 0, candidateCoordinates.y));
        Vector3 normal = plane.normal;

        // wall normal can face away from room, choose the side where the headset is
        Camera camera = Camera.main;
        if (onWall && camera != null && Vector3.Dot(normal, camera.transform.position - surfacePoint) < 0)
            normal = -normal;
        Vector3 cubePlacingPostion = surfacePoint + normal * (cubeSize / 2f);
        Quaternion rotation = onWall ? Quaternion.LookRotation(normal, Vector3.up) : plane.transform.rotation;

        GameObject cube = Instantiate(cubePrefab, cubePlacingPostion, rotation);
        cube.name = onWall ? "Wall hazard cube" : "Floor hazard cube";
        cube.transform.localScale = Vector3.one * cubeSize;
        cube.transform.SetParent(plane.transform, true);
        HazardTarget hazard = cube.GetComponent<HazardTarget>();
        hazard.setHazardDescriptionAndRisk(onWall ? WallScenario : FloorScenario);

        if (onWall)
        {
            placedWallCube = cube;
        }
        else
        {
            placedCube = cube;
        }


        hazard.Configure(interactionRig, onWall
            ? new Color(0.85f, 0.3f, 0.1f) : new Color(0.1f, 0.4f, 0.85f),
            risk => SubmitAnswer(onWall, risk));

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

    bool TryFindPlacementPoint(ARPlane plane, float requiredDistance, out Vector2 point)
    {
        point = Vector2.zero;

        if (plane == null || placementSearchStep <= 0 || maxPlacementAttempts <= 0 || requiredDistance < 0)
            return false;

        NativeArray<Vector2> boundaries = plane.boundary;
        if (!boundaries.IsCreated || boundaries.Length < 3 || plane.size.x <= 0 || plane.size.y <= 0)
            return false;

        // first check center, if it fits then we dont need to go through the grid
        Vector2 center = plane.centerInPlaneSpace;
        if (IsPlacementPointValid(plane, center, requiredDistance))
        {
            point = center;
            return true;
        }

        // extents is half of size, subtracting it gives bottom left corner and adding gives top right corner
        Vector2 min = center - plane.extents;
        Vector2 max = center + plane.extents;

        // divide each size by step and round up, so cell size will not be bigger than our step
        int columns = Mathf.Max(1, Mathf.CeilToInt((max.x - min.x) / placementSearchStep));
        int rows = Mathf.Max(1, Mathf.CeilToInt((max.y - min.y) / placementSearchStep));
        float cellWidth = (max.x - min.x) / columns;
        float cellHeight = (max.y - min.y) / rows;

        // center was already checked, so it also counts as one attempt
        int attempts = 1;

        // for each column go through all rows, this gives us one candidate in each cell
        for (int column = 0; column < columns; column++)
        {
            for (int row = 0; row < rows; row++)
            {
                if (attempts >= maxPlacementAttempts)
                    return false;

                attempts++;

                // start from min, skip whole cells and add half of cell to get its center
                float x = min.x + column * cellWidth + cellWidth / 2f;
                float y = min.y + row * cellHeight + cellHeight / 2f;
                Vector2 candidate = new Vector2(x, y);

                if (IsPlacementPointValid(plane, candidate, requiredDistance))
                {
                    point = candidate;
                    return true;
                }
            }
        }

        return false;
    }

    bool IsPlacementPointValid(ARPlane plane, Vector2 point, float requiredDistance)
    {
        return IsPointInsideBoundary(plane, point)
            && HasEdgeClearance(plane, point, requiredDistance)
            && (!plane.classifications.HasFlag(PlaneClassifications.WallFace)
                || !OverlapsOpening(plane, point, requiredDistance));
    }

    bool OverlapsOpening(ARPlane wall, Vector2 point, float clearance)
    {
        Vector3 world = wall.transform.TransformPoint(new Vector3(point.x, 0, point.y));
        foreach (ARPlane opening in SceneARPlaneManager.trackables)
        {
            if (!opening.classifications.HasFlag(PlaneClassifications.WindowFrame)
                && !opening.classifications.HasFlag(PlaneClassifications.DoorFrame)) continue;

            Vector3 local = opening.transform.InverseTransformPoint(world);
            // local y is distance from opening plane, skip openings on other walls
            if (Mathf.Abs(local.y) > clearance) continue;
            Vector2 min = opening.centerInPlaneSpace - opening.extents;
            Vector2 max = opening.centerInPlaneSpace + opening.extents;
            Vector2 nearest = new Vector2(Mathf.Clamp(local.x, min.x, max.x),
                Mathf.Clamp(local.z, min.y, max.y));
            // compare distance to opening rectangle with cube radius and margin
            if ((new Vector2(local.x, local.z) - nearest).sqrMagnitude <= clearance * clearance)
                return true;
        }
        return false;
    }
}
