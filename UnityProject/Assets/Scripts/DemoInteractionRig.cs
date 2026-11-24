using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.EventSystems;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals;
using UnityEngine.XR.Interaction.Toolkit.UI;

public class DemoInteractionRig : MonoBehaviour
{
    [SerializeField] private Transform trackingSpace;
    [SerializeField] private Material rayMaterial;
    [SerializeField] private InputActionAsset inputActions;
    [SerializeField] private HazardTarget selectedTarget;
    private readonly List<InputActionReference> references = new List<InputActionReference>();

    public HazardTarget SelectedTarget => selectedTarget;

    public void SelectTarget(HazardTarget target)
    {
        if (selectedTarget != null)
            selectedTarget.ShowOptions(false);
        selectedTarget = target;
        if (selectedTarget != null)
            selectedTarget.ShowOptions(true);
    }

    void Start()
    {
        if (trackingSpace == null || rayMaterial == null || inputActions == null)
        {
            Debug.LogError("Demo pointers need tracking space, ray material and input actions");
            return;
        }
        XRInteractionManager manager = FindAnyObjectByType<XRInteractionManager>();
        if (manager == null)
            manager = gameObject.AddComponent<XRInteractionManager>();

        EventSystem eventSystem = FindAnyObjectByType<EventSystem>();
        if (eventSystem == null)
            eventSystem = new GameObject("XR UI EventSystem").AddComponent<EventSystem>();
        if (eventSystem.GetComponent<XRUIInputModule>() == null)
            eventSystem.gameObject.AddComponent<XRUIInputModule>();

        GameObject modes = new GameObject("XRI input modality");
        modes.SetActive(false);
        modes.transform.SetParent(transform, false);
        var modality = modes.AddComponent<XRInputModalityManager>();
        // XRI switches controller and hand groups when tracking changes
        modality.leftController = CreatePointer("Left", false, manager);
        modality.rightController = CreatePointer("Right", false, manager);
        modality.leftHand = CreatePointer("Left", true, manager);
        modality.rightHand = CreatePointer("Right", true, manager);
        modes.SetActive(true);
    }

    GameObject CreatePointer(string side, bool hand, XRInteractionManager manager)
    {
        GameObject pointer = new GameObject(side + (hand ? " Hand Ray" : " Controller Ray"));
        pointer.SetActive(false);
        pointer.transform.SetParent(trackingSpace, false);
        string map = "XRI " + side + "/";
        var pose = pointer.AddComponent<TrackedPoseDriver>();
        pose.positionInput = new InputActionProperty(Reference(map + (hand ? "Aim Position" : "Position")));
        pose.rotationInput = new InputActionProperty(Reference(map + (hand ? "Aim Rotation" : "Rotation")));
        pose.trackingStateInput = new InputActionProperty(Reference(map + "Tracking State"));
        pose.updateType = TrackedPoseDriver.UpdateType.UpdateAndBeforeRender;

        XRRayInteractor ray = pointer.AddComponent<XRRayInteractor>();
        ray.interactionManager = manager;
        ray.rayOriginTransform = pointer.transform;
        ray.enableUIInteraction = true;
        ray.hitClosestOnly = true;
        ray.maxRaycastDistance = 6f;
        ray.selectActionTrigger = XRBaseInputInteractor.InputTriggerType.StateChange;
        // UI Press already maps controller trigger and hand pinch in Starter Assets
        ray.selectInput = new XRInputButtonReader
        {
            inputSourceMode = XRInputButtonReader.InputSourceMode.InputActionReference,
            inputActionReferencePerformed = Reference("XRI " + side + " Interaction/UI Press"),
            inputActionReferenceValue = Reference("XRI " + side + " Interaction/UI Press Value")
        };
        ray.uiPressInput = new XRInputButtonReader
        {
            inputSourceMode = XRInputButtonReader.InputSourceMode.InputActionReference,
            inputActionReferencePerformed = ray.selectInput.inputActionReferencePerformed,
            inputActionReferenceValue = ray.selectInput.inputActionReferenceValue
        };
        var line = pointer.AddComponent<LineRenderer>();
        line.sharedMaterial = rayMaterial;
        var visual = pointer.AddComponent<XRInteractorLineVisual>();
        visual.lineWidth = 0.003f;
        // groups stay inactive until XRInputModalityManager finds a tracked device
        return pointer;
    }

    InputActionReference Reference(string path)
    {
        var reference = InputActionReference.Create(inputActions.FindAction(path, true));
        references.Add(reference);
        return reference;
    }

    void OnDestroy()
    {
        foreach (var reference in references)
            Destroy(reference);
    }
}
