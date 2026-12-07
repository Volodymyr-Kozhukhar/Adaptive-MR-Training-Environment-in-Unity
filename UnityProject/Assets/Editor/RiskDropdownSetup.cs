using System;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.UI;

public static class RiskDropdownSetup
{
    const string MenuPath = "Assets/Prefabs/RiskDropdown.prefab";
    const string CubePath = "Assets/Prefabs/FloorTestCube.prefab";

    [MenuItem("Tools/Risk Options/Rebuild Dropdown")]
    public static void Configure()
    {
        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(MenuPath);
        if (existing != null && existing.transform.Find("RiskLevelConfirmButton") != null)
        {
            Debug.LogWarning("RiskDropdown is the authored training menu. Edit it in Prefab Mode.");
            return;
        }

        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
            "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
        if (font == null) throw new InvalidOperationException("Import TMP Essential Resources first");
        Scene previous = SceneManager.GetActiveScene();
        Scene staging = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        try
        {
            SceneManager.SetActiveScene(staging);
            GameObject menu = new GameObject("RiskOptions", typeof(RectTransform), typeof(Canvas),
                typeof(UnityEngine.UI.CanvasScaler), typeof(TrackedDeviceGraphicRaycaster));
            RectTransform menuRect = menu.GetComponent<RectTransform>();
            menuRect.sizeDelta = new Vector2(360, 310);
            menuRect.pivot = new Vector2(0.5f, 1);
            menuRect.localScale = Vector3.one * 0.0015f;
            menu.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            menu.GetComponent<UnityEngine.UI.CanvasScaler>().dynamicPixelsPerUnit = 10;

            TMP_DefaultControls.Resources resources = new TMP_DefaultControls.Resources
            {
                standard = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd"),
                background = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd"),
                dropdown = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/DropdownArrow.psd"),
                checkmark = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Checkmark.psd"),
                mask = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UIMask.psd")
            };
            GameObject field = TMP_DefaultControls.CreateDropdown(resources);
            field.name = "RiskDropdown";
            field.transform.SetParent(menu.transform, false);
            RectTransform fieldRect = field.GetComponent<RectTransform>();
            fieldRect.anchorMin = fieldRect.anchorMax = new Vector2(0.5f, 1);
            fieldRect.pivot = new Vector2(0.5f, 1);
            fieldRect.sizeDelta = new Vector2(360, 56);
            fieldRect.anchoredPosition = new Vector2(0, -52);

            TMP_Dropdown dropdown = field.GetComponent<TMP_Dropdown>();
            dropdown.ClearOptions();
            dropdown.AddOptions(new List<string> { "Low", "Medium", "High" });
            dropdown.template.sizeDelta = new Vector2(0, 184);
            dropdown.template.anchoredPosition = new Vector2(0, -4);
            // all three options fit, no scrollbar is needed
            UnityEngine.UI.ScrollRect scroll = dropdown.template.GetComponent<UnityEngine.UI.ScrollRect>();
            GameObject scrollbar = scroll.verticalScrollbar.gameObject;
            scroll.verticalScrollbar = null;
            scroll.vertical = false;
            UnityEngine.Object.DestroyImmediate(scrollbar);
            scroll.viewport.offsetMin = scroll.viewport.offsetMax = Vector2.zero;
            RectTransform item = (RectTransform)dropdown.itemText.transform.parent;
            item.sizeDelta = new Vector2(0, 56);
            ((RectTransform)item.parent).sizeDelta = new Vector2(0, 64);
            dropdown.captionText.rectTransform.offsetMin = new Vector2(16, 8);
            dropdown.captionText.rectTransform.offsetMax = new Vector2(-44, -8);
            dropdown.itemText.rectTransform.offsetMin = new Vector2(40, 8);
            dropdown.itemText.rectTransform.offsetMax = new Vector2(-12, -8);
            RectTransform arrow = (RectTransform)field.transform.Find("Arrow");
            arrow.sizeDelta = new Vector2(24, 24);
            arrow.anchoredPosition = new Vector2(-22, 0);
            RectTransform check = (RectTransform)item.Find("Item Checkmark");
            check.sizeDelta = new Vector2(24, 24);
            check.anchoredPosition = new Vector2(18, 0);

            TextMeshProUGUI title = NewText("Title", menu.transform, font);
            title.text = "Risk level";
            title.rectTransform.anchorMin = title.rectTransform.anchorMax = new Vector2(0.5f, 1);
            title.rectTransform.sizeDelta = new Vector2(360, 36);
            title.rectTransform.anchoredPosition = new Vector2(0, -20);
            title.fontSize = 28;
            TextMeshProUGUI placeholder = NewText("Placeholder", field.transform, font);
            placeholder.text = "Choose risk...";
            placeholder.rectTransform.anchorMin = Vector2.zero;
            placeholder.rectTransform.anchorMax = Vector2.one;
            placeholder.rectTransform.offsetMin = dropdown.captionText.rectTransform.offsetMin;
            placeholder.rectTransform.offsetMax = dropdown.captionText.rectTransform.offsetMax;
            placeholder.color = new Color(0.78f, 0.83f, 0.9f);
            dropdown.placeholder = placeholder;

            foreach (TMP_Text text in menu.GetComponentsInChildren<TMP_Text>(true))
            {
                text.font = font;
                text.fontSize = text == title ? 28 : 26;
                text.textWrappingMode = TextWrappingModes.NoWrap;
                text.overflowMode = TextOverflowModes.Ellipsis;
                text.alignment = TextAlignmentOptions.MidlineLeft;
                text.raycastTarget = false;
                if (text != placeholder) text.color = Color.white;
            }
            field.GetComponent<UnityEngine.UI.Image>().color = new Color(0.1f, 0.14f, 0.21f);
            dropdown.template.GetComponent<UnityEngine.UI.Image>().color = new Color(0.1f, 0.14f, 0.21f);
            item.Find("Item Background").GetComponent<UnityEngine.UI.Image>().color = new Color(0.16f, 0.21f, 0.29f);
            item.Find("Item Checkmark").GetComponent<UnityEngine.UI.Image>().color = new Color(0.3f, 0.8f, 1);
            dropdown.SetValueWithoutNotify(-1);
            foreach (Transform child in menu.GetComponentsInChildren<Transform>(true))
                child.gameObject.layer = LayerMask.NameToLayer("UI");
            PrefabUtility.SaveAsPrefabAsset(menu, MenuPath);
        }
        finally
        {
            SceneManager.SetActiveScene(previous);
            EditorSceneManager.CloseScene(staging, true);
        }

        GameObject cube = PrefabUtility.LoadPrefabContents(CubePath);
        try
        {
            SerializedObject target = new SerializedObject(cube.GetComponent<HazardTarget>());
            target.FindProperty("riskMenuPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(MenuPath);
            target.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(cube, CubePath);
        }
        finally { PrefabUtility.UnloadPrefabContents(cube); }
        AssetDatabase.SaveAssets();
    }

    static TextMeshProUGUI NewText(string name, Transform parent, TMP_FontAsset font)
    {
        GameObject label = new GameObject(name, typeof(RectTransform));
        label.transform.SetParent(parent, false);
        TextMeshProUGUI text = label.AddComponent<TextMeshProUGUI>();
        text.font = font;
        text.fontSize = 26;
        return text;
    }
}
