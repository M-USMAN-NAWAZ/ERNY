using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static class MyRaceRowLayoutChecks
{
    [MenuItem("Tools/Erny/Validate My Races Row Layout")]
    public static void Validate()
    {
        var canvas = new GameObject("My Races layout check", typeof(RectTransform), typeof(Canvas));
        canvas.hideFlags = HideFlags.HideAndDontSave;
        try
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Scene/gettingdata 5.prefab");
            var list = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup),
                typeof(ContentSizeFitter));
            list.transform.SetParent(canvas.transform, false);
            var content = (RectTransform)list.transform;
            content.sizeDelta = new Vector2(1400f, 0f);
            var layout = list.GetComponent<VerticalLayoutGroup>();
            layout.childControlWidth = layout.childControlHeight = false;
            list.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var longRow = UnityEngine.Object.Instantiate(prefab, content).GetComponent<MyEventData>();
            var shortRow = UnityEngine.Object.Instantiate(prefab, content).GetComponent<MyEventData>();
            var longRect = (RectTransform)longRow.transform;
            var shortRect = (RectTransform)shortRow.transform;
            float minimumHeight = shortRect.rect.height;
            var title = longRow.eventname;
            var card = (RectTransform)title.transform.parent;
            var badge = (RectTransform)card.Find("CountDown");

            longRow.SetRaceListTitle("Tampa Electric's Run for the Manatees and the Tampa Bay Family Running Festival");
            shortRow.SetRaceListTitle("Disney Dig & Dash");
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);

            Require(!title.resizeTextForBestFit && title.fontSize == shortRow.eventname.fontSize &&
                title.horizontalOverflow == HorizontalWrapMode.Wrap, "Titles must wrap without shrinking");
            Require(longRect.rect.height > shortRect.rect.height &&
                Mathf.Abs(shortRect.rect.height - minimumHeight) < .1f, "Only multiline rows should grow");
            Require(title.rectTransform.rect.height >= title.preferredHeight &&
                Mathf.Abs(card.rect.height - longRect.rect.height) < .1f,
                "The title and the card must fit the whole multiline row");
            var data = (RectTransform)longRow.date.transform.parent;
            Require(title.rectTransform.offsetMin.y + card.rect.height > data.offsetMax.y,
                "The wrapped title must stay above the date, type, and city");
            Require(title.rectTransform.offsetMax.x <= 0f &&
                Mathf.Approximately(title.rectTransform.anchorMax.x, badge.anchorMin.x),
                "The title must stop before a visible countdown badge");
            Require(Mathf.Abs(content.rect.height - longRect.rect.height - shortRect.rect.height) < .1f &&
                longRect.anchoredPosition.y > shortRect.anchoredPosition.y,
                "The scroll content must fit the rows without overlap");

            float futureTitleWidth = title.rectTransform.rect.width;
            longRow.GetComponent<FutureEventCountdown>().SetDeleteVisible(false);
            Require(!badge.gameObject.activeSelf && title.rectTransform.rect.width > futureTitleWidth,
                "A completed race should be able to use the countdown's space");

            longRow.SetRaceListTitle("5K");
            Require(Mathf.Abs(longRect.rect.height - minimumHeight) < .1f,
                "A renamed race should shrink back to its original row height");
            Debug.Log("My Races row layout checks passed.");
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
