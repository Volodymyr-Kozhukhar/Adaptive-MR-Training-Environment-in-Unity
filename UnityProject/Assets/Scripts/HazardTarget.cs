using Assets.Scripts;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public enum RiskLevel { None, Low, Medium, High }

[RequireComponent(typeof(XRSimpleInteractable), typeof(BoxCollider), typeof(MeshRenderer))]
public class HazardTarget : MonoBehaviour
{
    [SerializeField] private RiskLevel selectedRisk;
    [SerializeField] private GameObject riskMenuPrefab;
    public RiskLevel SelectedRisk => selectedRisk;

    private DemoInteractionRig interactionRig;
    private XRSimpleInteractable interactable;
    private GameObject options;
    private TMP_Dropdown riskDropdown;
    private HazardDescriptionAndRisk descriptionAndRisk;

    void Awake()
    {
        interactable = GetComponent<XRSimpleInteractable>();
        interactable.selectEntered.AddListener(OnSelected);
    }

    public void setHazardDescriptionAndRisk(HazardDescriptionAndRisk hazardDescriptionAndRisk)
    {
        descriptionAndRisk = hazardDescriptionAndRisk;
    }

    public void Configure(DemoInteractionRig rig, Color color)
    {
        interactionRig = rig;
        MaterialPropertyBlock properties = new MaterialPropertyBlock();
        GetComponent<Renderer>().GetPropertyBlock(properties);
        properties.SetColor("_BaseColor", color);
        GetComponent<Renderer>().SetPropertyBlock(properties);

        BuildOptions();
    }

    void OnSelected(SelectEnterEventArgs args)
    {
        if (interactionRig != null)
            interactionRig.SelectTarget(this);
    }

    public void ShowOptions(bool visible)
    {
        if (options == null) return;
        if (visible && Camera.main != null)
        {
            Transform camera = Camera.main.transform;
            Vector3 position = transform.position + Vector3.up * 0.3f;
            // floor cube is low, move options higher so we can read them
            position.y = Mathf.Max(position.y, camera.position.y - 0.45f);
            position += (camera.position - position).normalized * 0.2f;
            options.transform.SetPositionAndRotation(position,
                Quaternion.LookRotation(position - camera.position));
        }
        options.SetActive(visible);
    }

    public void SetRisk(RiskLevel risk)
    {
        if (risk < RiskLevel.Low || risk > RiskLevel.High) return;
        selectedRisk = risk;
        // enum starts with None, dropdown options start with Low at index 0
        riskDropdown.SetValueWithoutNotify((int)selectedRisk - 1);
    }

    void BuildOptions()
    {
        if (riskMenuPrefab == null)
        {
            Debug.LogError("HazardTarget needs the RiskDropdown prefab", this);
            return;
        }
        options = Instantiate(riskMenuPrefab);
        options.SetActive(false);
        // keep prefab world scale, cube itself has scale 0.2
        options.transform.SetParent(transform, true);
        options.GetComponent<Canvas>().worldCamera = Camera.main;
        riskDropdown = options.GetComponentInChildren<TMP_Dropdown>(true);
        // -1 displays the placeholder until this cube gets its first choice
        riskDropdown.SetValueWithoutNotify((int)selectedRisk - 1);
        riskDropdown.onValueChanged.AddListener(OnRiskChanged);
    }

    void OnRiskChanged(int index)
    {
        SetRisk((RiskLevel)(index + 1));
    }

    void OnDestroy()
    {
        if (interactable != null)
            interactable.selectEntered.RemoveListener(OnSelected);
        if (riskDropdown != null)
            riskDropdown.onValueChanged.RemoveListener(OnRiskChanged);
    }
}