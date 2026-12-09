using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public static class CalendarRowLayoutChecks
{
    [InitializeOnLoadMethod]
    private static void RunRequestedCheck()
    {
        EditorApplication.delayCall += () =>
        {
            const string request = "Library/CalendarRowLayoutChecks.request";
            if (!File.Exists(request)) return;
            File.Delete(request);
            Validate();
        };
    }

    [MenuItem("Tools/Erny/Validate Calendar Row Layout")]
    public static void Validate()
    {
        var canvas = new GameObject("Calendar layout check", typeof(RectTransform), typeof(Canvas));
        canvas.hideFlags = HideFlags.HideAndDontSave;
        try
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/UI/Calendar/Calendar Item Calendar Event.prefab");
            var group = new GameObject("List", typeof(RectTransform), typeof(VerticalLayoutGroup));
            group.transform.SetParent(canvas.transform, false);
            var content = (RectTransform)group.transform;
            content.sizeDelta = new Vector2(840, 1200);
            var layout = group.GetComponent<VerticalLayoutGroup>();
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandHeight = false;

            var longRow = UnityEngine.Object.Instantiate(prefab, content);
            var shortRow = UnityEngine.Object.Instantiate(prefab, content);
            var text = longRow.transform.Find("Title").GetComponent<Text>();
            text.text = "City of Tallahassee Jingle Bell Run Family 5K and Holiday Festival";
            shortRow.transform.Find("Title").GetComponent<Text>().text = "5K";
            var readOnlyRow = longRow.GetComponent<CalendarEventRow>();
            var manualRow = shortRow.GetComponent<CalendarEventRow>();
            readOnlyRow.Initialize(false, false, null);
            manualRow.Initialize(true, true, () => { });
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            var longRect = (RectTransform)longRow.transform;
            var shortRect = (RectTransform)shortRow.transform;
            Require(longRect.rect.height > shortRect.rect.height &&
                text.rectTransform.rect.height + .1f >= text.preferredHeight,
                "A long title should wrap and enlarge the row without clipping");
            Require(longRect.anchoredPosition.y > shortRect.anchoredPosition.y,
                "A multiline row must push the next event below it");

            var swipe = new PointerEventData(null) { delta = new Vector2(-60, 0), position = new Vector2(-60, 0) };
            readOnlyRow.OnBeginDrag(swipe);
            readOnlyRow.OnEndDrag(swipe);
            manualRow.OnBeginDrag(swipe);
            manualRow.OnEndDrag(swipe);
            Require(!longRow.transform.Find("Delete").gameObject.activeSelf &&
                 shortRow.transform.Find("Delete").gameObject.activeSelf,
                "Only manually created calendar events should reveal their Delete button");
            File.WriteAllText("Library/CalendarRowLayoutChecks.result", "PASS: wrapping, measured row heights, and manual-only swipe delete");
            Debug.Log("Calendar row layout checks passed.");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(canvas);
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
